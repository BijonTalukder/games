using UnityEngine;

namespace LastDraw
{
    /// <summary>Trauma-based camera shake. Driven by unscaled time so slow motion does not freeze it.</summary>
    public class CameraShaker : MonoBehaviour
    {
        [SerializeField] private float maxOffset = 0.18f;
        [SerializeField] private float maxAngle = 2.2f;
        [SerializeField] private float decayPerSecond = 1.6f;
        [SerializeField] private float frequency = 22f;

        private float trauma;
        public float Trauma => trauma;

        public void Add(float amount) => trauma = Mathf.Clamp01(trauma + amount);
        public void Clear() => trauma = 0f;

        /// <summary>Returns the shake offset/rotation to add on top of the shot pose this frame.</summary>
        public void Evaluate(out Vector3 offset, out Quaternion rotation)
        {
            trauma = Mathf.Max(0f, trauma - decayPerSecond * Time.unscaledDeltaTime);
            float power = trauma * trauma;
            float t = Time.unscaledTime * frequency;
            offset = power * maxOffset * new Vector3(Noise(t, 1f), Noise(t, 2f), Noise(t, 3f) * 0.5f);
            rotation = Quaternion.Euler(power * maxAngle * Noise(t, 4f), power * maxAngle * Noise(t, 5f), power * maxAngle * 0.6f * Noise(t, 6f));
        }

        private static float Noise(float t, float seed) => Mathf.PerlinNoise(t, seed * 17.3f) * 2f - 1f;
    }
}
