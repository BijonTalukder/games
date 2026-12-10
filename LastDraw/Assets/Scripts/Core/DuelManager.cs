using System;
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

        [Header("Gunfight (optional: without fighters the original instant-resolve duel is used)")]
        [SerializeField] private Gunfighter playerFighter;
        [SerializeField] private Gunfighter enemyFighter;
        [SerializeField, Range(0f, 1f)] private float playerAccuracy = 1f;
        [SerializeField, Range(0f, 1f)] private float enemyAccuracy = 1f;
        [SerializeField, Min(1f)] private float damagePerHit = 100f;
        [SerializeField, Min(1f)] private float bulletSpeed = 60f;
        [SerializeField, Min(0.05f)] private float playerDrawTime = 0.35f;
        [SerializeField, Min(0f)] private float refireDelay = 0.5f;
        [SerializeField, Min(0.2f)] private float missOffset = 1.15f;
        [SerializeField] private bool cinematicIntro = false;
        [SerializeField] private bool showCountdownNumbers = false;   // on-screen 3, 2, 1 before DRAW!

        [Header("Startup")]
        [SerializeField] private bool autoStart = true;

        public DuelState State { get; private set; } = DuelState.Idle;
        public Gunfighter PlayerFighter => playerFighter;
        public Gunfighter EnemyFighter => enemyFighter;
        public bool UsesBullets => playerFighter != null && enemyFighter != null;
        public bool ShotInFlight { get; private set; }
        /// <summary>True while the introduction cinematic plays; real player input is ignored during it.</summary>
        public bool IntroPlaying => cinematicIntro && State == DuelState.Preparing;
        public float PlayerAccuracy => playerAccuracy;
        public float EnemyAccuracy => enemyAccuracy;
        public int PlayerHits { get; private set; }
        public int EnemyHits { get; private set; }
        public int PlayerMisses { get; private set; }
        public int EnemyMisses { get; private set; }
        /// <summary>Source of [0,1) rolls for accuracy. Tests may replace it for deterministic results.</summary>
        public Func<float> RandomSource { get; set; }

        /// <summary>Where the player's shots are aimed. Chosen with the HEAD / BODY / LEGS buttons and kept until changed.</summary>
        public AimZone PlayerAimZone { get; set; } = AimZone.Chest;
        public AimZone LastAimZone { get; private set; } = AimZone.Chest;
        public const float HeadAccuracyFactor = 0.7f;
        public const float LegAccuracyFactor = 1.15f;
        public const float LegDamageFactor = 0.6f;

        public event Action<DuelState> StateChanged;
        public event Action<Gunfighter, Gunfighter, Bullet> ShotFired;
        public event Action<Gunfighter, Gunfighter, bool, Vector3> ShotResolved;
        public event Action<Gunfighter, Gunfighter> DuelEnded;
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
        private float playerCanFireAt;
        private readonly System.Random rng = new System.Random(Environment.TickCount);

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
                ui.ShootPressed += HandleUiShoot;
                ui.AimChosen += HandleAimChosen;
                ui.DuckPressed += HandleDuck;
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
                ui.ShootPressed -= HandleUiShoot;
                ui.AimChosen -= HandleAimChosen;
                ui.DuckPressed -= HandleDuck;
                ui.RestartPressed -= StartDuel;
            }

            SlowMotion.ResetImmediate();
        }

        private void OnDisable()
        {
            SlowMotion.ResetImmediate();
        }

        private void HandleAimChosen(AimZone zone) => PlayerAimZone = zone;

        /// <summary>Moves the aim to whichever zone (head / body / legs) of the Outlaw is closest to a screen point.</summary>
        public void AimAtScreenPoint(Vector2 screenPosition)
        {
            if (!UsesBullets || (State != DuelState.Countdown && State != DuelState.Draw)) return;
            var cam = Camera.main;
            if (cam == null) return;
            AimZone best = PlayerAimZone;
            float bestDist = Mathf.Max(160f, Screen.height * 0.2f);
            foreach (AimZone zone in new[] { AimZone.Head, AimZone.Chest, AimZone.Legs })
            {
                Vector3 sp = cam.WorldToScreenPoint(enemyFighter.ZonePoint(zone));
                if (sp.z <= 0f) continue;
                float d = Vector2.Distance(screenPosition, new Vector2(sp.x, sp.y));
                if (d < bestDist) { bestDist = d; best = zone; }
            }
            if (best == PlayerAimZone) return;
            PlayerAimZone = best;
            if (ui != null) ui.SelectAim(best);
        }

        private void LateUpdate()
        {
            if (ui == null || !UsesBullets) return;
            var cam = Camera.main;
            bool show = cam != null && !IntroPlaying && (State == DuelState.Countdown || State == DuelState.Draw) && !enemyFighter.IsDead;
            if (!show) { ui.SetAimMarker(Vector2.zero, false); return; }
            Vector3 sp = cam.WorldToScreenPoint(enemyFighter.ZonePoint(PlayerAimZone));
            ui.SetAimMarker(new Vector2(sp.x, sp.y), sp.z > 0f);
        }

        /// <summary>The Sheriff crouches. A bullet already in the air then passes overhead.</summary>
        public void HandleDuck()
        {
            if (!UsesBullets || IntroPlaying) return;
            if (State != DuelState.Draw && State != DuelState.Shooting) return;
            if (playerFighter.IsDead) return;
            playerFighter.Duck(1.2f);
        }

        private void HandleUiShoot()
        {
            if (IntroPlaying) return;
            HandlePlayerTap();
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

            SlowMotion.ResetImmediate();
            ShotInFlight = false;
            PlayerAimZone = AimZone.Chest;
            LastAimZone = AimZone.Chest;
            PlayerHits = EnemyHits = PlayerMisses = EnemyMisses = 0;
            playerCanFireAt = 0f;
            if (UsesBullets)
            {
                playerFighter.ResetForDuel();
                enemyFighter.ResetForDuel();
            }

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
                if (UsesBullets && Time.time < playerCanFireAt) return;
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

        private bool introSkipped;
        public event System.Action IntroSkipped;

        /// <summary>Ends the opening camera tour early (a tap during the introduction).</summary>
        public void SkipIntro()
        {
            if (!IntroPlaying || introSkipped) return;
            introSkipped = true;
            IntroSkipped?.Invoke();
        }

        private IEnumerator RunDuel(int session)
        {
            if (prepareDuration > 0f)
            {
                introSkipped = false;
                float waited = 0f;
                while (waited < prepareDuration && !introSkipped)
                {
                    waited += Time.deltaTime;
                    yield return null;
                }
            }

            if (!IsSessionActive(session) || State != DuelState.Preparing) yield break;

            SetState(session, DuelState.Countdown);
            if (UsesBullets)
            {
                playerFighter.SetPose(FighterPose.NearHolster);
                enemyFighter.SetPose(FighterPose.NearHolster);
            }
            if (audioManager != null) audioManager.PlayCountdownCue();

            LastCountdownDelay = UnityEngine.Random.Range(countdownDelayRange.x, countdownDelayRange.y);
            if (showCountdownNumbers && ui != null && LastCountdownDelay >= 0.3f)
            {
                float step = LastCountdownDelay / 3f;
                for (int n = 3; n >= 1; n--)
                {
                    ui.ShowCountdownNumber(n);
                    if (audioManager != null) audioManager.PlayDrawClick();
                    yield return new WaitForSeconds(step);
                }
            }
            else
            {
                yield return new WaitForSeconds(LastCountdownDelay);
            }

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

            if (UsesBullets)
            {
                playerFighter.BeginDraw(playerDrawTime);
                enemyFighter.BeginDraw(Mathf.Max(0.2f, LastEnemyReactionTime));
                if (audioManager != null) audioManager.PlayDrawClick();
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

            if (UsesBullets)
            {
                FireShot(session, true, "You drew first.");
                return;
            }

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

            if (UsesBullets)
            {
                FireShot(session, false, detail);
                return;
            }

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

        private float Roll() => RandomSource != null ? RandomSource() : (float)rng.NextDouble();

        private void FireShot(int session, bool byPlayer, string detail)
        {
            shotResolved = true;
            ShotInFlight = true;
            var shooter = byPlayer ? playerFighter : enemyFighter;
            var victim = byPlayer ? enemyFighter : playerFighter;
            AimZone zone = byPlayer ? PlayerAimZone : AimZone.Chest;
            float accuracy = byPlayer ? playerAccuracy : enemyAccuracy;
            if (zone == AimZone.Head) accuracy *= HeadAccuracyFactor;
            else if (zone == AimZone.Legs) accuracy = Mathf.Min(1f, accuracy * LegAccuracyFactor);
            float damage = zone == AimZone.Legs ? damagePerHit * LegDamageFactor : damagePerHit;
            if (byPlayer) LastAimZone = zone;
            bool aimedHit = Roll() < accuracy;

            if (byPlayer)
            {
                PlayerShotsFired++;
                if (aimedHit && enemy != null) enemy.CancelReaction();
                if (player != null) player.PlayShot();
            }
            else
            {
                EnemyShotsFired++;
                if (enemy != null)
                {
                    enemy.CancelReaction();
                    enemy.PlayShot();
                }
            }

            if (audioManager != null) audioManager.PlayShot();
            SetState(session, DuelState.Shooting);

            var bullet = shooter.Fire(victim, aimedHit, bulletSpeed, damage, missOffset, rng, zone);
            bullet.Resolved += (b, hit) => OnBulletResolved(session, byPlayer, shooter, victim, b, hit, detail);
            ShotFired?.Invoke(shooter, victim, bullet);
        }

        private void OnBulletResolved(int session, bool byPlayer, Gunfighter shooter, Gunfighter victim, Bullet bullet, bool hit, string detail)
        {
            ShotInFlight = false;
            if (!IsSessionActive(session)) return;

            if (byPlayer) { if (hit) PlayerHits++; else PlayerMisses++; }
            else { if (hit) EnemyHits++; else EnemyMisses++; }

            if (hit && audioManager != null) audioManager.PlayImpact();
            if (hit && byPlayer && LastAimZone == AimZone.Head && victim.IsDead && ui != null)
                ui.ShowFeedback("HEADSHOT!", new Color(1f, 0.3f, 0.2f));
            if (!hit)
            {
                if (audioManager != null) audioManager.PlayRicochet();
                if (DuelVfx.Instance != null) DuelVfx.Instance.DirtImpact(bullet.ImpactPoint, bullet.ImpactNormal);
            }
            if (ui != null) ui.ShowFeedback(hit ? (victim.IsDead ? "DOWN!" : "HIT!") : "MISS!", hit ? (byPlayer ? new Color(0.55f, 0.95f, 0.55f) : new Color(0.95f, 0.35f, 0.25f)) : new Color(0.95f, 0.85f, 0.55f));
            ShotResolved?.Invoke(shooter, victim, hit, bullet.ImpactPoint);

            if (hit && victim.IsDead)
            {
                shooter.SetPose(FighterPose.Victory);
                DuelEnded?.Invoke(shooter, victim);
                StartCoroutine(FinishDuel(session, byPlayer ? DuelState.Victory : DuelState.Defeat,
                    byPlayer ? "VICTORY" : "DEFEAT", byPlayer ? detail : "The stranger was faster."));
                return;
            }

            // A miss or a non-fatal hit: the gunfight goes on.
            shotResolved = false;
            drawTime = Time.time;
            playerCanFireAt = Time.time + refireDelay;
            shooter.SetPose(FighterPose.Aim);
            SetState(session, DuelState.Draw);
            if (enemy != null)
            {
                LastEnemyReactionTime = enemy.BeginReaction(this, session);
                enemyShotTime = Time.time + LastEnemyReactionTime;
            }
        }

        private void TriggerFalseStart()
        {
            if (shotResolved) return;

            shotResolved = true;
            StopAllCoroutines();
            if (UsesBullets) enemyFighter.SetPose(FighterPose.Victory);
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
            StateChanged?.Invoke(next);
        }
    }
}
