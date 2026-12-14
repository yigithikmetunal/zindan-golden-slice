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
        private float _shakeMagnitude;
        private float _baseEmberRate = 18f;

        private Coroutine _vignetteRoutine;
        private Coroutine _assistBeamRoutine;
        private Coroutine _hitstopRoutine;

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
                    float intensity = _shakeMagnitude * (_shakeTimer / 0.25f);
                    shakeOffset = new Vector3(
                        Random.Range(-intensity, intensity),
                        Random.Range(-intensity, intensity),
                        0f);
                }

                stageCamera.transform.position = _cameraOrigin + shakeOffset;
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

            if (_hitstopRoutine != null) StopCoroutine(_hitstopRoutine);
            _hitstopRoutine = StartCoroutine(HitstopRoutine(0.15f));
        }

        public void TriggerCameraShake(float duration, float magnitude)
        {
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
            _shakeMagnitude = Mathf.Max(_shakeMagnitude, magnitude);
        }

        private void PulseCrimsonVignette(float peakAlpha, float duration)
        {
            if (crimsonVignetteOverlay == null) return;
            if (_vignetteRoutine != null) StopCoroutine(_vignetteRoutine);
            _vignetteRoutine = StartCoroutine(VignettePulseRoutine(peakAlpha, duration));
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

        private IEnumerator HitstopRoutine(float realtimeSeconds)
        {
            float previousScale = Time.timeScale;
            Time.timeScale = 0.04f;
            yield return new WaitForSecondsRealtime(realtimeSeconds);
            Time.timeScale = previousScale > 0f ? previousScale : 1f;
            _hitstopRoutine = null;
        }
    }
}
