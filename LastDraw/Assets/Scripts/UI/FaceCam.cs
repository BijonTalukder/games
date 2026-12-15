using UnityEngine;
using UnityEngine.UI;

namespace LastDraw
{
    /// <summary>
    /// A small round portrait of Jack's face in the corner of the screen, shown only at the moments his face says something:
    /// while he talks, when he remembers, when he is hit, when he sees the house, after a killing shot. It is its own little camera,
    /// so the player's view never moves. Not rendered at all while hidden.
    /// </summary>
    public class FaceCam : MonoBehaviour
    {
        public static FaceCam Instance { get; private set; }
        [SerializeField] private Transform subject;
        private Camera cam; private RenderTexture rt; private GameObject frame; private Transform head; private float until = -1f, fade; private CanvasGroup group; private MissionHud hud;
        public bool Showing => frame != null && frame.activeSelf;
        public int TimesShown { get; private set; }

        private void Awake()
        {
            Instance = this;
            cam = gameObject.AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 24f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 60f;
            rt = new RenderTexture(256, 256, 16) { name = "FaceCam" }; cam.targetTexture = rt;
        }
        private void OnDestroy() { if (Instance == this) Instance = null; if (rt != null) rt.Release(); }

        private void Build()
        {
            var canvas = FindFirstObjectByType<Canvas>(); if (canvas == null) return;
            frame = new GameObject("FacePortrait", typeof(RectTransform)); var r = (RectTransform)frame.transform; r.SetParent(canvas.transform, false);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(44f, -300f); r.sizeDelta = new Vector2(236f, 236f);
            var bg = frame.AddComponent<Image>(); bg.color = new Color(0.10f, 0.07f, 0.04f, 0.9f); bg.raycastTarget = false;
            group = frame.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;
            var v = new GameObject("View", typeof(RectTransform)); var vr = (RectTransform)v.transform; vr.SetParent(r, false);
            vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = new Vector2(8f, 8f); vr.offsetMax = new Vector2(-8f, -8f);
            var raw = v.AddComponent<RawImage>(); raw.texture = rt; raw.raycastTarget = false;
            frame.SetActive(false);
        }

        /// <summary>Shows the portrait for this long (longer wins).</summary>
        public void Show(float seconds) { until = Mathf.Max(until, Time.unscaledTime + seconds); }
        public static void Flash(float seconds) { if (Instance != null) Instance.Show(seconds); }

        private void LateUpdate()
        {
            if (subject == null) return;
            if (frame == null) Build();
            if (hud == null) hud = FindFirstObjectByType<MissionHud>();
            if (head == null) { var a = subject.GetComponentInChildren<Animator>(); if (a != null && a.isHuman) head = a.GetBoneTransform(HumanBodyBones.Head); }
            if (frame == null || head == null) return;
            bool want = Time.unscaledTime < until || (hud != null && hud.DialogueOpen && subject.position.x < 150f);
            fade = Mathf.MoveTowards(fade, want ? 1f : 0f, Time.unscaledDeltaTime / 0.25f);
            bool on = fade > 0.01f;
            if (on && !frame.activeSelf) TimesShown++;
            if (frame.activeSelf != on) frame.SetActive(on);
            cam.enabled = on; if (!on) return;
            group.alpha = fade;
            // a little off to his right and just below eye level, looking up under the brim of the hat
            Vector3 face = head.position + Vector3.up * 0.07f, fwd = subject.forward;
            transform.position = face + fwd * 0.78f + subject.right * 0.2f - Vector3.up * 0.05f;
            transform.rotation = Quaternion.LookRotation(face - transform.position, Vector3.up);
        }
    }
}
