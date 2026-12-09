using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastDraw.Tests
{
    /// <summary>Plays the real scene and writes gameplay frames when CAPTURE_DIR is set (needs a graphics device).</summary>
    public class CaptureTests
    {
        static void Set(object target, string field, object value)
        {
            var f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(f, field);
            f.SetValue(target, value);
        }

        IEnumerator Snap(string dir, string label)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, label + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null; Object.Destroy(rt); Object.Destroy(tex);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CaptureFullDuel()
        {
            string dir = System.Environment.GetEnvironmentVariable("CAPTURE_DIR");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("CAPTURE_DIR not set"); yield break; }
            Directory.CreateDirectory(dir);
            bool enemyWins = System.Environment.GetEnvironmentVariable("CAPTURE_OUTCOME") == "lose";

            SceneManager.LoadScene("DuelScene");
            yield return null; yield return null;
            var manager = Object.FindFirstObjectByType<DuelManager>();
            var cin = Object.FindFirstObjectByType<DuelCinematics>();
            var enemy = Object.FindFirstObjectByType<EnemyAI>();
            Set(manager, "playerAccuracy", enemyWins ? 0f : 1f);
            Set(manager, "enemyAccuracy", enemyWins ? 1f : 0f);
            Set(enemy, "reactionTimeRange", new Vector2(enemyWins ? 0.4f : 6f, enemyWins ? 0.4f : 6f));
            Set(manager, "prepareDuration", 6f);
            Set(manager, "countdownDelayRange", new Vector2(3.5f, 3.5f));
            Set(manager, "resultDelay", 4.5f);
            // Render the HUD into the camera frames so the UI can be inspected too.
            var canvas = Object.FindFirstObjectByType<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = Camera.main; canvas.planeDistance = 0.15f;
            if (System.Environment.GetEnvironmentVariable("CAPTURE_AIM") == "head")
            {
                manager.RandomSource = () => 0f;
                manager.PlayerAimZone = AimZone.Head;
            }
            manager.StartDuel();

            float t0 = Time.realtimeSinceStartup;
            int i = 0;
            bool tapped = false;
            float tapAt = -1f;
            while (Time.realtimeSinceStartup - t0 < 30f)
            {
                if (!tapped && enemyWins && System.Environment.GetEnvironmentVariable("CAPTURE_DUCK") == "1" && manager.State == DuelState.Draw)
                {
                    manager.HandleDuck(); tapped = true;
                }
                if (!tapped && manager.State == DuelState.Draw && !enemyWins)
                {
                    if (tapAt < 0f) tapAt = Time.realtimeSinceStartup + 0.9f;
                    if (Time.realtimeSinceStartup >= tapAt) { manager.HandlePlayerTap(); tapped = true; }
                }
                string shot = cin != null ? cin.CurrentShot : "none";
                yield return Snap(dir, (i++).ToString("000") + "_" + manager.State + "_" + shot + "_ts" + Time.timeScale.ToString("0.00"));
                yield return new WaitForSecondsRealtime(0.22f);
                if (manager.State == DuelState.Victory || manager.State == DuelState.Defeat)
                {
                    yield return new WaitForSecondsRealtime(3.2f);
                    yield return Snap(dir, (i++).ToString("000") + "_END_" + manager.State);
                    break;
                }
            }
            Assert.IsTrue(manager.IsDuelOver);
        }
    }
}
