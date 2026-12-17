using UnityEngine;
using UnityEngine.EventSystems;

namespace LastDraw
{
    /// <summary>Transparent touch area on the right side: a swipe rotates the camera. Buttons drawn above it keep their own touches.</summary>
    public class LookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private int pointerId = int.MinValue, secondId = int.MinValue;
        private Vector2 pending, p1, p2;
        private float pinch, pinchRaw, secondDownAt; private float travelled; private bool slopDone;
        private const float TouchSlop = 12f;         // pixels a finger must travel before it counts as a look swipe: a brush or a rest of the thumb does not turn the view
        private const float PinchDeadZone = 55f, PinchHold = 0.12f;      // pixels of finger travel and seconds before a second finger counts as a pinch

        public bool Active => pointerId != int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (!Active) { pointerId = e.pointerId; p1 = e.position; travelled = 0f; slopDone = false; }
            else if (secondId == int.MinValue && e.pointerId != pointerId) { secondId = e.pointerId; p2 = e.position; pinchRaw = 0f; secondDownAt = Time.unscaledTime; }   // second finger: pinch to zoom
        }

        public void OnDrag(PointerEventData e)
        {
            if (secondId != int.MinValue && (e.pointerId == pointerId || e.pointerId == secondId))
            {
                float before = Vector2.Distance(p1, p2);
                if (e.pointerId == pointerId) p1 = e.position; else p2 = e.position;
                float d = Vector2.Distance(p1, p2) - before;       // fingers apart = zoom in
                // found on the phone (2026-12-15): a finger that brushed the screen beside JUMP or FIRE started a "pinch" and the view lurched.
                // So the first 55 px and the first 0.12 s are ignored; after that the gesture is clearly meant.
                bool was = Mathf.Abs(pinchRaw) > PinchDeadZone; pinchRaw += d;
                if (was && Time.unscaledTime - secondDownAt > PinchHold) pinch += d;
                return;
            }
            if (e.pointerId != pointerId) return;
            p1 = e.position;
            if (!slopDone) { travelled += e.delta.magnitude; if (travelled < TouchSlop) return; slopDone = true; }       // measured by how far the finger moved, whatever position the system reports
            pending += e.delta;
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
