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
        [SerializeField] private Light2D npcFocusLight;
        [SerializeField] private float focusLightActiveIntensity = 0.80f;
        [SerializeField] private Vector3 restingLocalPosition = new Vector3(-2.1f, -0.35f, 0f);
        [SerializeField] private float breathingAmplitude = 0.012f;
        [SerializeField] private float breathingSpeed = 1.65f;

        private string _activeNpcId = string.Empty;
        private Vector3 _baseScale = Vector3.one;
        private Color _baseTint = Color.white;
        private float _targetLightIntensity;
        private Coroutine _reactionRoutine;

        private void Awake()
        {
            if (portraitRenderer != null)
            {
                _baseScale = portraitRenderer.transform.localScale;
                restingLocalPosition = portraitRenderer.transform.localPosition;
            }
            _targetLightIntensity = npcFocusLight != null ? focusLightActiveIntensity : 0f;
        }

        public void ShowNpc(string npcId)
        {
            if (portraitRenderer == null) return;
            if (_activeNpcId == npcId && portraitRenderer.enabled) return;

            _activeNpcId = npcId;
            Sprite next = npcId == "npc_alaric"
                ? alaricSprite
                : npcId == "npc_vaelen"
                    ? vaelenSprite
                    : sorenSprite;
            portraitRenderer.sprite = next;
            portraitRenderer.enabled = next != null;
            _targetLightIntensity = next != null ? focusLightActiveIntensity : 0f;

            if (next != null)
            {
                StopReactionIfRunning();
                _reactionRoutine = StartCoroutine(EntranceRoutine());
            }
        }

        public void PlayTensionShakeAndFlash()
        {
            if (portraitRenderer == null || !portraitRenderer.enabled) return;
            StopReactionIfRunning();
            _reactionRoutine = StartCoroutine(DamageFlashRoutine());
        }

        private void Update()
        {
            if (npcFocusLight != null)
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
            portraitRenderer.transform.localPosition = restingLocalPosition;
            portraitRenderer.color = _baseTint;
            _reactionRoutine = null;
        }

        private void StopReactionIfRunning()
        {
            if (_reactionRoutine != null)
            {
                StopCoroutine(_reactionRoutine);
                _reactionRoutine = null;
            }
        }
    }
}
