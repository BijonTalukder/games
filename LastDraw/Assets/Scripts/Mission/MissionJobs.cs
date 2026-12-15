using System.Collections;
using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// The smaller life of Mission 01 around the search for the house: what the valley thinks of Jack (notoriety), four small jobs for
    /// its people, eight keepsakes of the Miller family scattered about, the tall man who watches from the hills, and the things Jack
    /// mutters to himself. None of it is required to finish the mission.
    /// </summary>
    public class MissionJobs : MonoBehaviour
    {
        public static MissionJobs Instance { get; private set; }
        [SerializeField] private Transform watcher;                 // Silas, far off (a figure only: no brain)
        [SerializeField] private Vector3 smithy = new Vector3(15.5f, 0f, 17.5f);
        private MissionDirector dir; private float stare, nextMutter = 45f, watcherGone = -1f; private int watcherSpot; private bool reinforced;

        public const int KeepsakeTotal = 8;
        public static int Keepsakes { get { int n = 0; foreach (var f in MissionState.Flags) if (f.StartsWith("relic_")) n++; return n; } }
        public static int JobsDone { get { int n = 0; foreach (var f in MissionState.Flags) if (f.StartsWith("jobdone_")) n++; return n; } }
        /// <summary>0..4 stars: how well the valley knows Jack as a man who shoots.</summary>
        public static int Stars => Mathf.Clamp(Mathf.FloorToInt(MissionState.Notoriety / 25f), 0, 4);
        public bool WatcherVisible => watcher != null && watcher.gameObject.activeSelf;

        private static readonly Vector3[] WatchSpots = { WorldLayout.Hills[2].centre + Vector3.up * WorldLayout.Hills[2].height, WorldLayout.Hills[1].centre + Vector3.up * WorldLayout.Hills[1].height, WorldLayout.Hills[3].centre + Vector3.up * WorldLayout.Hills[3].height };

        private void Awake() { Instance = this; dir = GetComponent<MissionDirector>(); }
        private void OnDestroy() { if (Instance == this) Instance = null; }
        private void Start() { if (watcher != null) watcher.gameObject.SetActive(false); nextMutter = Time.time + 45f; }

        // ------------------------------------------------------------------ what people think of him
        public static void Notice(float amount)
        {
            MissionState.Notoriety = Mathf.Clamp(MissionState.Notoriety + amount, 0f, 100f);
            var d = MissionDirector.Instance; if (d != null && d.Hud != null) d.Hud.SetWanted(Stars);
        }
        /// <summary>Citizens stop talking to a man who has made the street dangerous (the old man and the hunter have nothing left to lose).</summary>
        public static bool Shunned(Townsfolk who) => MissionState.Notoriety >= 50f && who.id != "josiah" && who.id != "tobias";

        // ------------------------------------------------------------------ jobs: offered as the third answer when a citizen has one
        public string Offer(Townsfolk who)
        {
            switch (who.id)
            {
                case "clara":
                    if (MissionState.Has("jobdone_clara")) return null;
                    if (MissionState.Has("clara_safe")) return "He won't trouble you again";
                    if (MissionState.Has("event_harass") && !MissionState.Has("job_clara")) return "I'll make him leave you be";
                    return null;
                case "bram": return MissionState.Has("job_bram") ? null : "Anything I can do for you?";
                case "martha": return MissionState.Has("job_martha") ? null : "Can I do something for you, ma'am?";
                case "tobias": return MissionState.Has("job_tobias") || !MissionState.Has("met_tobias_once") ? null : "Come on. I'll walk you to town";
                default: return null;
            }
        }

        /// <summary>Jack picked the job answer. Returns what the citizen says.</summary>
        public string Take(Townsfolk who)
        {
            switch (who.id)
            {
                case "clara":
                    if (MissionState.Has("clara_safe"))
                    {
                        Complete("clara", "Clara will not forget it.");
                        StartCoroutine(After(0.1f, () => dir.FoundClue("clue_clara", "A cut in the rocks, east side, behind the pines past the old well.")));
                        return "You did that? For me? ...My father cut wood up north before all this. He said the Miller place sits in a ring of rock with one way in, on the east side, past the old well. He made me promise never to say.";
                    }
                    MissionState.SetFlag("job_clara");
                    return "The one who stands by the hotel. He follows me every day. Don't get killed over it. ...But if he only saw that somebody was not afraid of him.";
                case "bram":
                    MissionState.SetFlag("job_bram");
                    return "They took my mare. Penny, a bay with a light mane, the best thing I ever owned. She is tied at their camp out west. Bring her to my yard and I will make it worth your while.";
                case "martha":
                    MissionState.SetFlag("job_martha");
                    return "Twenty-two years I have meant to take this to Ruth. A letter. I never could walk that far, and then nobody could. If you find where she lies, leave it with her.";
                case "tobias":
                    MissionState.SetFlag("job_tobias"); who.Escort = true;
                    return "You would? I can hobble. Don't walk too fast, and for God's sake keep me off the west road.";
                default: return "...";
            }
        }

        private void Complete(string job, string line)
        {
            if (MissionState.Has("jobdone_" + job)) return;
            MissionState.SetFlag("jobdone_" + job); Notice(-15f);
            if (!MissionNpc.AreaAlert) MissionState.SaveCheckpoint(dir.Player.position, dir.Player.eulerAngles.y);
            dir.Hud.Bark("", "Done (" + JobsDone + "/4): " + line, 5f); MissionNpc.QuietUntil = Time.time + 5f;
            FaceCam.Flash(3f);
        }
        private IEnumerator After(float s, System.Action a) { yield return new WaitForSeconds(s); while (dir.Hud.DialogueOpen) yield return null; a(); }

        private Townsfolk Citizen(string id) { foreach (var t in Townsfolk.All) if (t != null && t.id == id) return t; return null; }

        private void Update()
        {
            if (dir == null || dir.Player == null || dir.Busy || dir.InInterior) return;
            Vector3 p = dir.Player.position;

            // Clara's job: stand close to the man who bothers her, looking at him, and do not back off. No gun needed. (Killing him also ends it.)
            if (MissionState.Has("job_clara") && !MissionState.Has("clara_safe") && dir.Outlaws.Length > 1)
            {
                var bully = dir.Outlaws[1];
                if (bully.IsDead) MissionState.SetFlag("clara_safe");
                else if (bully.FlatDistance < 3.4f && !MissionNpc.AreaAlert && !dir.Hud.DialogueOpen && Vector3.Angle(dir.Player.forward, bully.transform.position - p) < 50f)
                {
                    stare += Time.deltaTime;
                    if (stare > 1f && stare - Time.deltaTime <= 1f) { dir.Hud.Bark(bully.npcName, "What are you looking at?", 2.5f); MissionNpc.QuietUntil = Time.time + 6f; }
                    if (stare > 4.5f) { MissionState.SetFlag("clara_safe"); dir.Hud.Bark(bully.npcName, "...Fine. The girl is nothing to me. Keep her.", 4f); MissionNpc.QuietUntil = Time.time + 4f; }
                }
                else stare = Mathf.Max(0f, stare - Time.deltaTime * 2f);
            }
            // Bram's job: Penny standing in the smith's yard with nobody on her
            if (MissionState.Has("job_bram") && !MissionState.Has("jobdone_bram"))
                foreach (var h in Horse.All)
                    if (h != null && h.horseName == "Penny" && !h.Mounted && Vector3.Distance(h.transform.position, smithy) < 9f)
                    {
                        Complete("bram", "Penny is home. Bram showed you how he loads: your reload is quicker now.");
                        var gun = dir.Player.GetComponent<JackGun>(); if (gun != null) gun.ReloadTime = 1.5f;
                    }
            // Tobias' job: he limps after Jack until the first houses
            if (MissionState.Has("job_tobias") && !MissionState.Has("jobdone_tobias"))
            {
                var t = Citizen("tobias");
                if (t != null && t.Escort && WorldLayout.InTown(t.transform.position)) { t.Escort = false; t.MoveHome(new Vector3(-9.5f, 0.02f, 16.5f)); Complete("tobias", "Tobias is back among people."); }
            }
            // the more the street fears Jack, the more of Kane's men come to stand in it
            if (!reinforced && MissionState.Notoriety >= 75f && !MissionNpc.AreaAlert)
            {
                reinforced = true; MissionState.SetFlag("reinforcements_m01"); int k = 0;
                Vector3[] posts = { new Vector3(-6f, 0f, -4f), new Vector3(6f, 0f, 14f), new Vector3(-2f, 0f, -16f) };
                foreach (var o in dir.ExtraOutlaws) if (!o.IsDead && o.group == "Camp" && k < posts.Length) o.Rehome(posts[k++]);
                if (k > 0) { dir.Hud.Bark("", "Word of the shooting has reached Kane's camp. Riders are coming into town.", 5f); MissionNpc.QuietUntil = Time.time + 5f; }
            }
            Watcher(p);
            Mutter(p);
        }

        // ------------------------------------------------------------------ the man on the hill
        private void Watcher(Vector3 p)
        {
            if (watcher == null || MissionState.Stage != MissionStage.FindHouse) { if (watcher != null && watcher.gameObject.activeSelf && MissionState.Stage != MissionStage.FindHouse) watcher.gameObject.SetActive(false); return; }
            if (!watcher.gameObject.activeSelf)
            {
                // he turns up once Jack has started asking questions, and again a while after each time he slips away
                if (MissionState.ClueCount >= 1 && watcherSpot < WatchSpots.Length && Time.time > watcherGone && Vector3.Distance(p, WatchSpots[watcherSpot]) > 60f)
                { watcher.position = WatchSpots[watcherSpot]; watcher.gameObject.SetActive(true); }
                return;
            }
            Vector3 to = p - watcher.position; to.y = 0f;
            if (to.sqrMagnitude > 1f) watcher.rotation = Quaternion.Slerp(watcher.rotation, Quaternion.LookRotation(to), 2f * Time.deltaTime);
            if (to.magnitude < 42f)
            {
                watcher.gameObject.SetActive(false); watcherSpot++; watcherGone = Time.time + 50f; MissionState.SetFlag("silas_seen_m01");
                dir.Hud.Bark("", "The tall man who stood on the hill is gone. He wanted you to see him.", 5f); MissionNpc.QuietUntil = Time.time + 5f;
                FaceCam.Flash(3f);
            }
        }

        // ------------------------------------------------------------------ what Jack says to nobody
        private static readonly (string zone, string line)[] Mutters =
        {
            ("town", "Twelve years. The street got smaller."), ("town", "Nobody looks up. Nobody ever looked up, here."), ("town", "Same boards on the saloon. Same men holding it up."),
            ("road", "Pa taught me to ride on this road. I fell off at the crossroads."), ("road", "Daniel used to count telegraph poles. He could not get past twenty."), ("road", "Dry as a bone. It never used to be."),
            ("forest", "We played Indians in here. Daniel always wanted to be the one who got away."), ("forest", "Somebody has kept this path open."), ("forest", "Quiet. The wrong kind."),
            ("ride", "Easy, girl. I have not sat a horse like you in years."), ("hill", "From up here it looks like nothing ever happened."),
        };
        private void Mutter(Vector3 p)
        {
            if (Time.time < nextMutter || MissionNpc.AreaAlert || dir.Hud.DialogueOpen || Time.time < MissionNpc.QuietUntil) return;
            string zone = dir.IsMounted ? "ride" : WorldLayout.HillHeight(p) > 3f ? "hill" : WorldLayout.InTown(p) ? "town" : WorldLayout.InForest(p) ? "forest" : "road";
            for (int i = 0; i < Mutters.Length; i++)
            {
                if (Mutters[i].zone != zone || MissionState.Has("mutter_" + i)) continue;
                MissionState.SetFlag("mutter_" + i); dir.Hud.Bark("Jack", Mutters[i].line, 4.5f); FaceCam.Flash(4f);
                nextMutter = Time.time + Random.Range(55f, 90f); LastMutter = Mutters[i].line; return;
            }
            nextMutter = Time.time + 20f;
        }
        public string LastMutter { get; private set; }
        /// <summary>Tests: say the next thing now.</summary>
        public void MutterNow() { nextMutter = 0f; }

        // ------------------------------------------------------------------ keepsakes
        public void FoundKeepsake()
        {
            int n = Keepsakes;
            dir.Hud.Bark("", "Keepsake " + n + "/" + KeepsakeTotal + (n >= KeepsakeTotal ? ". All of it, in your hands." : "."), 3.5f);
            if (n >= KeepsakeTotal && !MissionState.Has("keepsakes_all_m01")) { MissionState.SetFlag("keepsakes_all_m01"); StartCoroutine(AllKeepsakes()); }
        }
        private IEnumerator AllKeepsakes()
        {
            yield return new WaitForSeconds(0.2f); while (dir.Hud.DialogueOpen) yield return null;
            dir.Hud.Glow(); Ambience.Whistle(0.5f); FaceCam.Flash(9f);
            dir.Hud.Say("Jack remembers", "A tin, a thimble, a handful of marbles, a spur, a ribbon, a knife, a button, a page. Laid out on your palm they are a kitchen, a supper, four people at a table. Pa says grace too fast. Ma kicks him under the table. Daniel laughs with his mouth full. You had forgotten that you were happy.");
        }
    }
}
