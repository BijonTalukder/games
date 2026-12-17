using UnityEngine;

namespace LastDraw
{
    /// <summary>What Jack's feet do to the ground: a small puff of dust at each step (more at a run, a ring when he lands) and a boot print in the sand.</summary>
    public class FootDust : MonoBehaviour
    {
        [SerializeField] private ParticleSystem puffs;
        [SerializeField] private Footsteps steps;
        [SerializeField] private PlayerMover mover;
        public int Puffs { get; private set; }
        public int LandingPuffs { get; private set; }

        private void Awake()
        {
            if (mover == null) mover = GetComponent<PlayerMover>(); if (steps == null) steps = GetComponent<Footsteps>();
            Decals.Prewarm();
        }
        private void Start() { if (puffs != null) { puffs.Play(); Emit(Vector3.down * 500f, Vector3.zero, 0.1f, Color.clear); Puffs = 0; } }       // the first particle is paid for here, out of sight
        private void OnEnable() { if (steps != null) steps.StepTaken += OnStep; if (mover != null) mover.Landed += OnLanded; if (puffs != null && !puffs.isPlaying) puffs.Play(); }
        private void OnDisable() { if (steps != null) steps.StepTaken -= OnStep; if (mover != null) mover.Landed -= OnLanded; }

        private static Color Tint(Footsteps.Surface s) => s == Footsteps.Surface.Grass ? new Color(0.52f, 0.50f, 0.34f, 0.42f) : new Color(0.88f, 0.76f, 0.56f, 0.5f);

        private void Emit(Vector3 at, Vector3 vel, float size, Color c)
        {
            if (puffs == null) return;
            var ep = new ParticleSystem.EmitParams { position = at, velocity = vel, startSize = size, startLifetime = Random.Range(0.6f, 1.0f), startColor = c };
            puffs.Emit(ep, 1); Puffs++;
        }

        private void OnStep(Vector3 at, Footsteps.Surface surface, float speed, bool left)
        {
            if (surface == Footsteps.Surface.Wood) return;
            int n = speed > 4.6f ? 4 : speed > 2.4f ? 2 : 1; Vector3 back = -mover.transform.forward;
            for (int i = 0; i < n; i++)
                Emit(at + Vector3.up * 0.05f + Random.insideUnitSphere * 0.07f, back * Random.Range(0.2f, 0.9f) + Vector3.up * Random.Range(0.25f, 0.8f) + Random.insideUnitSphere * 0.25f, Random.Range(0.16f, 0.30f) * (speed > 4.6f ? 1.3f : 1f), Tint(surface));
            if (surface == Footsteps.Surface.Sand && !(WorldLayout.InForest(at))) Decals.Footprint(at, mover.transform.forward, !left, Mathf.InverseLerp(0.6f, 3f, speed) * 0.8f + 0.2f);
        }

        private void OnLanded(float fallSpeed)
        {
            var surface = steps != null ? steps.Under() : Footsteps.Surface.Sand; if (surface == Footsteps.Surface.Wood) return;
            int n = Mathf.Clamp(Mathf.RoundToInt(fallSpeed * 1.4f), 5, 11); LandingPuffs++;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n + Random.value * 0.4f; Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Emit(transform.position + dir * 0.25f + Vector3.up * 0.06f, dir * Random.Range(0.9f, 1.9f) + Vector3.up * Random.Range(0.2f, 0.6f), Random.Range(0.25f, 0.42f), Tint(surface));
            }
        }
    }
}
