using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Feeds the Animator's locomotion state machine from what the character really does: ground speed (Idle / Walk / Run blend
    /// tree, crouch blend tree), grounded (falling clip), crouched, dead (dying clip) and the upper-body aim / shoot layer.
    /// The stride follows the travelled distance; above a clip's natural speed the clip is played faster.
    /// </summary>
    public class LocomotionAnimator : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int RateId = Animator.StringToHash("Rate");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");
        private static readonly int CrouchId = Animator.StringToHash("Crouch");
        private static readonly int DeadId = Animator.StringToHash("Dead");
        private static readonly int ShootId = Animator.StringToHash("Shoot");
        private static readonly int SitId = Animator.StringToHash("Sit");
        private static readonly int ReloadId = Animator.StringToHash("Reload");
        private float reloadUntil = -1f; private bool hasReload;
        public bool Reloading => Time.time < reloadUntil;
        /// <summary>Opens the revolver and loads it: the arms play the reloading clip for this long, the gun stays in the hand.</summary>
        public void Reload(float seconds) { if (aimLayer < 0 || Dead || !animator.isActiveAndEnabled) return; reloadUntil = Time.time + seconds; aimUntil = Mathf.Max(aimUntil, reloadUntil + 0.3f); if (hasReload) animator.SetTrigger(ReloadId); }

        [SerializeField] private Animator animator;
        [SerializeField, Min(0.1f)] private float runClipSpeed = 5.27f;        // ground speed of the run clip on this rig, m/s
        [SerializeField, Min(0.1f)] private float crouchClipSpeed = 0.88f;     // ground speed of the crouch-walk clip, m/s
        [SerializeField, Min(0.01f)] private float damp = 0.1f;
        [SerializeField, Min(0.1f)] private float aimHold = 1.6f;              // seconds the gun arm stays up after a shot
        [SerializeField] private Transform gun, holsterSocket, handSocket;     // optional revolver: holstered until the arm comes up

        private Transform armR, armL, handR, foreR, foreL, handL, headBone, midR, midL;
        /// <summary>Where the gun points while aiming (world direction); null = straight ahead.</summary>
        public Vector3? AimDirection { get; set; }
        public bool GunInHand { get; private set; }
        public Transform Gun => gun;

        private Vector3 last; private bool hasLast, hasParams, hasStates; private float vel, aimUntil = -1f, aimWeight; private int aimLayer = -1;

        /// <summary>Smoothed ground speed sent to the Animator, m/s.</summary>
        public float Speed { get; private set; }
        public float Rate { get; private set; } = 1f;
        /// <summary>0 holds the idle pose whatever the speed (while a scripted pose owns the body).</summary>
        public float Weight { get; set; } = 1f;
        public bool Grounded { get; set; } = true;
        public bool Crouched { get; set; }
        public bool Dead { get; set; }
        /// <summary>Holds the gun up and on the aim line for as long as this is set (Jack while zoomed in).</summary>
        public bool Aiming { get; set; }
        private float drawT = 1f, recoil; private Vector3 drawFromPos; private Quaternion drawFromRot = Quaternion.identity;
        /// <summary>1 at the instant of a shot, back to 0 in about a fifth of a second.</summary>
        public float Recoil => recoil;
        /// <summary>Sitting on a crate or a bench (only people who stay put: camp outlaws, card players).</summary>
        public bool Sitting { get; set; }
        private bool hasSit;
        /// <summary>The controller has the Speed parameter (walk / run clips).</summary>
        public bool Active => hasParams;
        /// <summary>The controller also has falling, crouch and dying clips, so no code-made pose is needed for them.</summary>
        public bool HasPoseClips => hasStates;
        public bool HasAimLayer => aimLayer >= 0;
        public float AimWeight => aimWeight;
        public int ShotsShown { get; private set; }

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null) return;
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == SpeedId) hasParams = true;
                if (p.nameHash == GroundedId) hasStates = true;
                if (p.nameHash == SitId) hasSit = true;
                if (p.nameHash == ReloadId) hasReload = true;
            }
            for (int i = 1; i < animator.layerCount; i++) if (animator.GetLayerName(i) == "UpperBody") aimLayer = i;
            if (animator.isHuman)
            {
                armR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm); armL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                handR = animator.GetBoneTransform(HumanBodyBones.RightHand); handL = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                foreR = animator.GetBoneTransform(HumanBodyBones.RightLowerArm); foreL = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                headBone = animator.GetBoneTransform(HumanBodyBones.Head);
                midR = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal); midL = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            }
        }

        /// <summary>Raises the gun arm, plays the recoil and keeps aiming for a moment.</summary>
        public void Shoot()
        {
            if (aimLayer < 0 || Dead || !animator.isActiveAndEnabled) return;
            aimUntil = Time.time + aimHold; ShotsShown++; recoil = 1f;
            animator.SetTrigger(ShootId);
        }

        private void Update()
        {
            if (!hasParams || !animator.isActiveAndEnabled) return;
            float dt = Time.deltaTime; Vector3 p = transform.position;
            float measured = 0f;
            if (hasLast && dt > 1e-5f)
            {
                Vector3 d = p - last; d.y = 0f;
                if (d.sqrMagnitude < 1f) measured = d.magnitude / dt;      // a teleport is not a sprint
            }
            last = p; hasLast = true;
            Speed = Mathf.SmoothDamp(Speed, measured * Mathf.Clamp01(Weight), ref vel, damp, Mathf.Infinity, Mathf.Max(dt, 1e-5f));
            if (Speed < 0.01f) Speed = 0f;
            if (hasStates && Crouched) Rate = Speed > 0.2f ? Mathf.Clamp(Speed / crouchClipSpeed, 0.7f, 1.6f) : 1f;
            else Rate = Speed > runClipSpeed ? Mathf.Min(1.35f, Speed / runClipSpeed) : 1f;
            animator.SetFloat(SpeedId, Speed); animator.SetFloat(RateId, Rate);
            if (hasStates) { animator.SetBool(GroundedId, Grounded); animator.SetBool(CrouchId, Crouched); animator.SetBool(DeadId, Dead); }
            if (hasSit) animator.SetBool(SitId, Sitting && !Dead);
            if (aimLayer >= 0)
            {
                bool up = !Dead && (Aiming || Time.time < aimUntil);
                aimWeight = Mathf.MoveTowards(aimWeight, up ? 1f : 0f, dt / (up ? (Time.time < aimUntil ? 0.06f : 0.16f) : 0.35f));
                animator.SetLayerWeight(aimLayer, aimWeight);
            }
        }

        /// <summary>Puts the wrist at the target by turning the upper arm and the forearm (the elbow bends towards the pole direction). Works on any rig.</summary>
        private static void TwoBone(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole)
        {
            Vector3 a = upper.position, b = lower.position, c = end.position;
            float l1 = Vector3.Distance(a, b), l2 = Vector3.Distance(b, c); if (l1 < 1e-3f || l2 < 1e-3f) return;
            Vector3 to = target - a; float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.005f); Vector3 dir = to.normalized;
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f), sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 perp = Vector3.ProjectOnPlane(pole, dir); perp = perp.sqrMagnitude < 1e-6f ? Vector3.Cross(dir, Vector3.up) : perp.normalized;
            Vector3 elbow = a + dir * (cosA * l1) + perp * (sinA * l1);
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            b = lower.position; c = end.position;
            lower.rotation = Quaternion.FromToRotation(c - b, (a + dir * d) - b) * lower.rotation;
        }

        // After the Animator: the aim clip is played on the arms only, so where the hands end up depends on the body under them.
        // Swing both upper arms by the same small rotation so the gun hand lies on the aim line, then seat the revolver.
        private void LateUpdate()
        {
            if (aimLayer < 0 || !animator.isActiveAndEnabled) return;
            bool up = aimWeight > 0.35f;
            if (gun != null && holsterSocket != null && handSocket != null && up != GunInHand)
            {
                // the draw (and the return) is seen: the revolver travels between holster and hand instead of blinking from one to the other
                GunInHand = up; gun.SetParent(up ? handSocket : holsterSocket, true); drawT = 0f;
                drawFromPos = gun.localPosition; drawFromRot = gun.localRotation;
            }
            if (gun != null && drawT < 1f)
            {
                drawT = Mathf.Min(1f, drawT + Time.deltaTime / 0.14f); float e = drawT * drawT * (3f - 2f * drawT);
                gun.localPosition = Vector3.Lerp(drawFromPos, Vector3.zero, e); gun.localRotation = Quaternion.Slerp(drawFromRot, Quaternion.identity, e);
            }
            recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime / 0.22f);
            if (aimWeight < 0.001f || armR == null || handR == null) return;
            if (Reloading) return;      // both hands are busy with the cylinder: the clip owns the arms
            Vector3 want = AimDirection ?? transform.forward; if (want.sqrMagnitude < 1e-4f) want = transform.forward;
            want.Normalize();
            // an arm cannot point behind its own back: keep the aim inside 70 degrees of where the chest faces (the body is turning to follow)
            Vector3 fwd = transform.forward; float yawOff = Vector3.SignedAngle(fwd, Vector3.ProjectOnPlane(want, Vector3.up), Vector3.up);
            if (Mathf.Abs(yawOff) > 70f) { float pitch = Mathf.Asin(Mathf.Clamp(want.y, -1f, 1f)); Vector3 flat = Quaternion.AngleAxis(Mathf.Sign(yawOff) * 70f, Vector3.up) * fwd; want = (flat * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)).normalized; }
            float k = recoil * recoil;
            if (foreR != null && foreL != null && handL != null && armL != null && headBone != null)
            {
                // A real two-handed hold: the revolver rides just right of the face on the line of sight, arms bent with the elbows down,
                // the left hand cupping the right from below. (Before: one straight arm held out like a stick, the other hanging.)
                Vector3 side = Vector3.Cross(Vector3.up, want).normalized; if (side.sqrMagnitude < 1e-4f) side = transform.right;
                Vector3 eye = headBone.position - Vector3.up * 0.03f, back = want * (0.075f * k) + Vector3.up * (0.035f * k);       // recoil pushes the hands back and up
                Vector3 grip = eye + want * 0.37f + side * 0.07f - Vector3.up * 0.075f - back;       // close enough that the elbows must bend (at 0.5 m the arms were locked straight)
                Vector3 wristR = grip - want * 0.07f, wristL = grip - Vector3.up * 0.055f - side * 0.06f - want * 0.045f;
                float w = Mathf.SmoothStep(0f, 1f, aimWeight);
                TwoBone(armR, foreR, handR, Vector3.Lerp(handR.position, wristR, w), (-Vector3.up * 0.8f + side * 0.55f).normalized);
                TwoBone(armL, foreL, handL, Vector3.Lerp(handL.position, wristL, w), (-Vector3.up * 0.8f - side * 0.55f).normalized);
                // fingers along the barrel
                if (midR != null) handR.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(midR.position - handR.position, want), w) * handR.rotation;
                if (midL != null) handL.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(midL.position - handL.position, want), w) * handL.rotation;
            }
            else
            {
                Vector3 have = (handR.position - armR.position).normalized;
                Quaternion fix = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(have, want), aimWeight);
                fix = Quaternion.AngleAxis(-16f * k, transform.right) * fix;
                armR.rotation = fix * armR.rotation;
                if (armL != null) armL.rotation = fix * armL.rotation;
            }
            if (GunInHand && gun != null && drawT >= 1f) gun.rotation = Quaternion.AngleAxis(-22f * k, transform.right) * Quaternion.LookRotation(want, Vector3.up);
        }
    }
}
