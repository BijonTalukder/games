using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Third-person follow camera. Swipe rotates it around the character; a sphere cast from the head toward the
    /// wanted position pulls it in front of walls and props so it never clips through geometry.
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private ExplorationControls controls;
        [SerializeField] private Vector3 pivotOffset = new Vector3(0.45f, 1.55f, 0f);
        [SerializeField, Min(0.5f)] private float distance = 3.6f;
        [SerializeField] private float minPitch = -18f;
        [SerializeField] private float maxPitch = 62f;
        [SerializeField, Min(0.01f)] private float sensitivity = 0.11f;
        [SerializeField, Min(0.05f)] private float collisionRadius = 0.25f;
        [SerializeField] private LayerMask obstacleMask = ~0;
        [SerializeField, Min(1f)] private float followSharpness = 16f;
        [SerializeField, Min(1f)] private float pullInSharpness = 30f;
        [SerializeField, Min(1f)] private float releaseSharpness = 4f;
        [SerializeField, Min(0f)] private float crouchDrop = 0.45f;

        [SerializeField, Min(0.5f)] private float zoomDistance = 1.7f;       // pinch zoom: camera comes in over the shoulder...
        [SerializeField, Range(10f, 60f)] private float zoomFov = 24f;          // ...and the lens narrows, so faces, signs and far targets can be read
        [SerializeField, Min(50f)] private float pinchPixels = 420f;           // finger travel for the full zoom
        private float zoom, zoomTarget, baseFov = -1f; private Camera cam;
        /// <summary>0 = normal view, 1 = fully zoomed in. The view glides there; it never jumps.</summary>
        public float Zoom { get => zoom; set { zoom = zoomTarget = Mathf.Clamp01(value); } }
        public float ZoomTarget => zoomTarget;
        /// <summary>AIM button: all the way in, or back out.</summary>
        public void ToggleAim() { zoomTarget = zoomTarget > 0.5f ? 0f : 1f; }

        private float kick, kickTarget, fovPunch;
        /// <summary>Recoil: the view jumps up a little and settles back to exactly where it was. Degrees.</summary>
        public void Kick(float degrees) { kickTarget = Mathf.Max(kickTarget, degrees); fovPunch = 1f; }
        public float KickNow => kick;

        private float yaw = 0f;
        private float pitch = 14f;
        private float currentDistance;
        private Vector3 smoothPivot;
        private bool initialised;

        public Transform Target { get => target; set { target = value; initialised = false; } }
        public ExplorationControls Controls { get => controls; set => controls = value; }
        public float Yaw => yaw;
        public float Pitch => pitch;
        public float CurrentDistance => currentDistance;
        public float DesiredDistance => Mathf.Lerp(distance + ExtraDistance, zoomDistance + ExtraDistance * 0.4f, zoom) + speedT * 0.55f * (1f - zoom);
        private float speedT;
        /// <summary>0 standing or walking, 1 at a full run: the lens opens and the camera drops back a little, so speed can be felt.</summary>
        public float SpeedBlend => speedT;
        /// <summary>Something the camera must not be pushed in by (the horse under Jack).</summary>
        public Transform Ignore { get; set; }
        /// <summary>Added to the follow distance (riding needs a wider view).</summary>
        public float ExtraDistance { get; set; }
        private readonly RaycastHit[] hitBuffer = new RaycastHit[16];

        public void SetHeading(float yawDegrees, float pitchDegrees)
        {
            yaw = yawDegrees; pitch = Mathf.Clamp(pitchDegrees, minPitch, maxPitch);
        }

        private void LateUpdate()
        {
            if (target == null) return;
            if (controls != null)
            {
                zoomTarget = Mathf.Clamp01(zoomTarget + controls.ConsumeZoom() / pinchPixels);
                if (controls.ConsumeAim()) ToggleAim();
                zoom = Mathf.MoveTowards(zoom, zoomTarget, Time.deltaTime * 3.2f);
                var mdir = MissionDirector.Instance; var pm = target.GetComponent<PlayerMover>();
                float spd = mdir != null && mdir.IsMounted ? mdir.PlayerSpeed * 0.6f : pm != null ? pm.PlanarSpeed : 0f;
                speedT = Mathf.MoveTowards(speedT, Mathf.InverseLerp(3.3f, pm != null ? pm.SprintSpeed * 0.96f : 5.4f, spd), Time.deltaTime / 0.5f);
                Vector2 look = controls.ConsumeLook();
                float sens = sensitivity * Mathf.Lerp(1f, 0.42f, zoom);     // finer aim when zoomed
                yaw += look.x * sens;
                pitch = Mathf.Clamp(pitch - look.y * sens, minPitch, maxPitch);
            }
            float drop = 0f;
            var mover = target.GetComponent<PlayerMover>();
            if (mover != null && mover.IsCrouched) drop = crouchDrop;
            Vector3 wantedPivot = target.position + Vector3.up * (pivotOffset.y - drop) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(pivotOffset.x, 0f, pivotOffset.z);
            if (!initialised) { smoothPivot = wantedPivot; currentDistance = DesiredDistance; initialised = true; }
            // Sideways the view follows closely; up and down it follows slowly while he is in the air, so a jump lifts Jack inside the picture instead of
            // snapping the whole world up with him (owner, 2026-12-17: "it leaps with a thud").
            var mv = target.GetComponent<PlayerMover>(); bool air = mv != null && !mv.IsGrounded;
            float kxz = 1f - Mathf.Exp(-followSharpness * Time.deltaTime), ky = 1f - Mathf.Exp(-(air ? 3.2f : 10f) * Time.deltaTime);
            smoothPivot = new Vector3(Mathf.Lerp(smoothPivot.x, wantedPivot.x, kxz), Mathf.Lerp(smoothPivot.y, wantedPivot.y, ky), Mathf.Lerp(smoothPivot.z, wantedPivot.z, kxz));

            // rises in about three frames, falls back over a quarter of a second
            kick = kickTarget > kick ? Mathf.MoveTowards(kick, kickTarget, Time.deltaTime * 28f) : Mathf.MoveTowards(kick, 0f, Time.deltaTime * Mathf.Max(2.5f, kick * 6f));
            if (kick >= kickTarget) kickTarget = 0f;
            fovPunch = Mathf.MoveTowards(fovPunch, 0f, Time.deltaTime / 0.18f);
            Quaternion rot = Quaternion.Euler(pitch - kick, yaw, 0f);
            Vector3 back = rot * Vector3.back;
            if (cam == null) cam = GetComponent<Camera>();
            if (cam != null) { if (baseFov < 0f) baseFov = cam.fieldOfView; cam.fieldOfView = Mathf.Lerp(baseFov, zoomFov, zoom * zoom * (3f - 2f * zoom)) + fovPunch * 1.4f + speedT * 6.5f * (1f - zoom); }
            float distance = DesiredDistance;
            float allowed = distance;
            // nearest thing behind the pivot that is neither Jack nor the horse he sits on
            int hits = Physics.SphereCastNonAlloc(smoothPivot, collisionRadius, back, hitBuffer, distance + collisionRadius, obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var hit = hitBuffer[i];
                if (hit.collider.transform.IsChildOf(target) || (Ignore != null && hit.collider.transform.IsChildOf(Ignore)) || target.IsChildOf(hit.collider.transform)) continue;
                if (hit.collider.GetComponentInParent<CharacterController>() != null) continue;      // people and horses walking behind Jack never push the camera in (the view lurched whenever somebody passed)
                if (hit.distance <= 0f) continue;        // something the pivot already touches (a muzzle flash, a porch post at his shoulder) is not a wall behind him
                allowed = Mathf.Min(allowed, Mathf.Max(0.35f, hit.distance - collisionRadius * 0.5f));
            }
            float sharp = allowed < currentDistance ? pullInSharpness : releaseSharpness;
            currentDistance = Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-sharp * Time.deltaTime));
            if (allowed < currentDistance) currentDistance = allowed;   // never sit behind a wall

            transform.SetPositionAndRotation(smoothPivot + back * currentDistance, rot);
        }
    }
}
