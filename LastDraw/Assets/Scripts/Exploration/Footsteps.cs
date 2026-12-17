using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Jack's boots: recorded footsteps (Kenney "Impact Sounds", CC0), one each time a foot really comes down, chosen by what he is
    /// walking on: packed sand and road, grass and forest floor, or the boards of a porch. Quiet when he creeps.
    /// </summary>
    public class Footsteps : MonoBehaviour
    {
        public enum Surface { Sand, Grass, Wood }

        [SerializeField] private PlayerMover mover;
        [SerializeField] private AudioClip[] sand, grass, wood;
        [SerializeField, Range(0f, 1f)] private float volume = 0.55f;
        private AudioSource source; private Transform footL, footR; private int lower = -1, lastClip = -1; private float lastStep;
        public int Steps { get; private set; }
        /// <summary>A foot came down: where, on what, how fast he is going, and whether it was the left foot.</summary>
        public event System.Action<Vector3, Surface, float, bool> StepTaken;
        public Surface LastSurface { get; private set; }
        public AudioClip LastClip { get; private set; }

        private void Awake()
        {
            if (mover == null) mover = GetComponent<PlayerMover>();
            source = gameObject.AddComponent<AudioSource>(); source.spatialBlend = 0f; source.playOnAwake = false;
            var a = GetComponentInChildren<Animator>();
            if (a != null && a.isHuman) { footL = a.GetBoneTransform(HumanBodyBones.LeftFoot); footR = a.GetBoneTransform(HumanBodyBones.RightFoot); }
        }

        /// <summary>What is under his feet: boards (porch decks, the bridge, the house floor), the forest and grass, or sand.</summary>
        public Surface Under()
        {
            if (Physics.Raycast(transform.position + Vector3.up * 0.4f, Vector3.down, out var hit, 0.9f, ~(1 << 2), QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
            {
                string n = hit.collider.name;
                if (n == "Deck" || n == "Ramp" || n == "Floor" || n.StartsWith("Board") || n == "Foundation") return Surface.Wood;
            }
            return WorldLayout.InForest(transform.position) ? Surface.Grass : Surface.Sand;
        }

        private void LateUpdate()
        {
            if (mover == null || footL == null || footR == null) return;
            int now = footL.position.y < footR.position.y ? 0 : 1;
            bool landed = lower >= 0 && now != lower; lower = now;
            if (!landed || !mover.enabled || !mover.IsGrounded || mover.PlanarSpeed < 0.6f || Time.time - lastStep < 0.2f) return;
            lastStep = Time.time; Steps++;
            LastSurface = Under();
            var set = LastSurface == Surface.Wood ? wood : LastSurface == Surface.Grass ? grass : sand;
            if (set == null || set.Length == 0) return;
            int i = Random.Range(0, set.Length); if (i == lastClip && set.Length > 1) i = (i + 1) % set.Length;     // never the same sample twice running
            lastClip = i; LastClip = set[i];
            source.pitch = Random.Range(0.92f, 1.08f);
            float v = mover.IsCrouched ? 0.18f : Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(1.5f, 6f, mover.PlanarSpeed));
            source.PlayOneShot(set[i], v * volume);
            var foot = now == 0 ? footL : footR; StepTaken?.Invoke(new Vector3(foot.position.x, transform.position.y, foot.position.z), LastSurface, mover.PlanarSpeed, now == 0);
        }
    }
}
