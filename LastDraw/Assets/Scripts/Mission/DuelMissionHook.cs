using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastDraw
{
    /// <summary>
    /// Lives in DuelScene. When the duel is the Mission 01 Silas fight and Jack wins, plays the ending:
    /// Silas on his knees, decision D1 (spare or finish him), then "Mr. Kane said you'd come back."
    /// A loss restarts the duel from the existing flow (checkpoint is the street before the duel).
    /// </summary>
    public class DuelMissionHook : MonoBehaviour
    {
        [SerializeField] private DuelManager manager;
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private string townScene = "ExplorationScene";
        [SerializeField] private float endDelay = 3.2f;

        private GameObject panel; private TMP_Text title, line; private Button[] buttons; private TMP_Text[] labels;
        public bool EndingShown => panel != null && panel.activeSelf;
        public string EndingLine => line != null ? line.text : "";
        public string EndingTitle => title != null ? title.text : "";

        public void Setup(DuelManager m, Sprite sprite, TMP_FontAsset f) { manager = m; panelSprite = sprite; font = f; }
        private bool Active => MissionState.Stage == MissionStage.SilasDuel;

        private void OnEnable() { if (manager != null) manager.DuelEnded += OnEnded; }
        private void OnDisable() { if (manager != null) manager.DuelEnded -= OnEnded; }

        private void OnEnded(Gunfighter winner, Gunfighter loser)
        {
            if (!Active || winner != manager.PlayerFighter) return;
            StartCoroutine(Ending());
        }

        private IEnumerator Ending()
        {
            yield return new WaitForSecondsRealtime(endDelay);
            Build();
            panel.SetActive(true);
            title.text = "SILAS REED"; line.text = "\"Mr. Kane said you'd come back.\"";
            Show(new[] { "SPARE HIM", "FINISH HIM" }, i =>
            {
                MissionState.SetFlag(i == 0 ? "spared_silas" : "killed_silas");
                MissionState.Stage = MissionStage.Complete;
                title.text = "MISSION 01 COMPLETE"; line.text = "Homecoming. Jack Miller is back in Dust Creek, and Kane knew he would be.";
                Show(new[] { "BACK TO TOWN" }, j => { Time.timeScale = 1f; Time.fixedDeltaTime = 0.02f; InputGate.Block(); SceneManager.LoadScene(townScene); });
            });
        }

        public void Choose(int i) { if (i < activeCount) buttons[i].onClick.Invoke(); }
        private int activeCount;
        private void Show(string[] options, System.Action<int> pick)
        {
            activeCount = options.Length;
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].onClick.RemoveAllListeners(); buttons[i].gameObject.SetActive(i < options.Length);
                if (i < options.Length) { labels[i].text = options[i]; int k = i; buttons[i].onClick.AddListener(() => pick(k)); }
            }
        }

        private void Build()
        {
            if (panel != null) return;
            var canvas = FindFirstObjectByType<Canvas>();
            panel = new GameObject("MissionEnding", typeof(RectTransform), typeof(Image)); var rt = (RectTransform)panel.transform; rt.SetParent(canvas.transform, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = rt.anchorMin; rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(1400f, 560f);
            var im = panel.GetComponent<Image>(); im.sprite = panelSprite; im.type = panelSprite != null ? Image.Type.Sliced : Image.Type.Simple; im.color = new Color(0.07f, 0.05f, 0.03f, 0.93f);
            title = Txt("Title", rt, new Vector2(0f, 190f), new Vector2(1200f, 70f), 52f, new Color(0.95f, 0.72f, 0.25f));
            line = Txt("Line", rt, new Vector2(0f, 60f), new Vector2(1200f, 200f), 44f, Color.white);
            buttons = new Button[2]; labels = new TMP_Text[2];
            for (int i = 0; i < 2; i++)
            {
                var g = new GameObject("Btn" + i, typeof(RectTransform), typeof(Image), typeof(Button)); var r = (RectTransform)g.transform; r.SetParent(rt, false);
                r.sizeDelta = new Vector2(480f, 110f); r.anchoredPosition = new Vector2(-260f + i * 520f, -190f);
                var bi = g.GetComponent<Image>(); bi.sprite = panelSprite; bi.type = panelSprite != null ? Image.Type.Sliced : Image.Type.Simple; bi.color = new Color(0.45f, 0.27f, 0.12f, 1f);
                buttons[i] = g.GetComponent<Button>();
                labels[i] = Txt("L", r, Vector2.zero, new Vector2(460f, 100f), 38f, Color.white);
            }
            panel.SetActive(false);
        }

        private TMP_Text Txt(string n, RectTransform parent, Vector2 pos, Vector2 size, float fs, Color c)
        {
            var g = new GameObject(n, typeof(RectTransform), typeof(TextMeshProUGUI)); var r = (RectTransform)g.transform; r.SetParent(parent, false);
            r.anchoredPosition = pos; r.sizeDelta = size;
            var t = g.GetComponent<TextMeshProUGUI>(); t.font = font; t.fontSize = fs; t.alignment = TextAlignmentOptions.Center; t.color = c; t.raycastTarget = false; t.enableWordWrapping = true;
            return t;
        }
    }
}
