using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastDraw.Editor
{
    /// <summary>Renders still frames from the built scene in edit mode (rig/prop inspection).</summary>
    public static class EditorCapture
    {
        static string Out => System.Environment.GetEnvironmentVariable("CAPTURE_DIR") ?? "Captures";

        static void Shot(string name, Vector3 pos, Vector3 look, float fov)
        {
            Directory.CreateDirectory(Out);
            var go = new GameObject("CaptureCam"); var cam = go.AddComponent<Camera>();
            cam.transform.position = pos; cam.transform.LookAt(look); cam.fieldOfView = fov; cam.clearFlags = CameraClearFlags.Skybox; cam.farClipPlane = 300f;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(Out, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
            Debug.Log("[Capture] " + name);
        }

        static void Settle(Gunfighter f, FighterPose p)
        {
            f.ResetForDuel();
            f.SetPose(p);
            var a = f.Animator;
            for (int i = 0; i < 12; i++) a.Update(0.1f);
            if (p == FighterPose.Aim || p == FighterPose.Victory) f.EnsureDrawn();
        }

        public static void Sky()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/DuelScene.unity");
            var mat = RenderSettings.skybox;
            foreach (float ex in new[] { 0.25f, 1f })
            {
                mat.SetFloat("_Exposure", ex);
                for (int yaw = 0; yaw < 360; yaw += 90)
                    Shot("sky_e" + ex + "_y" + yaw, Vector3.zero + Vector3.up * 2f, Vector3.up * 2f + Quaternion.Euler(-8f, yaw, 0f) * Vector3.forward * 10f, 60);
            }
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/DuelScene.unity");
            var m = Object.FindFirstObjectByType<DuelManager>();
            var s = m.PlayerFighter; var o = m.EnemyFighter;
            Shot("00_street", new Vector3(16, 3.2f, -14), new Vector3(0, 1.8f, 0), 45);
            Shot("01_street_end", new Vector3(0, 2f, -10), new Vector3(0, 2.5f, 20), 50);
            Settle(s, FighterPose.FaceOff); Settle(o, FighterPose.FaceOff);
            Shot("10_sheriff_front", s.transform.position + new Vector3(0.6f, 1.3f, 3.2f), s.transform.position + Vector3.up * 1.0f, 38);
            Shot("11_sheriff_back", s.transform.position + new Vector3(0.6f, 1.3f, -3.2f), s.transform.position + Vector3.up * 1.0f, 38);
            Shot("12_outlaw_front", o.transform.position + new Vector3(-0.6f, 1.3f, -3.2f), o.transform.position + Vector3.up * 1.0f, 38);
            Shot("13_outlaw_back", o.transform.position + new Vector3(-0.6f, 1.3f, 3.2f), o.transform.position + Vector3.up * 1.0f, 38);
            Settle(s, FighterPose.Stance); Settle(o, FighterPose.NearHolster);
            Shot("20_sheriff_stance_side", s.transform.position + new Vector3(3.2f, 1.1f, 0.3f), s.transform.position + Vector3.up * 1.0f, 38);
            Shot("21_outlaw_nearholster_side", o.transform.position + new Vector3(-3.2f, 1.1f, -0.3f), o.transform.position + Vector3.up * 1.0f, 38);
            Settle(s, FighterPose.Aim); Settle(o, FighterPose.Aim);
            Shot("30_sheriff_aim_side", s.transform.position + new Vector3(3.2f, 1.2f, 0.8f), s.transform.position + Vector3.up * 1.2f, 38);
            Shot("31_outlaw_aim_side", o.transform.position + new Vector3(-3.2f, 1.2f, -0.8f), o.transform.position + Vector3.up * 1.2f, 38);
            Shot("32_sheriff_aim_front", s.transform.position + new Vector3(0.5f, 1.4f, 3.0f), s.transform.position + Vector3.up * 1.3f, 38);
            Shot("33_both_aim_wide", new Vector3(8, 1.8f, 0), new Vector3(0, 1.3f, 0), 40);
            Settle(s, FighterPose.Hit); Settle(o, FighterPose.Victory);
            Shot("40_hit_victory", new Vector3(8, 1.8f, 0), new Vector3(0, 1.3f, 0), 40);
            s.ResetForDuel(); s.SetPose(FighterPose.Death);
            for (int i = 0; i < 25; i++) s.Animator.Update(0.1f);
            Shot("41_death", new Vector3(5, 2.2f, -3.5f), s.transform.position + Vector3.up * 0.3f, 45);
            Shot("42_death_front", new Vector3(0.5f, 2.2f, 0f), s.transform.position + Vector3.up * 0.3f, 45);
        }
    }
}
