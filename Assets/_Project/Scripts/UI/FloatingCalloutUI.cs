using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Zindan.UI
{
    public enum CalloutKind
    {
        CritHit,
        FullHit,
        PartialHit,
        Evaded
    }

    /// <summary>
    /// Displays short-lived combat outcome callouts above targets or screen positions
    /// with bounce scale, upward drift, and smooth fade-out using unscaled time.
    /// </summary>
    public sealed class FloatingCalloutUI : MonoBehaviour
    {
        private const int MaxConcurrentCallouts = 6;
        private const float CalloutDuration = 0.95f;
        private const float FloatDistanceY = 85f;
        private const float ScaleStart = 0.55f;
        private const float ScalePeak = 1.18f;
        private const float ScaleEnd = 1.0f;
        private const float OutlineWidth = 0.22f;

        private static readonly int OutlineWidthProp = Shader.PropertyToID("_OutlineWidth");
        private static readonly int OutlineColorProp = Shader.PropertyToID("_OutlineColor");
        private static readonly Color OutlineColor = new Color(0.04f, 0.02f, 0.02f, 0.96f);

        private static readonly Color CritColor = new Color32(0xFF, 0xE2, 0x7A, 0xFF);
        private static readonly Color FullColor = new Color32(0xF2, 0xC9, 0x6B, 0xFF);
        private static readonly Color PartialColor = new Color32(0xF5, 0xA6, 0x23, 0xFF);
        private static readonly Color EvadedColor = new Color32(0xEF, 0x44, 0x44, 0xFF);

        private sealed class ActiveCallout
        {
            public GameObject GameObject;
            public Coroutine Coroutine;
        }

        private readonly List<ActiveCallout> _active = new List<ActiveCallout>(MaxConcurrentCallouts);
        private Material _outlineMaterial;
        private TMP_FontAsset _outlineSourceFont;
        private bool _hasShaderOutline;
        private Canvas _parentCanvas;

        private void Awake()
        {
            _parentCanvas = GetComponentInParent<Canvas>();
            EnsureOutlineMaterial(ObsidianTheme.GetCrispFont());
        }

        private void OnDisable()
        {
            ClearAllCallouts();
        }

        private void OnDestroy()
        {
            ClearAllCallouts();
            ReleaseOutlineMaterial();
        }

        public void ShowOutcomeCallout(CalloutKind kind, Vector2 screenPos)
        {
            GetStyle(kind, out string defaultText, out _, out _);
            ShowCallout(defaultText, kind, screenPos);
        }

        public void ShowCallout(string text, CalloutKind kind, Vector2 screenPos)
        {
            if (!isActiveAndEnabled || string.IsNullOrEmpty(text))
            {
                return;
            }

            while (_active.Count >= MaxConcurrentCallouts)
            {
                RemoveEntry(_active[0]);
            }

            GetStyle(kind, out _, out Color color, out float fontSize);

            var go = new GameObject("Callout_" + kind);
            go.transform.SetParent(transform, false);

            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(520f, 80f);
            rect.localScale = Vector3.one * ScaleStart;
            Vector2 startLocalPos = ScreenToLocalPosition(screenPos);
            rect.anchoredPosition = startLocalPos;

            var canvasGroup = go.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            var txt = go.AddComponent<TextMeshProUGUI>();
            ObsidianTheme.ApplyCrispFont(txt);
            txt.text = text;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyles.Bold;
            txt.color = color;
            txt.alignment = TextAlignmentOptions.Center;
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            txt.overflowMode = TextOverflowModes.Overflow;
            txt.raycastTarget = false;

            EnsureOutlineMaterial(txt.font);
            if (_hasShaderOutline && _outlineMaterial != null)
            {
                txt.fontSharedMaterial = _outlineMaterial;
            }
            else if (txt.fontSharedMaterial != null)
            {
                txt.outlineWidth = 0.2f;
                txt.outlineColor = new Color32(18, 10, 8, 240);
            }

            var entry = new ActiveCallout { GameObject = go };
            _active.Add(entry);
            entry.Coroutine = StartCoroutine(AnimateCallout(entry, rect, canvasGroup, startLocalPos));
        }

        private IEnumerator AnimateCallout(
            ActiveCallout entry,
            RectTransform rect,
            CanvasGroup canvasGroup,
            Vector2 startLocalPos)
        {
            float elapsed = 0f;

            while (elapsed < CalloutDuration)
            {
                if (rect == null || canvasGroup == null)
                {
                    break;
                }

                float t = Mathf.Clamp01(elapsed / CalloutDuration);

                // Bounce scale: 0.55 -> 1.18 -> 1.0
                float scale;
                if (t < 0.15f)
                {
                    float u = t / 0.15f;
                    float eased = 1f - (1f - u) * (1f - u);
                    scale = Mathf.LerpUnclamped(ScaleStart, ScalePeak, eased);
                }
                else if (t < 0.30f)
                {
                    float u = (t - 0.15f) / 0.15f;
                    float eased = 1f - (1f - u) * (1f - u);
                    scale = Mathf.LerpUnclamped(ScalePeak, ScaleEnd, eased);
                }
                else
                {
                    scale = ScaleEnd;
                }
                rect.localScale = Vector3.one * scale;

                // Upward float: +85px with ease-out
                float driftEase = 1f - (1f - t) * (1f - t);
                rect.anchoredPosition = startLocalPos + new Vector2(0f, FloatDistanceY * driftEase);

                // Smooth fade-out after mid-life
                if (t > 0.52f)
                {
                    float fadeU = (t - 0.52f) / 0.48f;
                    float smooth = fadeU * fadeU * (3f - 2f * fadeU);
                    canvasGroup.alpha = 1f - smooth;
                }
                else
                {
                    canvasGroup.alpha = 1f;
                }

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            _active.Remove(entry);
            if (entry.GameObject != null)
            {
                Destroy(entry.GameObject);
            }
        }

        private Vector2 ScreenToLocalPosition(Vector2 screenPos)
        {
            if (_parentCanvas == null)
            {
                _parentCanvas = GetComponentInParent<Canvas>();
            }

            var selfRect = transform as RectTransform;
            if (selfRect != null)
            {
                Camera cam = _parentCanvas != null && _parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                    ? _parentCanvas.worldCamera
                    : null;

                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(selfRect, screenPos, cam, out Vector2 localPt))
                {
                    return localPt;
                }
            }

            return new Vector2(screenPos.x - Screen.width * 0.5f, screenPos.y - Screen.height * 0.5f);
        }

        private void EnsureOutlineMaterial(TMP_FontAsset font)
        {
            if (font == null || font.material == null)
            {
                return;
            }

            if (_outlineMaterial != null && _outlineSourceFont == font)
            {
                return;
            }

            ReleaseOutlineMaterial();
            _outlineSourceFont = font;
            _hasShaderOutline = false;

            Material sourceMat = font.material;
            if (sourceMat.HasProperty(OutlineWidthProp) && sourceMat.HasProperty(OutlineColorProp))
            {
                var copy = new Material(sourceMat)
                {
                    name = sourceMat.name + "_CalloutOutline",
                    hideFlags = HideFlags.DontSave
                };
                copy.SetFloat(OutlineWidthProp, OutlineWidth);
                copy.SetColor(OutlineColorProp, OutlineColor);
                copy.EnableKeyword("OUTLINE_ON");
                _outlineMaterial = copy;
                _hasShaderOutline = true;
            }
        }

        private void ReleaseOutlineMaterial()
        {
            if (_outlineMaterial != null)
            {
                Destroy(_outlineMaterial);
                _outlineMaterial = null;
            }
            _outlineSourceFont = null;
            _hasShaderOutline = false;
        }

        private void ClearAllCallouts()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                RemoveEntry(_active[i]);
            }
            _active.Clear();
        }

        private void RemoveEntry(ActiveCallout entry)
        {
            if (entry == null)
            {
                return;
            }

            if (entry.Coroutine != null)
            {
                StopCoroutine(entry.Coroutine);
                entry.Coroutine = null;
            }

            if (entry.GameObject != null)
            {
                Destroy(entry.GameObject);
                entry.GameObject = null;
            }

            _active.Remove(entry);
        }

        private static void GetStyle(CalloutKind kind, out string defaultText, out Color color, out float fontSize)
        {
            switch (kind)
            {
                case CalloutKind.CritHit:
                    defaultText = "KRİTİK İSABET!";
                    color = CritColor;
                    fontSize = 34f;
                    break;
                case CalloutKind.FullHit:
                    defaultText = "TAM İSABET!";
                    color = FullColor;
                    fontSize = 30f;
                    break;
                case CalloutKind.PartialHit:
                    defaultText = "İSABET • BEDEL";
                    color = PartialColor;
                    fontSize = 27f;
                    break;
                default:
                    defaultText = "SAVUŞTURULDU!";
                    color = EvadedColor;
                    fontSize = 29f;
                    break;
            }
        }
    }
}
