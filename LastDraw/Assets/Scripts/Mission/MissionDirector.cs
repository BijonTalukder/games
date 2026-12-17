using System.Collections;
using System.Collections.Generic;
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
        /// <summary>Kane's men outside the town: the riders on the road and the camp. They only join trouble they can hear.</summary>
        [SerializeField] private MissionNpc[] extraOutlaws;
        [SerializeField] private ParticleSystem birds;
        [SerializeField] private CoverPoint[] covers;
        [SerializeField] private MissionInteractable[] interactables;
        [SerializeField] private Transform interiorSpawn;
        [SerializeField] private string duelScene = "DuelScene";
        [SerializeField] private float interactRange = 3.2f, silasRange = 7f;

        public Transform Player => player;
        public MissionHud Hud => hud;
        public MissionNpc[] Outlaws => outlaws;
        public MissionNpc[] ExtraOutlaws => extraOutlaws ?? new MissionNpc[0];
        public IEnumerable<MissionNpc> AllOutlaws { get { foreach (var o in outlaws) if (o != null) yield return o; if (extraOutlaws != null) foreach (var o in extraOutlaws) if (o != null) yield return o; } }
        private MissionInteractable[] worldItems = new MissionInteractable[0];
        private float campTimer, eavesdrop, cullTimer; private bool campWarned, eavesdropping;
        public bool Eavesdropping => eavesdropping;
        private float quietFor, lastHurt = -99f;
        public bool Busy { get; private set; }
        /// <summary>Jack is inside the house (a small room built far from the street).</summary>
        public bool InInterior => player != null && player.position.x > 150f;
        public int FoundCount { get { int n = 0; if (interactables != null) foreach (var i in interactables) if (i != null && !i.isExit && !i.optional && i.Done) n++; return n; } }
        public const float MaxHealth = 100f;
        public float JackHealth { get; private set; } = MaxHealth;
        public bool JackDead { get; private set; }
        public bool PlayerCrouched => mover != null && mover.IsCrouched;
        private PlayerMover mover;
        private ProceduralLocomotion loco;
        public float PlayerSpeed => horse != null ? horse.Speed : mover != null ? mover.PlanarSpeed : 0f;

        // ------------------------------------------------------------------ stealth: bushes to lie in, stones to throw
        private Vector3[] bushes = new Vector3[0]; private float hideCheck, nextThrow; private ExplorationControls controlsRef;
        /// <summary>Crouched inside a bush: nobody sees him unless they step on him.</summary>
        public bool PlayerHidden { get; private set; }
        public Vector3 LastStoneLanding { get; private set; }
        public int StonesThrown { get; private set; }

        private void Stealth()
        {
            hideCheck -= Time.deltaTime;
            if (hideCheck <= 0f)
            {
                hideCheck = 0.2f; bool hidden = false;
                if (PlayerCrouched && horse == null)
                {
                    Vector3 p = player.position;
                    for (int i = 0; i < bushes.Length; i++) { float dx = bushes[i].x - p.x, dz = bushes[i].z - p.z; if (dx * dx + dz * dz < 1.3f * 1.3f) { hidden = true; break; } }
                }
                if (hidden != PlayerHidden) { PlayerHidden = hidden; hud.SetHidden(hidden); }
            }
            if (controlsRef == null) controlsRef = FindFirstObjectByType<ExplorationControls>();
            if (controlsRef != null && controlsRef.ConsumeThrow() && Time.time >= nextThrow && horse == null)
            {
                var cam = Camera.main; Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : player.forward;
                StartCoroutine(StoneFlight(player.position + Vector3.up * 1.5f + fwd * 0.4f, (fwd + Vector3.up * 0.42f).normalized * 13f));
            }
        }
        /// <summary>Throws a stone so that it lands here (tests, and anything scripted).</summary>
        public void ThrowStoneAt(Vector3 landing) { StoneLanded(landing); }

        private IEnumerator StoneFlight(Vector3 pos, Vector3 vel)
        {
            nextThrow = Time.time + 1.4f; StonesThrown++;
            var stone = GameObject.CreatePrimitive(PrimitiveType.Sphere); DestroyImmediate(stone.GetComponent<Collider>()); stone.name = "ThrownStone"; stone.transform.localScale = Vector3.one * 0.12f;
            float t = 0f;
            while (t < 3f)
            {
                float dt = Time.deltaTime; t += dt; Vector3 next = pos + vel * dt; vel += Vector3.down * 14f * dt;
                if (Physics.Linecast(pos, next, out var hit, ~(1 << 2), QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(player)) { pos = hit.point; break; }
                pos = next; stone.transform.position = pos;
                if (pos.y < -1f) break;
                yield return null;
            }
            Destroy(stone); StoneLanded(pos);
        }
        private void StoneLanded(Vector3 at)
        {
            LastStoneLanding = at;
            var gun = player.GetComponent<JackGun>(); if (gun != null) gun.Knock(at);
            if (Vector3.Distance(at, player.position) < 3f) return;             // dropped at his own feet: that only tells them where he is
            foreach (var o in AllOutlaws) if (Vector3.Distance(o.transform.position, at) < 15f) o.Distract(at);
        }

        // ------------------------------------------------------------------ riding
        private Horse horse;
        public bool IsMounted => horse != null;
        public Horse CurrentHorse => horse;
        public bool IsHisHorse(Transform t) => horse != null && t != null && t.IsChildOf(horse.transform);

        private Horse NearestHorse()
        {
            Horse best = null; float bd = 2.8f;
            foreach (var h in Horse.All) { if (h == null || h.Mounted) continue; Vector3 d = h.transform.position - player.position; d.y = 0f; if (d.magnitude < bd) { bd = d.magnitude; best = h; } }
            return best;
        }

        /// <summary>Jack swings up: the horse carries him, the joystick steers the horse.</summary>
        public void MountHorse(Horse h)
        {
            if (h == null || horse != null || Busy || JackDead) return;
            var controls = FindFirstObjectByType<ExplorationControls>();
            controls.SetDuck(false); controls.SetAutoRun(false);
            var cc = player.GetComponent<CharacterController>();
            if (mover != null) { mover.Teleport(player.position); mover.enabled = false; }
            if (cc != null) cc.enabled = false;
            player.SetParent(h.Seat, false); player.localPosition = Vector3.zero; player.localRotation = Quaternion.identity;
            var body = player.GetComponent<LocomotionAnimator>(); if (body != null) { body.Sitting = true; body.Crouched = false; }
            horse = h; h.Mount(player, controls);
            var cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null; if (cam != null) { cam.Ignore = h.transform; cam.ExtraDistance = 1.6f; }
            MissionState.SetFlag("rode_horse_m01");
            hud.HidePrompt(); hud.Bark("", "You swing up on " + h.horseName + ". Joystick to ride, SPRINT to gallop.", 4f);
        }

        /// <summary>Jack steps down on the horse's left side (or the right, if something is in the way).</summary>
        public void Dismount()
        {
            if (horse == null) return;
            var h = horse; horse = null; h.Dismount();
            Vector3 spot = h.transform.position - h.transform.right * 1.25f; spot.y = h.transform.position.y + 0.05f;
            if (Physics.CheckCapsule(spot + Vector3.up * 0.4f, spot + Vector3.up * 1.4f, 0.3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) spot = h.transform.position + h.transform.right * 1.25f + Vector3.up * 0.05f;
            player.SetParent(null, true);
            player.SetPositionAndRotation(spot, Quaternion.Euler(0f, h.transform.eulerAngles.y, 0f));
            var cc = player.GetComponent<CharacterController>(); if (cc != null) cc.enabled = true;
            if (mover != null) { mover.enabled = true; mover.Teleport(spot); }
            var body = player.GetComponent<LocomotionAnimator>(); if (body != null) body.Sitting = false;
            var cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null; if (cam != null) { cam.Ignore = null; cam.ExtraDistance = 0f; }
        }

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
            var found = new List<MissionInteractable>();
            foreach (var w in FindObjectsByType<MissionInteractable>(FindObjectsSortMode.None)) if (w.transform.position.x < 150f) { w.Done = w.flag.Length > 0 && MissionState.Has(w.flag); found.Add(w); }
            worldItems = found.ToArray();
            ApplyStage();
            hud.SetWanted(MissionJobs.Stars);
            var bl = new List<Vector3>(); foreach (var t in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)) if (t.name == "Bush") bl.Add(t.transform.position);
            bushes = bl.ToArray();
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        public void ApplyStage()
        {
            hud.SetObjective(MissionState.Objective(MissionState.Stage));
            hud.SetHealth(JackHealth / MaxHealth);
            if (silas != null) silas.gameObject.SetActive(MissionState.Stage >= MissionStage.HouseFound);
        }

        public float DebugHouseDistance => HouseDistance();
        private float HouseDistance()
        {
            if (houseCollider == null) return 999f;
            Vector3 p = player.position; Vector3 c = houseCollider.ClosestPoint(p); c.y = p.y;
            return Vector3.Distance(p, c);
        }

        private MissionNpc NearestTalkable()
        {
            MissionNpc best = null; float bd = interactRange;
            foreach (var o in AllOutlaws) { if (!o.IsDead && o.State != Awareness.Pursuing && o.State != Awareness.Shooting && o.FlatDistance < bd) { bd = o.FlatDistance; best = o; } }
            return best;
        }
        private Townsfolk NearestCitizen(float within)
        {
            Townsfolk best = null; float bd = within;
            foreach (var t in Townsfolk.All) if (t != null && t.Talkable && t.FlatDistance < bd) { bd = t.FlatDistance; best = t; }
            return best;
        }
        private MissionInteractable NearestWorldItem()
        {
            MissionInteractable best = null; float bd = 99f;
            foreach (var i in worldItems)
            {
                if (i == null || i.Done) continue;
                if (i.requires.Length > 0 && !MissionState.Has(i.requires)) continue;
                Vector3 d = i.transform.position - player.position; d.y = 0f;
                if (d.magnitude < i.range && d.magnitude < bd) { bd = d.magnitude; best = i; }
            }
            return best;
        }

        private void Update()
        {
            if (loco != null)
            {
                MissionNpc look = null; float bd = 8f;
                foreach (var o in AllOutlaws) if (o.FlatDistance < bd) { bd = o.FlatDistance; look = o; }
                if (silas != null && silas.gameObject.activeInHierarchy) { float sd = Vector3.Distance(silas.transform.position, player.position); if (sd < bd) look = silas; }
                loco.LookTarget = look != null ? look.transform : null;
            }
            Cull();
            // an alarm nobody is acting on dies down: a shot no one heard, a lone rider dropped with one bullet, an emptied camp
            if (MissionNpc.AreaAlert || MissionNpc.Lethal)
            {
                bool fighting = false;
                foreach (var o in AllOutlaws) if (!o.IsDead && (o.State == Awareness.Pursuing || o.State == Awareness.Shooting)) { fighting = true; break; }
                quietFor = fighting || Busy ? 0f : quietFor + Time.deltaTime;
                if (quietFor > 8f) { quietFor = 0f; MissionNpc.ClearAlert(); hud.Bark("", "The echo dies. The valley goes quiet again.", 3f); }
            }
            else quietFor = 0f;
            // out of the fight for a while, he gets his breath back
            if (!JackDead && JackHealth < MaxHealth && Time.time - lastHurt > 6f && !MissionNpc.Lethal) { JackHealth = Mathf.Min(MaxHealth, JackHealth + 5f * Time.deltaTime); hud.SetHealth(JackHealth / MaxHealth); }
            if (Busy || hud.DialogueOpen) return;
            if (InInterior) { UpdateInterior(); return; }
            Places(); Camp(); StreetLife(); Stealth();
            if (horse != null)
            {
                // in the saddle the only thing to do with the hands is get down (and only once the horse has slowed)
                if (horse.Speed < 2.5f) hud.ShowPrompt("DISMOUNT", Dismount); else hud.HidePrompt();
                return;
            }
            // The door comes first: standing at the house, nothing else (a keepsake, a burnt tree, a horse) may hide the way in.
            // (the bot, which plays like a player, got stuck in front of the door on "TOUCH THE BURNED TREE" until this was changed)
            if (MissionState.Stage == MissionStage.FindHouse && HouseDistance() < interactRange + 1.6f) { hud.ShowPrompt("ENTER HOUSE", EnterHouse); return; }
            var npc = NearestTalkable();
            var cit = NearestCitizen(npc != null ? npc.FlatDistance : interactRange);
            if (cit != null) { hud.ShowPrompt("TALK", () => TalkTo(cit)); return; }
            if (npc != null) { hud.ShowPrompt("TALK", () => Talk(npc)); return; }
            var item = NearestWorldItem();
            if (item != null) { hud.ShowPrompt(item.label, () => Interact(item)); return; }
            var ride = NearestHorse();
            if (ride != null) { hud.ShowPrompt("RIDE", () => MountHorse(ride)); return; }
            if (MissionState.Stage == MissionStage.FindHouse && HouseDistance() < interactRange + 1.6f) { hud.ShowPrompt("ENTER HOUSE", EnterHouse); return; }       // (the new porch keeps him 3.1 m off the wall: 3.2 left no margin)
            hud.HidePrompt();
            if (MissionState.Stage == MissionStage.HouseFound && silas != null && silas.gameObject.activeInHierarchy)
            {
                Vector3 d = silas.transform.position - player.position; d.y = 0f;
                if (d.magnitude < silasRange) FaceSilas();
            }
        }

        // ------------------------------------------------------------------ the valley: places, clues, the camp, street life
        private static readonly (string flag, Vector3 at, float r, string line)[] PlaceList =
        {
            ("place_crossroads", WorldLayout.Crossroads, 9f, "The crossroads. North to the Hollis farm, east to the river. The board for the west road has been torn off."),
            ("place_farm", WorldLayout.Farm, 12f, "The Hollis farm. Burned, like the stories said. The windmill still turns when it feels like it."),
            ("place_bridge", WorldLayout.Bridge, 10f, "The river crossing. The river has been dry for years."),
            ("place_forest", new Vector3(5f, 0f, 127f), 8f, "The pines close in. A footpath, hardly wider than a boot."),
            ("place_burnt_tree", WorldLayout.BurntTree, 8f, "A great tree, burned black. The scorch on the ground has never grown over."),
            ("place_well", WorldLayout.Well, 8f, "An old well. You drew water here as a boy. The rope is gone."),
        };

        /// <summary>Coming to a landmark for the first time: one line about it, and the game remembers Jack got this far.</summary>
        private void Places()
        {
            foreach (var p in PlaceList)
            {
                if (MissionState.Has(p.flag)) continue;
                Vector3 d = p.at - player.position; d.y = 0f; if (d.magnitude > p.r) continue;
                MissionState.SetFlag(p.flag); hud.Bark("", p.line, 5f); MissionNpc.QuietUntil = Time.time + 4f;
                if (!MissionNpc.AreaAlert) MissionState.SaveCheckpoint(player.position, player.eulerAngles.y);
                if (p.flag == "place_crossroads") StartCoroutine(DistantShot());
            }
            if (MissionState.Stage == MissionStage.FindHouse && !MissionState.Has("saw_house_m01"))
            {
                Vector3 d = WorldLayout.HouseDoor - player.position; d.y = 0f;
                if (d.magnitude < 13f)
                {
                    // no cutscene: Jack simply sees it, and the game gives the moment a breath
                    MissionState.SetFlag("saw_house_m01"); MissionState.SaveCheckpoint(player.position, player.eulerAngles.y);
                    hud.Glow(); Ambience.Whistle(0.55f); FaceCam.Flash(7f); hud.SetObjective("The Miller place. Go to the door");
                    hud.Bark("", "First the roof, grey through the pines. Then the porch Pa built, one step still missing. Twelve years. It is still standing.", 8f);
                    MissionNpc.QuietUntil = Time.time + 8f;
                    var fc = player.GetComponent<FaceController>(); if (fc != null) fc.Flash(FaceController.Mood.Sad, 6f);
                }
            }
        }

        private IEnumerator DistantShot()
        {
            yield return new WaitForSeconds(2.5f);
            if (MissionNpc.Lethal || InInterior) yield break;
            JackGun.PlayShot(player.position + new Vector3(-30f, 0f, 14f), 0.25f);
            if (birds != null) birds.Play();
            yield return new WaitForSeconds(0.8f);
            hud.Bark("", "A shot, far off to the west. Birds lift out of the trees. Nobody in this valley looks up.", 5f);
        }

        private bool CampAlive(out MissionNpc any, out bool aware)
        {
            any = null; aware = false;
            foreach (var o in ExtraOutlaws) if (o.group == "Camp" && !o.IsDead) { any = o; if (o.State != Awareness.Idle) aware = true; }
            return any != null;
        }

        /// <summary>The camp: walking in is a provocation (one warning, then they come for him); lying low nearby lets Jack overhear them.</summary>
        private void Camp()
        {
            Vector3 d = WorldLayout.Camp - player.position; d.y = 0f; float dist = d.magnitude;
            if (dist > 20f) { campTimer = 0f; campWarned = false; eavesdrop = 0f; return; }
            if (!CampAlive(out var man, out bool aware)) return;
            if (aware && !MissionNpc.AreaAlert)
            {
                if (!campWarned) { campWarned = true; hud.Bark(man.npcName, "This is Kane's camp. Turn around and walk, stranger.", 4f); MissionNpc.QuietUntil = Time.time + 4f; }
                campTimer += Time.deltaTime;
                if (campTimer > 6f || dist < 4.5f)
                {
                    campTimer = 0f; MissionState.SetFlag("trespassed_camp_m01");
                    hud.Bark(man.npcName, "Told you once. Get him!", 3f);
                    foreach (var o in ExtraOutlaws) if (o.group == "Camp") o.RaiseAlert();
                }
            }
            else campTimer = Mathf.Max(0f, campTimer - Time.deltaTime);
            if (!aware && !eavesdropping && PlayerCrouched && dist < 13f && !MissionState.Has("clue_camp") && !MissionNpc.AreaAlert)
            {
                eavesdrop += Time.deltaTime;
                if (eavesdrop > 2f) StartCoroutine(Eavesdrop());
            }
            else if (!eavesdropping) eavesdrop = 0f;
        }

        private IEnumerator Eavesdrop()
        {
            eavesdropping = true;
            (string who, string line)[] talk =
            {
                ("Outlaw", "...every Sunday I ride up past the old well and look at an empty house. For what?"),
                ("Kane's man", "For Kane. He wants to know the day anybody walks through that door behind the rocks."),
                ("Outlaw", "Nobody's coming. Old man Miller is in the ground by that well. I've seen the crosses."),
            };
            foreach (var t in talk)
            {
                hud.Bark(t.who, t.line, 4.2f); MissionNpc.QuietUntil = Time.time + 4.5f;
                float end = Time.time + 4.2f;
                while (Time.time < end)
                {
                    Vector3 d = WorldLayout.Camp - player.position; d.y = 0f;
                    CampAlive(out _, out bool aware);
                    if (!PlayerCrouched || d.magnitude > 15f || aware || MissionNpc.AreaAlert) { hud.Bark("", "You lost the thread of it. Stay low and close to hear them.", 3f); eavesdropping = false; eavesdrop = 0f; yield break; }
                    yield return null;
                }
            }
            eavesdropping = false;
            FoundClue("clue_camp", "The house is behind rocks, past the old well, and Kane has it watched.");
        }

        /// <summary>A clue to the house: the search area on the map tightens and the game saves.</summary>
        public void FoundClue(string flag, string note)
        {
            if (MissionState.Has(flag)) return;
            MissionState.SetFlag(flag);
            if (MissionState.Stage == MissionStage.FindHouse && !MissionState.Has("saw_house_m01")) hud.SetObjective(MissionState.Objective(MissionState.Stage));
            if (!MissionNpc.AreaAlert) MissionState.SaveCheckpoint(player.position, player.eulerAngles.y);
            hud.Bark("", "Clue " + Mathf.Min(MissionState.ClueCount, 3) + "/3: " + note + " The map narrows.", 5.5f);
            MissionNpc.QuietUntil = Time.time + 5f;
        }

        private Townsfolk Citizen(string id) { foreach (var t in Townsfolk.All) if (t != null && t.id == id) return t; return null; }
        private IEnumerator Lines(params (string who, string line, float t)[] lines)
        {
            foreach (var l in lines) { if (MissionNpc.Lethal) yield break; hud.Bark(l.who, l.line, l.t); MissionNpc.QuietUntil = Time.time + l.t; yield return new WaitForSeconds(l.t); }
        }

        /// <summary>Small things that happen in town whether Jack cares or not.</summary>
        private void StreetLife()
        {
            if (MissionNpc.AreaAlert || !WorldLayout.InTown(player.position)) return;
            var gus = Citizen("gus"); var billy = Citizen("billy");
            if (!MissionState.Has("event_saloon") && gus != null && billy != null && gus.Talkable && billy.Talkable && gus.FlatDistance < 9f)
            {
                MissionState.SetFlag("event_saloon");
                StartCoroutine(Lines(("Kid Billy", "That's the third ace tonight, Gus. Three!", 2.6f), ("Gus", "Then quit playing against Kane's boys with my cards.", 3f), ("", "They see you. The talk on the porch stops.", 3f)));
            }
            var clara = Citizen("clara");
            if (!MissionState.Has("event_harass") && clara != null && clara.Talkable && clara.FlatDistance < 20f)
                foreach (var o in outlaws)
                    if (o != null && !o.IsDead && o.State == Awareness.Idle && Vector3.Distance(o.transform.position, clara.transform.position) < 4.5f)
                    {
                        MissionState.SetFlag("event_harass"); clara.HurryUntil = Time.time + 9f;
                        StartCoroutine(Lines((o.npcName, "Where you off to, girl? Kane never said you could walk this street.", 3.4f), ("Clara", "Let me by. Please.", 2.2f), ("", "Nobody on the porches moves. Nobody ever does.", 3.2f)));
                        break;
                    }
        }

        /// <summary>People far from Jack are neither drawn nor animated.</summary>
        private void Cull()
        {
            cullTimer -= Time.deltaTime; if (cullTimer > 0f) return; cullTimer = 0.3f;
            var cam = Camera.main; Vector3 eye = cam != null ? cam.transform.position : player.position;
            var tpc = cam != null ? cam.GetComponent<ThirdPersonCamera>() : null;
            float far = PeopleDrawDistance * (1f + (tpc != null ? tpc.Zoom : 0f) * 1.3f);      // zoomed in, people are drawn out to where the lens can pick them out
            foreach (var o in AllOutlaws) SetVisible(o.gameObject, eye, far);
            if (silas != null) SetVisible(silas.gameObject, eye, far);
            foreach (var t in Townsfolk.All) if (t != null && !t.Indoors) SetVisible(t.gameObject, eye, far);
        }
        public const float PeopleDrawDistance = 65f;
        private static void SetVisible(GameObject g, Vector3 eye, float far)
        {
            if (!g.activeInHierarchy) return;
            bool near = (g.transform.position - eye).sqrMagnitude < far * far;
            var r = g.GetComponentInChildren<SkinnedMeshRenderer>(true); if (r == null || r.enabled == near) return;
            foreach (var x in g.GetComponentsInChildren<Renderer>(true)) x.enabled = near;
            var a = g.GetComponentInChildren<Animator>(true); if (a != null) a.enabled = near;
        }

        // ------------------------------------------------------------------ citizens
        public void TalkTo(Townsfolk who)
        {
            if (who == null || Busy) return;
            if (who.Scared) { hud.Say(who.displayName, who.scaredLine); return; }
            if (MissionJobs.Shunned(who)) { hud.Say(who.displayName, "They say you have been shooting men in the street. I have people to think of. Don't stand near me."); return; }
            if (MissionState.Has("met_" + who.id)) MissionState.SetFlag("met_" + who.id + "_once");       // a second conversation: he knows Jack a little now
            MissionState.SetFlag("met_" + who.id);
            if (who.options == null || who.options.Length == 0) { hud.Say(who.displayName, who.greeting); return; }
            var jobs = MissionJobs.Instance; string offer = jobs != null ? jobs.Offer(who) : null;
            var options = (string[])who.options.Clone(); if (offer != null && options.Length >= 3) options[2] = offer;
            hud.Ask(who.displayName, who.greeting, options, i =>
            {
                if (offer != null && i == 2) { hud.Say(who.displayName, jobs.Take(who)); return; }
                string clue = null;
                if (i < who.flags.Length) foreach (var f in who.flags[i].Split(';')) if (f.Length > 0) { if (f.StartsWith("clue_")) clue = f; else MissionState.SetFlag(f); }
                hud.Say(who.displayName, Reply(who, i), () => { if (clue != null) FoundClue(clue, ClueNote(clue)); });
            });
        }

        private string Reply(Townsfolk who, int i)
        {
            if (who.id == "martha" && i == 0)
            {
                // the widow watches the road from her porch: she knows where Kane's riders are right now
                float near = 999f;
                foreach (var o in ExtraOutlaws) if (o.group == "Road" && !o.IsDead) near = Mathf.Min(near, Vector3.Distance(o.transform.position, WorldLayout.Crossroads));
                return near < 30f ? "Two of Kane's riders walk the north road. They are at the crossroads this minute. Wait a little, then go."
                     : near < 900f ? "Kane's riders walk the north road, but they are away up it now. Go quick and go quiet, and step off the road when you see them."
                     : "The road is empty now. God forgive whoever emptied it.";
            }
            return i < who.replies.Length ? who.replies[i] : "...";
        }
        private static string ClueNote(string flag)
        {
            switch (flag)
            {
                case "clue_josiah": return "North, past the broken windmill, where the road gives out. Look for the tree the fire took.";
                case "clue_hunter": return "A man goes up behind the rock ridge, north-west of the old well.";
                case "clue_clara": return "A cut in the rocks, east side, past the old well.";
                case "clue_graves": return "A footpath runs on north-west from the graves, towards the rocks.";
                default: return "You know a little more about where the house is.";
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
                        MissionState.SetFlag("threatened_outlaw_m01"); MissionJobs.Notice(10f);
                        hud.Say(npc.npcName, "Big mistake. Boys, grab him, and take him alive!", () => { npc.RaiseAlert(); hud.Bark("", "Run! Break line of sight, or lose them in the alleys.", 4f); });
                    }
                });
        }

        /// <summary>An outlaw caught Jack: he is shoved back a few steps where he stands (no teleport), everyone calms down.</summary>
        public void Capture(MissionNpc by)
        {
            if (Busy) return;
            if (horse != null) Dismount();          // pulled out of the saddle
            StartCoroutine(CaptureRoutine(by));
        }

        private IEnumerator CaptureRoutine(MissionNpc by)
        {
            Busy = true; MissionState.SetFlag("captured_m01");
            hud.HidePrompt();
            hud.Say(by.npcName, "Kane wants you breathing, Jack. Not today. Get him out of here.");
            while (hud.DialogueOpen) yield return null;
            // shoved away from the man who grabbed him; the CharacterController keeps him out of walls
            Vector3 away = player.position - by.transform.position; away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -player.forward;
            var pcc = player.GetComponent<CharacterController>();
            if (pcc != null && pcc.enabled) pcc.Move(away * 2.8f); else player.position += away * 2.8f;
            foreach (var o in AllOutlaws) if (!MissionState.Dead.Contains(o.name)) o.ResetToHome();
            campTimer = 0f; campWarned = false;
            MissionNpc.ClearAlert();
            MissionNpc.QuietUntil = Time.time + 5f;
            hud.Bark("", "He shoved you back. They only come for you if you threaten them or shoot.", 4.5f);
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
            hud.Say("", "The door has swollen in its frame. You put your shoulder to it, the way Pa did, and it gives. Dust on everything. Soot on every wall, one roof beam burned black. Home. Look around.");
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
            it.Done = true;
            bool clue = it.flag.StartsWith("clue_");
            if (!clue && it.flag.Length > 0) MissionState.SetFlag(it.flag);
            if (it.memory) { hud.Glow(); Ambience.Whistle(0.3f); FaceCam.Flash(5f); var fc = player.GetComponent<FaceController>(); if (fc != null) fc.Flash(FaceController.Mood.Sad, 4f); }
            string text = it.line;
            if (it.id == "wagon" && !MissionState.Has("lied_to_m01")) text = text.Replace(" Nothing here about any house: whoever sent you east wanted you out of the way.", " Nothing here about any house.");
            if (it.keepsake && MissionJobs.Instance != null) MissionJobs.Instance.FoundKeepsake();
            if (it.flag == "jobdone_martha") { MissionJobs.Notice(-15f); hud.Bark("", "Done (" + MissionJobs.JobsDone + "/4): the widow's letter is with Ruth.", 5f); }
            hud.Say(it.memory ? "Jack remembers" : "", text, () => { if (clue) FoundClue(it.flag, ClueNote(it.flag)); else if (InInterior) CheckHouseDone(); });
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
            Vector3 rp = MissionState.HasHouseReturn ? MissionState.HouseReturn : WorldLayout.HouseDoor;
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

        public void OnJackFired() { MissionState.SetFlag("fired_in_town_m01"); if (WorldLayout.InTown(player.position)) MissionJobs.Notice(12f); }

        public void OnOutlawKilled(MissionNpc n)
        {
            hud.Bark("", "One of Kane's men is down.", 2.5f);
            MissionJobs.Notice(WorldLayout.InTown(n.transform.position) ? 25f : 10f);
            foreach (var o in outlaws) if (o != null && !o.IsDead) return;
            foreach (var o in ExtraOutlaws) if (!o.IsDead && (o.State == Awareness.Pursuing || o.State == Awareness.Shooting)) return;   // the fight is not over yet
            if (MissionState.Has("cleared_gang_m01")) return;
            MissionNpc.ClearAlert(); MissionState.SetFlag("cleared_gang_m01");
            MissionState.SaveCheckpoint(player.position, player.eulerAngles.y);   // checkpoint: the encounter is over
            hud.Bark("", "The street goes quiet. Checkpoint saved.", 3.5f);
        }

        /// <summary>Back to full health (the owner's menu).</summary>
        public void HealFull() { if (JackDead) return; JackHealth = MaxHealth; hud.SetHealth(1f); }

        public void DamageJack(float amount)
        {
            if (JackDead || Busy) return;
            if (amount > 0f && DevMenu.Invincible) return;                 // the owner's "cannot die" switch
            lastHurt = Time.time; FaceCam.Flash(1.8f);
            { var lc = player != null ? player.GetComponent<ProceduralLocomotion>() : null; if (lc != null) lc.Flinch(amount / 12f); } Haptics.Pulse(Mathf.RoundToInt(Mathf.Lerp(40f, 90f, amount / 20f)), 230);
            JackHealth = Mathf.Max(0f, JackHealth - amount);
            hud.SetHealth(JackHealth / MaxHealth); hud.Flash();
            if (player != null) { var fc = player.GetComponent<FaceController>(); if (fc != null) fc.Flash(FaceController.Mood.Fear, 0.9f); }
            if (JackHealth <= 0f) StartCoroutine(DeathRoutine());
        }

        private IEnumerator DeathRoutine()
        {
            if (horse != null) Dismount();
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
            foreach (var t in Townsfolk.All) if (t != null) t.Calm();
            foreach (var o in AllOutlaws)
            {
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
            if (horse != null) Dismount();
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
        }
    }
}
