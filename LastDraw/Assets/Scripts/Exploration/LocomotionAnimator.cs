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

        [SerializeField] private Animator animator;
        [SerializeField, Min(0.1f)] private float runClipSpeed = 5.27f;        // ground speed of the run clip on this rig, m/s
        [SerializeField, Min(0.1f)] private float crouchClipSpeed = 0.88f;     // ground speed of the crouch-walk clip, m/s
        [SerializeField, Min(0.01f)] private float damp = 0.1f;
        [SerializeField, Min(0.1f)] private float aimHold = 0.9f;              // seconds the gun arm stays up after a shot

        private Vector3 last; private bool hasLast, hasParams, hasStates; private float vel, aimUntil = -1f, aimWeight; private int aimLayer = -1;

        /// <summary>Smoothed ground speed sent to the Animator, m/s.</summary>
        public float Speed { get; private set; }
        public float Rate { get; private set; } = 1f;
        /// <summary>0 holds the idle pose whatever the speed (while a scripted pose owns the body).</summary>
        public float Weight { get; set; } = 1f;
        public bool Grounded { get; set; } = true;
        public bool Crouched { get; set; }
        public bool Dead { get; set; }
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
            }
            for (int i = 1; i < animator.layerCount; i++) if (animator.GetLayerName(i) == "UpperBody") aimLayer = i;
        }

        /// <summary>Raises the gun arm, plays the recoil and keeps aiming for a moment.</summary>
        public void Shoot()
        {
            if (aimLayer < 0 || Dead) return;
            aimUntil = Time.time + aimHold; ShotsShown++;
            animator.SetTrigger(ShootId);
        }

        private void Update()
        {
            if (!hasParams) return;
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
            if (aimLayer >= 0)
            {
                aimWeight = Mathf.MoveTowards(aimWeight, !Dead && Time.time < aimUntil ? 1f : 0f, dt / (Time.time < aimUntil ? 0.08f : 0.3f));
                animator.SetLayerWeight(aimLayer, aimWeight);
            }
        }
    }
}
