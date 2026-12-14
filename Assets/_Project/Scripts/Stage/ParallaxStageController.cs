using UnityEngine;

namespace Zindan.Stage
{
    /// <summary>
    /// 3-depth-layer 2.5D Parallax controller for Altın Kadeh Hanı:
    /// - Background: Fireplace & ash-storm window
    /// - Midground: Oak tables & flickering candles
    /// - Foreground: Chandelier & timber arch silhouette
    /// Smoothly tracks mouse cursor position using Mathf.SmoothDamp.
    /// </summary>
    public sealed class ParallaxStageController : MonoBehaviour
    {
        [Header("3 Depth Layers + Character Layer")]
        [SerializeField] private Transform backgroundLayer;
        [SerializeField] private Transform midgroundLayer;
        [SerializeField] private Transform foregroundLayer;
        [SerializeField] private Transform characterLayer;

        [Header("Parallax Weights (BG=0.1, Mid=0.4, NPC=0.55, FG=1.2)")]
        [SerializeField] private Vector2 maxOffset = new Vector2(0.70f, 0.36f);
        [SerializeField] private float bgWeight = 0.1f;
        [SerializeField] private float mgWeight = 0.4f;
        [SerializeField] private float fgWeight = 1.2f;
        [SerializeField] private float charWeight = 0.55f;
        [SerializeField] private float smoothTime = 0.18f;

        private Vector3 _bgBase, _mgBase, _fgBase, _charBase;
        private Vector2 _currentNorm;
        private Vector2 _velocity;

        private void Awake()
        {
            if (backgroundLayer != null) _bgBase = backgroundLayer.localPosition;
            if (midgroundLayer != null) _mgBase = midgroundLayer.localPosition;
            if (foregroundLayer != null) _fgBase = foregroundLayer.localPosition;
            if (characterLayer != null) _charBase = characterLayer.localPosition;
        }

        private void Update()
        {
            Vector2 target = ComputeNormalizedPointer();
            _currentNorm = Vector2.SmoothDamp(_currentNorm, target, ref _velocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

            Vector2 shift = new Vector2(-_currentNorm.x * maxOffset.x, -_currentNorm.y * maxOffset.y);
            ApplyLayer(backgroundLayer, _bgBase, shift * bgWeight);
            ApplyLayer(midgroundLayer, _mgBase, shift * mgWeight);
            ApplyLayer(foregroundLayer, _fgBase, shift * fgWeight);
            ApplyLayer(characterLayer, _charBase, shift * charWeight);
        }

        private static Vector2 ComputeNormalizedPointer()
        {
            float idleX = Mathf.Sin(Time.unscaledTime * 0.45f) * 0.12f;
            float idleY = Mathf.Cos(Time.unscaledTime * 0.35f) * 0.06f;

            if (Screen.width <= 0 || Screen.height <= 0) return new Vector2(idleX, idleY);

            Vector3 mp = Input.mousePosition;
            float nx = Mathf.Clamp((mp.x / Screen.width) * 2f - 1f, -1f, 1f);
            float ny = Mathf.Clamp((mp.y / Screen.height) * 2f - 1f, -1f, 1f);
            return new Vector2(nx + idleX * 0.3f, ny + idleY * 0.3f);
        }

        private static void ApplyLayer(Transform layer, Vector3 origin, Vector2 delta)
        {
            if (layer == null) return;
            layer.localPosition = new Vector3(origin.x + delta.x, origin.y + delta.y, origin.z);
        }
    }
}
