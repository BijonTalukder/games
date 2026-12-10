using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastDraw
{
    /// <summary>
    /// Floating joystick: put it on a transparent touch area (left half of the screen). The base appears where the
    /// finger lands, so thumbs never have to find a fixed spot. Each finger is tracked by its pointer id, so the
    /// joystick and the look area work at the same time.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform baseRing;
        [SerializeField] private RectTransform knob;
        [SerializeField, Min(10f)] private float radius = 130f;
        [SerializeField, Range(0f, 0.4f)] private float deadZone = 0.12f;
        [SerializeField, Range(0.5f, 1f)] private float edgeThreshold = 0.92f;
        [SerializeField] private CanvasGroup visual;

        private int pointerId = int.MinValue;
        private RectTransform area;
        private Vector2 baseCenterLocal;
        private Canvas canvas;

        public Vector2 Value { get; private set; }
        public bool AtEdge { get; private set; }
        public bool Active => pointerId != int.MinValue;

        private void Awake()
        {
            area = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
            SetVisible(false);
        }

        private void OnDisable() => Release();

        public void OnPointerDown(PointerEventData e)
        {
            if (Active) return;
            pointerId = e.pointerId;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? e.pressEventCamera : null, out baseCenterLocal)) baseCenterLocal = Vector2.zero;
            if (baseRing != null) baseRing.anchoredPosition = baseCenterLocal;
            SetVisible(true);
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? e.pressEventCamera : null, out Vector2 local);
            ApplyOffset((local - baseCenterLocal) / radius);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            Release();
        }

        /// <summary>Directly sets the stick (-1..1 on both axes). Used by tests.</summary>
        public void ApplyOffset(Vector2 normalized)
        {
            Vector2 v = Vector2.ClampMagnitude(normalized, 1f);
            float m = v.magnitude;
            AtEdge = m >= edgeThreshold;
            Value = m < deadZone ? Vector2.zero : v.normalized * Mathf.InverseLerp(deadZone, 1f, m);
            if (knob != null) knob.anchoredPosition = v * radius;
        }

        private void Release()
        {
            pointerId = int.MinValue;
            Value = Vector2.zero;
            AtEdge = false;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            SetVisible(false);
        }

        private void SetVisible(bool on)
        {
            if (visual != null) visual.alpha = on ? 1f : 0f;
        }
    }
}
