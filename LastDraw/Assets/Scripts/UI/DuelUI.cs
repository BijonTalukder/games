using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastDraw
{
    public class DuelUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private TMP_Text countdownLabel;
        [SerializeField] private TMP_Text drawLabel;
        [SerializeField] private TMP_Text resultLabel;
        [SerializeField] private TMP_Text feedbackLabel;
        [SerializeField] private Button shootButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private RectTransform aimMarker;
        [SerializeField] private Button duckButton;
        [SerializeField] private Button camButton;
        [SerializeField] private Button[] aimButtons = new Button[0];   // Head, Body, Legs
        [SerializeField] private Color victoryColor = new Color(0.55f, 0.9f, 0.55f);
        [SerializeField] private Color defeatColor = new Color(0.95f, 0.4f, 0.3f);

        public event System.Action ShootPressed;
        public event System.Action RestartPressed;
        public event System.Action<AimZone> AimChosen;
        public event System.Action DuckPressed;
        public event System.Action CamPressed;
        public bool IsCamButtonVisible => camButton != null && camButton.gameObject.activeSelf;
        public bool IsDuckButtonVisible => duckButton != null && duckButton.gameObject.activeSelf;

        public bool IsDrawSignalVisible => drawLabel != null && drawLabel.gameObject.activeSelf;
        public bool IsShootButtonVisible => shootButton != null && shootButton.gameObject.activeSelf;
        public bool IsRestartButtonVisible => restartButton != null && restartButton.gameObject.activeSelf;
        public string StatusText => statusLabel != null ? statusLabel.text : string.Empty;
        public string CountdownText => countdownLabel != null ? countdownLabel.text : string.Empty;
        public string ResultText => resultLabel != null ? resultLabel.text : string.Empty;

        private void Awake()
        {
            if (shootButton != null) shootButton.onClick.AddListener(() => ShootPressed?.Invoke());
            if (restartButton != null) restartButton.onClick.AddListener(() => RestartPressed?.Invoke());
            for (int i = 0; i < aimButtons.Length; i++)
            {
                var zone = (AimZone)i;
                if (aimButtons[i] != null) aimButtons[i].onClick.AddListener(() => { SelectAim(zone); AimChosen?.Invoke(zone); });
            }
            if (duckButton != null) duckButton.onClick.AddListener(() => DuckPressed?.Invoke());
            if (camButton != null) camButton.onClick.AddListener(() => CamPressed?.Invoke());
            SetDuckVisible(false);
            SelectAim(AimZone.Chest);
        }

        /// <summary>Red crosshair that sits on the zone of the Outlaw the next shot will go to.</summary>
        public void SetAimMarker(Vector2 screenPosition, bool visible)
        {
            if (aimMarker == null) return;
            if (aimMarker.gameObject.activeSelf != visible) aimMarker.gameObject.SetActive(visible);
            if (visible) aimMarker.position = screenPosition;
        }

        public void SetCamLabel(string text)
        {
            if (camButton == null) return;
            var cap = camButton.transform.Find("Caption");
            var t = cap != null ? cap.GetComponent<TMP_Text>() : null;
            if (t != null) t.text = text;
        }

        private void SetCamVisible(bool visible)
        {
            if (camButton != null) camButton.gameObject.SetActive(visible);
        }

        private void SetDuckVisible(bool visible)
        {
            if (duckButton != null) duckButton.gameObject.SetActive(visible);
        }

        /// <summary>Highlights the chosen aim button (HEAD / BODY / LEGS).</summary>
        public void SelectAim(AimZone zone)
        {
            for (int i = 0; i < aimButtons.Length; i++)
            {
                if (aimButtons[i] == null) continue;
                bool on = i == (int)zone;
                var fill = aimButtons[i].targetGraphic as Image;
                if (fill != null) fill.color = on ? new Color(0.42f, 0.28f, 0.04f, 0.8f) : new Color(0f, 0f, 0f, 0.5f);
                var ring = aimButtons[i].transform.Find("Ring");
                var ringImg = ring != null ? ring.GetComponent<Image>() : null;
                if (ringImg != null) ringImg.color = on ? new Color(1f, 0.82f, 0.25f, 1f) : new Color(1f, 1f, 1f, 0.85f);
                aimButtons[i].transform.localScale = Vector3.one * (on ? 1.08f : 1f);
            }
        }

        private Coroutine feedbackRoutine;

        /// <summary>Short floating HIT / MISS caption. Uses unscaled time so slow motion does not stretch it.</summary>
        public void ShowFeedback(string text, Color color, float duration = 1.4f, float scale = 1f)
        {
            if (feedbackLabel == null) return;
            if (feedbackRoutine != null) StopCoroutine(feedbackRoutine);
            feedbackRoutine = StartCoroutine(FeedbackRoutine(text, color, duration, scale));
        }

        /// <summary>Big 3 / 2 / 1 number shown before DRAW!.</summary>
        public void ShowCountdownNumber(int number) => ShowFeedback(number.ToString(), new Color(1f, 0.92f, 0.65f), 0.95f, 3.2f);

        private System.Collections.IEnumerator FeedbackRoutine(string text, Color color, float duration, float scale)
        {
            feedbackLabel.text = text;
            feedbackLabel.gameObject.SetActive(true);
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float a = t < 0.15f ? t / 0.15f : Mathf.Clamp01((duration - t) / 0.5f);
                feedbackLabel.color = new Color(color.r, color.g, color.b, a);
                feedbackLabel.rectTransform.localScale = Vector3.one * scale * (1f + 0.25f * Mathf.Clamp01(1f - t * 4f));
                yield return null;
            }
            feedbackLabel.gameObject.SetActive(false);
            feedbackRoutine = null;
        }

        public void ResetUI()
        {
            if (feedbackRoutine != null) { StopCoroutine(feedbackRoutine); feedbackRoutine = null; }
            if (feedbackLabel != null) feedbackLabel.gameObject.SetActive(false);
            if (titleLabel != null) titleLabel.text = "A STRANGER ARRIVES";
            if (statusLabel != null) statusLabel.text = "A stranger waits at high noon.";
            if (countdownLabel != null) countdownLabel.text = string.Empty;
            if (drawLabel != null) drawLabel.gameObject.SetActive(false);
            if (resultLabel != null)
            {
                resultLabel.text = string.Empty;
                resultLabel.color = Color.white;
                resultLabel.gameObject.SetActive(false);
            }
            SetShootVisible(true);
            SetRestartVisible(false);
            SetDuckVisible(false);
            SetCamVisible(false);
            SelectAim(AimZone.Chest);
        }

        public void SetState(DuelState state)
        {
            if (resultLabel != null) resultLabel.gameObject.SetActive(false);
            if (drawLabel != null) drawLabel.gameObject.SetActive(state == DuelState.Draw);
            SetDuckVisible(state == DuelState.Draw || state == DuelState.Shooting);
            SetCamVisible(state == DuelState.Countdown || state == DuelState.Draw || state == DuelState.Shooting);

            switch (state)
            {
                case DuelState.Preparing:
                    SetShootVisible(true);
                    SetRestartVisible(false);
                    if (statusLabel != null) statusLabel.text = "PREPARING...";
                    if (countdownLabel != null) countdownLabel.text = "Steady your hand.";
                    break;
                case DuelState.Countdown:
                    SetShootVisible(true);
                    SetRestartVisible(false);
                    if (statusLabel != null) statusLabel.text = "WAIT FOR IT";
                    if (countdownLabel != null) countdownLabel.text = "Wait for DRAW! then tap SHOOT";
                    break;
                case DuelState.Draw:
                    SetShootVisible(true);
                    SetRestartVisible(false);
                    if (statusLabel != null) statusLabel.text = "FIRE!";
                    if (countdownLabel != null) countdownLabel.text = string.Empty;
                    break;
                case DuelState.Shooting:
                    SetShootVisible(false);
                    SetRestartVisible(false);
                    if (statusLabel != null) statusLabel.text = "SHOT FIRED";
                    if (countdownLabel != null) countdownLabel.text = string.Empty;
                    break;
                case DuelState.Victory:
                case DuelState.Defeat:
                case DuelState.FalseStart:
                    SetShootVisible(false);
                    SetRestartVisible(true);
                    break;
            }
        }

        public void ShowResult(string headline, string detail, bool victory)
        {
            if (drawLabel != null) drawLabel.gameObject.SetActive(false);
            if (countdownLabel != null) countdownLabel.text = string.Empty;
            if (statusLabel != null) statusLabel.text = "DUEL OVER";
            if (resultLabel != null)
            {
                resultLabel.text = headline + "\n<size=55%>" + detail + "</size>";
                resultLabel.color = victory ? victoryColor : defeatColor;
                resultLabel.gameObject.SetActive(true);
            }
            SetShootVisible(false);
            SetRestartVisible(true);
        }

        private void SetShootVisible(bool visible)
        {
            if (shootButton == null) return;

            shootButton.gameObject.SetActive(visible);
            shootButton.interactable = visible;
            foreach (var b in aimButtons) if (b != null) { b.gameObject.SetActive(visible); b.interactable = visible; }
        }

        private void SetRestartVisible(bool visible)
        {
            if (restartButton == null) return;

            restartButton.gameObject.SetActive(visible);
            restartButton.interactable = visible;
        }
    }
}
