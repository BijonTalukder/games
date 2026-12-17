using TMPro;
using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// A gold "!" that floats over somebody who has something for Jack. It faces the camera, grows with distance so it can be seen from
    /// across the street, and goes away once Jack has what that person had to give (a story flag) or the mission has moved on.
    /// </summary>
    public class QuestMarker : MonoBehaviour
    {
        [SerializeField] private string untilFlag = "";
        [SerializeField] private TMP_Text text;
        [SerializeField] private float height = 2.35f;
        public bool Showing { get; private set; }
        public float Scale { get; private set; }

        private void Update()
        {
            var cam = Camera.main; if (cam == null || text == null) return;
            var tf = GetComponentInParent<Townsfolk>();
            bool show = MissionState.Stage == MissionStage.FindHouse && !MissionState.Has(untilFlag) && (tf == null || (tf.Talkable && !tf.Scared));
            Showing = show; if (text.gameObject.activeSelf != show) text.gameObject.SetActive(show);
            if (!show) return;
            Vector3 p = transform.position + Vector3.up * (height + Mathf.Sin(Time.time * 3f) * 0.06f);
            float dist = Vector3.Distance(cam.transform.position, p);
            Scale = Mathf.Clamp(0.45f + dist * 0.022f, 0.5f, 1.7f);
            text.transform.position = p; text.transform.rotation = Quaternion.LookRotation(p - cam.transform.position); text.transform.localScale = Vector3.one * Scale;
        }
    }
}
