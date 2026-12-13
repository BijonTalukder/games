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
        [SerializeField] private float noticeRange = 9f, warnRange = 3.5f, restrainRange = 1.5f, pursueSpeed = 4f, giveUpRange = 20f;
        [SerializeField] private float grabTime = 1.0f, runningSpeed = 3.6f;
        [SerializeField] private float maxHealth = 3f, shootRange = 13f, shootInterval = 1.9f, shotDamage = 9f, baseAccuracy = 0.38f;

        public static bool AreaAlert { get; private set; }
        /// <summary>True once Jack has fired a shot: outlaws then use lethal force.</summary>
        public static bool Lethal { get; private set; }
        public static void ClearAlert() { AreaAlert = false; Lethal = false; }
        public static void SetLethal() { Lethal = true; AreaAlert = true; }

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
        }

        private LocomotionAnimator body; private Vector3 modelScale = Vector3.one;
        private bool ClipPoses => body != null && body.HasPoseClips;

        public void ResetToHome()
        {
            if (body != null) { body.Dead = false; body.Crouched = false; }
            cc.enabled = true; transform.SetPositionAndRotation(home, homeRot);
            if (model != null) { model.localPosition = Vector3.zero; model.localRotation = Quaternion.Euler(0f, 180f, 0f); }
            State = Awareness.Idle; warnTimer = farTimer = grabTimer = 0f; Health = maxHealth; LeaveCover();
            gameObject.SetActive(true);
        }

        public void RaiseAlert() { AreaAlert = true; if (State != Awareness.Pursuing && State != Awareness.Shooting && isOutlaw && !IsDead) State = Awareness.Pursuing; }
        public void Provoke() { if (isOutlaw && !IsDead) State = Awareness.Pursuing; }

        /// <summary>A shot from Jack lands. Returns true if this hit killed him.</summary>
        public bool TakeHit(float damage = 1f)
        {
            if (IsDead || !isOutlaw) return false;
            if (!Exposed) { SetLethal(); return false; }   // the shot hits the cover
            Health -= damage;
            SetLethal();
            if (Health > 0f) { State = Awareness.Shooting; return false; }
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
            LeaveCover(); State = Awareness.Dead; cc.enabled = false;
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
            if (dir.Busy || (dir.Hud != null && dir.Hud.DialogueOpen)) { Face(to); return; }
            bool runningAtMe = dir.PlayerSpeed > runningSpeed;

            if ((AreaAlert || Lethal) && State != Awareness.Pursuing && State != Awareness.Shooting) State = Lethal ? Awareness.Shooting : Awareness.Pursuing;
            if (Lethal && State == Awareness.Pursuing) State = Awareness.Shooting;

            switch (State)
            {
                case Awareness.Idle:
                    if (FlatDistance < noticeRange) { State = Awareness.Suspicious; Say(dir, "Don't know that face."); }
                    break;
                case Awareness.Suspicious:
                    Face(to);
                    if (FlatDistance > noticeRange + 4f) State = Awareness.Idle;
                    else if (FlatDistance < warnRange) { State = Awareness.Warned; warnTimer = 2f; Say(dir, "That's close enough, stranger."); }
                    break;
                case Awareness.Warned:
                    Face(to); warnTimer -= Time.deltaTime;
                    if (FlatDistance < warnRange * 0.6f && runningAtMe) { State = Awareness.Pursuing; Say(dir, "Hold it right there!"); }
                    else if (warnTimer <= 0f || FlatDistance > warnRange * 1.6f) State = Awareness.Suspicious;
                    break;
                case Awareness.Pursuing:
                    Face(to);
                    if (FlatDistance <= restrainRange) { grabTimer += Time.deltaTime; if (grabTimer >= grabTime) { grabTimer = 0f; dir.Capture(this); return; } }
                    else grabTimer = Mathf.Max(0f, grabTimer - Time.deltaTime * 2f);
                    cc.SimpleMove(to.normalized * pursueSpeed);
                    GiveUpCheck(dir);
                    break;
                case Awareness.Shooting:
                    Face(to);
                    if (cover == null) cover = dir.ClaimCover(this, shootRange);
                    if (cover != null) { CoverFight(dir, to); GiveUpCheck(dir); break; }
                    bool los = HasLineOfSight(dir);
                    if (FlatDistance > shootRange || !los) cc.SimpleMove(to.normalized * pursueSpeed);   // no cover left: close in until he can see Jack
                    shotTimer -= Time.deltaTime;
                    if (los && FlatDistance <= shootRange && shotTimer <= 0f) { shotTimer = shootInterval * Random.Range(0.8f, 1.3f); Shoot(dir); }
                    GiveUpCheck(dir);
                    break;
            }
        }

        /// <summary>Run to the cover, crouch behind it, stand up for a moment to fire, crouch again.</summary>
        private void CoverFight(MissionDirector dir, Vector3 toJack)
        {
            Vector3 spot = cover.StandingSpot(dir.Player.position); Vector3 d = spot - transform.position; d.y = 0f;
            if (d.magnitude > 0.5f) { peeking = false; cc.SimpleMove(d.normalized * pursueSpeed * 1.25f); SetCrouch(false); return; }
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
            return !Physics.Linecast(from, at, out var hit, ~0, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(dir.Player);
        }

        private void Shoot(MissionDirector dir)
        {
            float acc = AccuracyOverride >= 0f ? AccuracyOverride : baseAccuracy * (dir.PlayerCrouched ? 0.55f : 1f) * (dir.PlayerSpeed > 3f ? 0.75f : 1f);
            bool hit = Random.value < acc;
            JackGun.Tracer(transform.position + Vector3.up * 1.4f, dir.Player.position + Vector3.up * (hit ? 1.1f : 1.1f + Random.Range(-1.2f, 1.2f)), new Color(1f, 0.55f, 0.3f));
            JackGun.PlayShot(transform.position, 0.6f);
            if (body != null) body.Shoot();
            if (hit) dir.DamageJack(shotDamage); else dir.Hud.Bark(npcName, "Missed! Again!", 1.2f);
        }

        /// <summary>Head and neck follow Jack once this person has noticed him (the model has no face bones, so this is the acting we can do).</summary>
        private void LateUpdate()
        {
            var dir = MissionDirector.Instance;
            if (dir == null || dir.Player == null || IsDead) return;
            if (head == null) { var a = GetComponentInChildren<Animator>(); if (a != null && a.isHuman) head = a.GetBoneTransform(HumanBodyBones.Head); if (head == null) return; }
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
            if (barkCooldown > 0f || dir.Hud == null) return;
            barkCooldown = 4f; dir.Hud.Bark(npcName, line);
        }

        private void Face(Vector3 to)
        {
            if (to.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 6f * Time.deltaTime);
        }
    }
}
