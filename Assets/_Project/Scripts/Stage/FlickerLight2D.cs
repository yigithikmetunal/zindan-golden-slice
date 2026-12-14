using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Zindan.Stage
{
    /// <summary>
    /// Perlin-noise flicker for 2D URP fireplace amber light and storm window glow.
    /// </summary>
    [RequireComponent(typeof(Light2D))]
    public sealed class FlickerLight2D : MonoBehaviour
    {
        [SerializeField] private Color baseColor = new Color(1f, 0.62f, 0.22f, 1f);
        [SerializeField] private Color warmShiftColor = new Color(1f, 0.36f, 0.12f, 1f);
        [SerializeField] private float baseIntensity = 2.0f;
        [SerializeField] private float flickerAmplitude = 0.24f;
        [SerializeField] private float flickerSpeed = 2.6f;

        private Light2D _light;
        private float _seed;

        private void Awake()
        {
            _light = GetComponent<Light2D>();
            _seed = Random.Range(0f, 999f);
        }

        public void Configure(Color primary, Color warmShift, float intensity, float amplitude, float speed)
        {
            baseColor = primary;
            warmShiftColor = warmShift;
            baseIntensity = intensity;
            flickerAmplitude = amplitude;
            flickerSpeed = speed;
        }

        private void Update()
        {
            if (_light == null) return;
            float n = Mathf.PerlinNoise(_seed, Time.unscaledTime * flickerSpeed);
            _light.intensity = Mathf.Max(0.1f, baseIntensity + (n - 0.5f) * 2f * baseIntensity * flickerAmplitude);
            _light.color = Color.Lerp(baseColor, warmShiftColor, n * 0.55f);
        }
    }
}
