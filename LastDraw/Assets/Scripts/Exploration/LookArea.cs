using UnityEngine;
using UnityEngine.EventSystems;

namespace LastDraw
{
    /// <summary>Transparent touch area on the right side: a swipe rotates the camera. Buttons drawn above it keep their own touches.</summary>
    public class LookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private int pointerId = int.MinValue;
        private Vector2 pending;

        public bool Active => pointerId != int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (Active) return;
            pointerId = e.pointerId;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            pending += e.delta;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == pointerId) pointerId = int.MinValue;
        }

        private void OnDisable() { pointerId = int.MinValue; pending = Vector2.zero; }

        public Vector2 Consume()
        {
            Vector2 d = pending;
            pending = Vector2.zero;
            return d;
        }
    }
}
