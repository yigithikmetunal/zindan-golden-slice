using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Zindan.UI
{
    /// <summary>
    /// Tactile hover and press juice for Grimoire buttons: smooth scale punch
    /// and subtle warm parchment brighten using unscaledDeltaTime.
    /// </summary>
    public sealed class GrimoireButtonFX : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private Image targetImage;
        [SerializeField] private float hoverScale = 1.025f;
        [SerializeField] private float pressScale = 0.975f;
        [SerializeField] private float speed = 14f;

        private Selectable _selectable;
        private Vector3 _baseScale = Vector3.one;
        private Color _baseColor = Color.white;
        private bool _initialized;
        private bool _hovered;
        private bool _pressed;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void OnEnable()
        {
            InitializeIfNeeded();
            _hovered = false;
            _pressed = false;
            transform.localScale = _baseScale;
            if (targetImage != null) targetImage.color = _baseColor;
        }

        public void CaptureCurrentAsBase()
        {
            _initialized = false;
            InitializeIfNeeded();
        }

        private void InitializeIfNeeded()
        {
            if (_initialized) return;
            _selectable = GetComponent<Selectable>();
            if (targetImage == null) targetImage = GetComponent<Image>();
            _baseScale = transform.localScale;
            if (targetImage != null) _baseColor = targetImage.color;
            _initialized = true;
        }

        private void Update()
        {
            InitializeIfNeeded();
            bool interactable = _selectable == null || _selectable.IsInteractable();

            float scaleMul = 1f;
            Color targetCol = _baseColor;

            if (interactable)
            {
                if (_pressed)
                {
                    scaleMul = pressScale;
                    targetCol = Color.Lerp(_baseColor, new Color(0.75f, 0.65f, 0.55f, _baseColor.a), 0.25f);
                }
                else if (_hovered)
                {
                    scaleMul = hoverScale;
                    targetCol = Color.Lerp(_baseColor, new Color(1f, 0.94f, 0.80f, _baseColor.a), 0.22f);
                }
            }

            float k = 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);
            transform.localScale = Vector3.Lerp(transform.localScale, _baseScale * scaleMul, k);
            if (targetImage != null)
            {
                targetImage.color = Color.Lerp(targetImage.color, targetCol, k);
            }
        }

        public void OnPointerEnter(PointerEventData eventData) => _hovered = true;
        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            _pressed = false;
        }

        public void OnPointerDown(PointerEventData eventData) => _pressed = true;
        public void OnPointerUp(PointerEventData eventData) => _pressed = false;
    }
}
