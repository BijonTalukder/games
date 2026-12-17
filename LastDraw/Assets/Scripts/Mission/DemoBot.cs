using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastDraw
{
    /// <summary>
    /// Plays Mission 01 from the first step to "MISSION 01 COMPLETE" the way a player would: it holds the stick, turns the view, taps TALK / ENTER HOUSE /
    /// the three finds / LEAVE HOUSE, reads the dialogue, and takes the duel. It drives the same controls and buttons the touch screen does, so every
    /// real system runs. Used to prove the mission can be finished and to record a video on the phone. Starts only when a file named demo.txt is in the
    /// app's data folder (adb push it there), or when a test creates it.
    /// </summary>
    public class DemoBot : MonoBehaviour
    {
        public static DemoBot Instance { get; private set; }
        public string Step { get; private set; } = "";
        public bool Finished { get; private set; }
        public bool Failed { get; private set; }
        public int DuelTries { get; private set; }
        public float PlayerSeconds { get; private set; }

        private MissionDirector md; private Transform jack; private MissionHud hud; private ExplorationControls controls; private ThirdPersonCamera tpc;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            try { if (Instance == null && File.Exists(Path.Combine(Application.persistentDataPath, "demo.txt"))) Create(); } catch (System.Exception) { }
        }

        public static DemoBot Create()
        {
            if (Instance != null) return Instance;
            var g = new GameObject("DemoBot"); DontDestroyOnLoad(g); return g.AddComponent<DemoBot>();
        }

        private void Awake() { Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; }
        private void Start() { StartCoroutine(Run()); }
        private void Update() { PlayerSeconds += Time.deltaTime; }

        private void Log(string m)
        {
            Step = m; Debug.Log("[DEMO] " + m);
            try { File.AppendAllText(Path.Combine(Application.persistentDataPath, "demo_log.txt"), Mathf.RoundToInt(PlayerSeconds) + "s  " + m + "\n"); } catch (System.Exception) { }
        }

        private bool Refs()
        {
            md = MissionDirector.Instance; if (md == null) return false;
            jack = md.Player; hud = md.Hud; if (controls == null) controls = FindFirstObjectByType<ExplorationControls>(); if (tpc == null) tpc = FindFirstObjectByType<ThirdPersonCamera>();
            return jack != null && hud != null && controls != null && tpc != null;
        }

        /// <summary>Reads every line of a conversation (a pause for the eye), taking the first answer where there is a choice.</summary>
        private IEnumerator Dialogue(float dwell = 2.3f)
        {
            while (hud != null && hud.DialogueOpen)
            {
                yield return new WaitForSeconds(dwell);
                if (hud == null || !hud.DialogueOpen) break;
                if (hud.ChoiceCount > 0) hud.Choose(0); else hud.Continue();
                yield return new WaitForSeconds(0.3f);
            }
        }

        private IEnumerator Press(string label, float timeout = 10f)
        {
            float t = 0f;
            while (t < timeout)
            {
                Refs(); if (hud != null && hud.PromptVisible && hud.PromptText == label) { hud.TapPrompt(); yield return new WaitForSeconds(0.4f); yield return Dialogue(); yield break; }
                t += Time.deltaTime; yield return null;
            }
            Log("!! no button \"" + label + "\" within " + timeout + " s; Jack at " + (jack != null ? jack.position.ToString() : "?") + " prompt \"" + (hud != null ? hud.PromptText : "?") + "\" dialogue " + (hud != null && hud.DialogueOpen) + " busy " + (md != null && md.Busy) + " stage " + MissionState.Stage + " house dist " + (md != null ? md.DebugHouseDistance.ToString("F1") : "?")); Failed = true;
        }

        private IEnumerator GoTo(Vector3 p, float radius = 1.6f, bool sprint = true, float timeout = 80f)
        {
            float t = 0f, stuckT = 0f; Vector3 lastPos = Vector3.zero; bool first = true; int stuck = 0;
            while (t < timeout)
            {
                // Silas started the duel while he was still walking: the town is gone, so stop walking (found on the phone, where he stood
                // in "back to town" for ever while the duel scene ran)
                if (SceneManager.GetActiveScene().name != "ExplorationScene") { if (controls != null) controls.OverrideMove = Vector2.zero; yield break; }
                if (!Refs()) { yield return null; continue; }
                if (md.Busy || md.JackDead) { controls.OverrideMove = Vector2.zero; yield return null; continue; }
                if (hud.DialogueOpen) { controls.OverrideMove = Vector2.zero; yield return Dialogue(); continue; }
                Vector3 to = p - jack.position; to.y = 0f; float d = to.magnitude; if (d < radius) break;
                float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                tpc.SetHeading(Mathf.MoveTowardsAngle(tpc.Yaw, want, 170f * Time.deltaTime), 12f);
                controls.OverrideMove = new Vector2(0f, 1f); controls.SetSprint(sprint && d > 5f);
                t += Time.deltaTime; stuckT += Time.deltaTime;
                if (first) { lastPos = jack.position; first = false; }
                if (stuckT > 2.2f)
                {
                    float moved = (jack.position - lastPos).magnitude; lastPos = jack.position; stuckT = 0f;
                    if (moved < 0.6f && d > 2.5f) { stuck++; if (stuck % 2 == 1) controls.QueueJump(); else md.TeleportPlayer(jack.position + to.normalized * 2.6f, jack.eulerAngles.y); Log("(stuck " + stuck + " on the way to " + p + ")"); }
                }
                yield return null;
            }
            if (controls != null) { controls.OverrideMove = Vector2.zero; controls.SetSprint(false); }
            if (t >= timeout) { Log("!! did not reach " + p); Failed = true; }
        }

        private IEnumerator Route(Vector3[] pts, float finalRadius = 1.6f)
        {
            for (int i = 0; i < pts.Length; i++) { yield return GoTo(pts[i], i == pts.Length - 1 ? finalRadius : 3f); if (Failed || SceneManager.GetActiveScene().name != "ExplorationScene") yield break; }
        }

        private static Vector3 V(float x, float z) => new Vector3(x, 0.02f, z);

        private IEnumerator Run()
        {
            File.WriteAllText(Path.Combine(Application.persistentDataPath, "demo_log.txt"), ""); 
            while (SceneManager.GetActiveScene().name != "ExplorationScene" || !Refs()) yield return null;
            Log("start: Dust Creek"); yield return new WaitForSeconds(3f);

            Log("1  Old Josiah, the church bench");
            yield return Route(new[] { V(2.5f, -14f), V(2.5f, 12f), V(2.5f, 17f), V(-6.5f, 16.9f) }, 0.9f); if (Failed) yield break;
            if (controls != null) { Vector3 toJ = V(-6.5f, 19.3f) - jack.position; tpc.SetHeading(Mathf.Atan2(toJ.x, toJ.z) * Mathf.Rad2Deg, 8f); }
            yield return new WaitForSeconds(1f); yield return Press("TALK"); if (Failed) yield break;
            Log("   clue from Josiah: " + MissionState.Has("clue_josiah"));

            Log("2  the road north: crossroads, farm");
            Vector3[] outbound = { V(5f, 26f), V(8f, 30f), V(10f, 46f), V(10f, 62f), V(7f, 84f), V(0f, 108f) };
            yield return Route(outbound); if (Failed) yield break;
            Log("3  the footpath: burnt tree, old well, the bend, the gap in the rocks");
            Vector3[] forest = { V(5f, 127f), V(14f, 146f), V(-5f, 155f), V(-22f, 160f), V(-30f, 176f), V(-37f, 190f), V(-49.5f, 191f) };      // the door: ENTER HOUSE shows within 4.8 m of the wall, and this is 3.1 m off it
            yield return Route(forest, 0.8f); if (Failed) yield break;

            Log("4  the house");
            yield return Press("ENTER HOUSE", 25f); if (Failed) yield break;
            yield return new WaitForSeconds(1f);
            Log("5  inside: the photograph, the letter, the floorboard");
            foreach (var id in new[] { "photo", "letter", "box" })
            {
                MissionInteractable it = null; foreach (var x in FindObjectsByType<MissionInteractable>(FindObjectsSortMode.None)) if (x.id == id && x.transform.position.x > 150f) it = x;
                if (it == null) { Log("!! no " + id); Failed = true; yield break; }
                yield return GoTo(it.transform.position, 0.55f, false, 25f); if (Failed) yield break;
                yield return Press(it.label); if (Failed) yield break;
            }
            Log("   evidence found, stage " + MissionState.Stage);
            MissionInteractable exit = null; foreach (var x in FindObjectsByType<MissionInteractable>(FindObjectsSortMode.None)) if (x.isExit) exit = x;
            yield return GoTo(exit.transform.position, 0.5f, false, 25f); yield return Press("LEAVE HOUSE"); if (Failed) yield break;

            Log("6  back to town, Silas is waiting");
            System.Array.Reverse(forest); System.Array.Reverse(outbound);
            yield return Route(new[] { forest[1], forest[2], forest[3], forest[4], forest[5], forest[6] }); if (Failed) yield break;     // (the first point is where he already stands)
            yield return Route(new[] { outbound[1], outbound[2], outbound[3], outbound[4], outbound[5], V(2.5f, 17f), V(2.5f, 11f) }, 1.5f); if (Failed) yield break;

            Log("7  Silas, and the duel");
            float wait = 0f; while (SceneManager.GetActiveScene().name != "DuelScene" && wait < 40f) { wait += Time.deltaTime; if (Refs() && hud.DialogueOpen) yield return Dialogue(); yield return null; }
            if (SceneManager.GetActiveScene().name != "DuelScene") { Log("!! the duel never started"); Failed = true; yield break; }
            yield return new WaitForSeconds(2f);
            var dm = FindFirstObjectByType<DuelManager>(); var hook = FindFirstObjectByType<DuelMissionHook>(); float dt0 = 0f;
            while (hook != null && !hook.EndingShown && dt0 < 150f)
            {
                dt0 += Time.deltaTime;
                if (dm.State == DuelState.Draw) { yield return new WaitForSeconds(0.14f); if (dm.State == DuelState.Draw) dm.HandlePlayerTap(); yield return new WaitForSeconds(0.5f); }
                else if ((dm.State == DuelState.Defeat || dm.State == DuelState.FalseStart) && DuelTries < 6) { Log("   lost the duel, again"); yield return new WaitForSeconds(2.5f); DuelTries++; dm.StartDuel(); }
                yield return null;
            }
            if (hook == null || !hook.EndingShown) { Log("!! no ending"); Failed = true; yield break; }
            yield return new WaitForSeconds(3f);
            hook.Choose(0); yield return new WaitForSeconds(1f);
            Log("8  " + hook.EndingTitle);
            yield return new WaitForSeconds(6f);
            Finished = true; Log("DONE: " + MissionState.Stage);
            try { File.WriteAllText(Path.Combine(Application.persistentDataPath, "demo_done.txt"), "done " + MissionState.Stage); } catch (System.Exception) { }
        }
    }
}
