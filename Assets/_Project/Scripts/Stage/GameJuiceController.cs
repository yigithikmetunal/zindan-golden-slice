using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Audio;

namespace Zindan.Stage
{
    /// <summary>
    /// Cinematic Game Juice controller for the Golden Slice:
    /// 1. Clutch d20 start: 0.5s 8% camera zoom-in, subtle backdrop dimming, ambience ducking + heartbeat.
    /// 2. Ally Assist: golden streak/spark flying from helper portrait to d20 + camera impact punch + chime.
    /// 3. Threat Clock advance: brief shake, crimson vignette pulse, boosted ember emission + dark bell.
    /// 4. 0 HP -> Permanent Scar: 0.15s hitstop, heavy camera shake, crimson edge flash + muffled impact.
    /// </summary>
    public sealed class GameJuiceController : MonoBehaviour
    {
        [Header("Camera & Stage References")]
        [SerializeField] private Camera stageCamera;
        [SerializeField] private SpriteRenderer backdropDimmer;
        [SerializeField] private ParticleSystem ashEmberParticles;
        [SerializeField] private GoldenSliceAudioManager audioManager;

        [Header("Screen-Space Juice Overlays")]
        [SerializeField] private Image crimsonVignetteOverlay;
        [SerializeField] private RectTransform assistBeamRect;
        [SerializeField] private Image assistBeamImage;

        private float _defaultOrthoSize = 5.4f;
        private float _targetOrthoSize = 5.4f;
        private Vector3 _cameraOrigin = new Vector3(0f, 0f, -10f);
        private float _targetDimAlpha;
        private float _shakeTimer;
        private float _shakeDuration = 0.25f;
        private float _shakeMagnitude;
        private Vector3 _punchOffset;
        private float _baseEmberRate = 18f;
        private float _savedTimeScale = 1f;
        private bool _isInHitstop;
        private float _hitstopEndUnscaled;

        private Coroutine _vignetteRoutine;
        private Coroutine _assistBeamRoutine;
        private Coroutine _hitstopRoutine;
        private Coroutine _punchRoutine;

        private void Awake()
        {
            if (stageCamera == null) stageCamera = Camera.main;
            if (stageCamera != null)
            {
                _defaultOrthoSize = stageCamera.orthographicSize;
                _targetOrthoSize = _defaultOrthoSize;
                _cameraOrigin = stageCamera.transform.position;
            }

            if (assistBeamRect != null) assistBeamRect.gameObject.SetActive(false);
            if (crimsonVignetteOverlay != null) crimsonVignetteOverlay.color = new Color(0.72f, 0.12f, 0.15f, 0f);
        }

        private void OnDisable()
        {
            StopAllJuiceRoutines();
            RestoreTimeScale();
            _punchOffset = Vector3.zero;
            _shakeTimer = 0f;
            _shakeDuration = 0f;
            _shakeMagnitude = 0f;
            if (stageCamera != null) stageCamera.transform.position = _cameraOrigin;
        }

        private void OnDestroy()
        {
            StopAllJuiceRoutines();
            RestoreTimeScale();
        }

        private void Update()
        {
            if (stageCamera != null)
            {
                float k = 1f - Mathf.Exp(-6.5f * Time.unscaledDeltaTime);
                stageCamera.orthographicSize = Mathf.Lerp(stageCamera.orthographicSize, _targetOrthoSize, k);

                Vector3 shakeOffset = Vector3.zero;
                if (_shakeTimer > 0f)
                {
                    _shakeTimer = Mathf.Max(0f, _shakeTimer - Time.unscaledDeltaTime);
                    if (_shakeTimer <= 0f)
                    {
                        _shakeTimer = 0f;
                        _shakeDuration = 0f;
                        _shakeMagnitude = 0f;
                    }
                    else
                    {
                        float intensity = _shakeMagnitude * (_shakeTimer / Mathf.Max(0.01f, _shakeDuration));
                        shakeOffset = new Vector3(
                            Random.Range(-intensity, intensity),
                            Random.Range(-intensity, intensity),
                            0f);
                    }
                }
                else
                {
                    _shakeMagnitude = 0f;
                    _shakeDuration = 0f;
                }

                stageCamera.transform.position = _cameraOrigin + shakeOffset + _punchOffset;
            }

            if (backdropDimmer != null)
            {
                var c = backdropDimmer.color;
                c.a = Mathf.Lerp(c.a, _targetDimAlpha, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
                backdropDimmer.color = c;
            }
        }

        /// <summary>0.5s smooth 8% zoom-in + backdrop dimming + ambience ducking + heartbeat.</summary>
        public void SetClutchFocus(bool active)
        {
            _targetOrthoSize = active ? _defaultOrthoSize * 0.92f : _defaultOrthoSize;
            _targetDimAlpha = active ? 0.42f : 0f;
            audioManager?.SetClutchDucking(active);
        }

        /// <summary>Golden flying streak from helper portrait to d20 modal + micro camera punch + metallic chime.</summary>
        public void PlayAssistJuice(Vector2 fromScreenPos, Vector2 toScreenPos)
        {
            TriggerCameraShake(0.16f, 0.12f);
            audioManager?.PlayAssistChime();

            if (assistBeamRect != null)
            {
                if (_assistBeamRoutine != null) StopCoroutine(_assistBeamRoutine);
                _assistBeamRoutine = StartCoroutine(AssistStreakRoutine(fromScreenPos, toScreenPos));
            }
        }

        /// <summary>Threat Clock tick: edge vibration, crimson flash, boosted embers + dark bell.</summary>
        public void PlayClockAdvanceJuice(int newSegments)
        {
            TriggerCameraShake(0.22f, 0.16f);
            audioManager?.PlayClockBell();
            PulseCrimsonVignette(0.32f, 0.45f);

            if (ashEmberParticles != null)
            {
                var emission = ashEmberParticles.emission;
                emission.rateOverTime = _baseEmberRate + newSegments * 14f;
            }
        }

        /// <summary>0 HP -> Permanent Scar: 0.15s hitstop, heavy shake, blood-crimson flash + muffled impact.</summary>
        public void PlayScarHitstopJuice()
        {
            TriggerCameraShake(0.38f, 0.32f);
            audioManager?.PlayScarImpact();
            PulseCrimsonVignette(0.62f, 0.85f);
            TriggerHitstop(0.15f, 0.04f);
        }

        /// <summary>Boss phase shift: roar SFX, dramatic camera zoom pulse, hitstop, shake & crimson surge.</summary>
        public void PlayBossPhaseTransitionJuice()
        {
            audioManager?.PlayBossRoar();
            TriggerCameraShake(0.45f, 0.28f);
            PulseCrimsonVignette(0.48f, 0.90f);
            TriggerHitstop(0.10f, 0.06f);
            _targetOrthoSize = _defaultOrthoSize * 0.90f;
            if (ashEmberParticles != null)
            {
                var emission = ashEmberParticles.emission;
                emission.rateOverTime = _baseEmberRate + 36f;
            }
        }

        public void SetWorldClockCrimsonTint(int stage)
        {
            if (crimsonVignetteOverlay == null || _vignetteRoutine != null) return;
            float baseAlpha = stage >= 8 ? 0.34f : stage >= 6 ? 0.16f : 0f;
            crimsonVignetteOverlay.color = new Color(0.68f, 0.10f, 0.12f, baseAlpha);
        }

        public void TriggerCameraShake(float duration, float magnitude)
        {
            float clampedDuration = Mathf.Max(0.01f, duration);
            if (clampedDuration >= _shakeTimer)
            {
                _shakeDuration = clampedDuration;
                _shakeTimer = clampedDuration;
            }
            _shakeMagnitude = Mathf.Max(_shakeMagnitude, magnitude);
        }

        public void PlayAttackPunch(Vector2 direction, float magnitude, float duration, float hitstopSeconds = 0f)
        {
            if (hitstopSeconds > 0f)
            {
                TriggerHitstop(hitstopSeconds);
            }

            if (stageCamera == null) return;
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            float clampedDuration = Mathf.Max(0.04f, duration);

            if (_punchRoutine != null) StopCoroutine(_punchRoutine);
            _punchRoutine = StartCoroutine(AttackPunchRoutine(dir, magnitude, clampedDuration));
        }

        public void TriggerHitstop(float realtimeSeconds, float scale = 0.04f)
        {
            if (realtimeSeconds <= 0f) return;

            if (!_isInHitstop)
            {
                if (Time.timeScale <= 0f) return;
                _savedTimeScale = Time.timeScale;
                _isInHitstop = true;
            }
            else if ((_hitstopEndUnscaled - Time.unscaledTime) > realtimeSeconds)
            {
                return;
            }

            _hitstopEndUnscaled = Time.unscaledTime + realtimeSeconds;

            if (_hitstopRoutine != null) StopCoroutine(_hitstopRoutine);
            _hitstopRoutine = StartCoroutine(HitstopRoutine(realtimeSeconds, Mathf.Clamp(scale, 0f, 1f)));
        }

        private void PulseCrimsonVignette(float peakAlpha, float duration)
        {
            if (crimsonVignetteOverlay == null) return;
            if (_vignetteRoutine != null) StopCoroutine(_vignetteRoutine);
            _vignetteRoutine = StartCoroutine(VignettePulseRoutine(peakAlpha, duration));
        }

        private IEnumerator AttackPunchRoutine(Vector2 dir, float magnitude, float duration)
        {
            float elapsed = 0f;
            float peakTime = duration * 0.22f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float weight;
                if (elapsed <= peakTime)
                {
                    weight = Mathf.Sin((elapsed / Mathf.Max(0.001f, peakTime)) * Mathf.PI * 0.5f);
                }
                else
                {
                    float recoverT = Mathf.Clamp01((elapsed - peakTime) / Mathf.Max(0.001f, duration - peakTime));
                    weight = Mathf.Pow(1f - recoverT, 2.4f);
                }

                _punchOffset = new Vector3(dir.x, dir.y, 0f) * (magnitude * weight);
                yield return null;
            }

            _punchOffset = Vector3.zero;
            _punchRoutine = null;
        }

        private IEnumerator VignettePulseRoutine(float peakAlpha, float duration)
        {
            float elapsed = 0f;
            Color baseCol = new Color(0.722f, 0.161f, 0.184f, 0f);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float alpha = t < 0.2f ? Mathf.Lerp(0f, peakAlpha, t / 0.2f) : Mathf.Lerp(peakAlpha, 0f, (t - 0.2f) / 0.8f);
                crimsonVignetteOverlay.color = new Color(baseCol.r, baseCol.g, baseCol.b, alpha);
                yield return null;
            }
            crimsonVignetteOverlay.color = baseCol;
            _vignetteRoutine = null;
        }

        private IEnumerator AssistStreakRoutine(Vector2 from, Vector2 to)
        {
            assistBeamRect.gameObject.SetActive(true);
            float elapsed = 0f;
            float duration = 0.28f;
            Vector2 dir = (to - from).normalized;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            assistBeamRect.rotation = Quaternion.Euler(0f, 0f, angle);

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(elapsed / duration);
                assistBeamRect.position = Vector2.Lerp(from, to, k);
                if (assistBeamImage != null)
                {
                    assistBeamImage.color = new Color(0.95f, 0.78f, 0.30f, 1f - k * 0.4f);
                }
                yield return null;
            }

            assistBeamRect.gameObject.SetActive(false);
            _assistBeamRoutine = null;
        }

        private IEnumerator HitstopRoutine(float realtimeSeconds, float scale)
        {
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(realtimeSeconds);
            RestoreTimeScale();
            _hitstopRoutine = null;
        }

        private void RestoreTimeScale()
        {
            if (!_isInHitstop) return;
            Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
            _isInHitstop = false;
            _hitstopEndUnscaled = 0f;
        }

        private void StopAllJuiceRoutines()
        {
            if (_vignetteRoutine != null) { StopCoroutine(_vignetteRoutine); _vignetteRoutine = null; }
            if (_assistBeamRoutine != null) { StopCoroutine(_assistBeamRoutine); _assistBeamRoutine = null; }
            if (_hitstopRoutine != null) { StopCoroutine(_hitstopRoutine); _hitstopRoutine = null; }
            if (_punchRoutine != null) { StopCoroutine(_punchRoutine); _punchRoutine = null; }
        }
    }
}
