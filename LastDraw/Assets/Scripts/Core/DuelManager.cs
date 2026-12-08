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
        public float PrepareDuration => prepareDuration;
        public Vector2 CountdownDelayRange => countdownDelayRange;
        public float ResultDelay => resultDelay;
        public float LastCountdownDelay { get; private set; }
        public float LastPlayerReactionTime { get; private set; } = -1f;
        public float LastEnemyReactionTime { get; private set; } = -1f;
        public int PlayerShotsFired { get; private set; }
        public int EnemyShotsFired { get; private set; }
        public bool IsDuelRunning =>
            State == DuelState.Preparing ||
            State == DuelState.Countdown ||
            State == DuelState.Draw;
        public bool IsPlayerDefeated =>
            State == DuelState.Defeat ||
            State == DuelState.FalseStart;
        public bool IsDuelOver =>
            State == DuelState.Victory ||
            IsPlayerDefeated;

        private int sessionId;
        private bool shotResolved;
        private float drawTime;
        private float playerShotTime;
        private float enemyShotTime = float.PositiveInfinity;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        private void OnValidate()
        {
            prepareDuration = Mathf.Max(0f, prepareDuration);
            resultDelay = Mathf.Max(0f, resultDelay);
            countdownDelayRange.x = Mathf.Max(0f, countdownDelayRange.x);
            countdownDelayRange.y = Mathf.Max(countdownDelayRange.x, countdownDelayRange.y);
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
            drawTime = 0f;
            playerShotTime = 0f;
            enemyShotTime = float.PositiveInfinity;
            LastCountdownDelay = 0f;
            LastPlayerReactionTime = -1f;
            LastEnemyReactionTime = -1f;
            PlayerShotsFired = 0;
            EnemyShotsFired = 0;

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

        public static bool IsPlayerFirst(float playerTime, float enemyTime)
        {
            return playerTime <= enemyTime;
        }

        internal void NotifyEnemyFired(int session)
        {
            if (session != sessionId || State != DuelState.Draw || shotResolved) return;

            ResolveEnemyWin(session, "The stranger was faster.");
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

            LastCountdownDelay = Random.Range(countdownDelayRange.x, countdownDelayRange.y);
            yield return new WaitForSeconds(LastCountdownDelay);

            if (!IsSessionActive(session) || State != DuelState.Countdown) yield break;

            shotResolved = false;
            drawTime = Time.time;
            playerShotTime = 0f;
            enemyShotTime = float.PositiveInfinity;
            SetState(session, DuelState.Draw);
            if (audioManager != null) audioManager.PlayDrawCue();

            if (enemy != null)
            {
                LastEnemyReactionTime = enemy.BeginReaction(this, session);
                enemyShotTime = drawTime + LastEnemyReactionTime;
            }
        }

        private void ResolvePlayerShot()
        {
            if (State != DuelState.Draw || shotResolved) return;

            int session = sessionId;
            playerShotTime = Time.time;
            LastPlayerReactionTime = Mathf.Max(0f, playerShotTime - drawTime);

            if (!IsPlayerFirst(playerShotTime, enemyShotTime))
            {
                ResolveEnemyWin(session, "The stranger was faster.");
                return;
            }

            ResolvePlayerWin(session);
        }

        private void ResolvePlayerWin(int session)
        {
            if (shotResolved) return;

            shotResolved = true;
            PlayerShotsFired++;
            if (enemy != null) enemy.CancelReaction();
            if (player != null) player.PlayShot();
            if (audioManager != null) audioManager.PlayShot();

            SetState(session, DuelState.Shooting);
            StartCoroutine(FinishDuel(session, DuelState.Victory, "VICTORY", "You drew first."));
        }

        private void ResolveEnemyWin(int session, string detail)
        {
            if (shotResolved) return;

            shotResolved = true;
            EnemyShotsFired++;
            if (enemy != null)
            {
                enemy.CancelReaction();
                enemy.PlayShot();
            }
            if (audioManager != null) audioManager.PlayShot();

            SetState(session, DuelState.Shooting);
            StartCoroutine(FinishDuel(session, DuelState.Defeat, "DEFEAT", detail));
        }

        private void TriggerFalseStart()
        {
            if (shotResolved) return;

            shotResolved = true;
            StopAllCoroutines();
            if (enemy != null) enemy.CancelReaction();
            if (audioManager != null) audioManager.PlayFalseStart();

            SetState(sessionId, DuelState.FalseStart);
            if (ui != null) ui.ShowResult("FALSE START", "You drew before the signal.", false);
        }

        private IEnumerator FinishDuel(int session, DuelState outcome, string headline, string detail)
        {
            if (resultDelay > 0f)
            {
                yield return new WaitForSeconds(resultDelay);
            }

            if (!IsSessionActive(session)) yield break;

            SetState(session, outcome);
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
