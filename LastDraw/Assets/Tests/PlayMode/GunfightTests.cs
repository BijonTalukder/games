using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastDraw.Tests
{
    /// <summary>Two-gunslinger gunfight: bullets, hit detection, damage, death, restart, slow motion and the camera director.</summary>
    public class GunfightTests
    {
        private DuelManager manager;
        private EnemyAI enemyAi;
        private DuelCinematics director;

        private static void Set(object target, string field, object value)
        {
            var f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(f, "Missing field " + field);
            f.SetValue(target, value);
        }

        private IEnumerator Load(float playerAcc, float enemyAcc, float enemyReaction, float damage = 100f, float prepare = 0f, float refire = 0.05f, float countdown = 0.05f)
        {
            SceneManager.LoadScene("DuelScene");
            yield return null;
            yield return null;
            manager = Object.FindFirstObjectByType<DuelManager>();
            enemyAi = Object.FindFirstObjectByType<EnemyAI>();
            director = Object.FindFirstObjectByType<DuelCinematics>();
            Assert.IsNotNull(manager); Assert.IsNotNull(enemyAi); Assert.IsNotNull(director);
            Assert.IsTrue(manager.UsesBullets, "Scene must be wired with two Gunfighters");
            Set(manager, "prepareDuration", prepare);
            Set(manager, "countdownDelayRange", new Vector2(countdown, countdown));
            Set(manager, "resultDelay", 0f);
            Set(manager, "playerAccuracy", playerAcc);
            Set(manager, "enemyAccuracy", enemyAcc);
            Set(manager, "damagePerHit", damage);
            Set(manager, "refireDelay", refire);
            Set(enemyAi, "reactionTimeRange", new Vector2(enemyReaction, enemyReaction));
            manager.StartDuel();
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, float realSeconds, string what)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("Timed out waiting for " + what);
                yield return null;
            }
        }

        private static IEnumerator WaitState(DuelManager m, DuelState s, float realSeconds) =>
            WaitFor(() => m.State == s, realSeconds, "state " + s + " (now " + m.State + ")");

        // ------------------------------------------------------------------ shooting, hit detection, damage, death
        [UnityTest]
        public IEnumerator PlayerBulletHitsAndKillsOutlaw()
        {
            yield return Load(1f, 0f, 30f);
            yield return WaitState(manager, DuelState.Draw, 5f);
            Assert.AreEqual(0, Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None).Length);

            manager.HandlePlayerTap();
            var bullet = Object.FindFirstObjectByType<Bullet>();
            Assert.IsNotNull(bullet, "A physical bullet should exist right after the shot");
            Assert.AreSame(manager.PlayerFighter, bullet.Shooter);

            yield return WaitState(manager, DuelState.Victory, 12f);
            var outlaw = manager.EnemyFighter;
            Assert.IsTrue(outlaw.IsDead);
            Assert.AreEqual(0f, outlaw.Health, 0.01f);
            Assert.AreEqual(FighterPose.Death, outlaw.Pose);
            Assert.IsFalse(manager.PlayerFighter.IsDead);
            Assert.AreEqual(1, manager.PlayerHits);
            Assert.IsTrue(bullet == null || bullet.DidHit);
        }

        [UnityTest]
        public IEnumerator OutlawBulletHitsAndKillsSheriff()
        {
            yield return Load(1f, 1f, 0.15f);
            yield return WaitState(manager, DuelState.Defeat, 12f);
            Assert.IsTrue(manager.PlayerFighter.IsDead);
            Assert.AreEqual(FighterPose.Death, manager.PlayerFighter.Pose);
            Assert.IsFalse(manager.EnemyFighter.IsDead);
            Assert.AreEqual(1, manager.EnemyHits);
            Assert.GreaterOrEqual(manager.EnemyFighter.ShotsFired, 1);
        }

        [UnityTest]
        public IEnumerator BothCharactersShootIndependently()
        {
            // Sheriff misses first, then the Outlaw (two revolvers) answers and wins.
            yield return Load(0f, 1f, 0.9f);
            Assert.AreEqual(1, manager.PlayerFighter.RevolverCount, "Sheriff carries one revolver");
            Assert.AreEqual(2, manager.EnemyFighter.RevolverCount, "Outlaw carries two revolvers");
            yield return WaitState(manager, DuelState.Draw, 5f);
            manager.HandlePlayerTap();
            yield return WaitFor(() => manager.PlayerMisses == 1, 8f, "player's miss");
            yield return WaitState(manager, DuelState.Defeat, 15f);
            Assert.GreaterOrEqual(manager.PlayerFighter.ShotsFired, 1);
            Assert.GreaterOrEqual(manager.EnemyFighter.ShotsFired, 1);
            Assert.IsTrue(manager.PlayerFighter.IsDead);
            Assert.IsFalse(manager.EnemyFighter.IsDead, "The missed shot must not hurt the Outlaw");
        }

        [UnityTest]
        public IEnumerator MissLeavesDuelRunningAndAllowsAnotherShot()
        {
            yield return Load(0f, 1f, 60f);
            yield return WaitState(manager, DuelState.Draw, 5f);
            manager.HandlePlayerTap();
            yield return WaitFor(() => manager.PlayerMisses == 1, 8f, "first miss");
            Assert.IsFalse(manager.IsDuelOver);
            Assert.AreEqual(100f, manager.EnemyFighter.Health, 0.01f);
            yield return WaitState(manager, DuelState.Draw, 5f);
            yield return new WaitForSecondsRealtime(0.6f);
            manager.HandlePlayerTap();
            yield return WaitFor(() => manager.PlayerMisses == 2, 8f, "second miss");
            Assert.AreEqual(2, manager.PlayerFighter.ShotsFired);
        }

        [UnityTest]
        public IEnumerator PartialDamageNeedsSeveralHits()
        {
            yield return Load(1f, 0f, 60f, 40f);
            yield return WaitState(manager, DuelState.Draw, 5f);
            manager.HandlePlayerTap();
            yield return WaitFor(() => manager.PlayerHits == 1, 8f, "first hit");
            Assert.AreEqual(60f, manager.EnemyFighter.Health, 0.01f);
            Assert.IsFalse(manager.EnemyFighter.IsDead);
            Assert.IsFalse(manager.IsDuelOver);

            for (int hit = 2; hit <= 3; hit++)
            {
                yield return WaitState(manager, DuelState.Draw, 6f);
                yield return new WaitForSecondsRealtime(0.7f);
                manager.HandlePlayerTap();
                yield return WaitFor(() => manager.PlayerHits == hit, 8f, "hit " + hit);
            }
            yield return WaitState(manager, DuelState.Victory, 8f);
            Assert.IsTrue(manager.EnemyFighter.IsDead);
        }

        [UnityTest]
        public IEnumerator BulletRaycastHitsHurtboxAndRegistersDamage()
        {
            yield return Load(1f, 0f, 60f);
            manager.StopAllCoroutines();
            var sheriff = manager.PlayerFighter; var outlaw = manager.EnemyFighter;
            float before = outlaw.Health;
            var bullet = sheriff.Fire(outlaw, true, 60f, 30f, 1.2f, new System.Random(3));
            yield return WaitFor(() => bullet == null || bullet.IsResolved, 4f, "bullet resolution");
            Assert.AreEqual(before - 30f, outlaw.Health, 0.01f, "Bullet damage goes through the Hurtbox owner");

            float healthAfterHit = outlaw.Health;
            var missed = sheriff.Fire(outlaw, false, 60f, 30f, 1.2f, new System.Random(4));
            yield return WaitFor(() => missed == null || missed.IsResolved, 6f, "miss resolution");
            Assert.AreEqual(healthAfterHit, outlaw.Health, 0.01f, "A bullet that passes beside the target does no damage");
        }

        // ------------------------------------------------------------------ restart and time scale
        [UnityTest]
        public IEnumerator RestartRestoresFightersPosesAndTimeScale()
        {
            yield return Load(1f, 0f, 60f);
            yield return WaitState(manager, DuelState.Draw, 5f);
            manager.HandlePlayerTap();
            yield return WaitState(manager, DuelState.Victory, 12f);
            Assert.IsTrue(manager.EnemyFighter.IsDead);

            manager.StartDuel();
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);
            Assert.AreEqual(0.02f, Time.fixedDeltaTime, 0.0001f);
            Assert.AreEqual(100f, manager.EnemyFighter.Health, 0.01f);
            Assert.AreEqual(100f, manager.PlayerFighter.Health, 0.01f);
            Assert.IsFalse(manager.EnemyFighter.IsDead);
            Assert.IsTrue(manager.EnemyFighter.Pose == FighterPose.FaceOff || manager.EnemyFighter.Pose == FighterPose.NearHolster, "pose was " + manager.EnemyFighter.Pose);
            Assert.AreEqual(0, manager.PlayerHits);
            Assert.IsFalse(manager.EnemyFighter.GunsDrawn);
            yield return WaitState(manager, DuelState.Draw, 6f);   // the restarted duel is fully playable
        }

        [UnityTest]
        public IEnumerator SlowMotionEngagesDuringShotAndAlwaysRestores()
        {
            yield return Load(1f, 0f, 60f);
            yield return WaitState(manager, DuelState.Draw, 5f);
            float lowest = 1f;
            manager.HandlePlayerTap();
            float end = Time.realtimeSinceStartup + 14f;
            while (manager.State != DuelState.Victory && Time.realtimeSinceStartup < end)
            {
                lowest = Mathf.Min(lowest, Time.timeScale);
                yield return null;
            }
            Assert.Less(lowest, 0.5f, "Slow motion should engage around the shot");
            yield return WaitFor(() => Mathf.Approximately(Time.timeScale, 1f) && !SlowMotion.IsActive, 8f, "time scale restored");
            Assert.AreEqual(0.02f, Time.fixedDeltaTime, 0.0001f);
        }

        [UnityTest]
        public IEnumerator RestartDuringSlowMotionRestoresTimeScaleImmediately()
        {
            yield return Load(1f, 0f, 60f, 100f, 0f, 0.05f, 6f);
            SlowMotion.Request(0.1f, 10f, 0.01f, 0.5f);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.Less(Time.timeScale, 0.5f);
            manager.StartDuel();
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);
        }

        [UnityTest]
        public IEnumerator SceneReloadDuringSlowMotionRestoresTimeScale()
        {
            yield return Load(1f, 0f, 60f);
            SlowMotion.Request(0.05f, 10f, 0.01f, 0.5f);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.Less(Time.timeScale, 0.5f);
            SceneManager.LoadScene("DuelScene");
            yield return null;
            yield return null;
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);
            Assert.AreEqual(0.02f, Time.fixedDeltaTime, 0.0001f);
        }

        [UnityTest]
        public IEnumerator UiStaysResponsiveDuringSlowMotion()
        {
            yield return Load(1f, 0f, 60f);
            yield return WaitState(manager, DuelState.Draw, 5f);
            manager.HandlePlayerTap();
            yield return WaitFor(() => Time.timeScale < 0.5f, 3f, "slow motion");
            var hud = Object.FindFirstObjectByType<HealthHud>();
            Assert.IsNotNull(hud);
            yield return WaitState(manager, DuelState.Victory, 12f);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.Less(hud.EnemyFillAmount, 0.2f, "Health bar drains on unscaled time while the world is slow");
            Assert.IsTrue(Object.FindFirstObjectByType<DuelUI>().IsRestartButtonVisible);
        }

        // ------------------------------------------------------------------ camera director
        [UnityTest]
        public IEnumerator CameraDirectorCutsThroughTheWholeGunfight()
        {
            yield return Load(1f, 0f, 60f, 100f, 0f, 0.05f, 3.4f);
            yield return WaitState(manager, DuelState.Draw, 8f);
            Vector3 camAtDraw = director.Camera.transform.position;
            manager.HandlePlayerTap();
            yield return WaitState(manager, DuelState.Victory, 14f);
            yield return new WaitForSecondsRealtime(1.0f);
            var shots = director.ShotLog;
            foreach (var expected in new[] { "BulletImpact", "DeathCam", "VictoryCam" })
                CollectionAssert.Contains(shots.ToList(), expected);
            Assert.Greater((director.Camera.transform.position - camAtDraw).magnitude, 0.5f, "Camera must have moved");
            foreach (var closeUp in new[] { "SheriffEyes", "OutlawEyes", "SheriffHand", "OutlawHand", "DrawHandPlayer", "BulletTracking" })
                CollectionAssert.DoesNotContain(shots.ToList(), closeUp, "No close-up cameras while the player is aiming");
        }

        [UnityTest]
        public IEnumerator IntroSequenceShowsEstablishingShotsAndBlocksInput()
        {
            yield return Load(1f, 0f, 60f, 100f, 2.4f);
            yield return WaitFor(() => director.ShotLog.Count > 0, 2f, "first shot");
            Assert.AreEqual(DuelState.Preparing, manager.State);
            Assert.IsTrue(manager.IsDuelRunning || manager.State == DuelState.Preparing);
            Assert.AreEqual("IntroWide", director.ShotLog[0]);
            Assert.IsTrue(manager.IntroPlaying, "Tapping during the introduction is ignored");
            typeof(DuelManager).GetMethod("HandleUiShoot", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, null);
            Assert.AreEqual(DuelState.Preparing, manager.State, "Input is gated during the introduction");
            yield return WaitState(manager, DuelState.Countdown, 6f);
            var shots = director.ShotLog.ToList();
            CollectionAssert.Contains(shots, "SheriffCloseUp");
            CollectionAssert.Contains(shots, "OutlawCloseUp");
            CollectionAssert.Contains(shots, "SideWide");
        }
    
        [UnityTest]
        public IEnumerator TappingSkipsTheIntroduction()
        {
            yield return Load(1f, 0f, 60f, 100f, 6f);
            yield return WaitFor(() => director.ShotLog.Count > 0, 2f, "first shot");
            Assert.IsTrue(manager.IntroPlaying);
            manager.SkipIntro();
            yield return WaitState(manager, DuelState.Countdown, 1.5f);
            CollectionAssert.DoesNotContain(director.ShotLog.ToList(), "OutlawCloseUp", "The rest of the tour was skipped");
            Assert.IsTrue(director.ShotLog.Last().StartsWith("Gunfight") || director.ShotLog.Last() == "SideWide", "Skipping lands on the playing camera");
        }

        // ------------------------------------------------------------------ aim zones
        [UnityTest]
        public IEnumerator HeadshotKillTriggersDeepSlowMotionAndHeadshotCam()
        {
            yield return Load(1f, 0f, 60f);
            manager.RandomSource = () => 0f;             // always hits
            yield return WaitState(manager, DuelState.Draw, 5f);
            manager.PlayerAimZone = AimZone.Head;
            float lowest = 1f;
            manager.HandlePlayerTap();
            float end = Time.realtimeSinceStartup + 14f;
            while (manager.State != DuelState.Victory && Time.realtimeSinceStartup < end)
            {
                lowest = Mathf.Min(lowest, Time.timeScale);
                yield return null;
            }
            // the kill-cam slow motion starts when the bullet lands, so keep sampling for a moment
            float sampleEnd = Time.realtimeSinceStartup + 2.5f;
            while (Time.realtimeSinceStartup < sampleEnd) { lowest = Mathf.Min(lowest, Time.timeScale); yield return null; }
            Assert.AreEqual(AimZone.Head, manager.LastAimZone);
            Assert.IsTrue(manager.EnemyFighter.IsDead);
            Assert.Less(lowest, 0.1f, "Headshot slow motion is deeper than a body shot");
            CollectionAssert.Contains(director.ShotLog.ToList(), "HeadshotCam");
            yield return WaitFor(() => Mathf.Approximately(Time.timeScale, 1f), 10f, "time scale restored");
        }

        [UnityTest]
        public IEnumerator BodyShotDoesNotUseHeadshotCam()
        {
            yield return Load(1f, 0f, 60f);
            manager.RandomSource = () => 0f;
            yield return WaitState(manager, DuelState.Draw, 5f);
            manager.HandlePlayerTap();
            yield return WaitState(manager, DuelState.Victory, 14f);
            Assert.AreEqual(AimZone.Chest, manager.LastAimZone);
            CollectionAssert.DoesNotContain(director.ShotLog.ToList(), "HeadshotCam");
        }

        [UnityTest]
        public IEnumerator LegShotIsNonFatalAndDuelContinues()
        {
            yield return Load(1f, 0f, 60f);
            manager.RandomSource = () => 0f;
            yield return WaitState(manager, DuelState.Draw, 5f);
            manager.PlayerAimZone = AimZone.Legs;
            manager.HandlePlayerTap();
            yield return WaitFor(() => manager.PlayerHits == 1, 8f, "leg hit");
            Assert.AreEqual(40f, manager.EnemyFighter.Health, 0.01f, "Leg shot does 60% damage");
            Assert.IsFalse(manager.EnemyFighter.IsDead);
            Assert.IsFalse(manager.IsDuelOver);
        }

        [UnityTest]
        public IEnumerator AimButtonsSelectZoneAndShootButtonFires()
        {
            yield return Load(1f, 0f, 60f);
            manager.RandomSource = () => 0f;
            var ui = Object.FindFirstObjectByType<DuelUI>();
            var buttons = (UnityEngine.UI.Button[])typeof(DuelUI).GetField("aimButtons", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
            Assert.AreEqual(3, buttons.Length, "HEAD / BODY / LEGS buttons exist");
            yield return WaitState(manager, DuelState.Draw, 5f);
            Assert.IsTrue(ui.IsShootButtonVisible);
            buttons[0].onClick.Invoke();
            Assert.AreEqual(AimZone.Head, manager.PlayerAimZone);
            buttons[2].onClick.Invoke();
            Assert.AreEqual(AimZone.Legs, manager.PlayerAimZone);
            var shoot = (UnityEngine.UI.Button)typeof(DuelUI).GetField("shootButton", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
            shoot.onClick.Invoke();
            Assert.AreEqual(AimZone.Legs, manager.LastAimZone);
            yield return WaitFor(() => manager.PlayerHits == 1, 8f, "hit from the SHOOT button");
        }

        [UnityTest]
        public IEnumerator DuckingMakesTheOutlawsBulletPassOverhead()
        {
            yield return Load(0f, 1f, 0.3f);                       // the Sheriff never fires; the Outlaw aims straight at the chest
            manager.ShotFired += (shooter, victim, bullet) => { if (shooter == manager.EnemyFighter) manager.HandleDuck(); };
            yield return WaitFor(() => manager.EnemyMisses == 1 || manager.State == DuelState.Defeat, 12f, "Outlaw bullet resolution");
            Assert.AreEqual(1, manager.EnemyMisses, "The bullet should miss a ducking Sheriff");
            Assert.IsFalse(manager.PlayerFighter.IsDead);
            Assert.AreEqual(100f, manager.PlayerFighter.Health, 0.01f);
        }

        [UnityTest]
        public IEnumerator DuckLowersTheSheriffThenStandsBackUp()
        {
            yield return Load(0f, 0f, 60f);
            yield return WaitState(manager, DuelState.Draw, 6f);
            var sheriff = manager.PlayerFighter;
            float standing = sheriff.HeadPoint.position.y;
            manager.HandleDuck();
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(sheriff.IsCrouched);
            Assert.Less(sheriff.HeadPoint.position.y, standing - 0.3f, "Head drops when crouching");
            yield return new WaitForSecondsRealtime(1.4f);
            Assert.IsFalse(sheriff.IsCrouched);
            Assert.AreEqual(standing, sheriff.HeadPoint.position.y, 0.1f, "Stands back up");
        }

        [UnityTest]
        public IEnumerator DuckButtonOnlyShowsDuringTheGunfight()
        {
            yield return Load(1f, 0f, 60f, 100f, 0f, 0.05f, 1.2f);
            var ui = Object.FindFirstObjectByType<DuelUI>();
            yield return WaitState(manager, DuelState.Countdown, 5f);
            Assert.IsFalse(ui.IsDuckButtonVisible);
            yield return WaitState(manager, DuelState.Draw, 6f);
            Assert.IsTrue(ui.IsDuckButtonVisible);
        }

        [UnityTest]
        public IEnumerator CountdownShowsThreeTwoOneBeforeDraw()
        {
            yield return Load(1f, 0f, 60f, 100f, 0f, 0.05f, 3f);
            var ui = Object.FindFirstObjectByType<DuelUI>();
            var label = (TMPro.TMP_Text)typeof(DuelUI).GetField("feedbackLabel", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
            Assert.IsNotNull(label, "feedback label is wired");
            var seen = new System.Collections.Generic.List<string>();
            float end = Time.realtimeSinceStartup + 6f;
            while (manager.State != DuelState.Draw && Time.realtimeSinceStartup < end)
            {
                if (label.gameObject.activeSelf && (seen.Count == 0 || seen[seen.Count - 1] != label.text)) seen.Add(label.text);
                yield return null;
            }
            Assert.AreEqual(DuelState.Draw, manager.State);
            CollectionAssert.AreEqual(new[] { "3", "2", "1" }, seen);
        }

        [UnityTest]
        public IEnumerator CamButtonSwitchesBetweenAutoShoulderAndSideView()
        {
            yield return Load(0f, 0f, 60f);
            var ui = Object.FindFirstObjectByType<DuelUI>();
            yield return WaitState(manager, DuelState.Draw, 6f);
            Assert.IsTrue(ui.IsCamButtonVisible);
            yield return WaitFor(() => director.CurrentShot == "GunfightSide", 4f, "auto gunfight cut");
            var cam = (UnityEngine.UI.Button)typeof(DuelUI).GetField("camButton", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
            cam.onClick.Invoke();
            Assert.AreEqual(DuelCinematics.GunfightView.OverShoulder, director.View);
            Assert.AreEqual("GunfightOverShoulder", director.CurrentShot);
            Vector3 shoulderPos = director.Camera.transform.position;
            cam.onClick.Invoke();
            Assert.AreEqual(DuelCinematics.GunfightView.Side, director.View);
            Assert.AreEqual("GunfightSide", director.CurrentShot);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.Greater((director.Camera.transform.position - shoulderPos).magnitude, 1f, "Camera really moved to the side view");
            cam.onClick.Invoke();
            Assert.AreEqual(DuelCinematics.GunfightView.Auto, director.View);
        }

        [UnityTest]
        public IEnumerator TouchingTheOutlawMovesTheAimAndShowsTheMarker()
        {
            yield return Load(1f, 0f, 60f);
            manager.RandomSource = () => 0f;
            var ui = Object.FindFirstObjectByType<DuelUI>();
            yield return WaitState(manager, DuelState.Draw, 6f);
            yield return new WaitForSecondsRealtime(1.6f);          // let the gunfight camera settle
            var cam = Camera.main;
            Vector3 head = cam.WorldToScreenPoint(manager.EnemyFighter.ZonePoint(AimZone.Head));
            manager.AimAtScreenPoint(new Vector2(head.x, head.y));
            Assert.AreEqual(AimZone.Head, manager.PlayerAimZone);
            Vector3 legs = cam.WorldToScreenPoint(manager.EnemyFighter.ZonePoint(AimZone.Legs));
            manager.AimAtScreenPoint(new Vector2(legs.x, legs.y));
            Assert.AreEqual(AimZone.Legs, manager.PlayerAimZone);
            yield return null;
            var marker = (RectTransform)typeof(DuelUI).GetField("aimMarker", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
            Assert.IsTrue(marker.gameObject.activeSelf, "Crosshair marker is visible on the Outlaw");
            Vector3 now = cam.WorldToScreenPoint(manager.EnemyFighter.ZonePoint(AimZone.Legs));
            Assert.Less(Vector2.Distance(marker.position, new Vector2(now.x, now.y)), 40f, "Marker sits on the aimed zone");
            Assert.AreEqual(0, manager.PlayerShotsFired, "Aiming alone never fires");
        }
    }
}
