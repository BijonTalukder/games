using System.Collections.Generic;
using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// A saddle horse. Tied up it stands and grazes; with Jack on its back it is steered by the same joystick (same rule: the
    /// direction is read from the camera when the stick is pushed). It turns like a horse, not on the spot, and at a gallop it
    /// leaves any man on foot behind.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class Horse : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed"), RateId = Animator.StringToHash("Rate"), EatId = Animator.StringToHash("Eat");

        public string horseName = "Horse";
        [SerializeField] private Animator animator;
        [SerializeField] private Transform seat, backBone;
        [SerializeField] private float walkSpeed = 2.3f, trotSpeed = 5.5f, gallopSpeed = 10f, turnRate = 150f, acceleration = 6f;
        [SerializeField] private float seatLift = 0.0f, walkClipSpeed = 1.6f, gallopClipSpeed = 9f;

        public static readonly List<Horse> All = new List<Horse>();
        public bool Mounted => rider != null;
        /// <summary>The rider is not Jack: somebody else steers with Drive().</summary>
        public bool NpcRider { get; private set; }
        private Vector3 aiDir; private float aiSpeed;
        /// <summary>An outlaw swings up. He steers by calling Drive every frame.</summary>
        public void MountNpc(Transform who) { Mount(who, null); NpcRider = true; aiSpeed = 0f; }
        /// <summary>Ride this way at this speed (world direction; zero speed = rein in).</summary>
        public void Drive(Vector3 worldDir, float speed) { worldDir.y = 0f; aiDir = worldDir.sqrMagnitude > 0.001f ? worldDir.normalized : Vector3.zero; aiSpeed = speed; }
        public float Speed { get; private set; }
        public Transform Seat => seat;
        public float GallopSpeed => gallopSpeed;
        public int HoofBeats { get; private set; }

        private CharacterController cc; private Transform rider; private Animator riderAnim; private ExplorationControls controls; private Transform yawSource;
        private bool wasPushing; private float lockedYaw; private Vector2 lockedInput; private float eatTimer, travelled; private bool eating;
        private Transform thighL, thighR, calfL, calfR; private AudioSource hooves; private AudioClip hoof;

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }
        private void Awake()
        {
            cc = GetComponent<CharacterController>(); if (animator == null) animator = GetComponentInChildren<Animator>();
            eatTimer = Random.Range(3f, 8f);
            hooves = gameObject.AddComponent<AudioSource>(); hooves.spatialBlend = 1f; hooves.rolloffMode = AudioRolloffMode.Linear; hooves.minDistance = 3f; hooves.maxDistance = 30f; hooves.playOnAwake = false;
            int rate = 22050, n = (int)(rate * 0.09f); var d = new float[n]; var rnd = new System.Random(21); float lp = 0f;
            for (int i = 0; i < n; i++) { float t = i / (float)rate; lp = Mathf.Lerp(lp, (float)(rnd.NextDouble() * 2 - 1), 0.25f); d[i] = (lp * 0.8f + Mathf.Sin(t * 2f * Mathf.PI * 160f) * 0.5f) * Mathf.Exp(-t / 0.018f); }
            hoof = AudioClip.Create("hoof", n, 1, rate, false); hoof.SetData(d, 0);
        }

        public void Mount(Transform who, ExplorationControls c)
        {
            rider = who; controls = c; riderAnim = who.GetComponentInChildren<Animator>(); wasPushing = false; eating = false;
            yawSource = Camera.main != null ? Camera.main.transform : null;
            if (riderAnim != null && riderAnim.isHuman)
            {
                thighL = riderAnim.GetBoneTransform(HumanBodyBones.LeftUpperLeg); thighR = riderAnim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                calfL = riderAnim.GetBoneTransform(HumanBodyBones.LeftLowerLeg); calfR = riderAnim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            }
        }
        public void Dismount() { rider = null; controls = null; riderAnim = null; NpcRider = false; aiSpeed = 0f; }

        private void Update()
        {
            float dt = Time.deltaTime, target = 0f;
            if (Mounted && controls != null)
            {
                Vector2 input = controls.Move; bool pushing = input.magnitude >= 0.01f;
                float camYaw = yawSource != null ? yawSource.eulerAngles.y : transform.eulerAngles.y;
                if (!pushing || !wasPushing) lockedYaw = camYaw; else lockedYaw = Mathf.MoveTowardsAngle(lockedYaw, camYaw, 150f * dt);      // the horse follows the view, smoothly
                wasPushing = pushing;
                if (pushing)
                {
                    Vector3 wish = Quaternion.Euler(0f, lockedYaw, 0f) * new Vector3(input.x, 0f, input.y);
                    float off = Vector3.Angle(transform.forward, wish);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(wish), turnRate * dt);
                    float full = controls.Sprint ? gallopSpeed : trotSpeed;
                    target = (input.magnitude < 0.55f ? walkSpeed * input.magnitude / 0.55f : full) * Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(40f, 150f, off));   // a horse slows to come about
                }
            }
            else if (Mounted && NpcRider)
            {
                if (aiSpeed > 0.05f && aiDir != Vector3.zero)
                {
                    float off = Vector3.Angle(transform.forward, aiDir);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(aiDir), turnRate * dt);
                    target = aiSpeed * Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(40f, 150f, off));
                }
                aiSpeed = 0f;       // must be asked for again next frame
            }
            else
            {
                eatTimer -= dt; if (eatTimer <= 0f) { eating = !eating; eatTimer = eating ? Random.Range(4f, 7f) : Random.Range(5f, 11f); }
            }
            Speed = Mathf.MoveTowards(Speed, target, acceleration * dt);
            if (cc.enabled) cc.SimpleMove(transform.forward * Speed);
            if (animator != null && animator.isActiveAndEnabled)
            {
                animator.SetFloat(SpeedId, Speed);
                animator.SetFloat(RateId, Speed < 0.3f ? 1f : Speed < walkSpeed * 1.3f ? Mathf.Clamp(Speed / walkClipSpeed, 0.6f, 1.8f) : Mathf.Clamp(Speed / gallopClipSpeed, 0.75f, 1.25f));
                animator.SetBool(EatId, eating && !Mounted);
            }
            travelled += Speed * dt;
            float beat = Speed > trotSpeed * 1.2f ? 1.15f : 0.85f;
            if (Speed > 0.5f && travelled > beat) { travelled = 0f; HoofBeats++; hooves.pitch = Random.Range(0.9f, 1.15f); hooves.PlayOneShot(hoof, Mathf.Lerp(0.25f, 0.7f, Speed / gallopSpeed)); }
        }

        /// <summary>After the animators: the saddle follows the horse's back, and the rider's legs go round the barrel instead of through it.</summary>
        private void LateUpdate()
        {
            if (seat != null && backBone != null)
            {
                Vector3 p = transform.InverseTransformPoint(backBone.position);
                seat.localPosition = new Vector3(0f, p.y + seatLift, seat.localPosition.z);
            }
            if (!Mounted || thighL == null || thighR == null) return;
            rider.localPosition = Vector3.zero; rider.localRotation = Quaternion.identity;
            Vector3 fwd = transform.forward, right = transform.right;
            thighL.rotation = Quaternion.AngleAxis(26f, fwd) * Quaternion.AngleAxis(28f, right) * thighL.rotation;
            thighR.rotation = Quaternion.AngleAxis(-26f, fwd) * Quaternion.AngleAxis(28f, right) * thighR.rotation;
            if (calfL != null) calfL.rotation = Quaternion.AngleAxis(-22f, fwd) * Quaternion.AngleAxis(-12f, right) * calfL.rotation;
            if (calfR != null) calfR.rotation = Quaternion.AngleAxis(22f, fwd) * Quaternion.AngleAxis(-12f, right) * calfR.rotation;
        }
    }
}
