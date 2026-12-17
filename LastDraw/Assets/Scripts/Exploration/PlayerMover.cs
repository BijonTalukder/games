using UnityEngine;

namespace LastDraw
{
    public enum Gait { Idle, Walk, Run, Air, Crouch }

    /// <summary>
    /// Third-person character movement on a CharacterController. Moves relative to the camera's heading, turns the
    /// body toward the movement direction, and supports walk, sprint, jump and duck.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMover : MonoBehaviour
    {
        [SerializeField] private ExplorationControls controls;
        [SerializeField] private Transform cameraYaw;
        [SerializeField, Min(0.5f)] private float walkSpeed = 2.2f;
        [SerializeField, Min(0.5f)] private float runSpeed = 4.0f;
        [SerializeField, Min(0.5f)] private float sprintSpeed = 5.6f;
        [SerializeField, Min(0.2f)] private float crouchSpeed = 1.3f;
        [SerializeField, Min(0.1f)] private float jumpHeight = 1.0f;
        [SerializeField, Min(1f)] private float gravity = 22f;
        [SerializeField, Min(1f)] private float turnSpeed = 14f;
        [SerializeField, Min(0.5f)] private float acceleration = 14f;
        [SerializeField] private float standHeight = 1.75f;
        [SerializeField] private float crouchHeight = 1.1f;

        private CharacterController cc;
        private Vector3 horizontalVelocity;
        private float verticalVelocity;
        private float coyote;

        public ExplorationControls Controls { get => controls; set => controls = value; }
        public Transform CameraYaw { get => cameraYaw; set => cameraYaw = value; }
        public bool IsGrounded { get; private set; }
        public bool IsCrouched { get; private set; }
        public bool IsSprinting { get; private set; }
        public float PlanarSpeed => new Vector3(horizontalVelocity.x, 0f, horizontalVelocity.z).magnitude;
        public float VerticalVelocity => verticalVelocity;
        public float RunSpeed => runSpeed;
        public float SprintSpeed => sprintSpeed;
        public float CrouchAmount => IsCrouched ? 1f : 0f;
        public int JumpCount { get; private set; }

        public Gait CurrentGait
        {
            get
            {
                if (!IsGrounded) return Gait.Air;
                if (IsCrouched) return Gait.Crouch;
                float s = PlanarSpeed;
                if (s < 0.15f) return Gait.Idle;
                return s > walkSpeed + 0.9f ? Gait.Run : Gait.Walk;
            }
        }

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (cc.height < 0.1f) { cc.height = standHeight; }
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
        }

        private bool wasPushing; private float lockedYaw, settle; private Vector2 lockedInput;
        /// <summary>While set, the body faces this way instead of the way he runs (aiming: he must not twist his arm behind his back).</summary>
        public Vector3? FaceOverride { get; set; }
        /// <summary>Camera yaw that "stick up" currently means.</summary>
        public float MoveYaw => lockedYaw;
        private float windupT, landT; public const float WindupTime = 0.08f;
        /// <summary>Loading the legs before a jump / absorbing a landing: the body dips a little.</summary>
        public bool Windup => windupT > 0f;
        public bool Landing => landT > 0f;
        /// <summary>He hit the ground after a fall of this speed (m/s).</summary>
        public event System.Action<float> Landed;
        public int PushChecks { get; private set; }
        public int PushHits { get; private set; }

        /// <summary>Barrels, crates and buckets are loose: walking into them pushes them along.</summary>
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            PushChecks++; var rb = hit.collider.attachedRigidbody; if (rb == null || rb.isKinematic || hit.moveDirection.y < -0.3f) return; PushHits++;
            Vector3 push = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z); if (push.sqrMagnitude < 0.001f) return;
            rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, push.normalized * Mathf.Min(Mathf.Max(PlanarSpeed, 1f), 3.2f), 0.6f);
        }
        /// <summary>Where the stick points, in the world (zero when it is released).</summary>
        public Vector3 WishDirection { get; private set; }

        private void Update()
        {
            if (controls == null) return;
            float dt = Time.deltaTime;

            // duck: shrink the capsule; stand back up only if there is room
            bool wantDuck = controls.DuckHeld && IsGrounded;
            if (wantDuck != IsCrouched)
            {
                if (wantDuck || CanStand()) { IsCrouched = wantDuck; }
                else controls.SetDuck(true);
            }
            float h = Mathf.MoveTowards(cc.height, IsCrouched ? crouchHeight : standHeight, 6f * dt);
            cc.height = h; cc.center = new Vector3(0f, h * 0.5f, 0f);

            // heading from camera yaw
            Vector2 input = controls.Move;
            Transform yawSource = cameraYaw != null ? cameraYaw : (Camera.main != null ? Camera.main.transform : null);
            // owner (2026-12-13): only the joystick steers Jack. The direction is read from the camera at the moment the stick is pushed
            // and kept until it is released, so looking around (or aiming) while running does not bend his path.
            bool pushing = input.magnitude >= 0.01f;
            // The camera is read once, when the thumb first lands. While the stick is held Jack only turns as far as the stick itself is turned.
            // (2026-12-15, phone: re-reading the camera when the stick moved more than 25 degrees made him swing round with no warning.)
            // The first few hundredths of a second of a floating stick point anywhere, so the reading is taken once the push is real.
            // 2026-12-17: one thumb walks, the other turns the view, and the owner could not tell where Jack was going because his path stayed
            // fixed while the screen turned. Now "stick up" means where the screen looks, like Free Fire and PUBG, but his path follows the view
            // at no more than 220 degrees a second, so one hard swipe (or a stray touch) bends it smoothly instead of yanking him round.
            float camYaw = yawSource != null ? yawSource.eulerAngles.y : 0f;
            if (!pushing || !wasPushing) lockedYaw = camYaw;
            else if (!FaceOverride.HasValue) lockedYaw = Mathf.MoveTowardsAngle(lockedYaw, camYaw, 220f * dt);      // with the gun up the path does not follow the view: he can back away from men he is shooting at
            wasPushing = pushing;
            Quaternion heading = Quaternion.Euler(0f, lockedYaw, 0f);
            Vector3 wish = heading * new Vector3(input.x, 0f, input.y);
            IsSprinting = controls.Sprint && !IsCrouched && input.magnitude > 0.5f;
            float top = IsCrouched ? crouchSpeed : IsSprinting ? sprintSpeed : Mathf.Lerp(walkSpeed, runSpeed, Mathf.InverseLerp(0.55f, 1f, input.magnitude));
            float targetSpeed = input.magnitude < 0.01f ? 0f : top * Mathf.Clamp01(input.magnitude < 0.55f ? input.magnitude / 0.55f : 1f);
            Vector3 wishDir = wish.sqrMagnitude > 0.0001f ? wish.normalized : Vector3.zero;
            WishDirection = wishDir;
            if (IsGrounded && wishDir != Vector3.zero)
            {
                // Owner (2026-12-17): "when I step sideways I cannot tell which way he faces or goes." The speed used to be pulled straight from the old
                // velocity to the new one, so a sideways push bent his path through a slow diagonal: he slid before he went. Now the DIRECTION of his
                // movement turns at 900 degrees a second and the SPEED is changed separately, so he keeps going while he comes about.
                float spd = horizontalVelocity.magnitude;
                Vector3 dirNow = spd > 0.25f ? horizontalVelocity / spd : wishDir;
                dirNow = Vector3.RotateTowards(dirNow, wishDir, 900f * Mathf.Deg2Rad * dt, 0f);
                spd = Mathf.MoveTowards(spd, targetSpeed, acceleration * dt);
                horizontalVelocity = dirNow * spd;
            }
            else
            {
                Vector3 targetVel = wishDir * targetSpeed;
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVel, acceleration * dt * (IsGrounded ? 1f : 0.35f));
            }

            if (FaceOverride.HasValue && FaceOverride.Value.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(FaceOverride.Value.normalized, Vector3.up), 1f - Mathf.Exp(-turnSpeed * dt));
            else if (wishDir != Vector3.zero)
            {
                // he turns to where the stick points, at once and not after the speed has followed: that is what makes the direction readable
                Quaternion face = Quaternion.LookRotation(wishDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, face, 1f - Mathf.Exp(-turnSpeed * dt));
            }

            // gravity / jump
            if (IsGrounded) coyote = 0.1f; else coyote -= dt;
            // owner (2026-12-17): "he leaps up with a thud, not smooth". A short dip first (the legs load), then the take-off, and a dip on landing.
            if (windupT > 0f)
            {
                windupT -= dt;
                if (windupT <= 0f) { verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight); coyote = 0f; IsGrounded = false; JumpCount++; }
            }
            else if (controls.ConsumeJump() && coyote > 0f && !IsCrouched && IsGrounded) windupT = WindupTime;
            if (landT > 0f) landT -= dt;
            verticalVelocity = IsGrounded && verticalVelocity <= 0f ? -4f : verticalVelocity - gravity * dt;

            var flags = cc.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
            // A standing CharacterController hovers one skin width above the floor, so contact is not always reported; probe just below the feet too.
            bool wasAir = !IsGrounded; float fell = verticalVelocity;
            IsGrounded = (flags & CollisionFlags.Below) != 0 || cc.isGrounded || (verticalVelocity <= 0.01f && GroundProbe());
            if (IsGrounded && wasAir && fell < -3.5f) { landT = 0.16f; Landed?.Invoke(-fell); }
            if (IsGrounded && verticalVelocity < 0f) verticalVelocity = -4f;
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;
        }

        private bool GroundProbe()
        {
            Vector3 origin = transform.position + Vector3.up * (cc.radius + 0.1f);
            return Physics.SphereCast(origin, cc.radius * 0.9f, Vector3.down, out _, 0.2f + 0.1f, ~0, QueryTriggerInteraction.Ignore);
        }

        private bool CanStand()
        {
            Vector3 origin = transform.position + Vector3.up * (cc.radius + 0.05f);
            return !Physics.SphereCast(origin, cc.radius * 0.9f, Vector3.up, out _, standHeight - cc.radius * 2f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Puts the character at a position without a physics step (spawn / tests).</summary>
        public void Teleport(Vector3 position)
        {
            cc.enabled = false;
            transform.position = position;
            cc.enabled = true;
            horizontalVelocity = Vector3.zero; verticalVelocity = 0f;
        }
    }
}
