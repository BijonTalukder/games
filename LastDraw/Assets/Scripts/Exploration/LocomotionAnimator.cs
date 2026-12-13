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

        [SerializeField] private Animator animator;
        [SerializeField, Min(0.1f)] private float runClipSpeed = 5.27f;        // ground speed of the run clip on this rig, m/s
        [SerializeField, Min(0.1f)] private float crouchClipSpeed = 0.88f;     // ground speed of the crouch-walk clip, m/s
        [SerializeField, Min(0.01f)] private float damp = 0.1f;
        [SerializeField, Min(0.1f)] private float aimHold = 1.6f;              // seconds the gun arm stays up after a shot
        [SerializeField] private Transform gun, holsterSocket, handSocket;     // optional revolver: holstered until the arm comes up

        private Transform armR, armL, handR;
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
            }
            for (int i = 1; i < animator.layerCount; i++) if (animator.GetLayerName(i) == "UpperBody") aimLayer = i;
            if (animator.isHuman)
            {
                armR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm); armL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
            }
        }

        /// <summary>Raises the gun arm, plays the recoil and keeps aiming for a moment.</summary>
        public void Shoot()
        {
            if (aimLayer < 0 || Dead || !animator.isActiveAndEnabled) return;
            aimUntil = Time.time + aimHold; ShotsShown++;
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

        // After the Animator: the aim clip is played on the arms only, so where the hands end up depends on the body under them.
        // Swing both upper arms by the same small rotation so the gun hand lies on the aim line, then seat the revolver.
        private void LateUpdate()
        {
            if (aimLayer < 0 || !animator.isActiveAndEnabled) return;
            bool up = aimWeight > 0.35f;
            if (gun != null && holsterSocket != null && handSocket != null && up != GunInHand)
            {
                GunInHand = up; gun.SetParent(up ? handSocket : holsterSocket, false);
                gun.localPosition = Vector3.zero; gun.localRotation = Quaternion.identity;
            }
            if (aimWeight < 0.001f || armR == null || handR == null) return;
            Vector3 want = AimDirection ?? transform.forward; if (want.sqrMagnitude < 1e-4f) want = transform.forward;
            want.Normalize();
            Vector3 have = (handR.position - armR.position).normalized;
            Quaternion fix = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(have, want), aimWeight);
            armR.rotation = fix * armR.rotation;
            if (armL != null) armL.rotation = fix * armL.rotation;
            if (GunInHand && gun != null) gun.rotation = Quaternion.LookRotation(want, Vector3.up);
        }
    }
}
