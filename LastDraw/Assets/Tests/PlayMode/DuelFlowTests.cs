using System.Collections;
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

        [UnityTest]
        public IEnumerator EarlyTapCausesFalseStart()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            Assert.IsNotNull(manager, "DuelManager was not found in DuelScene.");
            Assert.IsTrue(manager.State == DuelState.Preparing || manager.State == DuelState.Countdown);

            manager.HandlePlayerTap();

            Assert.AreEqual(DuelState.FalseStart, manager.State);
        }

        [UnityTest]
        public IEnumerator PlayerTapOnDrawWinsDuel()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            Assert.IsNotNull(manager);

            manager.StartDuel();
            yield return WaitForState(manager, DuelState.Draw, 8f);
            Assert.AreEqual(DuelState.Draw, manager.State);

            manager.HandlePlayerTap();
            Assert.AreEqual(DuelState.Shooting, manager.State);

            yield return new WaitForSeconds(manager.ResultDelay + 0.6f);
            Assert.AreEqual(DuelState.Victory, manager.State);
        }

        [UnityTest]
        public IEnumerator EnemyWinsWhenPlayerDoesNotShoot()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            Assert.IsNotNull(manager);

            manager.StartDuel();
            yield return WaitForState(manager, DuelState.Draw, 8f);
            Assert.AreEqual(DuelState.Draw, manager.State);

            yield return WaitForState(manager, DuelState.Defeat, 4f);
            Assert.AreEqual(DuelState.Defeat, manager.State);
        }

        [UnityTest]
        public IEnumerator RestartResetsDuelState()
        {
            yield return LoadDuel();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            Assert.IsNotNull(manager);

            yield return WaitForState(manager, DuelState.Draw, 8f);
            manager.HandlePlayerTap();
            yield return new WaitForSeconds(manager.ResultDelay + 0.6f);
            Assert.AreEqual(DuelState.Victory, manager.State);

            manager.StartDuel();
            Assert.AreEqual(DuelState.Preparing, manager.State);

            yield return WaitForState(manager, DuelState.Draw, 8f);
            Assert.AreEqual(DuelState.Draw, manager.State);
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
