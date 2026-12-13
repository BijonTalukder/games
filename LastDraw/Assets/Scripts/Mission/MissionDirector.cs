using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastDraw
{
    /// <summary>
    /// Mission 01 "Homecoming" on the town street. Objective: find Jack's old house (any order of encounters),
    /// read the letter, then Silas Reed arrives and the existing Quick Draw duel decides the mission.
    /// </summary>
    public class MissionDirector : MonoBehaviour
    {
        public static MissionDirector Instance { get; private set; }

        [SerializeField] private Transform player;
        [SerializeField] private MissionHud hud;
        [SerializeField] private Collider houseCollider;
        [SerializeField] private MissionNpc silas;
        [SerializeField] private MissionNpc[] outlaws;
        [SerializeField] private CoverPoint[] covers;
        [SerializeField] private MissionInteractable[] interactables;
        [SerializeField] private Transform interiorSpawn;
        [SerializeField] private string duelScene = "DuelScene";
        [SerializeField] private float interactRange = 3.2f, silasRange = 7f;

        public Transform Player => player;
        public MissionHud Hud => hud;
        public MissionNpc[] Outlaws => outlaws;
        public bool Busy { get; private set; }
        /// <summary>Jack is inside the house (a small room built far from the street).</summary>
        public bool InInterior => player != null && player.position.x > 150f;
        public int FoundCount { get { int n = 0; if (interactables != null) foreach (var i in interactables) if (i != null && !i.isExit && i.Done) n++; return n; } }
        public const float MaxHealth = 100f;
        public float JackHealth { get; private set; } = MaxHealth;
        public bool JackDead { get; private set; }
        public bool PlayerCrouched => mover != null && mover.IsCrouched;
        private PlayerMover mover;
        private ProceduralLocomotion loco;
        public float PlayerSpeed => mover != null ? mover.PlanarSpeed : 0f;

        private void Awake()
        {
            Instance = this;
            MissionNpc.ClearAlert();
            if (player != null) FaceController.Ensure(player.gameObject, true);
            if (player != null) { mover = player.GetComponent<PlayerMover>(); loco = player.GetComponent<ProceduralLocomotion>(); }
            if (MissionState.Stage == MissionStage.SilasDuel) MissionState.Stage = MissionStage.HouseFound;   // came back from the duel screen
            if (MissionState.Stage == MissionStage.Complete) MissionState.Stage = MissionStage.HouseFound;
        }

        private void Start()
        {
            if (interactables != null) foreach (var i in interactables) if (i != null && !i.isExit) i.Done = MissionState.Has(i.flag);
            if (MissionState.HasCheckpoint) TeleportPlayer(MissionState.Checkpoint, MissionState.CheckpointYaw);
            else MissionState.SaveCheckpoint(player.position, player.eulerAngles.y);   // checkpoint 1: street entrance
            ApplyStage();
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        public void ApplyStage()
        {
            hud.SetObjective(MissionState.Objective(MissionState.Stage));
            hud.SetHealth(JackHealth / MaxHealth);
            if (silas != null) silas.gameObject.SetActive(MissionState.Stage >= MissionStage.HouseFound);
        }

        private float HouseDistance()
        {
            if (houseCollider == null) return 999f;
            Vector3 p = player.position; Vector3 c = houseCollider.ClosestPoint(p); c.y = p.y;
            return Vector3.Distance(p, c);
        }

        private MissionNpc NearestTalkable()
        {
            MissionNpc best = null; float bd = interactRange;
            foreach (var o in outlaws) { if (o != null && !o.IsDead && o.State != Awareness.Pursuing && o.State != Awareness.Shooting && o.FlatDistance < bd) { bd = o.FlatDistance; best = o; } }
            return best;
        }

        private void Update()
        {
            if (loco != null)
            {
                MissionNpc look = null; float bd = 8f;
                foreach (var o in outlaws) if (o != null && o.FlatDistance < bd) { bd = o.FlatDistance; look = o; }
                if (silas != null && silas.gameObject.activeInHierarchy) { float sd = Vector3.Distance(silas.transform.position, player.position); if (sd < bd) look = silas; }
                loco.LookTarget = look != null ? look.transform : null;
            }
            if (Busy || hud.DialogueOpen) return;
            if (InInterior) { UpdateInterior(); return; }
            var npc = NearestTalkable();
            if (npc != null) { hud.ShowPrompt("TALK", () => Talk(npc)); return; }
            if (MissionState.Stage == MissionStage.FindHouse && HouseDistance() < interactRange) { hud.ShowPrompt("ENTER HOUSE", EnterHouse); return; }
            hud.HidePrompt();
            if (MissionState.Stage == MissionStage.HouseFound && silas != null && silas.gameObject.activeInHierarchy)
            {
                Vector3 d = silas.transform.position - player.position; d.y = 0f;
                if (d.magnitude < silasRange) FaceSilas();
            }
        }

        // ------------------------------------------------------------------ outlaw conversation
        public void Talk(MissionNpc npc)
        {
            hud.Ask(npc.npcName, "What do you want, stranger?",
                new[] { "Ask about the old house", "Just passing through", "Threaten him" },
                i =>
                {
                    if (i == 0) hud.Say(npc.npcName, "The Miller place? Empty a long time. Nobody goes out there. Best you don't either.");
                    else if (i == 1) hud.Say(npc.npcName, "Then pass. And keep your hand off that iron.");
                    else
                    {
                        MissionState.SetFlag("threatened_outlaw_m01");
                        hud.Say(npc.npcName, "Big mistake. Boys, grab him, and take him alive!", () => { npc.RaiseAlert(); hud.Bark("", "Run! Break line of sight, or lose them in the alleys.", 4f); });
                    }
                });
        }

        /// <summary>An outlaw caught Jack: he is hauled back to the last checkpoint, everyone calms down.</summary>
        public void Capture(MissionNpc by)
        {
            if (Busy) return;
            StartCoroutine(CaptureRoutine(by));
        }

        private IEnumerator CaptureRoutine(MissionNpc by)
        {
            Busy = true; MissionState.SetFlag("captured_m01");
            hud.HidePrompt();
            hud.Say(by.npcName, "Kane wants you breathing, Jack. Not today. Get him out of here.");
            while (hud.DialogueOpen) yield return null;
            TeleportPlayer(MissionState.Checkpoint, MissionState.CheckpointYaw);
            foreach (var o in outlaws) if (o != null && !MissionState.Dead.Contains(o.name)) o.ResetToHome();
            MissionNpc.ClearAlert();
            hud.Bark("", "They dragged you back to where you started.", 3.5f);
            Busy = false;
        }

        // ------------------------------------------------------------------ the house
        /// <summary>Walks through the door into the house interior (checkpoint inside the house).</summary>
        public void EnterHouse()
        {
            if (Busy || interiorSpawn == null) return;
            Busy = true; hud.HidePrompt();
            MissionState.HouseReturn = player.position; MissionState.HouseReturnYaw = player.eulerAngles.y; MissionState.HasHouseReturn = true;
            TeleportPlayer(interiorSpawn.position, 0f);
            MissionState.SaveCheckpoint(interiorSpawn.position, 0f);
            Busy = false;
            RefreshInteriorObjective();
            hud.Say("", "The door hangs open. Soot on every wall, one roof beam burned black. Home. Look around.");
        }

        private void RefreshInteriorObjective()
        {
            if (MissionState.Stage >= MissionStage.HouseFound) hud.SetObjective("Leave the house");
            else hud.SetObjective("Search the house (" + FoundCount + "/3)");
        }

        private MissionInteractable NearestInteractable()
        {
            MissionInteractable best = null; float bd = 99f;
            if (interactables == null) return null;
            foreach (var i in interactables)
            {
                if (i == null) continue;
                Vector3 d = i.transform.position - player.position; d.y = 0f;
                if (d.magnitude < i.range && d.magnitude < bd) { bd = d.magnitude; best = i; }
            }
            return best;
        }

        private void UpdateInterior()
        {
            var it = NearestInteractable();
            if (it == null) { hud.HidePrompt(); return; }
            hud.ShowPrompt(it.Done && !it.isExit ? it.label + " (DONE)" : it.label, () => Interact(it));
        }

        public void Interact(MissionInteractable it)
        {
            if (Busy || it == null) return;
            if (it.isExit) { LeaveHouse(); return; }
            if (it.Done) { hud.Say("", "Nothing more here."); return; }
            it.Done = true; MissionState.SetFlag(it.flag);
            hud.Say("", it.line, CheckHouseDone);
        }

        private void CheckHouseDone()
        {
            if (FoundCount >= 3 && MissionState.Stage == MissionStage.FindHouse)
            {
                MissionState.Stage = MissionStage.HouseFound;
                if (silas != null) silas.gameObject.SetActive(true);
                hud.Bark("", "Objective complete: you found the house. Outside, boots on the street.", 4f);
            }
            RefreshInteriorObjective();
        }

        public void LeaveHouse()
        {
            if (!InInterior) return;
            Vector3 rp = MissionState.HasHouseReturn ? MissionState.HouseReturn : new Vector3(11f, 0.02f, 18f);
            TeleportPlayer(rp, MissionState.HouseReturnYaw);
            MissionState.SaveCheckpoint(rp, MissionState.HouseReturnYaw);
            ApplyStage();
        }

        // ------------------------------------------------------------------ Silas
        private void FaceSilas()
        {
            if (Busy) return; Busy = true; hud.HidePrompt();
            bool loud = MissionState.Has("threatened_outlaw_m01") || MissionState.Has("killed_outlaw_m01");
            string open = loud ? "Heard you made noise in town, Jack Miller. That's all right. I like it loud." : "Jack Miller. Walked in quiet, did you? Smart.";
            hud.Say("Silas Reed", open, () =>
            hud.Say("Silas Reed", "Twelve years I waited on this street. Let's see who's faster.", StartSilasDuel));
        }

        public void StartSilasDuel()
        {
            MissionState.SaveCheckpoint(player.position, player.eulerAngles.y);   // checkpoint: before the Silas duel
            MissionState.Stage = MissionStage.SilasDuel;
            Busy = false;
            InputGate.Block();
            SceneManager.LoadScene(duelScene);
        }

        // ------------------------------------------------------------------ fighting
        /// <summary>Best free cover for an outlaw: close to him and not on the Jack side of the street.</summary>
        public CoverPoint ClaimCover(MissionNpc who, float maxRange)
        {
            CoverPoint best = null; float bd = 14f;
            if (covers == null) return null;
            foreach (var c in covers)
            {
                if (c == null || (c.Taken != null && c.Taken != who)) continue;
                float d = Vector3.Distance(c.Position, who.transform.position);
                float toJack = Vector3.Distance(c.Position, player.position);
                if (d < bd && toJack > 3.5f && toJack < maxRange + 4f) { bd = d; best = c; }
            }
            if (best != null) best.Taken = who;
            return best;
        }

        public void OnJackFired() { MissionState.SetFlag("fired_in_town_m01"); }

        public void OnOutlawKilled(MissionNpc n)
        {
            hud.Bark("", "One of Kane's men is down.", 2.5f);
            foreach (var o in outlaws) if (o != null && !o.IsDead) return;
            MissionNpc.ClearAlert(); MissionState.SetFlag("cleared_gang_m01");
            MissionState.SaveCheckpoint(player.position, player.eulerAngles.y);   // checkpoint: the encounter is over
            hud.Bark("", "The street goes quiet. Checkpoint saved.", 3.5f);
        }

        public void DamageJack(float amount)
        {
            if (JackDead || Busy) return;
            JackHealth = Mathf.Max(0f, JackHealth - amount);
            hud.SetHealth(JackHealth / MaxHealth); hud.Flash();
            if (player != null) { var fc = player.GetComponent<FaceController>(); if (fc != null) fc.Flash(FaceController.Mood.Fear, 0.9f); }
            if (JackHealth <= 0f) StartCoroutine(DeathRoutine());
        }

        private IEnumerator DeathRoutine()
        {
            Busy = true; JackDead = true; hud.HidePrompt();
            var body = player != null ? player.GetComponent<LocomotionAnimator>() : null; if (body != null) body.Dead = true;
            hud.Say("", "You're down. Dust Creek goes dark... then you wake up where you last felt safe.");
            while (hud.DialogueOpen) yield return null;
            RestoreCheckpoint();
        }

        /// <summary>Back to the last checkpoint: outlaws killed before it stay dead, the ones killed later return, health is full again.</summary>
        public void RestoreCheckpoint()
        {
            MissionState.Dead.Clear(); foreach (var d in MissionState.DeadAtCheckpoint) MissionState.Dead.Add(d);
            foreach (var o in outlaws)
            {
                if (o == null) continue;
                o.ResetToHome();
                if (MissionState.Dead.Contains(o.name)) o.SetDeadSilently();
            }
            MissionNpc.ClearAlert();
            TeleportPlayer(MissionState.Checkpoint, MissionState.CheckpointYaw);
            JackHealth = MaxHealth; JackDead = false; hud.SetHealth(1f);
            var body = player != null ? player.GetComponent<LocomotionAnimator>() : null; if (body != null) body.Dead = false;
            hud.Bark("", "Back at the last checkpoint.", 3f);
            Busy = false;
        }

        // ------------------------------------------------------------------ helpers
        public void TeleportPlayer(Vector3 pos, float yaw)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
        }
    }
}
