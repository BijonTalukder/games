using UnityEngine;
using UnityEngine.EventSystems;

namespace LastDraw
{
    /// <summary>Transparent touch area on the right side: a swipe rotates the camera. Buttons drawn above it keep their own touches.</summary>
    public class LookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private int pointerId = int.MinValue, secondId = int.MinValue;
        private Vector2 pending, p1, p2;
        private float pinch;

        public bool Active => pointerId != int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (!Active) { pointerId = e.pointerId; p1 = e.position; }
            else if (secondId == int.MinValue && e.pointerId != pointerId) { secondId = e.pointerId; p2 = e.position; }   // second finger: pinch to zoom
        }

        public void OnDrag(PointerEventData e)
        {
            if (secondId != int.MinValue && (e.pointerId == pointerId || e.pointerId == secondId))
            {
                float before = Vector2.Distance(p1, p2);
                if (e.pointerId == pointerId) p1 = e.position; else p2 = e.position;
                pinch += Vector2.Distance(p1, p2) - before;      // fingers apart = zoom in
                return;
            }
            if (e.pointerId != pointerId) return;
            p1 = e.position; pending += e.delta;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == secondId) secondId = int.MinValue;
            else if (e.pointerId == pointerId) { pointerId = secondId; p1 = p2; secondId = int.MinValue; }
        }

        private void OnDisable() { pointerId = secondId = int.MinValue; pending = Vector2.zero; pinch = 0f; }

        /// <summary>Pinch movement in pixels since the last call (positive = fingers moved apart).</summary>
        public float ConsumePinch() { float d = pinch; pinch = 0f; return d; }

        public Vector2 Consume()
        {
            Vector2 d = pending;
            pending = Vector2.zero;
            return d;
        }
    }
}
