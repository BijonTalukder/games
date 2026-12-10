using UnityEngine;
using UnityEngine.UI;

namespace LastDraw
{
    /// <summary>
    /// Small north-up street map (top right): buildings, Jack (with a facing nose), the current objective (pulsing gold) and
    /// any outlaw who is actually aware of Jack. Drawn with UI rectangles, so it costs no extra camera.
    /// </summary>
    public class MissionMap : MonoBehaviour
    {
        [SerializeField] private Sprite panelSprite, dotSprite;
        [SerializeField] private Transform player;
        [SerializeField] private Collider house;
        [SerializeField] private MissionNpc silas;
        [SerializeField] private MissionNpc[] outlaws;
        [SerializeField] private Vector2 worldMin = new Vector2(-26f, -33f), worldMax = new Vector2(26f, 33f);
        [SerializeField] private float width = 250f;

        private RectTransform panel, playerMark, objectiveMark;
        private RectTransform[] outlawMarks;
        private float scale;

        public RectTransform ObjectiveMark => objectiveMark;
        public Vector3 ObjectiveWorld { get; private set; }

        public void Setup(Sprite panelSpr, Sprite dot, Transform p, Collider h, MissionNpc s, MissionNpc[] o)
        { panelSprite = panelSpr; dotSprite = dot; player = p; house = h; silas = s; outlaws = o; }

        private RectTransform Rect(string n, Transform parent, Vector2 size, Color c, Sprite sp, Image.Type type = Image.Type.Simple)
        {
            var g = new GameObject(n, typeof(RectTransform), typeof(Image)); var r = (RectTransform)g.transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = size;
            var im = g.GetComponent<Image>(); im.sprite = sp; im.type = sp != null ? type : Image.Type.Simple; im.color = c; im.raycastTarget = false; return r;
        }
        private Vector2 ToMap(Vector3 w) => new Vector2((w.x - (worldMin.x + worldMax.x) * 0.5f) * scale, (w.z - (worldMin.y + worldMax.y) * 0.5f) * scale);

        private void Start()
        {
            var canvas = FindFirstObjectByType<Canvas>();
            scale = width / (worldMax.x - worldMin.x);
            float height = (worldMax.y - worldMin.y) * scale;
            var g = new GameObject("MiniMap", typeof(RectTransform)); panel = (RectTransform)g.transform; panel.SetParent(canvas.transform, false);
            panel.anchorMin = panel.anchorMax = new Vector2(1f, 1f); panel.pivot = new Vector2(1f, 1f);
            panel.anchoredPosition = new Vector2(-40f, -150f); panel.sizeDelta = new Vector2(width + 16f, height + 16f);
            var bg = g.AddComponent<Image>(); bg.sprite = panelSprite; bg.type = panelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color(0.10f, 0.08f, 0.05f, 0.62f); bg.raycastTarget = false;
            var ground = Rect("Street", panel, new Vector2(width, height), new Color(0.62f, 0.52f, 0.38f, 0.75f), null);

            foreach (var r in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!(r.name.StartsWith("Building_") || r.name == "ImportedHouse")) continue;
                var rs = r.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
                var m = Rect(r.name, ground, new Vector2(Mathf.Max(6f, b.size.x * scale), Mathf.Max(6f, b.size.z * scale)),
                    r.name == "ImportedHouse" ? new Color(0.95f, 0.78f, 0.35f, 0.95f) : new Color(0.33f, 0.24f, 0.16f, 0.95f), null);
                m.anchoredPosition = ToMap(b.center);
            }
            objectiveMark = Rect("Objective", ground, new Vector2(26f, 26f), new Color(1f, 0.82f, 0.2f, 1f), dotSprite);
            playerMark = Rect("Jack", ground, new Vector2(18f, 18f), new Color(0.35f, 0.8f, 1f, 1f), dotSprite);
            var nose = Rect("Nose", playerMark, new Vector2(7f, 12f), Color.white, null); nose.anchoredPosition = new Vector2(0f, 11f);
            outlawMarks = new RectTransform[outlaws != null ? outlaws.Length : 0];
            for (int i = 0; i < outlawMarks.Length; i++) outlawMarks[i] = Rect("Outlaw" + i, ground, new Vector2(14f, 14f), new Color(0.9f, 0.2f, 0.15f, 1f), dotSprite);
        }

        private void LateUpdate()
        {
            if (panel == null || player == null) return;
            panel.gameObject.SetActive(player.position.x < 150f);   // no street map inside the house
            playerMark.anchoredPosition = ToMap(player.position);
            playerMark.localRotation = Quaternion.Euler(0f, 0f, -player.eulerAngles.y);

            bool toHouse = MissionState.Stage == MissionStage.FindHouse;
            Vector3 target = toHouse ? (house != null ? house.bounds.center : Vector3.zero) : (silas != null ? silas.transform.position : Vector3.zero);
            ObjectiveWorld = target;
            objectiveMark.gameObject.SetActive(MissionState.Stage <= MissionStage.HouseFound);
            objectiveMark.anchoredPosition = ToMap(target);
            float pulse = 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
            objectiveMark.localScale = new Vector3(pulse, pulse, 1f);
            for (int i = 0; i < outlawMarks.Length; i++)
            {
                var o = outlaws[i]; bool aware = o != null && o.State != Awareness.Idle;
                outlawMarks[i].gameObject.SetActive(aware);
                if (aware) outlawMarks[i].anchoredPosition = ToMap(o.transform.position);
            }
        }
    }
}
