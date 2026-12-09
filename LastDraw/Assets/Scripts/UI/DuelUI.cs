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
        [SerializeField] private Color victoryColor = new Color(0.55f, 0.9f, 0.55f);
        [SerializeField] private Color defeatColor = new Color(0.95f, 0.4f, 0.3f);

        public event System.Action ShootPressed;
        public event System.Action RestartPressed;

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
        }

        private Coroutine feedbackRoutine;

        /// <summary>Short floating HIT / MISS caption. Uses unscaled time so slow motion does not stretch it.</summary>
        public void ShowFeedback(string text, Color color)
        {
            if (feedbackLabel == null) return;
            if (feedbackRoutine != null) StopCoroutine(feedbackRoutine);
            feedbackRoutine = StartCoroutine(FeedbackRoutine(text, color));
        }

        private System.Collections.IEnumerator FeedbackRoutine(string text, Color color)
        {
            feedbackLabel.text = text;
            feedbackLabel.gameObject.SetActive(true);
            float t = 0f;
            const float duration = 1.4f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float a = t < 0.15f ? t / 0.15f : Mathf.Clamp01((duration - t) / 0.5f);
                feedbackLabel.color = new Color(color.r, color.g, color.b, a);
                feedbackLabel.rectTransform.localScale = Vector3.one * (1f + 0.25f * Mathf.Clamp01(1f - t * 4f));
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
        }

        public void SetState(DuelState state)
        {
            if (resultLabel != null) resultLabel.gameObject.SetActive(false);
            if (drawLabel != null) drawLabel.gameObject.SetActive(state == DuelState.Draw);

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
                    if (countdownLabel != null) countdownLabel.text = "The signal is coming...";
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
        }

        private void SetRestartVisible(bool visible)
        {
            if (restartButton == null) return;

            restartButton.gameObject.SetActive(visible);
            restartButton.interactable = visible;
        }
    }
}
