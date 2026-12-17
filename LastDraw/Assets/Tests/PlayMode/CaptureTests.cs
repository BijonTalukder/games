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
            var mv = Object.FindFirstObjectByType<PlayerMover>(); var lc = Object.FindFirstObjectByType<ProceduralLocomotion>();
            if (mv != null && lc != null) Debug.Log("[CAPDBG] " + label + " gait=" + mv.CurrentGait + " grounded=" + mv.IsGrounded + " crouched=" + mv.IsCrouched + " speed=" + mv.PlanarSpeed.ToString("F2") + " air=" + lc.AirBlend.ToString("F2") + " move=" + lc.MoveBlend.ToString("F2") + " crouchB=" + lc.CrouchBlend.ToString("F2") + " pos=" + mv.transform.position);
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
        public IEnumerator CaptureExploration()
        {
            string dir = System.Environment.GetEnvironmentVariable("CAPTURE_DIR");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("CAPTURE_DIR not set"); yield break; }
            dir = Path.Combine(dir, "exploration"); Directory.CreateDirectory(dir);
            SceneManager.LoadScene("ExplorationScene");
            yield return null; yield return null;
            InputGate.Clear();
            var controls = Object.FindFirstObjectByType<ExplorationControls>();
            var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            var mover = Object.FindFirstObjectByType<PlayerMover>();
            IEnumerator Wait(float sec) { float e = Time.realtimeSinceStartup + sec; while (Time.realtimeSinceStartup < e) yield return null; }
            controls.OverrideMove = Vector2.zero;
            yield return Wait(1.0f);
            yield return Snap(dir, "01_idle_behind");
            tpc.SetHeading(180f, 12f); yield return Wait(0.7f); yield return Snap(dir, "02_idle_front");
            tpc.SetHeading(90f, 10f); yield return Wait(0.7f); yield return Snap(dir, "03_idle_side_east");
            tpc.SetHeading(-90f, 10f); yield return Wait(0.7f); yield return Snap(dir, "04_idle_side_west");
            tpc.SetHeading(0f, 40f); yield return Wait(0.7f); yield return Snap(dir, "05_high_angle");
            tpc.SetHeading(0f, 14f); yield return Wait(0.6f);
            controls.OverrideMove = new Vector2(0f, 0.4f);
            yield return Wait(1.2f); yield return Snap(dir, "06_walk_a"); yield return Wait(0.23f); yield return Snap(dir, "06_walk_b");
            controls.OverrideMove = new Vector2(0f, 1f); controls.SetSprint(true);
            yield return Wait(1.5f); yield return Snap(dir, "07_sprint_a"); yield return Wait(0.17f); yield return Snap(dir, "07_sprint_b");
            controls.SetSprint(false); controls.OverrideMove = Vector2.zero;
            yield return Wait(0.6f);
            tpc.SetHeading(90f, 8f); yield return Wait(0.6f);
            controls.QueueJump(); yield return Wait(0.3f); yield return Snap(dir, "08_jump_side");
            yield return Wait(1.2f);
            controls.SetDuck(true); yield return Wait(0.7f); yield return Snap(dir, "09_duck_side");
            tpc.SetHeading(0f, 14f); yield return Wait(0.5f); yield return Snap(dir, "10_duck_behind");
            controls.SetDuck(false); yield return Wait(0.7f);
            mover.Teleport(new Vector3(-8f, 0.02f, 2f)); tpc.SetHeading(40f, 16f); yield return Wait(0.8f); yield return Snap(dir, "11_street_middle");
            mover.Teleport(new Vector3(-13.5f, 0.02f, -1f)); tpc.SetHeading(-90f, 14f); yield return Wait(0.9f); yield return Snap(dir, "12_camera_against_building");
            mover.Teleport(new Vector3(0f, 0.02f, 20f)); tpc.SetHeading(0f, 12f); yield return Wait(0.8f); yield return Snap(dir, "13_toward_church");
        }

        /// <summary>Records idle, walk, run, sprint, duck, duck-walk and jump from a side and a front camera as numbered frames (30 fps) for a video.</summary>
        [UnityTest]
        public IEnumerator CaptureLocomotionVideo()
        {
            string dir = System.Environment.GetEnvironmentVariable("CAPTURE_DIR");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("CAPTURE_DIR not set"); yield break; }
            dir = Path.Combine(dir, "video"); Directory.CreateDirectory(dir);
            SceneManager.LoadScene("ExplorationScene");
            yield return null; yield return null;
            InputGate.Clear();
            var controls = Object.FindFirstObjectByType<ExplorationControls>();
            var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            var mover = Object.FindFirstObjectByType<PlayerMover>();
            var face = mover.GetComponent<FaceController>();
            var cam = new GameObject("VidCam").AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 38f;
            var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32); var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            int n = 0; Time.captureFramerate = 30;
            tpc.SetHeading(0f, 14f); controls.OverrideMove = Vector2.zero;
            IEnumerator Shoot(int frames, Vector3 local, float lookUp)
            {
                for (int i = 0; i < frames; i++)
                {
                    yield return null;
                    var j = mover.transform; cam.transform.position = j.position + j.right * local.x + Vector3.up * local.y + j.forward * local.z;
                    cam.transform.LookAt(j.position + Vector3.up * lookUp);
                    cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(dir, "f_" + (n++).ToString("D4") + ".png"), tex.EncodeToPNG());
                }
            }
            var side = new Vector3(4.2f, 1.2f, 1.2f); var front = new Vector3(1.4f, 1.3f, 4.6f); var close = new Vector3(0.25f, 1.62f, 1.1f);
            yield return Shoot(30, side, 0.95f);                                                     // idle
            controls.OverrideMove = new Vector2(0f, 0.4f); yield return Shoot(90, side, 0.95f);      // walk
            controls.OverrideMove = new Vector2(0f, 1f); yield return Shoot(75, side, 0.95f);        // run
            controls.SetSprint(true); yield return Shoot(60, side, 0.95f);                           // sprint
            controls.SetSprint(false); controls.OverrideMove = Vector2.zero; yield return Shoot(25, side, 0.95f);
            controls.SetDuck(true); yield return Shoot(40, side, 0.8f);                              // duck
            controls.OverrideMove = new Vector2(0f, 0.6f); yield return Shoot(60, side, 0.8f);       // duck-walk
            controls.OverrideMove = Vector2.zero; controls.SetDuck(false); yield return Shoot(25, side, 0.95f);
            controls.QueueJump(); yield return Shoot(40, side, 0.95f);                               // jump
            mover.Teleport(new Vector3(-8f, 0.02f, -18f)); yield return Shoot(10, front, 0.95f);
            controls.OverrideMove = new Vector2(0f, 0.4f); yield return Shoot(75, front, 0.95f);     // walk, front view
            controls.OverrideMove = new Vector2(0f, 1f); yield return Shoot(60, front, 0.95f);       // run, front view
            controls.OverrideMove = Vector2.zero; yield return Shoot(20, front, 0.95f);
            var jg = mover.GetComponent<JackGun>(); var three = new Vector3(2.2f, 1.5f, 2.6f);
            if (jg != null) { jg.TryFire(); yield return Shoot(25, three, 1.2f); jg.TryFire(); yield return Shoot(50, three, 1.2f); }   // shoot twice, arm comes down
            var body = mover.GetComponent<LocomotionAnimator>();
            if (body != null) { body.Dead = true; yield return Shoot(100, three, 0.6f); body.Dead = false; yield return Shoot(25, three, 0.95f); }   // dying clip, then up again
            controls.OverrideMove = Vector2.zero; yield return Shoot(20, close, 1.62f);              // face close-up: expressions
            foreach (var m in new[] { FaceController.Mood.Happy, FaceController.Mood.Laugh, FaceController.Mood.Angry, FaceController.Mood.Surprised, FaceController.Mood.Sad, FaceController.Mood.Wink, FaceController.Mood.Neutral })
            { if (face != null) face.Current = m; yield return Shoot(28, close, 1.62f); }
            Time.captureFramerate = 0; Object.Destroy(rt); Object.Destroy(tex);
        }

        [UnityTest]
        public IEnumerator CaptureMission()
        {
            string dir = System.Environment.GetEnvironmentVariable("CAPTURE_DIR");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("CAPTURE_DIR not set"); yield break; }
            dir = Path.Combine(dir, "mission"); Directory.CreateDirectory(dir);
            MissionState.Reset();
            SceneManager.LoadScene("ExplorationScene");
            yield return null; yield return null;
            InputGate.Clear();
            var md = Object.FindFirstObjectByType<MissionDirector>();
            var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            IEnumerator Wait(float sec) { float e = Time.realtimeSinceStartup + sec; while (Time.realtimeSinceStartup < e) yield return null; }
            yield return Wait(0.6f);
            md.TeleportPlayer(new Vector3(9f, 0.02f, -1f), 0f); tpc.SetHeading(0f, 10f); yield return Wait(0.9f); yield return Snap(dir, "01_outlaw_ahead");
            foreach (var n in Object.FindObjectsByType<MissionNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (n.npcName == "Silas Reed") n.gameObject.SetActive(true);
            md.TeleportPlayer(new Vector3(1f, 0.02f, 11f), 0f); tpc.SetHeading(0f, 8f); yield return Wait(0.9f); yield return Snap(dir, "02_silas");
            md.TeleportPlayer(new Vector3(300f, 0.02f, 297.9f), 0f); tpc.SetHeading(0f, 18f); yield return Wait(1.0f); yield return Snap(dir, "03_interior_entry");
            md.TeleportPlayer(new Vector3(298.3f, 0.02f, 300.9f), 0f); tpc.SetHeading(-40f, 20f); yield return Wait(1.0f); yield return Snap(dir, "04_interior_table");
            md.TeleportPlayer(new Vector3(302f, 0.02f, 298.9f), 0f); tpc.SetHeading(40f, 24f); yield return Wait(1.0f); yield return Snap(dir, "05_interior_floorboard");
            md.TeleportPlayer(new Vector3(9f, 0.02f, -1f), 0f); tpc.SetHeading(0f, 10f);
            var gun = Object.FindFirstObjectByType<JackGun>(); Set(gun, "cooldown", 0f);
            foreach (var o in md.Outlaws) o.AccuracyOverride = 0f;
            yield return Wait(0.5f); gun.TryFire(); yield return Wait(3.5f); yield return Snap(dir, "06_outlaws_in_cover");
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

        /// <summary>Stills of the valley: stands Jack at each landmark and looks around, plus two high views.</summary>
        [UnityTest]
        public IEnumerator CaptureWorldTour()
        {
            string dir = System.Environment.GetEnvironmentVariable("CAPTURE_DIR");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("CAPTURE_DIR not set"); yield break; }
            dir = Path.Combine(dir, "world"); Directory.CreateDirectory(dir);
            MissionState.Reset();
            SceneManager.LoadScene("ExplorationScene");
            yield return null; yield return null;
            InputGate.Clear();
            var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            var md = Object.FindFirstObjectByType<MissionDirector>();
            IEnumerator Wait(float sec) { float e = Time.realtimeSinceStartup + sec; while (Time.realtimeSinceStartup < e) yield return null; }
            (string, Vector3, float)[] shots =
            {
                ("01_town_start", new Vector3(-8f, 0.02f, -18f), 20f), ("02_town_north_end", new Vector3(6f, 0.02f, 24f), 10f), ("03_road_out", new Vector3(10f, 0.02f, 44f), 0f),
                ("04_crossroads", WorldLayout.Crossroads + new Vector3(-2f, 0, -5f), 30f), ("05_farm", WorldLayout.Farm + new Vector3(0, 0, -12f), 10f), ("06_windmill", WorldLayout.Windmill + new Vector3(8f, 0, -10f), -40f),
                ("07_bridge", WorldLayout.Bridge + new Vector3(-16f, 0, -3f), 80f), ("08_wagon", WorldLayout.Wagon + new Vector3(-7f, 0, -3f), 70f), ("09_camp", WorldLayout.Camp + new Vector3(16f, 0, -6f), -70f),
                ("10_forest_edge", new Vector3(3f, 0, 118f), 10f), ("11_forest_path", new Vector3(9f, 0, 136f), 25f), ("12_burnt_tree", WorldLayout.BurntTree + new Vector3(-3f, 0, -8f), 20f),
                ("13_well", WorldLayout.Well + new Vector3(7f, 0, -4f), -60f), ("14_graves", WorldLayout.Graves + new Vector3(5f, 0, -5f), -45f), ("15_path_before_bend", new Vector3(-30f, 0, 176f), -30f),
                ("50_plain_grass", new Vector3(30f, 0f, 52f), -60f), ("51_telegraph_road", new Vector3(11f, 0f, 36f), -10f), ("52_outcrop_plain", new Vector3(-45f, 0f, 48f), 40f), ("53_farm_horse_crows", WorldLayout.Farm + new Vector3(2f, 0f, -16f), -25f),
                ("54_lookout_from_below", WorldLayout.Hills[0].centre + new Vector3(30f, 0f, -6f), -80f), ("55_lookout_top_north", WorldLayout.Lookout + new Vector3(0f, 0.1f, -2f), 10f), ("56_lookout_top_east", WorldLayout.Lookout + new Vector3(-2f, 0.1f, 0f), 90f),
                ("20_saloon_porch", new Vector3(-7f, 0, -10.5f), -90f), ("21_church_josiah", new Vector3(-6f, 0, 14.5f), 0f), ("22_smithy", new Vector3(10f, 0, 16.5f), 80f), ("23_sheriff_wall", new Vector3(-9.5f, 0, -1.5f), -90f),
                ("24_store_hotel", new Vector3(0f, 0, 4f), 60f), ("25_camp_close", WorldLayout.Camp + new Vector3(9f, 0, -7f), -55f), ("26_tobias", WorldLayout.HunterBlind + new Vector3(-4.5f, 0, -4.5f), 45f),
                ("16_ridge_gap", new Vector3(-37f, 0, 190f), -85f), ("17_house_yard", WorldLayout.HouseDoor + new Vector3(4f, 0, -1f), -85f), ("18_hunter_blind", WorldLayout.HunterBlind + new Vector3(-6f, 0, -6f), 45f),
            };
            foreach (var (label, pos, yaw) in shots)
            {
                md.TeleportPlayer(pos + Vector3.up * 0.02f, yaw); tpc.SetHeading(yaw, 12f);
                yield return Wait(0.8f);
                yield return Snap(dir, label);
            }
            // on horseback
            { Horse bess = null; foreach (var h in Horse.All) if (h.horseName == "Bess") bess = h;
              if (bess != null)
              {
                  md.TeleportPlayer(bess.transform.position + new Vector3(-3.0f, 0f, -2.5f), 50f); tpc.SetHeading(50f, 10f); yield return Wait(0.8f); yield return Snap(dir, "40_horse_at_rail");
                  md.MountHorse(bess); tpc.SetHeading(90f, 12f); yield return Wait(1.0f); yield return Snap(dir, "41_mounted_behind");
                  tpc.SetHeading(0f, 8f); yield return Wait(0.6f); yield return Snap(dir, "42_mounted_side");
                  var ctl = Object.FindFirstObjectByType<ExplorationControls>(); tpc.SetHeading(-60f, 12f); yield return null; yield return null;
                  ctl.OverrideMove = new Vector2(0f, 1f); ctl.SetSprint(true); yield return Wait(1.8f); tpc.SetHeading(20f, 8f); yield return Wait(0.5f); yield return Snap(dir, "43_gallop");
                  ctl.OverrideMove = Vector2.zero; ctl.SetSprint(false); yield return Wait(2f); md.Dismount(); yield return Wait(0.3f);
              } }
            // the face portrait and the shot, with the HUD drawn through the camera
            { var cv = Object.FindFirstObjectByType<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = Camera.main; cv.planeDistance = 0.5f;
              md.TeleportPlayer(new Vector3(2f, 0.02f, -14f), 0f); tpc.SetHeading(0f, 10f); yield return Wait(0.6f);
              FaceCam.Flash(3f); yield return Wait(0.8f); yield return Snap(dir, "60_face_portrait");
              var g = Object.FindFirstObjectByType<JackGun>(); tpc.Zoom = 1f; yield return Wait(0.9f); yield return Snap(dir, "61_aiming");
              g.TryFire(); yield return null; yield return Snap(dir, "62_shot_flash"); yield return Wait(0.1f); yield return Snap(dir, "63_shot_after");
              tpc.Zoom = 0f; g.StartReload(); yield return Wait(1.0f); yield return Snap(dir, "64_reloading"); yield return Wait(2.5f);
              cv.renderMode = RenderMode.ScreenSpaceOverlay; MissionNpc.ClearAlert(); yield return Wait(0.2f); }
            // the HUD as the player sees it (crosshair, map, objective, FPS): draw the overlay canvas through the camera for these frames
            var canvas = Object.FindFirstObjectByType<Canvas>(); var cam0 = Camera.main;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam0; canvas.planeDistance = 0.5f;
            md.TeleportPlayer(new Vector3(-8f, 0.02f, -18f), 20f); tpc.SetHeading(20f, 12f); yield return Wait(1.0f); yield return Snap(dir, "30_hud_town");
            MissionState.SetFlag("clue_josiah"); MissionState.SetFlag("place_crossroads"); MissionState.SetFlag("place_farm");
            md.TeleportPlayer(new Vector3(9f, 0.02f, 40f), 0f); tpc.SetHeading(0f, 8f); tpc.Zoom = 1f; yield return Wait(1.2f); yield return Snap(dir, "31_hud_zoomed_road");
            tpc.Zoom = 0f; canvas.renderMode = RenderMode.ScreenSpaceOverlay; yield return Wait(0.3f);
            var cam = Camera.main; tpc.enabled = false; float far = cam.farClipPlane; cam.farClipPlane = 600f;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 150f, -70f), Quaternion.Euler(42f, 0f, 0f)); yield return null; yield return Snap(dir, "90_valley_from_south");
            cam.transform.SetPositionAndRotation(new Vector3(0f, 260f, 90f), Quaternion.Euler(90f, 0f, 0f)); yield return null; yield return Snap(dir, "91_top_down");
            cam.transform.SetPositionAndRotation(WorldLayout.House + new Vector3(30f, 30f, -30f), Quaternion.LookRotation(new Vector3(-30f, -30f, 30f))); yield return null; yield return Snap(dir, "92_clearing_above");
            cam.farClipPlane = far; tpc.enabled = true;
        }

        /// <summary>Close views of how Jack holds the revolver: from the side, behind, front and above, aimed level and up.</summary>
        [UnityTest]
        public IEnumerator CaptureGunHold()
        {
            string dir = System.Environment.GetEnvironmentVariable("CAPTURE_DIR");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("CAPTURE_DIR not set"); yield break; }
            dir = Path.Combine(dir, "gun"); Directory.CreateDirectory(dir);
            MissionState.Reset(); SceneManager.LoadScene("ExplorationScene"); yield return null; yield return null; InputGate.Clear();
            var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>(); var md = Object.FindFirstObjectByType<MissionDirector>(); var gun = Object.FindFirstObjectByType<JackGun>();
            var body = Object.FindFirstObjectByType<LocomotionAnimator>(); var jack = md.Player;
            IEnumerator Wait(float sec) { float e = Time.realtimeSinceStartup + sec; while (Time.realtimeSinceStartup < e) yield return null; }
            md.TeleportPlayer(new Vector3(60f, 0.02f, 20f), 90f); tpc.SetHeading(90f, 6f); tpc.Zoom = 1f; yield return Wait(1.4f);
            var cam = Camera.main; Vector3 aimDir = cam.transform.forward; tpc.enabled = false; cam.fieldOfView = 38f;
            body = jack.GetComponent<LocomotionAnimator>();
            Vector3 aimFlat = Vector3.ProjectOnPlane(aimDir, Vector3.up).normalized, sideV = Vector3.Cross(Vector3.up, aimFlat).normalized;   // sideV points to Jack's right
            Vector3 c = body.Gun != null ? body.Gun.position : jack.position + Vector3.up * 1.5f; Vector3 chest = jack.position + Vector3.up * 1.45f + aimFlat * 0.3f;
            Debug.Log("[GUN] jack aimWeight " + body.AimWeight.ToString("F2") + " inHand " + body.GunInHand + " gun " + c + " aim " + aimDir);
            (string, Vector3, Vector3)[] views = {
                ("a_side_right", chest + sideV * 2.0f, chest), ("b_behind_close", chest - aimFlat * 1.6f + Vector3.up * 0.15f, chest + aimFlat * 1.0f), ("c_front_left", chest + aimFlat * 2.1f - sideV * 0.9f, chest),
                ("d_side_left", chest - sideV * 2.0f, chest), ("e_front_right", chest + aimFlat * 2.0f + sideV * 0.9f, chest), ("f_over_shoulder", chest - aimFlat * 0.75f + sideV * 0.5f + Vector3.up * 0.28f, chest + aimFlat * 3f) };
            foreach (var (name, pos, look) in views)
            {
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos)); yield return null; yield return null;
                var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; RenderTexture.active = rt;
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG()); RenderTexture.active = null; Object.Destroy(rt); Object.Destroy(tex);
                
            }
            tpc.enabled = true;
        }

        /// <summary>The second half of Mission 01 for the walkthrough: inside the house (three finds), Silas waiting in town, the duel and its ending.</summary>
        [UnityTest]
        public IEnumerator CaptureWalkthroughEnd()
        {
            string dir = System.Environment.GetEnvironmentVariable("CAPTURE_DIR");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("CAPTURE_DIR not set"); yield break; }
            dir = Path.Combine(dir, "walk"); Directory.CreateDirectory(dir);
            Time.captureFramerate = 0; Time.timeScale = 1f; MissionState.Reset(); SceneManager.LoadScene("ExplorationScene"); yield return null; yield return null; InputGate.Clear();
            var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>(); var md = Object.FindFirstObjectByType<MissionDirector>();
            IEnumerator Wait(float sec) { float e = Time.realtimeSinceStartup + sec; while (Time.realtimeSinceStartup < e) yield return null; }
            // the door and inside
            md.TeleportPlayer(WorldLayout.HouseDoor + new Vector3(4f, 0f, 0f), -90f); tpc.SetHeading(-90f, 8f); yield return Wait(1.0f); yield return Snap(dir, "10_house_door");
            md.EnterHouse(); yield return Wait(0.6f); md.Hud.Continue(); yield return Wait(0.4f); tpc.SetHeading(0f, 10f); yield return Wait(0.5f); yield return Snap(dir, "11_inside_start");
            MissionInteractable Find(string id) { foreach (var x in Object.FindObjectsByType<MissionInteractable>(FindObjectsSortMode.None)) if (x.id == id) return x; return null; }
            int n = 12;
            foreach (var id in new[] { "photo", "letter", "box" })
            {
                var it = Find(id); md.TeleportPlayer(it.transform.position, 0f); tpc.SetHeading(it.transform.position.x < 300f ? 70f : -60f, 18f); yield return Wait(0.7f);
                yield return Snap(dir, n + "_inside_" + id); n++;
                md.Interact(it); yield return Wait(0.3f); md.Hud.Continue(); yield return Wait(0.3f);
            }
            var exit = Find("exit"); md.TeleportPlayer(exit.transform.position, 0f); tpc.SetHeading(0f, 10f); yield return Wait(0.6f); yield return Snap(dir, "15_inside_exit");
            md.Interact(exit); yield return Wait(0.8f);
            // Silas at the end of the street
            md.TeleportPlayer(new Vector3(1f, 0.02f, 3f), 0f); tpc.SetHeading(0f, 8f); yield return Wait(1.0f); yield return Snap(dir, "16_silas_waiting");
            md.TeleportPlayer(new Vector3(1f, 0.02f, 11f), 0f); yield return Wait(0.6f); yield return Snap(dir, "17_silas_speaks");
        }
    }
}
