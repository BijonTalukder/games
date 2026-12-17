using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace LastDraw
{
    /// <summary>
    /// The owner's own menu, hidden: tap "DUST CREEK" at the top of the screen five times (within three seconds) to open it. Jump to any place of
    /// Mission 01, add clues, refill health, stop dying, change the hour, raise a dust storm, start again. It is for testing by hand on the phone,
    /// with no computer; it is not shown to anybody who does not know the gesture. Remove it (or turn <see cref="Enabled"/> off) before a public release.
    /// </summary>
    public class DevMenu : MonoBehaviour
    {
        public static bool Enabled = true;
        public static DevMenu Instance { get; private set; }
        public bool IsOpen => panel != null && panel.activeSelf;
        public IReadOnlyList<string> ActionNames => names;
        public static bool Invincible { get; private set; }

        private GameObject panel; private Canvas canvas; private TMP_FontAsset font;
        private readonly List<string> names = new List<string>(); private readonly Dictionary<string, System.Action> actions = new Dictionary<string, System.Action>();
        private float savedScale = 1f; private readonly List<float> taps = new List<float>();
        private TMP_Text status;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!Enabled || Instance != null) return;
            var g = new GameObject("DevMenu"); DontDestroyOnLoad(g); g.AddComponent<DevMenu>();
        }

        private void Awake() { Instance = this; SceneManager.sceneLoaded += OnLoaded; }
        private void OnDestroy() { SceneManager.sceneLoaded -= OnLoaded; if (Instance == this) Instance = null; }
        /// <summary>The menu outlives scene changes (town to duel and back); its panel and the title it listens to do not, so they are found again.</summary>
        private void OnLoaded(Scene s, LoadSceneMode m) { canvas = null; panel = null; attached = false; taps.Clear(); }
        private bool attached;

        private MissionDirector D => MissionDirector.Instance;
        private void Tp(Vector3 p, float yaw = 0f) { if (D != null) D.TeleportPlayer(new Vector3(p.x, p.y + 0.05f, p.z), yaw); Close(); }

        private void Register()
        {
            if (names.Count > 0) return;
            void A(string n, System.Action a) { names.Add(n); actions[n] = a; }
            A("Josiah (church)", () => Tp(new Vector3(-6.5f, 0.26f, 17.2f), 0f));
            A("Crossroads", () => Tp(WorldLayout.Crossroads + new Vector3(-2f, 0f, -4f), 0f));
            A("Hollis farm", () => Tp(WorldLayout.Farm + new Vector3(0f, 0f, -10f), 0f));
            A("Burnt tree", () => Tp(WorldLayout.BurntTree + new Vector3(-2f, 0f, -6f), 0f));
            A("Old well", () => Tp(WorldLayout.Well + new Vector3(4f, 0f, -3f), 270f));
            A("Rock gap", () => Tp(new Vector3(-37f, 0f, 190f), 270f));
            A("House door", () => Tp(WorldLayout.HouseDoor + new Vector3(-0.5f, 0f, -1f), 270f));       // 3.1 m off the wall: ENTER HOUSE shows
            A("Kane's camp", () => Tp(WorldLayout.Camp + new Vector3(18f, 0f, -4f), 270f));
            A("Lookout hill", () => Tp(WorldLayout.Lookout, 0f));
            A("Silas (town)", () => Tp(new Vector3(1f, 0f, 9f), 0f));
            A("+1 clue", () => { MissionState.SetFlag("clue_dev_" + MissionState.ClueCount); if (D != null) D.Hud.SetObjective(MissionState.Objective(MissionState.Stage)); Say("clues: " + MissionState.ClueCount); });
            A("All 3 evidence", () => { foreach (var f in new[] { "found_evidence_photo", "read_letter_m01", "has_locked_box" }) MissionState.SetFlag(f); if (D != null) { MissionState.Stage = MissionStage.HouseFound; D.ApplyStage(); } Say("evidence: all found, Silas waits"); });
            A("Health full", () => { if (D != null) D.HealFull(); Say("health full"); });
            A("Cannot die", () => { Invincible = !Invincible; Say("cannot die: " + (Invincible ? "ON" : "off")); });
            A("Night / day", () => { if (DayCycle.Instance != null) { DayCycle.Instance.TimeOfDay = DayCycle.Night > 0.5f ? 0.5f : 0f; Say(DayCycle.Night > 0.5f ? "day" : "night"); } });
            A("Dust storm", () => { var d = DayCycle.Instance; if (d != null) { if (d.StormActive) d.EndStorm(); else d.StartStorm(60f); Say("storm: " + (d.StormActive ? "ON" : "off")); } });
            A("Calm all", () => { MissionNpc.ClearAlert(); Say("alarm cleared"); });
            A("Restart mission", () => { MissionState.Reset(); Time.timeScale = 1f; InputGate.Block(); SceneManager.LoadScene("ExplorationScene"); });
        }

        private void Say(string s) { if (status != null) status.text = s; if (D != null && D.Hud != null) D.Hud.Bark("DEV", s, 2f); }

        /// <summary>Runs one action by name (tests).</summary>
        public bool Run(string name) { Register(); if (!actions.TryGetValue(name, out var a)) return false; a(); return true; }
        public void RegisterForTests() { Register(); }

        private void Update()
        {
            if (!Enabled || attached || SceneManager.GetActiveScene().name != "ExplorationScene") return;
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>(); if (canvas == null) return;
            Attach();
        }

        /// <summary>Five taps on the title count as "open".</summary>
        public void TitleTapped()
        {
            float now = Time.unscaledTime; taps.Add(now); taps.RemoveAll(t => now - t > 3f);
            if (taps.Count >= 5) { taps.Clear(); if (IsOpen) Close(); else Open(); }
        }

        private void Attach()
        {
            var title = GameObject.Find("Title"); if (title == null) return; attached = true;
            var g = title.GetComponent<TMP_Text>(); if (g == null) return; g.raycastTarget = true; font = g.font;
            var b = title.GetComponent<Button>() ?? title.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = g;
            b.onClick.AddListener(TitleTapped);
        }

        private RectTransform Rt(string n, Transform parent) { var go = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(parent, false); return r; }

        public void Open()
        {
            Register(); if (canvas == null) canvas = FindFirstObjectByType<Canvas>(); if (canvas == null) return;
            if (panel == null) Build();
            panel.SetActive(true); savedScale = Time.timeScale > 0f ? Time.timeScale : 1f; Time.timeScale = 0f; InputGate.Block(0.4f);
            status.text = "DEV MENU  (5 taps on the title closes it too)  stage: " + MissionState.Stage + "  clues: " + MissionState.ClueCount;
        }
        public void Close() { if (panel != null) panel.SetActive(false); Time.timeScale = savedScale; InputGate.Block(0.3f); }

        private void Build()
        {
            panel = new GameObject("DevPanel", typeof(RectTransform), typeof(Image)); var pr = (RectTransform)panel.transform; pr.SetParent(canvas.transform, false);
            pr.anchorMin = new Vector2(0.5f, 0.5f); pr.anchorMax = new Vector2(0.5f, 0.5f); pr.pivot = new Vector2(0.5f, 0.5f); pr.sizeDelta = new Vector2(1500f, 880f);
            panel.GetComponent<Image>().color = new Color(0.07f, 0.05f, 0.03f, 0.94f);
            var s = Rt("Status", pr); s.anchorMin = new Vector2(0f, 1f); s.anchorMax = new Vector2(1f, 1f); s.pivot = new Vector2(0.5f, 1f); s.sizeDelta = new Vector2(-40f, 70f); s.anchoredPosition = new Vector2(0f, -14f);
            status = s.gameObject.AddComponent<TextMeshProUGUI>(); status.font = font; status.fontSize = 30f; status.alignment = TextAlignmentOptions.Left; status.color = new Color(1f, 0.9f, 0.6f);
            var grid = Rt("Grid", pr); grid.anchorMin = Vector2.zero; grid.anchorMax = Vector2.one; grid.offsetMin = new Vector2(30f, 120f); grid.offsetMax = new Vector2(-30f, -100f);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(450f, 92f); gl.spacing = new Vector2(20f, 16f); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 3;
            foreach (var n in names) MakeButton(grid, n, actions[n], new Color(0.35f, 0.22f, 0.10f, 1f));
            var close = MakeButton(pr, "CLOSE", Close, new Color(0.45f, 0.12f, 0.10f, 1f));
            close.anchorMin = close.anchorMax = new Vector2(0.5f, 0f); close.pivot = new Vector2(0.5f, 0f); close.sizeDelta = new Vector2(420f, 92f); close.anchoredPosition = new Vector2(0f, 18f);
            panel.SetActive(false);
        }

        private RectTransform MakeButton(Transform parent, string label, System.Action act, Color c)
        {
            var r = Rt(label, parent); var im = r.gameObject.AddComponent<Image>(); im.color = c;
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.onClick.AddListener(() => act());
            var t = Rt("Text", r); t.anchorMin = Vector2.zero; t.anchorMax = Vector2.one; t.offsetMin = t.offsetMax = Vector2.zero;
            var tx = t.gameObject.AddComponent<TextMeshProUGUI>(); tx.font = font; tx.text = label; tx.fontSize = 32f; tx.alignment = TextAlignmentOptions.Center; tx.color = Color.white; tx.raycastTarget = false;
            return r;
        }
    }
}
