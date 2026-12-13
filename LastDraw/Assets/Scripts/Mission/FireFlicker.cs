using UnityEngine;

namespace LastDraw
{
    /// <summary>Camp fire light: small uneven changes in brightness, and it is switched off when Jack is far away.</summary>
    public class FireFlicker : MonoBehaviour
    {
        [SerializeField] private float baseIntensity = 5f, amount = 1.6f, cullDistance = 70f;
        private Light lamp; private float seed;
        private void Awake() { lamp = GetComponent<Light>(); seed = Random.value * 10f; }
        private void Update()
        {
            var cam = Camera.main; if (lamp == null || cam == null) return;
            bool near = (cam.transform.position - transform.position).sqrMagnitude < cullDistance * cullDistance;
            if (lamp.enabled != near) lamp.enabled = near;
            if (near) lamp.intensity = baseIntensity + amount * (Mathf.PerlinNoise(seed, Time.time * 7f) - 0.5f) * 2f;
        }
    }
}
