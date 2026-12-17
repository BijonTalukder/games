using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Body layer on top of the Animator for the Humanoid character. With <see cref="clipDriven"/> the Animator plays real
    /// Idle / Walk / Run clips (see <see cref="LocomotionAnimator"/>) and this component only adds what has no clip yet: the
    /// jump tuck, the duck squat and the head look. Without it, it also synthesises the stride (legs, knees, arms, bob, lean).
    /// </summary>
    public class ProceduralLocomotion : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private PlayerMover mover;
        [SerializeField] private bool clipDriven;                                    // true: walk/run come from animation clips
        [SerializeField] private LocomotionAnimator clips;
        [SerializeField, Range(30f, 70f)] private float maxSwing = 44f;               // largest thigh swing in degrees
        [SerializeField, Range(1.2f, 3.5f)] private float slowStepRate = 2.4f;       // steps per second when walking slowly
        [SerializeField, Range(2f, 5f)] private float fastStepRate = 4.0f;         // steps per second at full sprint
        [SerializeField, Range(30f, 85f)] private float crouchAngle = 62f;

        private float phase;
        private float legLength0;      // thigh + shin length measured from the rig
        private float moveBlend;        // 0 idle .. 1 full stride
        private float runBlend;         // 0 walk .. 1 run
        private float airBlend;
        private float crouchBlend;
        [SerializeField, Range(0.3f, 1.2f)] private float walkFootSpread = 0.85f;     // feet lateral distance vs hip width while walking (1 = straight under the hips)
        [SerializeField, Range(0.2f, 1.0f)] private float runFootSpread = 0.55f;      // runners place the feet almost on one line
        [SerializeField, Range(0f, 1f)] private float headLookWeight = 0.65f;

        /// <summary>Optional point the head turns towards (a person Jack is near); null = look ahead.</summary>
        public Transform LookTarget { get; set; }
        private float lastYaw, yawRate, flinchT, flinchStrength = 1f, flinchSide = 1f, glanceT, glanceYaw, nextGlance = 6f;
        /// <summary>Degrees of lean into the turn he is making (positive = to the right).</summary>
        public float LeanNow { get; private set; }
        /// <summary>0..1 while he is reeling from a hit.</summary>
        public float FlinchNow => Mathf.Sin(Mathf.Clamp01(flinchT) * Mathf.PI);
        public float GlanceWeight => glanceT > 0f ? Mathf.Sin(Mathf.Clamp01(glanceT / 1.4f) * Mathf.PI) : 0f;
        /// <summary>A hit: the upper body is thrown back and to one side, and comes up again in about a third of a second.</summary>
        public void Flinch(float strength = 1f) { flinchT = 1f; flinchStrength = Mathf.Clamp(strength, 0.4f, 1.6f); flinchSide = Random.value < 0.5f ? -1f : 1f; }
        /// <summary>Standing about, he looks round now and then. (Tests: do it now.)</summary>
        public void GlanceNow() { glanceT = 1.4f; glanceYaw = (Random.value < 0.5f ? -1f : 1f) * Random.Range(35f, 60f); }
        private float lookBlend;
        private Vector3 lookDirSmooth;
        private Transform head, neck;
        private Transform hips, thighL, thighR, calfL, calfR, footL, footR, armL, armR, foreL, foreR, spine, chest;

        public float Phase => phase;
        public float MoveBlend => moveBlend;
        public float RunBlend => runBlend;
        public float AirBlend => airBlend;
        public float CrouchBlend => crouchBlend;
        /// <summary>Thigh swing amplitude applied last frame, in degrees (for tests and tuning).</summary>
        public float LastThighSwing { get; private set; }
        public bool ClipDriven => clipDriven && clips != null && clips.Active;

        // measured thigh pitch over the last 0.7 s (clip-driven mode): the stride amplitude really shown on the rig
        private readonly float[] pitchSample = new float[64]; private readonly float[] pitchTime = new float[64]; private int pitchHead;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (mover == null) mover = GetComponentInParent<PlayerMover>();
            if (clips == null) clips = GetComponent<LocomotionAnimator>();
        }

        /// <summary>Sine blended with a triangle wave (90% triangle). Range -1..1, same period as sin.</summary>
        private static float Wave(float x) => Mathf.Lerp(Mathf.Sin(x), 2f / Mathf.PI * Mathf.Asin(Mathf.Sin(x)), 0.9f);

        private bool Resolve()
        {
            if (animator == null || !animator.isHuman) return false;
            if (hips != null) return true;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            thighL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg); thighR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            calfL = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg); calfR = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            footL = animator.GetBoneTransform(HumanBodyBones.LeftFoot); footR = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            armL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); armR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            foreL = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm); foreR = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            head = animator.GetBoneTransform(HumanBodyBones.Head); neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            if (thighL != null && calfL != null && footL != null) legLength0 = Vector3.Distance(thighL.position, calfL.position) + Vector3.Distance(calfL.position, footL.position);
            return hips != null && thighL != null && thighR != null && calfL != null && calfR != null && footL != null && footR != null;
        }

        private void Adduct(Transform thigh, Transform foot, Vector3 right, Vector3 fwd, float targetHalf, float weight)
        {
            if (weight <= 0.001f) return;
            Vector3 centre = (thighL.position + thighR.position) * 0.5f;
            float side = Vector3.Dot(foot.position - centre, right);
            float want = Mathf.Sign(side) * targetHalf;
            float delta = (Mathf.Abs(side) - targetHalf) * Mathf.Sign(side);
            if (Mathf.Abs(delta) < 0.004f) return;
            float len = Mathf.Max(0.5f, Vector3.Distance(thigh.position, foot.position));
            float phi = Mathf.Asin(Mathf.Clamp(delta / len, -0.7f, 0.7f)) * Mathf.Rad2Deg * weight;
            Quaternion before = thigh.rotation;
            thigh.rotation = Quaternion.AngleAxis(phi, fwd) * before;
            float after = Mathf.Abs(Vector3.Dot(foot.position - centre, right) - want);
            if (after > Mathf.Abs(side - want)) thigh.rotation = Quaternion.AngleAxis(-phi, fwd) * before;   // wrong direction: use the other sign
        }

        /// <summary>Half the range of the left thigh's forward/back angle over the last 0.7 s, in degrees, read from the animated bones.</summary>
        private float MeasuredSwing()
        {
            Vector3 d = calfL.position - thighL.position; Vector3 f = mover.transform.forward;
            float pitch = Mathf.Atan2(Vector3.Dot(d, f), -d.y) * Mathf.Rad2Deg;
            pitchSample[pitchHead] = pitch; pitchTime[pitchHead] = Time.time; pitchHead = (pitchHead + 1) % pitchSample.Length;
            float min = pitch, max = pitch, since = Time.time - 0.7f;
            for (int i = 0; i < pitchSample.Length; i++)
                if (pitchTime[i] >= since && pitchTime[i] > 0f) { min = Mathf.Min(min, pitchSample[i]); max = Mathf.Max(max, pitchSample[i]); }
            return (max - min) * 0.5f;
        }

        private void LookHead(float dt)
        {
            if (head == null) return;
            Vector3 fwd = mover.transform.forward;
            Vector3 want = fwd; float target = 0f;
            if (LookTarget == null && mover.PlanarSpeed < 0.1f && mover.IsGrounded)
            {
                if (glanceT <= 0f && Time.time > nextGlance) { GlanceNow(); nextGlance = Time.time + Random.Range(5f, 11f); }
            }
            if (glanceT > 0f) { glanceT -= dt; if (LookTarget == null) { want = Quaternion.AngleAxis(glanceYaw, Vector3.up) * fwd; target = headLookWeight * GlanceWeight; } }
            if (LookTarget != null)
            {
                Vector3 d = LookTarget.position + Vector3.up * 1.55f - head.position;
                float yaw = Vector3.SignedAngle(fwd, Vector3.ProjectOnPlane(d, Vector3.up), Vector3.up);
                if (Mathf.Abs(yaw) < 100f && d.magnitude < 12f) { want = d.normalized; target = headLookWeight; }
            }
            lookBlend = Mathf.MoveTowards(lookBlend, target, dt / 0.35f);
            lookDirSmooth = Vector3.Slerp(lookDirSmooth.sqrMagnitude < 0.01f ? fwd : lookDirSmooth, want, 1f - Mathf.Exp(-8f * dt));
            if (lookBlend < 0.001f) return;
            Vector3 dir = lookDirSmooth;
            float y = Vector3.SignedAngle(fwd, Vector3.ProjectOnPlane(dir, Vector3.up), Vector3.up);
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg, -22f, 22f);
            y = Mathf.Clamp(y, -60f, 60f);
            Quaternion look = Quaternion.AngleAxis(y, Vector3.up) * Quaternion.AngleAxis(-pitch, mover.transform.right);
            Quaternion delta = Quaternion.Slerp(Quaternion.identity, look, lookBlend);
            if (neck != null) neck.rotation = Quaternion.Slerp(Quaternion.identity, delta, 0.4f) * neck.rotation;
            head.rotation = Quaternion.Slerp(Quaternion.identity, delta, 0.6f) * head.rotation;
        }

        private void LateUpdate()
        {
            if (mover == null || !Resolve()) return;
            float dt = Time.deltaTime;
            float speed = mover.PlanarSpeed;
            bool grounded = mover.IsGrounded;

            moveBlend = Mathf.MoveTowards(moveBlend, grounded && speed > 0.15f ? 1f : 0f, dt / 0.12f);
            float runTarget = Mathf.InverseLerp(2.6f, 4.0f, speed);   // visual gait blend: knees and arms
            runBlend = Mathf.MoveTowards(runBlend, runTarget, dt / 0.2f);
            airBlend = Mathf.MoveTowards(airBlend, grounded ? 0f : 1f, dt / (grounded ? 0.1f : 0.08f));
            crouchBlend = Mathf.MoveTowards(crouchBlend, mover.IsCrouched ? 1f : 0f, dt / 0.2f);

            // Anti foot-slide: one step (half a cycle) must cover the distance Jack travels in that time. The thigh swing that
            // places the foot that far from the hip is asin(stride / (2 * leg length)), so the planted foot moves back at
            // ground speed. The step rate rises with speed; only at the very top speed the swing hits its cap.
            float legLen = Mathf.Max(0.5f, legLength0 * Mathf.Lerp(1f, Mathf.Cos(crouchAngle * Mathf.Deg2Rad), crouchBlend));
            float stepRate = Mathf.Lerp(slowStepRate, fastStepRate, Mathf.Clamp01(speed / 5.6f));
            float strideNeeded = speed / stepRate;
            float swingDeg = Mathf.Min(maxSwing, Mathf.Asin(Mathf.Clamp01(strideNeeded / (2f * legLen))) * Mathf.Rad2Deg);
            if (grounded && speed > 0.15f) phase += stepRate * Mathf.PI * dt;
            phase = Mathf.Repeat(phase, Mathf.PI * 2f);

            Vector3 right = mover.transform.right;
            bool byClip = ClipDriven;
            float proc = byClip ? 0f : 1f;                    // 1: synthesise the stride here, 0: the clips own it
            bool poseClips = byClip && clips.HasPoseClips;      // falling / crouch clips exist: no code-made tuck or squat
            if (byClip) { clips.Weight = grounded ? 1f : 0f; clips.Grounded = grounded; clips.Crouched = mover.IsCrouched || mover.Windup || mover.Landing; }
            float pose = poseClips ? 0f : 1f;
            float amp = swingDeg * moveBlend * (1f - airBlend) * proc;
            float kneeMax = Mathf.Lerp(34f, 105f, runBlend) * moveBlend * (1f - airBlend) * proc;
            float sL = Mathf.Sin(phase), sR = Mathf.Sin(phase + Mathf.PI);
            // leg swing uses a rounded triangle wave: constant angular speed during stance keeps the planted foot still on the ground
            float swingL = amp * Wave(phase), swingR = amp * Wave(phase + Mathf.PI);
            float bendL = kneeMax * Mathf.Max(0f, Mathf.Cos(phase)), bendR = kneeMax * Mathf.Max(0f, Mathf.Cos(phase + Mathf.PI));

            // jump: both thighs forward with knees tucked
            float tuck = 38f * airBlend;
            swingL += tuck * 0.9f * pose; swingR += tuck * 0.5f * pose;
            bendL += 70f * airBlend * pose; bendR += 85f * airBlend * pose;
            LastThighSwing = Mathf.Max(byClip ? MeasuredSwing() * moveBlend * (1f - airBlend) : amp, tuck);   // stride amplitude (not the instantaneous angle, which crosses zero every step)

            float cAngle = crouchAngle * crouchBlend * pose;

            // pelvis twists against the shoulders: the main thing that makes a stride look human instead of robotic
            float twist = Mathf.Lerp(4f, 9f, runBlend) * moveBlend * (1f - airBlend) * proc;
            // (upper body only: twisting the hips would drag the planted feet and bring the foot slide back)
            if (spine != null) spine.rotation = Quaternion.AngleAxis(-twist * Mathf.Sin(phase), Vector3.up) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(-twist * 0.6f * Mathf.Sin(phase), Vector3.up) * chest.rotation;

            // bring the feet in under the hips: the idle pose is wide-legged, which made walking and running look splayed
            float hipWidth = Mathf.Abs(Vector3.Dot(thighL.position - thighR.position, right));
            float spread = Mathf.Lerp(walkFootSpread, runFootSpread, runBlend);
            float targetHalf = hipWidth * 0.5f * spread;
            float w = moveBlend * (1f - airBlend) * proc;
            Vector3 fwd = mover.transform.forward;
            Adduct(thighL, footL, right, fwd, targetHalf, w);
            Adduct(thighR, footR, right, fwd, targetHalf, w);

            Quaternion keepFootL = footL.rotation, keepFootR = footR.rotation;
            float legLength = Vector3.Distance(thighL.position, calfL.position) + Vector3.Distance(calfL.position, footL.position);

            // body bob (two bounces per stride) and crouch drop
            float bob = Mathf.Abs(Mathf.Cos(phase)) * Mathf.Lerp(0.012f, 0.055f, runBlend) * moveBlend * proc;
            hips.position += Vector3.up * (-bob - legLength * (1f - Mathf.Cos(cAngle * Mathf.Deg2Rad)));

            thighL.rotation = Quaternion.AngleAxis(-(swingL + cAngle), right) * thighL.rotation;
            thighR.rotation = Quaternion.AngleAxis(-(swingR + cAngle), right) * thighR.rotation;
            calfL.rotation = Quaternion.AngleAxis(bendL + 2f * cAngle, right) * calfL.rotation;
            calfR.rotation = Quaternion.AngleAxis(bendR + 2f * cAngle, right) * calfR.rotation;
            footL.rotation = keepFootL; footR.rotation = keepFootR;

            // arms counter-swing, elbows bend with speed; arms lift a little in the air
            if (armL != null && armR != null)
            {
                float armAmp = Mathf.Lerp(12f, 52f, runBlend) * moveBlend * (1f - airBlend) * proc;
                float lift = 26f * airBlend * pose;
                armL.rotation = Quaternion.AngleAxis(-(-armAmp * sL + lift), right) * armL.rotation;
                armR.rotation = Quaternion.AngleAxis(-(-armAmp * sR + lift), right) * armR.rotation;
                float elbow = Mathf.Lerp(8f, 95f, runBlend) * moveBlend * proc + 20f * airBlend * pose;
                if (foreL != null) foreL.rotation = Quaternion.AngleAxis(-elbow, right) * foreL.rotation;
                if (foreR != null) foreR.rotation = Quaternion.AngleAxis(-elbow, right) * foreR.rotation;
            }

            // head: turn towards whoever Jack is near (face acting without face bones), steady otherwise
            LookHead(dt);

            // lean into the run, hunch while ducking
            float lean = 20f * runBlend * moveBlend * proc + 18f * crouchBlend * pose;
            if (spine != null) spine.rotation = Quaternion.AngleAxis(lean * 0.6f, right) * spine.rotation;
            // weight: a runner leans into a turn, and a man who is hit is thrown back
            float yawNow = mover.transform.eulerAngles.y; float yr = Mathf.DeltaAngle(lastYaw, yawNow) / Mathf.Max(dt, 1e-4f); lastYaw = yawNow;
            yawRate = Mathf.Lerp(yawRate, Mathf.Clamp(yr, -720f, 720f), 1f - Mathf.Exp(-12f * dt));
            float leanTarget = grounded ? Mathf.Clamp(yawRate * 0.035f, -11f, 11f) * Mathf.InverseLerp(1.2f, 4f, speed) : 0f;
            LeanNow = Mathf.Lerp(LeanNow, leanTarget, 1f - Mathf.Exp(-14f * dt));
            if (spine != null && Mathf.Abs(LeanNow) > 0.05f) spine.rotation = Quaternion.AngleAxis(LeanNow, mover.transform.forward) * spine.rotation;
            if (flinchT > 0f)
            {
                float k = FlinchNow * flinchStrength; flinchT -= dt / 0.38f;
                if (spine != null) spine.rotation = Quaternion.AngleAxis(-15f * k, mover.transform.right) * Quaternion.AngleAxis(9f * k * flinchSide, mover.transform.forward) * spine.rotation;
                if (head != null) head.rotation = Quaternion.AngleAxis(-9f * k, mover.transform.right) * head.rotation;
            }
            if (chest != null) chest.rotation = Quaternion.AngleAxis(lean * 0.4f, right) * chest.rotation;
        }
    }
}
