using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Zindan.Audio;

namespace Zindan.Stage
{
    /// <summary>
    /// Seamless 2.5D region crossfade controller transitioning between
    /// Altın Kadeh Hanı ("tavern") and Fısıldayan Orman ("forest"):
    /// fades full-screen overlay, swaps 3 parallax SpriteRenderers (keeping 10% bleed scale),
    /// retunes 2D URP lights & flickers, updates particle palette, and crossfades ambience audio.
    /// </summary>
    public sealed class StageRegionController : MonoBehaviour
    {
        [Header("Parallax Layer Renderers")]
        [SerializeField] private SpriteRenderer bgRenderer;
        [SerializeField] private SpriteRenderer midRenderer;
        [SerializeField] private SpriteRenderer fgRenderer;

        [Header("Tavern Sprites (Chapter 1)")]
        [SerializeField] private Sprite tavernBg;
        [SerializeField] private Sprite tavernMid;
        [SerializeField] private Sprite tavernFg;

        [Header("Forest Sprites (Chapter 2)")]
        [SerializeField] private Sprite forestBg;
        [SerializeField] private Sprite forestMid;
        [SerializeField] private Sprite forestFg;

        [Header("Mines Sprites (Chapter 3)")]
        [SerializeField] private Sprite minesBg;
        [SerializeField] private Sprite minesMid;
        [SerializeField] private Sprite minesFg;

        [Header("Undercity Sprites (Chapter 4)")]
        [SerializeField] private Sprite undercityBg;
        [SerializeField] private Sprite undercityMid;
        [SerializeField] private Sprite undercityFg;

        [Header("Crimson Dungeon Sprites (Chapter 5)")]
        [SerializeField] private Sprite dungeonBg;
        [SerializeField] private Sprite dungeonMid;
        [SerializeField] private Sprite dungeonFg;

        [Header("2D URP Lights & Flickers")]
        [SerializeField] private Light2D globalLight;
        [SerializeField] private Light2D primaryAccentLight;
        [SerializeField] private FlickerLight2D primaryAccentFlicker;
        [SerializeField] private Light2D secondaryAccentLight;
        [SerializeField] private FlickerLight2D secondaryAccentFlicker;
        [SerializeField] private Light2D npcFocusLight;

        [Header("Particles & Transitions")]
        [SerializeField] private ParticleSystem primaryParticles;
        [SerializeField] private ParticleSystem dustParticles;
        [SerializeField] private Image regionFadeOverlay;
        [SerializeField] private GoldenSliceAudioManager audioManager;

        [Header("Scale Parameters")]
        [SerializeField] private float cameraOrthoSize = 5.4f;
        [SerializeField] private float referenceAspect = 16f / 9f;
        [SerializeField] private float parallaxBleedFactor = 1.10f;

        private string _activeRegionId = "tavern";
        private int _worldClockStage;
        private Coroutine _transitionRoutine;

        public void ApplyWorldClockAtmosphere(int stage)
        {
            _worldClockStage = stage;
            if (globalLight != null && stage >= 6)
            {
                globalLight.color = Color.Lerp(globalLight.color, Hex("#3A1014"), stage >= 8 ? 0.65f : 0.35f);
            }
            if (primaryParticles != null && stage >= 6)
            {
                var em = primaryParticles.emission;
                em.rateOverTime = stage >= 8 ? 42f : 28f;
            }
        }

        private void Awake()
        {
            if (regionFadeOverlay != null)
            {
                regionFadeOverlay.raycastTarget = false;
                var c = regionFadeOverlay.color;
                c.a = 0f;
                regionFadeOverlay.color = c;
            }
        }

        public void SetRegionImmediate(string regionId)
        {
            string normalized = NormalizeRegion(regionId);
            _activeRegionId = normalized;
            if (_transitionRoutine != null)
            {
                StopCoroutine(_transitionRoutine);
                _transitionRoutine = null;
            }

            ApplyRegionVisuals(normalized);
            audioManager?.SetRegionAmbience(normalized);
            SetFadeAlpha(0f);
        }

        public void TransitionToRegion(string regionId)
        {
            string normalized = NormalizeRegion(regionId);
            if (_activeRegionId == normalized) return;
            _activeRegionId = normalized;

            if (_transitionRoutine != null) StopCoroutine(_transitionRoutine);
            _transitionRoutine = StartCoroutine(TransitionRoutine(normalized));
        }

        private IEnumerator TransitionRoutine(string regionId)
        {
            float half = 0.42f;
            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                SetFadeAlpha(Mathf.Clamp01(t / half));
                yield return null;
            }

            SetFadeAlpha(1f);
            ApplyRegionVisuals(regionId);
            audioManager?.SetRegionAmbience(regionId);

            t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                SetFadeAlpha(1f - Mathf.Clamp01(t / half));
                yield return null;
            }

            SetFadeAlpha(0f);
            _transitionRoutine = null;
        }

        private void ApplyRegionVisuals(string regionId)
        {
            bool isDungeon = regionId == "dungeon";
            bool isUndercity = regionId == "undercity";
            bool isMines = regionId == "mines";
            bool isForest = regionId == "forest";
            float targetH = cameraOrthoSize * 2f * parallaxBleedFactor;
            float targetW = targetH * referenceAspect;

            SwapLayer(bgRenderer, isDungeon ? dungeonBg : isUndercity ? undercityBg : isMines ? minesBg : isForest ? forestBg : tavernBg, targetW, targetH);
            SwapLayer(midRenderer, isDungeon ? dungeonMid : isUndercity ? undercityMid : isMines ? minesMid : isForest ? forestMid : tavernMid, targetW, targetH);
            SwapLayer(fgRenderer, isDungeon ? dungeonFg : isUndercity ? undercityFg : isMines ? minesFg : isForest ? forestFg : tavernFg, targetW, targetH);

            if (isDungeon)
            {
                if (globalLight != null)
                {
                    globalLight.color = Hex("#2B0D11");
                    globalLight.intensity = 0.38f;
                }
                if (primaryAccentLight != null)
                {
                    primaryAccentLight.transform.localPosition = new Vector3(0.5f, -3.2f, 0f);
                    primaryAccentLight.pointLightOuterRadius = 15.5f;
                    primaryAccentLight.pointLightInnerRadius = 3.0f;
                }
                primaryAccentFlicker?.Configure(Hex("#FF4A1A"), Hex("#A8171C"), 1.65f, 0.16f, 2.4f);

                if (secondaryAccentLight != null)
                {
                    secondaryAccentLight.transform.localPosition = new Vector3(-5.8f, 2.0f, 0f);
                    secondaryAccentLight.pointLightOuterRadius = 12.0f;
                }
                secondaryAccentFlicker?.Configure(Hex("#D96B27"), Hex("#6E1419"), 0.90f, 0.12f, 1.5f);

                if (npcFocusLight != null)
                    npcFocusLight.color = Hex("#FFBDA3");

                RetintParticles(primaryParticles, Hex("#FF4E24"), 28f);
                RetintParticles(dustParticles, new Color(0.95f, 0.62f, 0.52f, 0.30f), 22f);
            }
            else if (isUndercity)
            {
                if (globalLight != null)
                {
                    globalLight.color = Hex("#0B2226");
                    globalLight.intensity = 0.44f;
                }
                if (primaryAccentLight != null)
                {
                    primaryAccentLight.transform.localPosition = new Vector3(-2.8f, 1.8f, 0f);
                    primaryAccentLight.pointLightOuterRadius = 15.0f;
                    primaryAccentLight.pointLightInnerRadius = 2.4f;
                }
                primaryAccentFlicker?.Configure(Hex("#20E3C2"), Hex("#0D9488"), 1.25f, 0.14f, 1.3f);

                if (secondaryAccentLight != null)
                {
                    secondaryAccentLight.transform.localPosition = new Vector3(5.6f, -1.6f, 0f);
                    secondaryAccentLight.pointLightOuterRadius = 12.0f;
                }
                secondaryAccentFlicker?.Configure(Hex("#F5B84C"), Hex("#C83E3B"), 0.85f, 0.12f, 1.8f);

                if (npcFocusLight != null)
                    npcFocusLight.color = Hex("#CCFBF1");

                RetintParticles(primaryParticles, Hex("#34F5D5"), 18f);
                RetintParticles(dustParticles, new Color(0.68f, 0.96f, 0.92f, 0.28f), 16f);
            }
            else if (isMines)
            {
                if (globalLight != null)
                {
                    globalLight.color = Hex("#241412");
                    globalLight.intensity = 0.34f;
                }
                if (primaryAccentLight != null)
                {
                    primaryAccentLight.transform.localPosition = new Vector3(4.5f, -3.4f, 0f);
                    primaryAccentLight.pointLightOuterRadius = 14.5f;
                    primaryAccentLight.pointLightInnerRadius = 2.8f;
                }
                primaryAccentFlicker?.Configure(Hex("#FF6B1A"), Hex("#D92B1C"), 1.55f, 0.15f, 2.2f);

                if (secondaryAccentLight != null)
                {
                    secondaryAccentLight.transform.localPosition = new Vector3(-4.6f, 0.4f, 0f);
                    secondaryAccentLight.pointLightOuterRadius = 11.0f;
                }
                secondaryAccentFlicker?.Configure(Hex("#5CA8D6"), Hex("#A8383B"), 0.62f, 0.10f, 1.2f);

                if (npcFocusLight != null)
                    npcFocusLight.color = Hex("#FFD1A1");

                RetintParticles(primaryParticles, Hex("#FF7824"), 22f);
                RetintParticles(dustParticles, new Color(0.92f, 0.78f, 0.68f, 0.28f), 18f);
            }
            else if (isForest)
            {
                if (globalLight != null)
                {
                    globalLight.color = Hex("#142235");
                    globalLight.intensity = 0.42f;
                }
                if (primaryAccentLight != null)
                {
                    primaryAccentLight.transform.localPosition = new Vector3(-2.4f, 0.2f, 0f);
                    primaryAccentLight.pointLightOuterRadius = 12.5f;
                    primaryAccentLight.pointLightInnerRadius = 2.0f;
                }
                primaryAccentFlicker?.Configure(Hex("#6BC8EB"), Hex("#C74247"), 1.10f, 0.16f, 1.4f);

                if (secondaryAccentLight != null)
                {
                    secondaryAccentLight.transform.localPosition = new Vector3(-6.8f, 3.2f, 0f);
                    secondaryAccentLight.pointLightOuterRadius = 13.5f;
                }
                secondaryAccentFlicker?.Configure(Hex("#89B3D9"), Hex("#5A7FA3"), 0.72f, 0.06f, 0.9f);

                if (npcFocusLight != null)
                    npcFocusLight.color = Hex("#D8ECFF");

                RetintParticles(primaryParticles, Hex("#7BD6F2"), 12f);
                RetintParticles(dustParticles, new Color(0.76f, 0.88f, 0.96f, 0.30f), 18f);
            }
            else
            {
                if (globalLight != null)
                {
                    globalLight.color = Hex("#1A2030");
                    globalLight.intensity = 0.35f;
                }
                if (primaryAccentLight != null)
                {
                    primaryAccentLight.transform.localPosition = new Vector3(6.8f, -2.5f, 0f);
                    primaryAccentLight.pointLightOuterRadius = 13.5f;
                    primaryAccentLight.pointLightInnerRadius = 2.6f;
                }
                primaryAccentFlicker?.Configure(Hex("#FF8C28"), Hex("#FF5E1A"), 1.35f, 0.12f, 2.6f);

                if (secondaryAccentLight != null)
                {
                    secondaryAccentLight.transform.localPosition = new Vector3(-7.7f, 0.8f, 0f);
                    secondaryAccentLight.pointLightOuterRadius = 11.5f;
                }
                secondaryAccentFlicker?.Configure(Hex("#6B8CAE"), Hex("#4E6D8F"), 0.45f, 0.08f, 1.3f);

                if (npcFocusLight != null)
                    npcFocusLight.color = Hex("#FFE0BC");

                RetintParticles(primaryParticles, Hex("#FF9E3D"), 16f);
                RetintParticles(dustParticles, new Color(0.95f, 0.92f, 0.88f, 0.24f), 14f);
            }

            if (_worldClockStage >= 6) ApplyWorldClockAtmosphere(_worldClockStage);
        }

        private static void SwapLayer(SpriteRenderer sr, Sprite sp, float targetW, float targetH)
        {
            if (sr == null || sp == null) return;
            sr.sprite = sp;
            Vector2 boundsSize = sp.bounds.size;
            float sx = boundsSize.x > 0.001f ? targetW / boundsSize.x : 1f;
            float sy = boundsSize.y > 0.001f ? targetH / boundsSize.y : 1f;
            float uniform = Mathf.Max(sx, sy);
            sr.transform.localScale = new Vector3(uniform, uniform, 1f);
        }

        private static void RetintParticles(ParticleSystem ps, Color col, float rate)
        {
            if (ps == null) return;
            var main = ps.main;
            main.startColor = col;
            var em = ps.emission;
            em.rateOverTime = rate;
        }

        private void SetFadeAlpha(float alpha)
        {
            if (regionFadeOverlay == null) return;
            var c = regionFadeOverlay.color;
            c.a = alpha;
            regionFadeOverlay.color = c;
        }

        private static string NormalizeRegion(string regionId) =>
            string.IsNullOrEmpty(regionId) ? "tavern" : regionId.ToLowerInvariant();

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
    }
}
