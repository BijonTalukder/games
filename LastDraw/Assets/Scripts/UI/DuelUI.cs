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

        public void ResetUI()
        {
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
