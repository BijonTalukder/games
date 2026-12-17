using UnityEngine;

namespace LastDraw
{
    public enum Awareness { Idle, Suspicious, Warned, Pursuing, Shooting, Dead }

    /// <summary>
    /// Mission 01 townsperson / outlaw. Individual awareness: one outlaw noticing Jack does not alert the others;
    /// only a threat (talk option) or a gunshot raises the shared area alert. While Jack has not fired, outlaws only warn,
    /// pursue and restrain him (Kane wants him alive). Once Jack shoots, they shoot back (Lethal).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class MissionNpc : MonoBehaviour
    {
        public string npcName = "Outlaw";
        public bool isOutlaw = true;
        /// <summary>Town, Road or Camp: who stands with whom.</summary>
        public string group = "Town";
        /// <summary>Patrol: walks these points back and forth while nothing is wrong.</summary>
        public Vector3[] route = new Vector3[0];
        public bool sits;
        /// <summary>His own horse, if he has one tied up nearby: he rides it when Jack is on horseback or far ahead.</summary>
        public Horse horse;
        private Horse riding;
        public bool Riding => riding != null;

        private void SwingUp()
        {
            LeaveCover(); riding = horse; cc.enabled = false;
            transform.SetParent(horse.Seat, false); transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity;
            if (body != null) { body.Sitting = true; body.Crouched = false; }
            horse.MountNpc(transform);
        }
        /// <summary>Gets down (or falls off, if he is dead) on the horse's left side.</summary>
        private void Unseat()
        {
            if (riding == null) return; var h = riding; riding = null; h.Dismount();
            Vector3 spot = h.transform.position - h.transform.right * 1.2f; spot.y = h.transform.position.y;
            transform.SetParent(null, true); transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, h.transform.eulerAngles.y, 0f));
            if (body != null) body.Sitting = false;
            if (!IsDead) cc.enabled = true;
        }
        /// <summary>On foot and he needs speed: run for the horse. True while he is busy with that.</summary>
        private bool GoForHorse(MissionDirector dir)
        {
            if (horse == null || riding != null || horse.Mounted) return false;
            if (!(dir.IsMounted || FlatDistance > 16f)) return false;
            Vector3 d = horse.transform.position - transform.position; d.y = 0f;
            if (d.magnitude > 70f) return false;
            if (d.magnitude < 2.0f) { SwingUp(); return true; }
            LeaveCover(); SetCrouch(false); steer.Move(cc, transform, d, pursueSpeed * 1.3f, d.magnitude);
            return true;
        }
        /// <summary>In the saddle after Jack: close the distance at a gallop; with guns out, rein in at pistol range and fire.</summary>
        private void RideAfter(MissionDirector dir, Vector3 to)
        {
            bool lethal = State == Awareness.Shooting;
            float stop = lethal ? 9f : 2.6f;
            if (!lethal && FlatDistance < 3.2f && riding.Speed < 2.5f) { Unseat(); return; }        // down to lay hands on him
            float speed = FlatDistance > stop + 10f ? riding.GallopSpeed * 0.92f : FlatDistance > stop ? 5f : 0f;
            riding.Drive(to, speed);
            if (!lethal) return;
            shotTimer -= Time.deltaTime;
            if (FlatDistance <= shootRange + 3f && shotTimer <= 0f && HasLineOfSight(dir)) { shotTimer = shootInterval * Random.Range(1.0f, 1.6f); Shoot(dir); }
        }
        [SerializeField] private float noticeRange = 9f, warnRange = 3.5f, restrainRange = 1.5f, pursueSpeed = 4f, giveUpRange = 20f;
        [SerializeField] private float grabTime = 1.0f, runningSpeed = 3.6f;
        [SerializeField] private float maxHealth = 3f, shootRange = 13f, shootInterval = 1.9f, shotDamage = 9f, baseAccuracy = 0.38f;

        public static bool AreaAlert { get; private set; }
        /// <summary>True once Jack has fired a shot: outlaws then use lethal force.</summary>
        public static bool Lethal { get; private set; }
        public static void ClearAlert() { AreaAlert = false; Lethal = false; alertEpoch++; }
        /// <summary>Where the trouble is and how far it carries: only outlaws inside this radius join in. A shout carries 30 m, a gunshot 55 m.</summary>
        public static Vector3 AlertPos { get; private set; }
        public static float AlertRadius { get; private set; }
        private static int alertEpoch; private int heardEpoch = -1;
        /// <summary>This man has heard the current alarm.</summary>
        public bool Heard => heardEpoch == alertEpoch && (AreaAlert || Lethal);
        public const float ShoutRadius = 30f, GunshotRadius = 55f;
        /// <summary>Nobody barks before this time, so a hint on screen is not replaced at once.</summary>
        public static float QuietUntil;
        public static void SetLethal() { var d = MissionDirector.Instance; SetLethal(d != null && d.Player != null ? d.Player.position : AlertPos); }
        public static void SetLethal(Vector3 at) { Lethal = true; AreaAlert = true; AlertPos = at; AlertRadius = GunshotRadius; }

        public Awareness State { get; private set; } = Awareness.Idle;
        public float FlatDistance { get; private set; } = 999f;
        public float Health { get; private set; }
        public bool IsDead => State == Awareness.Dead;
        public float AccuracyOverride = -1f;     // tests

        private Vector3 home; private Quaternion homeRot;
        private CharacterController cc;
        private Transform head, model;
        private float headBlend;
        private float warnTimer, farTimer, barkCooldown, grabTimer, shotTimer, peekTimer;
        private CoverPoint cover;
        private bool peeking;
        private readonly NpcSteer steer = new NpcSteer(); private int leg, legStep = 1; private float routeWait;
        public Vector3 Home => home;
        /// <summary>He sees what is in front of him: half the width of his field of view, in degrees.</summary>
        public const float ViewHalfAngle = 90f;
        private Vector3 distractAt; private float distractUntil = -1f;
        public bool Distracted => Time.time < distractUntil && State == Awareness.Idle;
        /// <summary>How far he would notice Jack right now: less if Jack keeps low, at night, in dust, and almost nothing if Jack is down in a bush.</summary>
        public float NoticeRangeNow(MissionDirector dir) => noticeRange * (dir.PlayerCrouched ? 0.42f : 1f) * DayCycle.Sight * (dir.PlayerHidden ? 0.15f : 1f);
        /// <summary>In range and in front of him; or so close he hears a breath; or Jack is sprinting, which anybody hears.</summary>
        private bool Sees(MissionDirector dir, Vector3 to)
        {
            if (FlatDistance < 2.0f && !dir.PlayerHidden) return true;
            if (dir.PlayerSpeed > 5.8f && !dir.IsMounted && FlatDistance < noticeRange * 0.8f) return true;
            if (dir.IsMounted && dir.PlayerSpeed > 3f && FlatDistance < noticeRange) return true;        // hooves
            return FlatDistance < NoticeRangeNow(dir) && Vector3.Angle(transform.forward, to) < ViewHalfAngle;
        }
        /// <summary>A stone lands, a bottle breaks: a man who suspects nothing goes to look.</summary>
        public void Distract(Vector3 at)
        {
            if (IsDead || riding != null || !(State == Awareness.Idle || State == Awareness.Suspicious)) return;
            State = Awareness.Idle; distractAt = at; distractUntil = Time.time + 9f;
            var d = MissionDirector.Instance; if (d != null) Say(d, "What was that?");
        }
        /// <summary>A new post: he leaves where he was and goes to stand there (on his horse, if it is a long way).</summary>
        public void Rehome(Vector3 p) { home = p; route = new Vector3[0]; sits = false; }
        public int ShotsFired { get; private set; }
        private float stagger; private Transform chest;
        /// <summary>1 when a bullet has just struck him: he is thrown back and bends over it for a moment.</summary>
        public float Stagger => stagger;
        public bool LastShotBlocked { get; private set; }
        /// <summary>Centre of the head, for shots (the head bone when the body is animated).</summary>
        public Vector3 HeadPoint
        {
            get
            {
                if (head == null) { var a = GetComponentInChildren<Animator>(); if (a != null && a.isHuman) head = a.GetBoneTransform(HumanBodyBones.Head); }
                return head != null ? head.position + Vector3.up * 0.09f : transform.position + Vector3.up * 1.62f;
            }
        }

        /// <summary>False while crouched behind cover: Jack's shots hit the cover instead.</summary>
        public bool Exposed => State != Awareness.Dead && (cover == null || peeking || FlatDistanceToCover() > 0.9f);
        public bool InCover => cover != null && !Exposed;
        private float FlatDistanceToCover() { if (cover == null) return 999f; var d = cover.StandingSpot(MissionDirector.Instance.Player.position) - transform.position; d.y = 0f; return d.magnitude; }

        private void Awake()
        {
            cc = GetComponent<CharacterController>(); home = transform.position; homeRot = transform.rotation; Health = maxHealth;
            model = transform.childCount > 0 ? transform.GetChild(0) : null;
            body = GetComponent<LocomotionAnimator>(); if (model != null) modelScale = model.localScale;
            FaceController.Ensure(gameObject);
            if (route != null && route.Length > 1) leg = 1;      // a patrol sets off at once
        }

        private LocomotionAnimator body; private Vector3 modelScale = Vector3.one;
        private bool ClipPoses => body != null && body.HasPoseClips;

        public void ResetToHome()
        {
            Unseat();
            if (body != null) { body.Dead = false; body.Crouched = false; }
            cc.enabled = true; transform.SetPositionAndRotation(home, homeRot);
            if (model != null) { model.localPosition = Vector3.zero; model.localRotation = Quaternion.Euler(0f, 180f, 0f); }
            State = Awareness.Idle; warnTimer = farTimer = grabTimer = 0f; Health = maxHealth; LeaveCover();
            gameObject.SetActive(true);
        }

        public void RaiseAlert() { if (!AreaAlert || !Lethal) { AlertPos = transform.position; AlertRadius = Mathf.Max(Lethal ? AlertRadius : 0f, ShoutRadius); } AreaAlert = true; heardEpoch = alertEpoch; if (State != Awareness.Pursuing && State != Awareness.Shooting && isOutlaw && !IsDead) State = Awareness.Pursuing; }
        public void Provoke() { if (isOutlaw && !IsDead) { heardEpoch = alertEpoch; State = Awareness.Pursuing; } }

        /// <summary>A shot from Jack lands. Returns true if this hit killed him.</summary>
        public bool TakeHit(float damage = 1f)
        {
            if (IsDead || !isOutlaw) return false;
            if (!Exposed) { SetLethal(); heardEpoch = alertEpoch; return false; }   // the shot hits the cover
            Health -= damage;
            SetLethal(); heardEpoch = alertEpoch;
            if (Health > 0f) { State = Awareness.Shooting; stagger = 1f; var fc = GetComponent<FaceController>(); if (fc != null) fc.Flash(FaceController.Mood.Fear, 0.7f); return false; }
            Die(); return true;
        }

        private void Die()
        {
            SetDeadSilently();
            MissionState.Dead.Add(name); MissionState.SetFlag("killed_outlaw_m01");
            var dir = MissionDirector.Instance; if (dir != null) dir.OnOutlawKilled(this);
        }

        /// <summary>Lies on the ground without touching the story flags (used when a checkpoint is restored with this outlaw already dead).</summary>
        public void SetDeadSilently()
        {
            Unseat(); LeaveCover(); State = Awareness.Dead; cc.enabled = false;
            if (ClipPoses) { body.Dead = true; body.Crouched = false; }      // the dying clip lays him down
            else if (model != null) { model.localRotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-88f, 0f, 0f); model.localPosition = new Vector3(0f, 0.18f, 0f); }
        }

        private void Update()
        {
            var dir = MissionDirector.Instance;
            if (dir == null || dir.Player == null || !isOutlaw || IsDead) return;
            Vector3 to = dir.Player.position - transform.position; to.y = 0f;
            FlatDistance = to.magnitude;
            barkCooldown -= Time.deltaTime;

            // while Jack is talking (or being hauled off) nobody escalates: the conversation must not turn into an ambush
            if (body != null) body.Sitting = sits && State == Awareness.Idle && FlatTo(home) < 0.5f;
            if (dir.Busy || (dir.Hud != null && dir.Hud.DialogueOpen)) { if (FlatDistance < 12f) Face(to); return; }

            // trouble is local: a shout or a shot only reaches the men close enough to hear it
            if ((AreaAlert || Lethal) && heardEpoch != alertEpoch && (transform.position - AlertPos).sqrMagnitude < AlertRadius * AlertRadius) heardEpoch = alertEpoch;
            if (Heard && State != Awareness.Pursuing && State != Awareness.Shooting) State = Lethal ? Awareness.Shooting : Awareness.Pursuing;
            if (Lethal && Heard && State == Awareness.Pursuing) State = Awareness.Shooting;

            switch (State)
            {
                case Awareness.Idle:
                    // a man who keeps low and quiet gets much closer before he is noticed
                    if (Sees(dir, to)) { distractUntil = -1f; State = Awareness.Suspicious; Say(dir, group == "Camp" ? "Hold it. This is Kane's camp." : "Don't know that face."); }
                    else if (Time.time < distractUntil)
                    {   // a noise: he walks over to look at it, with his back to wherever Jack is
                        Vector3 dn = distractAt - transform.position; dn.y = 0f;
                        if (dn.magnitude > 1.4f) steer.Move(cc, transform, dn, 1.7f, dn.magnitude); else Face(dn);
                    }
                    else IdleRoutine();
                    break;
                case Awareness.Suspicious:
                    if (riding != null) { IdleRoutine(); break; }
                    Face(to);
                    if (FlatDistance > noticeRange + 4f) State = Awareness.Idle;
                    else if (FlatDistance < warnRange) { State = Awareness.Warned; warnTimer = 2f; Say(dir, "That's close enough, stranger."); }
                    break;
                case Awareness.Warned:
                    Face(to); warnTimer -= Time.deltaTime;
                    // coming close, even at a run, is never an attack: Jack talks and walks on. Only a threat or a shot starts trouble.
                    if (warnTimer <= 0f || FlatDistance > warnRange * 1.6f) State = Awareness.Suspicious;
                    break;
                case Awareness.Pursuing:
                    if (riding != null) { RideAfter(dir, to); GiveUpCheck(dir); break; }
                    if (GoForHorse(dir)) { GiveUpCheck(dir); break; }
                    Face(to);
                    if (FlatDistance <= restrainRange) { grabTimer += Time.deltaTime; if (grabTimer >= grabTime) { grabTimer = 0f; dir.Capture(this); return; } }
                    else grabTimer = Mathf.Max(0f, grabTimer - Time.deltaTime * 2f);
                    steer.Move(cc, transform, to, pursueSpeed, FlatDistance);
                    GiveUpCheck(dir);
                    break;
                case Awareness.Shooting:
                    if (riding != null) { RideAfter(dir, to); GiveUpCheck(dir); break; }
                    if (GoForHorse(dir)) { GiveUpCheck(dir); break; }
                    Face(to);
                    if (cover == null) cover = dir.ClaimCover(this, shootRange);
                    if (cover != null) { CoverFight(dir, to); GiveUpCheck(dir); break; }
                    bool los = HasLineOfSight(dir);
                    if (FlatDistance > shootRange || !los) steer.Move(cc, transform, to, pursueSpeed, FlatDistance);   // no cover left: close in until he can see Jack
                    shotTimer -= Time.deltaTime;
                    if (los && FlatDistance <= shootRange && shotTimer <= 0f) { shotTimer = shootInterval * Random.Range(0.8f, 1.3f); Shoot(dir); }
                    GiveUpCheck(dir);
                    break;
            }
        }

        private float FlatTo(Vector3 p) { p -= transform.position; p.y = 0f; return p.magnitude; }

        /// <summary>Nothing is wrong: walk the patrol, or go back to his post and stand (or sit) there.</summary>
        private void IdleRoutine()
        {
            if (riding != null)
            {   // it is over: ride back to his post and get down
                Vector3 back = home - transform.position; back.y = 0f;
                if (back.magnitude < 3f) { if (riding.Speed < 1f) Unseat(); return; }
                riding.Drive(back, back.magnitude > 12f ? 5f : 2.3f); return;
            }
            if (route != null && route.Length > 1)
            {
                Vector3 d = route[leg] - transform.position; d.y = 0f;
                if (d.magnitude < 0.7f)
                {
                    routeWait += Time.deltaTime; if (routeWait < (leg == 0 || leg == route.Length - 1 ? 4f : 0.2f)) return;
                    routeWait = 0f; if (leg + legStep < 0 || leg + legStep >= route.Length) legStep = -legStep; leg += legStep; return;
                }
                steer.Move(cc, transform, d, 1.45f, d.magnitude); return;
            }
            Vector3 h = home - transform.position; h.y = 0f;
            if (h.magnitude > 35f && horse != null && !horse.Mounted)
            {   // a long way to go: fetch the horse
                Vector3 hd = horse.transform.position - transform.position; hd.y = 0f;
                if (hd.magnitude < 70f) { if (hd.magnitude < 2f) SwingUp(); else steer.Move(cc, transform, hd, 2.4f, hd.magnitude); return; }
            }
            if (h.magnitude > 0.6f) steer.Move(cc, transform, h, 1.6f, h.magnitude);
            else transform.rotation = Quaternion.Slerp(transform.rotation, homeRot, 3f * Time.deltaTime);
        }

        /// <summary>Run to the cover, crouch behind it, stand up for a moment to fire, crouch again.</summary>
        private void CoverFight(MissionDirector dir, Vector3 toJack)
        {
            Vector3 spot = cover.StandingSpot(dir.Player.position); Vector3 d = spot - transform.position; d.y = 0f;
            if (d.magnitude > 0.5f) { peeking = false; steer.Move(cc, transform, d, pursueSpeed * 1.25f, d.magnitude); SetCrouch(false); return; }
            peekTimer -= Time.deltaTime;
            if (peekTimer <= 0f)
            {
                peeking = !peeking;
                peekTimer = peeking ? 1.1f : Random.Range(1.4f, 2.4f);
                if (peeking) { shotTimer = 0.45f; }
            }
            SetCrouch(!peeking);
            if (peeking) { shotTimer -= Time.deltaTime; if (shotTimer <= 0f) { shotTimer = 99f; Shoot(dir); } }
        }

        private void SetCrouch(bool crouched)
        {
            if (model == null || IsDead) return;
            if (ClipPoses) { body.Crouched = crouched; return; }           // real crouch clip instead of squashing the model
            model.localScale = new Vector3(1f, Mathf.MoveTowards(model.localScale.y, crouched ? 0.68f : 1f, Time.deltaTime * 4f), 1f);
        }

        private void LeaveCover()
        {
            if (cover != null && cover.Taken == this) cover.Taken = null;
            cover = null; peeking = false; peekTimer = 0f;
            if (ClipPoses) body.Crouched = false; else if (model != null) model.localScale = Vector3.one;
        }

        private void GiveUpCheck(MissionDirector dir)
        {
            farTimer = FlatDistance > giveUpRange ? farTimer + Time.deltaTime : 0f;
            if (farTimer > 6f) { State = Awareness.Suspicious; farTimer = 0f; if (!AnyAggressor()) ClearAlert(); Say(dir, "Lost him. Stay sharp."); }
        }

        private bool HasLineOfSight(MissionDirector dir)
        {
            Vector3 from = transform.position + Vector3.up * 1.5f, at = dir.Player.position + Vector3.up * 1.2f;
            return !Physics.Linecast(from, at, out var hit, ~0, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(dir.Player) || dir.IsHisHorse(hit.transform);
        }

        private void Shoot(MissionDirector dir)
        {
            float acc = AccuracyOverride >= 0f ? AccuracyOverride : baseAccuracy * (dir.PlayerCrouched ? 0.55f : 1f) * (dir.PlayerSpeed > 3f ? 0.75f : 1f) * (riding != null ? 0.6f : 1f) * (dir.PlayerSpeed > 7f ? 0.7f : 1f) * Mathf.Lerp(0.5f, 1f, DayCycle.Sight);
            bool hit = Random.value < acc;
            // a bullet cannot go through a wall, a tree or a rock: with something solid in the way it is a miss, whatever the dice say
            Vector3 muzzle = transform.position + Vector3.up * 1.65f, mark = dir.Player.position + Vector3.up * (dir.PlayerCrouched ? 0.6f : 1.1f);
            Vector3 end = hit ? mark : mark + Vector3.up * Random.Range(-1.2f, 1.2f) + transform.right * Random.Range(-0.9f, 0.9f);
            if (Physics.Linecast(muzzle, mark, out var wall, ~0, QueryTriggerInteraction.Ignore) && !wall.transform.IsChildOf(dir.Player) && !wall.transform.IsChildOf(transform) && !dir.IsHisHorse(wall.transform)
                && (cover == null || !wall.transform.IsChildOf(cover.transform)))
            { hit = false; end = wall.point; LastShotBlocked = true; Decals.BulletHole(wall.point, wall.normal); }
            else LastShotBlocked = false;
            ShotsFired++;
            JackGun.Tracer(transform.position + Vector3.up * 1.4f, end, new Color(1f, 0.55f, 0.3f));
            JackGun.PlayShot(transform.position, 0.6f); JackGun.Flash(transform.position + Vector3.up * 1.4f + transform.forward * 0.5f);
            if (body != null) body.Shoot();
            if (hit) dir.DamageJack(shotDamage); else dir.Hud.Bark(npcName, "Missed! Again!", 1.2f);
        }

        /// <summary>Head and neck follow Jack once this person has noticed him (the model has no face bones, so this is the acting we can do).</summary>
        private void LateUpdate()
        {
            var dir = MissionDirector.Instance;
            if (dir == null || dir.Player == null || IsDead) return;
            if (head == null) { var a = GetComponentInChildren<Animator>(); if (a != null && a.isHuman) head = a.GetBoneTransform(HumanBodyBones.Head); if (head == null) return; }
            if (stagger > 0f)
            {
                if (chest == null) { var a = GetComponentInChildren<Animator>(); if (a != null && a.isHuman) chest = a.GetBoneTransform(HumanBodyBones.Spine); }
                float k = Mathf.Sin(Mathf.Clamp01(stagger) * Mathf.PI);
                if (chest != null) chest.rotation = Quaternion.AngleAxis(-26f * k, transform.right) * Quaternion.AngleAxis(14f * k, transform.forward) * chest.rotation;
                if (cc != null && cc.enabled && stagger > 0.6f) cc.Move(-transform.forward * 1.6f * Time.deltaTime);
                stagger = Mathf.MoveTowards(stagger, 0f, Time.deltaTime / 0.45f);
            }
            bool look = (State != Awareness.Idle || !isOutlaw) && FlatDistance < 10f;
            headBlend = Mathf.MoveTowards(headBlend, look ? 1f : 0f, Time.deltaTime / 0.4f);
            if (headBlend < 0.01f) return;
            Vector3 d = dir.Player.position + Vector3.up * 1.55f - head.position;
            float yaw = Mathf.Clamp(Vector3.SignedAngle(transform.forward, Vector3.ProjectOnPlane(d, Vector3.up), Vector3.up), -60f, 60f);
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, -20f, 20f);
            var look3 = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(-pitch, transform.right);
            head.rotation = Quaternion.Slerp(Quaternion.identity, look3, 0.7f * headBlend) * head.rotation;
        }

        private static bool AnyAggressor()
        {
            foreach (var n in FindObjectsByType<MissionNpc>(FindObjectsSortMode.None)) if (!n.IsDead && (n.State == Awareness.Pursuing || n.State == Awareness.Shooting)) return true;
            return false;
        }

        private void Say(MissionDirector dir, string line)
        {
            if (barkCooldown > 0f || dir.Hud == null || Time.time < QuietUntil) return;
            barkCooldown = 4f; dir.Hud.Bark(npcName, line);
        }

        private void Face(Vector3 to)
        {
            if (riding != null) return;         // in the saddle the horse does the turning
            if (to.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 6f * Time.deltaTime);
        }
    }
}
