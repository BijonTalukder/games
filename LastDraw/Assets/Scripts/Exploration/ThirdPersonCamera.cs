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
        public float DesiredDistance => distance;

        public void SetHeading(float yawDegrees, float pitchDegrees)
        {
            yaw = yawDegrees; pitch = Mathf.Clamp(pitchDegrees, minPitch, maxPitch);
        }

        private void LateUpdate()
        {
            if (target == null) return;
            if (controls != null)
            {
                Vector2 look = controls.ConsumeLook();
                yaw += look.x * sensitivity;
                pitch = Mathf.Clamp(pitch - look.y * sensitivity, minPitch, maxPitch);
            }
            float drop = 0f;
            var mover = target.GetComponent<PlayerMover>();
            if (mover != null && mover.IsCrouched) drop = crouchDrop;
            Vector3 wantedPivot = target.position + Vector3.up * (pivotOffset.y - drop) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(pivotOffset.x, 0f, pivotOffset.z);
            if (!initialised) { smoothPivot = wantedPivot; currentDistance = distance; initialised = true; }
            smoothPivot = Vector3.Lerp(smoothPivot, wantedPivot, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back;
            float allowed = distance;
            if (Physics.SphereCast(smoothPivot, collisionRadius, back, out RaycastHit hit, distance + collisionRadius, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(target)) allowed = Mathf.Max(0.35f, hit.distance - collisionRadius * 0.5f);
            }
            float sharp = allowed < currentDistance ? pullInSharpness : releaseSharpness;
            currentDistance = Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-sharp * Time.deltaTime));
            if (allowed < currentDistance) currentDistance = allowed;   // never sit behind a wall

            transform.SetPositionAndRotation(smoothPivot + back * currentDistance, rot);
        }
    }
}
