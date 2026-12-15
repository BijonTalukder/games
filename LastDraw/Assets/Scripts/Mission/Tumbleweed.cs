using UnityEngine;

namespace LastDraw
{
    /// <summary>A ball of dry brush that the wind rolls across the plain: it hops, slows, picks up again, and comes back in on the upwind side.</summary>
    public class Tumbleweed : MonoBehaviour
    {
        public float speed = 2.4f;
        private float phase, radius; private Renderer rend;
        private void Awake() { phase = Random.value * 10f; radius = 0.5f * transform.localScale.y; rend = GetComponent<Renderer>(); }
        private void Update()
        {
            var cam = Camera.main; if (cam == null) return;
            bool near = (cam.transform.position - transform.position).sqrMagnitude < 90f * 90f;
            if (rend != null && rend.enabled != near) rend.enabled = near;
            float gust = 0.55f + 0.6f * Mathf.PerlinNoise(phase, Time.time * 0.25f), v = speed * gust, dt = Time.deltaTime;
            Vector3 p = transform.position; p.x += v * dt; p.z += Mathf.Sin(Time.time * 0.3f + phase) * 0.4f * dt;
            p.y = WorldLayout.HillHeight(p) + radius + Mathf.Abs(Mathf.Sin(Time.time * (1.5f + v * 0.5f) + phase)) * 0.35f * gust;
            if (p.x > WorldLayout.Max.x - 4f) { p.x = WorldLayout.Min.x + 4f; p.z = 36f + Random.value * 72f; }
            transform.position = p;
            transform.Rotate(Vector3.back, v * dt / Mathf.Max(0.1f, radius) * Mathf.Rad2Deg, Space.World);
        }
    }
}
