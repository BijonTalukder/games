using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Feeds the Animator's locomotion blend tree (Idle / Walk / Run clips) from how fast the character really moves over the
    /// ground, so the stride matches the travelled distance. Above the run clip's natural speed the clip is played faster.
    /// </summary>
    public class LocomotionAnimator : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int RateId = Animator.StringToHash("Rate");

        [SerializeField] private Animator animator;
        [SerializeField, Min(0.1f)] private float runClipSpeed = 5.27f;     // ground speed of the run clip on this rig, m/s
        [SerializeField, Min(0.01f)] private float damp = 0.1f;

        private Vector3 last; private bool hasLast, hasParams; private float vel;

        /// <summary>Smoothed ground speed sent to the Animator, m/s.</summary>
        public float Speed { get; private set; }
        public float Rate { get; private set; } = 1f;
        /// <summary>0 holds the idle pose whatever the speed (in the air, or while a scripted pose owns the body).</summary>
        public float Weight { get; set; } = 1f;
        public bool Active => hasParams;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null) return;
            foreach (var p in animator.parameters) if (p.nameHash == SpeedId) hasParams = true;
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
            Rate = Speed > runClipSpeed ? Mathf.Min(1.35f, Speed / runClipSpeed) : 1f;
            animator.SetFloat(SpeedId, Speed); animator.SetFloat(RateId, Rate);
        }
    }
}
