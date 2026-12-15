using UnityEngine;
using UnityEngine.UI;

namespace LastDraw
{
    /// <summary>
    /// The crosshair answers the player: it turns red when it is on a man, kicks open on every shot, and flashes a hit mark when the
    /// bullet lands (white for the body, red for the head).
    /// </summary>
    public class CrosshairFeedback : MonoBehaviour
    {
        [SerializeField] private Image ring, dot;
        [SerializeField] private RectTransform[] ticks;      // four short strokes that make the hit mark
        private float punch, hit; private Color hitColor = Color.white; private bool onTarget;
        public int HitMarks { get; private set; }
        public bool OnTarget => onTarget;
        public bool HitMarkVisible => hit > 0.02f;

        public void Shot() { punch = 1f; }
        public void Hit(bool head) { hit = 1f; hitColor = head ? new Color(1f, 0.25f, 0.2f) : Color.white; HitMarks++; }
        public void SetOnTarget(bool on) { onTarget = on; }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            punch = Mathf.MoveTowards(punch, 0f, dt / 0.22f); hit = Mathf.MoveTowards(hit, 0f, dt / 0.32f);
            transform.localScale = Vector3.one * (1f + 0.9f * punch * punch);
            var c = onTarget ? new Color(1f, 0.3f, 0.25f, 0.95f) : new Color(1f, 1f, 1f, 0.55f);
            if (ring != null) ring.color = c;
            if (dot != null) dot.color = onTarget ? new Color(1f, 0.35f, 0.3f, 1f) : new Color(1f, 0.95f, 0.8f, 0.9f);
            if (ticks != null)
                foreach (var t in ticks)
                {
                    if (t == null) continue;
                    t.gameObject.SetActive(hit > 0.02f);
                    var im = t.GetComponent<Image>(); if (im != null) im.color = new Color(hitColor.r, hitColor.g, hitColor.b, Mathf.Clamp01(hit * 1.6f));
                    t.anchoredPosition = t.anchoredPosition.normalized * (16f + 14f * (1f - hit));
                }
        }
    }
}
