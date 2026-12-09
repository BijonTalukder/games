using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastDraw.Tests
{
    public class DuelFlowTests
    {
        private const string SceneName = "DuelScene";

        private IEnumerator LoadDuel()
        {
            SceneManager.LoadScene(SceneName);
            yield return null;
            yield return null;
        }

        private static void ConfigureDuel(
            DuelManager manager,
            EnemyAI enemy,
            float enemyReactionMin,
            float enemyReactionMax,
            float countdownMin = 0f,
            float countdownMax = 0f,
            float resultDelay = 0f)
        {
            SetPrivateField(manager, "prepareDuration", 0f);
            SetPrivateField(manager, "countdownDelayRange", new Vector2(countdownMin, countdownMax));
            SetPrivateField(manager, "resultDelay", resultDelay);
            // The shipped scene uses imperfect marksmanship for drama; these timing tests need deterministic outcomes.
            SetPrivateField(manager, "playerAccuracy", 1f);
            SetPrivateField(manager, "enemyAccuracy", 1f);
            SetPrivateField(enemy, "reactionTimeRange", new Vector2(enemyReactionMin, enemyReactionMax));
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Missing field " + fieldName + " on " + target.GetType().Name);
            field.SetValue(target, value);
        }

        [UnityTest]
        public IEnumerator EarlyTapCausesFalseStartAndPlayerDefeat()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            var ui = Object.FindFirstObjectByType<DuelUI>();
            Assert.IsNotNull(manager);
            Assert.IsNotNull(ui);
            Assert.IsTrue(manager.State == DuelState.Preparing || manager.State == DuelState.Countdown);

            manager.HandlePlayerTap();

            Assert.AreEqual(DuelState.FalseStart, manager.State);
            Assert.IsTrue(manager.IsPlayerDefeated);
            Assert.IsTrue(manager.IsDuelOver);
            Assert.AreEqual(0, manager.PlayerShotsFired);
            Assert.AreEqual(0, manager.EnemyShotsFired);
            Assert.IsFalse(ui.IsShootButtonVisible);
            Assert.IsTrue(ui.IsRestartButtonVisible);
            StringAssert.Contains("FALSE START", ui.ResultText);

            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(DuelState.FalseStart, manager.State);
            Assert.AreEqual(0, manager.EnemyShotsFired);
        }

        [UnityTest]
        public IEnumerator DrawSignalAppearsAfterRandomizedCountdown()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            var enemy = Object.FindFirstObjectByType<EnemyAI>();
            var ui = Object.FindFirstObjectByType<DuelUI>();
            Assert.IsNotNull(manager);
            Assert.IsNotNull(enemy);
            Assert.IsNotNull(ui);

            ConfigureDuel(manager, enemy, 10f, 10f, 0.05f, 0.25f);
            const int seed = 12345;
            Random.InitState(seed);
            float expectedDelay = Random.Range(0.05f, 0.25f);
            Random.InitState(seed);

            manager.StartDuel();
            yield return WaitForState(manager, DuelState.Draw, 2f);

            Assert.AreEqual(DuelState.Draw, manager.State);
            Assert.That(manager.LastCountdownDelay, Is.EqualTo(expectedDelay).Within(0.0001f));
            Assert.That(manager.LastCountdownDelay, Is.InRange(0.05f, 0.25f));
            Assert.IsTrue(ui.IsDrawSignalVisible);
            Assert.AreEqual("FIRE!", ui.StatusText);

            manager.HandlePlayerTap();
            yield return WaitForState(manager, DuelState.Victory, 2f);
            Assert.AreEqual(DuelState.Victory, manager.State);
        }

        [UnityTest]
        public IEnumerator EnemyReactionUsesConfiguredRandomRange()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            var enemy = Object.FindFirstObjectByType<EnemyAI>();
            Assert.IsNotNull(manager);
            Assert.IsNotNull(enemy);

            ConfigureDuel(manager, enemy, 0.2f, 0.4f, 0.05f, 0.1f);
            const int seed = 98765;
            Random.InitState(seed);
            float expectedCountdown = Random.Range(0.05f, 0.1f);
            float expectedReaction = Random.Range(0.2f, 0.4f);
            Random.InitState(seed);

            manager.StartDuel();
            yield return WaitForState(manager, DuelState.Draw, 2f);

            Assert.AreEqual(DuelState.Draw, manager.State);
            Assert.That(manager.LastCountdownDelay, Is.EqualTo(expectedCountdown).Within(0.0001f));
            Assert.That(manager.LastEnemyReactionTime, Is.EqualTo(expectedReaction).Within(0.0001f));
            Assert.That(manager.LastEnemyReactionTime, Is.InRange(0.2f, 0.4f));
            Assert.AreEqual(expectedReaction, enemy.LastReactionTime, 0.0001f);

            manager.HandlePlayerTap();
            yield return WaitForState(manager, DuelState.Victory, 2f);
            Assert.AreEqual(DuelState.Victory, manager.State);
        }

        [UnityTest]
        public IEnumerator PlayerWinsWhenFasterThanEnemyReaction()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            var enemy = Object.FindFirstObjectByType<EnemyAI>();
            Assert.IsNotNull(manager);
            Assert.IsNotNull(enemy);

            ConfigureDuel(manager, enemy, 0.2f, 0.2f);
            manager.StartDuel();
            yield return WaitForState(manager, DuelState.Draw, 2f);

            manager.HandlePlayerTap();

            Assert.AreEqual(1, manager.PlayerShotsFired);
            Assert.AreEqual(0, manager.EnemyShotsFired);
            Assert.That(manager.LastPlayerReactionTime, Is.LessThan(manager.LastEnemyReactionTime));

            yield return WaitForState(manager, DuelState.Victory, 2f);
            Assert.AreEqual(DuelState.Victory, manager.State);
        }

        [UnityTest]
        public IEnumerator EnemyWinsWhenPlayerDoesNotShoot()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            var enemy = Object.FindFirstObjectByType<EnemyAI>();
            Assert.IsNotNull(manager);
            Assert.IsNotNull(enemy);

            ConfigureDuel(manager, enemy, 0.05f, 0.05f);
            manager.StartDuel();
            yield return WaitForState(manager, DuelState.Draw, 2f);

            yield return WaitForState(manager, DuelState.Defeat, 2f);

            Assert.AreEqual(DuelState.Defeat, manager.State);
            Assert.IsTrue(manager.IsPlayerDefeated);
            Assert.AreEqual(0, manager.PlayerShotsFired);
            Assert.AreEqual(1, manager.EnemyShotsFired);
        }

        [UnityTest]
        public IEnumerator LatePlayerTapLosesWhenEnemyDeadlinePassed()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            var enemy = Object.FindFirstObjectByType<EnemyAI>();
            Assert.IsNotNull(manager);
            Assert.IsNotNull(enemy);

            ConfigureDuel(manager, enemy, 10f, 10f);
            manager.StartDuel();
            yield return WaitForState(manager, DuelState.Draw, 2f);

            SetPrivateField(manager, "enemyShotTime", Time.time - 0.01f);
            manager.HandlePlayerTap();

            Assert.AreEqual(0, manager.PlayerShotsFired);
            Assert.AreEqual(1, manager.EnemyShotsFired);

            yield return WaitForState(manager, DuelState.Defeat, 2f);
            Assert.AreEqual(DuelState.Defeat, manager.State);
        }

        [UnityTest]
        public IEnumerator NearSimultaneousPlayerTapWinsWhenEarlier()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            var enemy = Object.FindFirstObjectByType<EnemyAI>();
            Assert.IsNotNull(manager);
            Assert.IsNotNull(enemy);

            ConfigureDuel(manager, enemy, 0.02f, 0.02f);
            manager.StartDuel();
            yield return WaitForState(manager, DuelState.Draw, 2f);

            manager.HandlePlayerTap();

            Assert.AreEqual(1, manager.PlayerShotsFired);
            Assert.AreEqual(0, manager.EnemyShotsFired);

            yield return WaitForState(manager, DuelState.Victory, 2f);
            Assert.AreEqual(DuelState.Victory, manager.State);
        }

        [Test]
        public void ShotRaceTieBreakIsDeterministic()
        {
            Assert.IsTrue(DuelManager.IsPlayerFirst(1f, 1f));
            Assert.IsTrue(DuelManager.IsPlayerFirst(0.99f, 1f));
            Assert.IsFalse(DuelManager.IsPlayerFirst(1.01f, 1f));
        }

        [UnityTest]
        public IEnumerator MultipleTapsOnlyFireOneShot()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            var enemy = Object.FindFirstObjectByType<EnemyAI>();
            Assert.IsNotNull(manager);
            Assert.IsNotNull(enemy);

            ConfigureDuel(manager, enemy, 10f, 10f, 0f, 0f, 0.1f);
            manager.StartDuel();
            yield return WaitForState(manager, DuelState.Draw, 2f);

            for (int i = 0; i < 5; i++)
            {
                manager.HandlePlayerTap();
            }

            Assert.AreEqual(1, manager.PlayerShotsFired);
            Assert.AreEqual(0, manager.EnemyShotsFired);
            Assert.AreEqual(DuelState.Shooting, manager.State);

            yield return WaitForState(manager, DuelState.Victory, 2f);
            Assert.AreEqual(DuelState.Victory, manager.State);

            manager.HandlePlayerTap();
            Assert.AreEqual(1, manager.PlayerShotsFired);
        }

        [UnityTest]
        public IEnumerator RestartResetsAllGameplayState()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            var enemy = Object.FindFirstObjectByType<EnemyAI>();
            var player = Object.FindFirstObjectByType<PlayerController>();
            var ui = Object.FindFirstObjectByType<DuelUI>();
            Assert.IsNotNull(manager);
            Assert.IsNotNull(enemy);
            Assert.IsNotNull(player);
            Assert.IsNotNull(ui);

            Quaternion playerBase = player.transform.localRotation;
            Quaternion enemyBase = enemy.transform.localRotation;

            ConfigureDuel(manager, enemy, 10f, 10f, 0.01f, 0.02f);
            SetPrivateField(manager, "prepareDuration", 0.05f);
            manager.StartDuel();
            yield return WaitForState(manager, DuelState.Draw, 2f);

            manager.HandlePlayerTap();
            yield return WaitForState(manager, DuelState.Victory, 2f);

            Assert.AreEqual(DuelState.Victory, manager.State);
            Assert.AreEqual(1, manager.PlayerShotsFired);
            Assert.That(manager.LastCountdownDelay, Is.GreaterThan(0f));
            Assert.That(manager.LastPlayerReactionTime, Is.GreaterThanOrEqualTo(0f));
            Assert.That(manager.LastEnemyReactionTime, Is.GreaterThan(0f));
            Assert.IsTrue(ui.IsRestartButtonVisible);
            Assert.IsFalse(ui.IsShootButtonVisible);
            Assert.IsFalse(ui.IsDrawSignalVisible);
            StringAssert.Contains("VICTORY", ui.ResultText);

            manager.StartDuel();

            Assert.AreEqual(DuelState.Preparing, manager.State);
            Assert.AreEqual(0, manager.PlayerShotsFired);
            Assert.AreEqual(0, manager.EnemyShotsFired);
            Assert.AreEqual(0f, manager.LastCountdownDelay);
            Assert.AreEqual(-1f, manager.LastPlayerReactionTime);
            Assert.AreEqual(-1f, manager.LastEnemyReactionTime);
            Assert.AreEqual(-1f, enemy.LastReactionTime);
            Assert.IsFalse(enemy.IsReacting);
            Assert.AreEqual(playerBase, player.transform.localRotation);
            Assert.AreEqual(enemyBase, enemy.transform.localRotation);
            Assert.IsTrue(ui.IsShootButtonVisible);
            Assert.IsFalse(ui.IsRestartButtonVisible);
            Assert.IsFalse(ui.IsDrawSignalVisible);
            Assert.AreEqual(string.Empty, ui.ResultText);
            Assert.AreEqual("PREPARING...", ui.StatusText);
            Assert.AreEqual("Steady your hand.", ui.CountdownText);

            yield return WaitForState(manager, DuelState.Draw, 2f);
            Assert.AreEqual(DuelState.Draw, manager.State);
            Assert.IsTrue(ui.IsDrawSignalVisible);
        }

        [UnityTest]
        public IEnumerator RestartAfterFalseStartClearsResult()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            var ui = Object.FindFirstObjectByType<DuelUI>();
            Assert.IsNotNull(manager);
            Assert.IsNotNull(ui);

            manager.HandlePlayerTap();
            Assert.AreEqual(DuelState.FalseStart, manager.State);
            Assert.IsTrue(ui.IsRestartButtonVisible);

            manager.StartDuel();

            Assert.AreEqual(DuelState.Preparing, manager.State);
            Assert.IsFalse(ui.IsRestartButtonVisible);
            Assert.IsTrue(ui.IsShootButtonVisible);
            Assert.AreEqual(string.Empty, ui.ResultText);
        }

        private static IEnumerator WaitForState(DuelManager manager, DuelState target, float timeout)
        {
            float remaining = timeout;
            while (manager.State != target && remaining > 0f)
            {
                remaining -= Time.deltaTime;
                yield return null;
            }
        }
    }
}
