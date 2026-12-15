using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastDraw
{
    /// <summary>
    /// Text-only mission UI built at runtime on the scene canvas: objective line, interact prompt and a dialogue box
    /// with up to three choices. While a dialogue is open it keeps the exploration input gated.
    /// </summary>
    public class MissionHud : MonoBehaviour
    {
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private TMP_FontAsset font;

        private TMP_Text objective, prompt, speaker, body, bark;
        private float barkUntil, flashAlpha;
        private RectTransform healthFill;
        private Image flash;
        private Button interactButton;
        private GameObject dialogueRoot;
        private readonly List<Button> choiceButtons = new List<Button>();
        private readonly List<TMP_Text> choiceLabels = new List<TMP_Text>();
        private Action onInteract, onContinue;
        private bool built;

        public bool DialogueOpen => dialogueRoot != null && dialogueRoot.activeSelf;

        public void Setup(Sprite sprite, TMP_FontAsset f) { panelSprite = sprite; font = f; }

        private void Awake() { Build(); }

        private RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var g = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; return r;
        }
        private Image Panel(RectTransform r, Color c, bool raycast)
        {
            var im = r.gameObject.AddComponent<Image>(); im.sprite = panelSprite; im.type = panelSprite != null ? Image.Type.Sliced : Image.Type.Simple; im.color = c; im.raycastTarget = raycast; return im;
        }
        private TMP_Text Text(RectTransform r, string t, float size, TextAlignmentOptions al, Color c)
        {
            var tx = r.gameObject.AddComponent<TextMeshProUGUI>(); tx.font = font; tx.text = t; tx.fontSize = size; tx.alignment = al; tx.color = c; tx.raycastTarget = false; tx.enableWordWrapping = true; return tx;
        }

        private void Build()
        {
            if (built) return; built = true;
            var canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
            var root = new GameObject("MissionHud", typeof(RectTransform)); var rt = (RectTransform)root.transform; rt.SetParent(canvas.transform, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;

            var oBack = Rect("ObjectiveBack", rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(100f, -170f), new Vector2(640f, 74f));
            Panel(oBack, new Color(0.10f, 0.07f, 0.04f, 0.62f), false);
            var oTitle = Rect("ObjTitle", oBack, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -6f), new Vector2(600f, 26f));
            Text(oTitle, "OBJECTIVE", 20f, TextAlignmentOptions.Left, new Color(0.95f, 0.72f, 0.25f));
            var oText = Rect("ObjText", oBack, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 6f), new Vector2(610f, 38f));
            objective = Text(oText, "", 28f, TextAlignmentOptions.Left, Color.white);

            var hBack = Rect("HealthBack", rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(100f, -252f), new Vector2(640f, 16f));
            Panel(hBack, new Color(0.05f, 0.04f, 0.03f, 0.7f), false);
            healthFill = Rect("HealthFill", hBack, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(640f, 16f));
            healthFill.anchorMin = Vector2.zero; healthFill.anchorMax = Vector2.one; healthFill.offsetMin = healthFill.offsetMax = Vector2.zero;
            Panel(healthFill, new Color(0.35f, 0.8f, 0.4f, 0.95f), false);
            var fl = Rect("Flash", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000f, 4000f));
            flash = fl.gameObject.AddComponent<Image>(); flash.color = new Color(0.8f, 0.05f, 0.05f, 0f); flash.raycastTarget = false;
            var ch = Rect("Crosshair", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(80f, 80f));
            Text(ch, "+", 64f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.5f));
            var bk = Rect("Bark", rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -235f), new Vector2(1250f, 120f));     // below the title, hints and map, so long lines do not run over them
            bark = Text(bk, "", 31f, TextAlignmentOptions.Center, new Color(1f, 0.93f, 0.75f)); bark.enableWordWrapping = true;
            bark.fontMaterial.EnableKeyword("UNDERLAY_ON"); bark.fontMaterial.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.85f)); bark.fontMaterial.SetFloat("_UnderlaySoftness", 0.35f); bark.fontMaterial.SetFloat("_UnderlayOffsetY", -0.6f);
            var pBtn = Rect("InteractButton", rt, new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-640f, 300f), new Vector2(330f, 96f));
            Panel(pBtn, new Color(0.95f, 0.72f, 0.25f, 0.95f), true);
            interactButton = pBtn.gameObject.AddComponent<Button>();
            interactButton.onClick.AddListener(() => onInteract?.Invoke());
            var pText = Rect("Label", pBtn, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(310f, 80f));
            prompt = Text(pText, "", 32f, TextAlignmentOptions.Center, new Color(0.12f, 0.08f, 0.04f));
            pBtn.gameObject.SetActive(false);

            dialogueRoot = Rect("Dialogue", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1500f, 430f)).gameObject;
            var dr = (RectTransform)dialogueRoot.transform;
            var dBack = Panel(dr, new Color(0.08f, 0.05f, 0.03f, 0.88f), true);
            var dButton = dialogueRoot.AddComponent<Button>(); dButton.targetGraphic = dBack; dButton.transition = Selectable.Transition.None;
            dButton.onClick.AddListener(Continue);
            var sp = Rect("Speaker", dr, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -22f), new Vector2(900f, 50f));
            speaker = Text(sp, "", 38f, TextAlignmentOptions.Left, new Color(0.95f, 0.72f, 0.25f));
            var bd = Rect("Body", dr, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -80f), new Vector2(1420f, 170f));
            body = Text(bd, "", 38f, TextAlignmentOptions.TopLeft, Color.white);
            for (int i = 0; i < 3; i++)
            {
                var cb = Rect("Choice" + i, dr, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f + i * 470f, 24f), new Vector2(450f, 96f));
                Panel(cb, new Color(0.28f, 0.19f, 0.10f, 0.98f), true);
                var b = cb.gameObject.AddComponent<Button>(); int idx = i; b.onClick.AddListener(() => PickChoice(idx));
                var cl = Rect("Label", cb, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(430f, 90f));
                choiceLabels.Add(Text(cl, "", 30f, TextAlignmentOptions.Center, Color.white)); choiceButtons.Add(b); cb.gameObject.SetActive(false);
            }
            dialogueRoot.SetActive(false);
        }

        private Action<int> onChoice;
        private void PickChoice(int i) { var cb = onChoice; Close(); cb?.Invoke(i); }

        public void SetObjective(string text) { Build(); objective.text = text; }
        public string ObjectiveText => objective != null ? objective.text : "";

        public void ShowPrompt(string text, Action onTap) { Build(); onInteract = onTap; prompt.text = text; interactButton.gameObject.SetActive(!DialogueOpen); }
        public void HidePrompt() { Build(); interactButton.gameObject.SetActive(false); }
        public bool PromptVisible => interactButton != null && interactButton.gameObject.activeSelf;
        public string PromptText => prompt != null ? prompt.text : "";
        public void TapPrompt() { onInteract?.Invoke(); }

        public string CurrentSpeaker => speaker != null ? speaker.text : "";
        public string CurrentBody => body != null ? body.text : "";
        public int ChoiceCount { get { int n = 0; foreach (var b in choiceButtons) if (b.gameObject.activeSelf) n++; return n; } }
        public void Choose(int i) { if (i < ChoiceCount) PickChoice(i); }
        public void Continue() { var c = onContinue; if (DialogueOpen && ChoiceCount == 0) { Close(); c?.Invoke(); } }

        /// <summary>Shows one line. Tapping the box continues.</summary>
        public void Say(string who, string line, Action then = null)
        {
            Build(); interactButton.gameObject.SetActive(false);
            speaker.text = who; body.text = line; onContinue = then; onChoice = null;
            foreach (var b in choiceButtons) b.gameObject.SetActive(false);
            dialogueRoot.SetActive(true);
        }
        /// <summary>Shows a line with up to three answers.</summary>
        public void Ask(string who, string line, string[] options, Action<int> pick)
        {
            Build(); interactButton.gameObject.SetActive(false);
            speaker.text = who; body.text = line; onContinue = null; onChoice = pick;
            for (int i = 0; i < choiceButtons.Count; i++)
            {
                bool on = i < options.Length; choiceButtons[i].gameObject.SetActive(on);
                if (on) choiceLabels[i].text = options[i];
            }
            dialogueRoot.SetActive(true);
        }
        public void Close() { if (dialogueRoot != null) dialogueRoot.SetActive(false); onContinue = null; }

        /// <summary>Short spoken line that does not stop the player.</summary>
        public void Bark(string who, string line, float seconds = 2.8f) { Build(); bark.text = who + ": " + line; barkUntil = Time.unscaledTime + seconds; }
        /// <summary>Jack's health bar (0..1).</summary>
        public void SetHealth(float t)
        {
            Build(); t = Mathf.Clamp01(t);
            healthFill.anchorMax = new Vector2(t, 1f);
            healthFill.GetComponent<Image>().color = Color.Lerp(new Color(0.85f, 0.2f, 0.15f, 0.95f), new Color(0.35f, 0.8f, 0.4f, 0.95f), t);
        }
        public float HealthFill => healthFill != null ? healthFill.anchorMax.x : 1f;
        private TMP_Text wanted;
        /// <summary>Stars under the health bar: how wanted Jack is (0 hides it).</summary>
        public void SetWanted(int stars)
        {
            Build();
            if (wanted == null)
            {
                var r = Rect("Wanted", (RectTransform)healthFill.parent.parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(100f, -276f), new Vector2(640f, 30f));
                wanted = Text(r, "", 22f, TextAlignmentOptions.Left, new Color(1f, 0.45f, 0.3f));
            }
            wanted.text = stars <= 0 ? "" : "WANTED  " + new string('*', stars);
        }
        public string WantedText => wanted != null ? wanted.text : "";
        private TMP_Text hiddenLabel;
        /// <summary>"HIDDEN" over the crosshair while Jack lies in a bush.</summary>
        public void SetHidden(bool on)
        {
            Build();
            if (hiddenLabel == null)
            {
                var r = Rect("Hidden", (RectTransform)healthFill.parent.parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(400f, 40f));
                hiddenLabel = Text(r, "", 30f, TextAlignmentOptions.Center, new Color(0.6f, 1f, 0.6f));
            }
            hiddenLabel.text = on ? "HIDDEN" : "";
        }
        public string HiddenText => hiddenLabel != null ? hiddenLabel.text : "";
        public void Flash() { flashAlpha = 0.45f; flashColor = new Color(0.8f, 0.05f, 0.05f); }
        /// <summary>A warm wash over the screen for a moment: something Jack remembers.</summary>
        public void Glow() { flashAlpha = 0.5f; flashColor = new Color(1f, 0.9f, 0.68f); }
        private Color flashColor = new Color(0.8f, 0.05f, 0.05f);
        public string BarkText => bark != null ? bark.text : "";

        private void Update()
        {
            if (DialogueOpen) InputGate.Block(0.12f);
            if (flash != null && flashAlpha > 0f) { flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.unscaledDeltaTime * 1.2f); flash.color = new Color(flashColor.r, flashColor.g, flashColor.b, flashAlpha); }
            if (bark != null && bark.text.Length > 0 && Time.unscaledTime > barkUntil) bark.text = "";
        }
    }
}
