using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Jack's boots, made in code. A step sounds when a foot really comes down (the lower foot changes), so the sound sits on the
    /// animation instead of ticking on its own. It is a short soft scuff of grit, not a thump: gritty on the road, duller in the
    /// forest, nearly silent when he creeps.
    /// </summary>
    public class Footsteps : MonoBehaviour
    {
        [SerializeField] private PlayerMover mover;
        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;
        private AudioSource source; private AudioClip[] dirt, needles; private Transform footL, footR; private int lower = -1; private float lastStep;
        public int Steps { get; private set; }

        /// <summary>Band-limited noise: a quick heel contact and a longer, softer roll of the sole.</summary>
        private static AudioClip Scuff(string name, float bright, float length, int seed)
        {
            int rate = 22050, n = (int)(rate * length); var d = new float[n]; var rnd = new System.Random(seed); float lp = 0f, slow = 0f, peak = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)(rnd.NextDouble() * 2 - 1);
                lp = Mathf.Lerp(lp, white, bright); slow = Mathf.Lerp(slow, lp, 0.02f);
                float t = i / (float)rate;
                float heel = Mathf.Exp(-t / 0.012f), sole = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-(t - 0.02f) / (length * 0.28f)) * 0.55f;
                d[i] = (lp - slow) * (heel + sole);                    // the rumble below ~70 Hz is taken out: that was the "knock"
                peak = Mathf.Max(peak, Mathf.Abs(d[i]));
            }
            for (int i = 0; i < n; i++) d[i] *= 0.6f / peak;
            var c = AudioClip.Create(name, n, 1, rate, false); c.SetData(d, 0); return c;
        }

        private void Awake()
        {
            if (mover == null) mover = GetComponent<PlayerMover>();
            source = gameObject.AddComponent<AudioSource>(); source.spatialBlend = 0f; source.playOnAwake = false;
            dirt = new[] { Scuff("step_dirt_a", 0.32f, 0.13f, 3), Scuff("step_dirt_b", 0.26f, 0.15f, 8), Scuff("step_dirt_c", 0.36f, 0.12f, 14) };
            needles = new[] { Scuff("step_forest_a", 0.12f, 0.16f, 4), Scuff("step_forest_b", 0.10f, 0.18f, 9) };
            var a = GetComponentInChildren<Animator>();
            if (a != null && a.isHuman) { footL = a.GetBoneTransform(HumanBodyBones.LeftFoot); footR = a.GetBoneTransform(HumanBodyBones.RightFoot); }
        }

        private void LateUpdate()
        {
            if (mover == null || footL == null || footR == null) return;
            int now = footL.position.y < footR.position.y ? 0 : 1;
            bool landed = lower >= 0 && now != lower; lower = now;
            if (!landed || !mover.IsGrounded || mover.PlanarSpeed < 0.6f || Time.time - lastStep < 0.2f) return;
            lastStep = Time.time; Steps++;
            var set = WorldLayout.InForest(transform.position) ? needles : dirt;
            source.pitch = Random.Range(0.9f, 1.1f);
            float v = mover.IsCrouched ? 0.1f : Mathf.Lerp(0.3f, 0.6f, Mathf.InverseLerp(1.5f, 6f, mover.PlanarSpeed));
            source.PlayOneShot(set[Random.Range(0, set.Length)], v * volume);
        }
    }
}
