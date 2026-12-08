using System.Collections;
using UnityEngine;

namespace LastDraw
{
    public class DuelManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private EnemyAI enemy;
        [SerializeField] private DuelUI ui;
        [SerializeField] private AudioManager audioManager;

        [Header("Duel Timing")]
        [SerializeField, Min(0f)] private float prepareDuration = 1.25f;
        [SerializeField] private Vector2 countdownDelayRange = new Vector2(1.5f, 3.5f);
        [SerializeField, Min(0f)] private float resultDelay = 1f;

        [Header("Startup")]
        [SerializeField] private bool autoStart = true;

        public DuelState State { get; private set; } = DuelState.Idle;
        public float ResultDelay => resultDelay;
        public bool IsDuelRunning =>
            State == DuelState.Preparing ||
            State == DuelState.Countdown ||
            State == DuelState.Draw;

        private int sessionId;
        private bool shotResolved;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        private void Start()
        {
            if (ui != null)
            {
                ui.ShootPressed += HandlePlayerTap;
                ui.RestartPressed += StartDuel;
            }

            if (autoStart)
            {
                StartDuel();
            }
            else if (ui != null)
            {
                ui.ResetUI();
            }
        }

        private void OnDestroy()
        {
            if (ui != null)
            {
                ui.ShootPressed -= HandlePlayerTap;
                ui.RestartPressed -= StartDuel;
            }
        }

        public void StartDuel()
        {
            StopAllCoroutines();
            sessionId++;
            shotResolved = false;

            if (enemy != null) enemy.CancelReaction();
            if (player != null) player.ResetForDuel();
            if (enemy != null) enemy.ResetForDuel();
            if (audioManager != null) audioManager.StopAll();
            if (ui != null) ui.ResetUI();

            SetState(sessionId, DuelState.Preparing);
            StartCoroutine(RunDuel(sessionId));
        }

        public void HandlePlayerTap()
        {
            if (State == DuelState.Draw)
            {
                ResolvePlayerShot();
                return;
            }

            if (State == DuelState.Preparing || State == DuelState.Countdown)
            {
                TriggerFalseStart();
            }
        }

        internal void NotifyEnemyFired(int session)
        {
            if (session != sessionId || State != DuelState.Draw || shotResolved) return;

            shotResolved = true;
            if (enemy != null) enemy.PlayShot();
            if (audioManager != null) audioManager.PlayShot();

            SetState(session, DuelState.Shooting);
            StartCoroutine(FinishDuel(session, DuelState.Defeat, "DEFEAT", "The stranger was faster."));
        }

        private IEnumerator RunDuel(int session)
        {
            if (prepareDuration > 0f)
            {
                yield return new WaitForSeconds(prepareDuration);
            }

            if (!IsSessionActive(session) || State != DuelState.Preparing) yield break;

            SetState(session, DuelState.Countdown);
            if (audioManager != null) audioManager.PlayCountdownCue();

            float delay = Random.Range(countdownDelayRange.x, countdownDelayRange.y);
            yield return new WaitForSeconds(delay);

            if (!IsSessionActive(session) || State != DuelState.Countdown) yield break;

            shotResolved = false;
            SetState(session, DuelState.Draw);
            if (audioManager != null) audioManager.PlayDrawCue();
            if (enemy != null) enemy.BeginReaction(this, session);
        }

        private void ResolvePlayerShot()
        {
            if (State != DuelState.Draw || shotResolved) return;

            shotResolved = true;
            int session = sessionId;

            if (enemy != null) enemy.CancelReaction();
            if (player != null) player.PlayShot();
            if (audioManager != null) audioManager.PlayShot();

            SetState(session, DuelState.Shooting);
            StartCoroutine(FinishDuel(session, DuelState.Victory, "VICTORY", "You drew first."));
        }

        private void TriggerFalseStart()
        {
            if (shotResolved) return;

            shotResolved = true;
            if (enemy != null) enemy.CancelReaction();
            if (audioManager != null) audioManager.PlayFalseStart();

            State = DuelState.FalseStart;
            if (ui != null) ui.ShowResult("FALSE START", "You drew before the signal.", false);
        }

        private IEnumerator FinishDuel(int session, DuelState outcome, string headline, string detail)
        {
            if (resultDelay > 0f)
            {
                yield return new WaitForSeconds(resultDelay);
            }

            if (!IsSessionActive(session)) yield break;

            State = outcome;
            bool won = outcome == DuelState.Victory;
            if (ui != null) ui.ShowResult(headline, detail, won);
            if (audioManager != null) audioManager.PlayResult(won);
        }

        private bool IsSessionActive(int session)
        {
            return session == sessionId;
        }

        private void SetState(int session, DuelState next)
        {
            if (!IsSessionActive(session)) return;

            State = next;
            if (ui != null) ui.SetState(next);
        }
    }
}
