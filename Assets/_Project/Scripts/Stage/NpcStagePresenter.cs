using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Zindan.Stage
{
    /// <summary>
    /// Face-to-face NPC presenter for Soren and Yüzbaşı Alaric inside Altın Kadeh Hanı:
    /// smooth entrance slide, idle sine breathing, soft warm 2D URP focus fill light,
    /// and tension/damage shake + crimson flash.
    /// </summary>
    public sealed class NpcStagePresenter : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer portraitRenderer;
        [SerializeField] private Sprite sorenSprite;
        [SerializeField] private Sprite alaricSprite;
        [SerializeField] private Sprite vaelenSprite;
        [SerializeField] private Sprite brokkSprite;
        [SerializeField] private Sprite cassianSprite;
        [SerializeField] private Sprite vaelgorSprite;
        [SerializeField] private Light2D npcFocusLight;
        [SerializeField] private Material unlitFlashTemplateMaterial;
        [SerializeField] private float focusLightActiveIntensity = 0.80f;
        [SerializeField] private Vector3 restingLocalPosition = new Vector3(-2.1f, -0.35f, 0f);
        [SerializeField] private float breathingAmplitude = 0.012f;
        [SerializeField] private float breathingSpeed = 1.65f;

        private string _activeNpcId = string.Empty;
        private string _queuedNpcId;
        private Vector3 _baseScale = Vector3.one;
        private Quaternion _baseRotation = Quaternion.identity;
        private Color _baseTint = Color.white;
        private Material _baseMaterial;
        private Material _flashMaterial;
        private float _targetLightIntensity;
        private bool _isActionReactionActive;
        private Coroutine _reactionRoutine;

        public Vector3 PortraitWorldPosition => portraitRenderer != null ? portraitRenderer.bounds.center : transform.position;

        private void Awake()
        {
            if (portraitRenderer != null)
            {
                _baseScale = portraitRenderer.transform.localScale;
                _baseRotation = portraitRenderer.transform.localRotation;
                _baseTint = portraitRenderer.color;
                _baseMaterial = portraitRenderer.sharedMaterial;
                restingLocalPosition = portraitRenderer.transform.localPosition;
            }
            _targetLightIntensity = npcFocusLight != null ? focusLightActiveIntensity : 0f;

            if (unlitFlashTemplateMaterial != null)
            {
                _flashMaterial = new Material(unlitFlashTemplateMaterial)
                {
                    name = "Runtime_NpcWhiteFlash",
                    hideFlags = HideFlags.DontSave
                };
            }
            else
            {
                Shader unlitShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
                if (unlitShader != null)
                {
                    _flashMaterial = new Material(unlitShader)
                    {
                        name = "Runtime_NpcWhiteFlash",
                        hideFlags = HideFlags.DontSave
                    };
                }
            }
        }

        private void OnDisable()
        {
            StopReactionIfRunning();
            _queuedNpcId = null;
            ResetPortraitState();
        }

        private void OnDestroy()
        {
            StopReactionIfRunning();
            _queuedNpcId = null;
            ResetPortraitState();

            if (_flashMaterial != null)
            {
                Destroy(_flashMaterial);
                _flashMaterial = null;
            }
        }

        public void ShowNpc(string npcId)
        {
            _queuedNpcId = null;
            if (portraitRenderer == null) return;

            if (string.IsNullOrEmpty(npcId) || npcId == "none")
            {
                _activeNpcId = "none";
                portraitRenderer.enabled = false;
                _targetLightIntensity = 0f;
                return;
            }

            if (_activeNpcId == npcId && portraitRenderer.enabled) return;

            _activeNpcId = npcId;
            Sprite next = npcId == "npc_alaric"
                ? alaricSprite
                : npcId == "npc_vaelen"
                    ? vaelenSprite
                    : npcId == "npc_brokk"
                        ? brokkSprite
                        : npcId == "npc_cassian"
                            ? cassianSprite
                            : npcId == "npc_vaelgor"
                                ? vaelgorSprite
                                : sorenSprite;
            portraitRenderer.sprite = next;
            portraitRenderer.enabled = next != null;
            _targetLightIntensity = next != null ? focusLightActiveIntensity : 0f;

            if (next != null)
            {
                StopReactionIfRunning();
                ResetPortraitState();
                _reactionRoutine = StartCoroutine(EntranceRoutine());
            }
        }

        public void QueueShowNpc(string npcId)
        {
            if (_isActionReactionActive)
            {
                _queuedNpcId = npcId;
                return;
            }
            ShowNpc(npcId);
        }

        public void PlayTensionShakeAndFlash()
        {
            if (portraitRenderer == null || !portraitRenderer.enabled) return;
            StopReactionIfRunning();
            ResetPortraitState();
            _isActionReactionActive = true;
            _reactionRoutine = StartCoroutine(DamageFlashRoutine());
        }

        public void PlayHitReaction(float directionX = -1f, bool heavy = false)
        {
            if (portraitRenderer == null || !portraitRenderer.enabled) return;
            StopReactionIfRunning();
            ResetPortraitState();
            _isActionReactionActive = true;
            float dir = Mathf.Approximately(directionX, 0f) ? -1f : Mathf.Sign(directionX);
            _reactionRoutine = StartCoroutine(HitReactionRoutine(dir, heavy));
        }

        public void PlayCounterLunge(float directionX = 1f)
        {
            if (portraitRenderer == null || !portraitRenderer.enabled) return;
            StopReactionIfRunning();
            ResetPortraitState();
            _isActionReactionActive = true;
            float dir = Mathf.Approximately(directionX, 0f) ? 1f : Mathf.Sign(directionX);
            _reactionRoutine = StartCoroutine(CounterLungeRoutine(dir));
        }

        private void Update()
        {
            if (npcFocusLight != null && !_isActionReactionActive)
            {
                float k = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
                npcFocusLight.intensity = Mathf.Lerp(npcFocusLight.intensity, _targetLightIntensity, k);
            }

            if (portraitRenderer == null || !portraitRenderer.enabled) return;
            float breath = 1f + Mathf.Sin(Time.unscaledTime * breathingSpeed) * breathingAmplitude;
            portraitRenderer.transform.localScale = new Vector3(_baseScale.x, _baseScale.y * breath, _baseScale.z);
        }

        private IEnumerator EntranceRoutine()
        {
            float elapsed = 0f;
            float duration = 0.35f;
            Vector3 from = restingLocalPosition + new Vector3(0f, -0.35f, 0f);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / duration), 3f);
                portraitRenderer.transform.localPosition = Vector3.Lerp(from, restingLocalPosition, k);
                portraitRenderer.color = new Color(_baseTint.r, _baseTint.g, _baseTint.b, k);
                yield return null;
            }
            portraitRenderer.transform.localPosition = restingLocalPosition;
            portraitRenderer.color = _baseTint;
            _reactionRoutine = null;
        }

        private IEnumerator DamageFlashRoutine()
        {
            float elapsed = 0f;
            float duration = 0.34f;
            Color flash = new Color(1f, 0.22f, 0.22f, 1f);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float damp = 1f - Mathf.Clamp01(elapsed / duration);
                Vector3 jitter = new Vector3(
                    Mathf.Sin(elapsed * 72f) * 0.16f * damp,
                    Mathf.Cos(elapsed * 58f) * 0.08f * damp,
                    0f);
                portraitRenderer.transform.localPosition = restingLocalPosition + jitter;
                portraitRenderer.color = Color.Lerp(_baseTint, flash, damp);
                yield return null;
            }
            CompleteActionReaction();
        }

        private IEnumerator HitReactionRoutine(float dirX, bool heavy)
        {
            float elapsed = 0f;
            float flashDuration = heavy ? 0.11f : 0.075f;
            float totalDuration = heavy ? 0.44f : 0.32f;
            float knockDistance = heavy ? 0.48f : 0.28f;
            float tiltAngle = (heavy ? -11.5f : -6.5f) * dirX;
            float baseLight = npcFocusLight != null ? _targetLightIntensity : 0f;
            float peakLight = heavy ? baseLight + 1.55f : baseLight + 0.95f;
            Color crimson = new Color(1f, 0.24f, 0.22f, 1f);

            if (_flashMaterial != null)
            {
                portraitRenderer.sharedMaterial = _flashMaterial;
            }
            portraitRenderer.color = Color.white;
            if (npcFocusLight != null) npcFocusLight.intensity = peakLight;

            while (elapsed < totalDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / totalDuration);

                // Quick recoil outward, then damped return to resting position
                float recoilCurve = t < 0.22f
                    ? Mathf.Sin((t / 0.22f) * Mathf.PI * 0.5f)
                    : Mathf.Pow(1f - ((t - 0.22f) / 0.78f), 2.2f);
                float microShake = (1f - t) * Mathf.Sin(elapsed * 78f) * (heavy ? 0.08f : 0.045f);
                portraitRenderer.transform.localPosition = restingLocalPosition + new Vector3(dirX * knockDistance * recoilCurve + microShake, 0.04f * recoilCurve, 0f);
                portraitRenderer.transform.localRotation = _baseRotation * Quaternion.Euler(0f, 0f, tiltAngle * recoilCurve);

                if (elapsed < flashDuration)
                {
                    portraitRenderer.color = Color.white;
                    if (npcFocusLight != null) npcFocusLight.intensity = peakLight;
                }
                else
                {
                    if (_baseMaterial != null && portraitRenderer.sharedMaterial != _baseMaterial)
                    {
                        portraitRenderer.sharedMaterial = _baseMaterial;
                    }
                    float recoverT = Mathf.Clamp01((elapsed - flashDuration) / Mathf.Max(0.01f, totalDuration - flashDuration));
                    portraitRenderer.color = Color.Lerp(crimson, _baseTint, recoverT);
                    if (npcFocusLight != null) npcFocusLight.intensity = Mathf.Lerp(peakLight, baseLight, recoverT);
                }

                yield return null;
            }

            CompleteActionReaction();
        }

        private IEnumerator CounterLungeRoutine(float dirX)
        {
            float elapsed = 0f;
            float totalDuration = 0.36f;
            float lungeDistance = 0.55f;
            float lungeTilt = -8.0f * dirX;
            Color crimson = new Color(1f, 0.32f, 0.24f, 1f);

            while (elapsed < totalDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / totalDuration);

                // Wind-up slightly back, then sharp forward lunge, then recover
                float offsetFactor;
                if (t < 0.25f)
                {
                    offsetFactor = Mathf.Lerp(0f, -0.22f, t / 0.25f);
                }
                else if (t < 0.50f)
                {
                    float p = (t - 0.25f) / 0.25f;
                    offsetFactor = Mathf.Lerp(-0.22f, 1.0f, 1f - Mathf.Pow(1f - p, 3f));
                }
                else
                {
                    float p = (t - 0.50f) / 0.50f;
                    offsetFactor = Mathf.Lerp(1.0f, 0f, p * p * (3f - 2f * p));
                }

                portraitRenderer.transform.localPosition = restingLocalPosition + new Vector3(dirX * lungeDistance * offsetFactor, 0.05f * Mathf.Max(0f, offsetFactor), 0f);
                portraitRenderer.transform.localRotation = _baseRotation * Quaternion.Euler(0f, 0f, lungeTilt * offsetFactor);
                portraitRenderer.color = Color.Lerp(_baseTint, crimson, Mathf.Clamp01(offsetFactor * 0.85f));
                yield return null;
            }

            CompleteActionReaction();
        }

        private void CompleteActionReaction()
        {
            ResetPortraitState();
            _isActionReactionActive = false;
            _reactionRoutine = null;

            if (!string.IsNullOrEmpty(_queuedNpcId))
            {
                string nextNpc = _queuedNpcId;
                _queuedNpcId = null;
                ShowNpc(nextNpc);
            }
        }

        private void ResetPortraitState()
        {
            if (portraitRenderer != null)
            {
                portraitRenderer.transform.localPosition = restingLocalPosition;
                portraitRenderer.transform.localRotation = _baseRotation;
                portraitRenderer.color = _baseTint;
                if (_baseMaterial != null && portraitRenderer.sharedMaterial != _baseMaterial)
                {
                    portraitRenderer.sharedMaterial = _baseMaterial;
                }
            }

            if (npcFocusLight != null)
            {
                npcFocusLight.intensity = _targetLightIntensity;
            }
        }

        private void StopReactionIfRunning()
        {
            if (_reactionRoutine != null)
            {
                StopCoroutine(_reactionRoutine);
                _reactionRoutine = null;
            }
            _isActionReactionActive = false;
        }
    }
}
