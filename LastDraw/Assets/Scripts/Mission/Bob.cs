using UnityEngine;

namespace LastDraw
{
    /// <summary>Bobs gently up and down (the glow over something to find).</summary>
    public class Bob : MonoBehaviour
    {
        private Vector3 start; private float phase;
        private void Awake() { start = transform.localPosition; phase = Random.value * 6f; }
        private void Update() { transform.localPosition = start + Vector3.up * (Mathf.Sin(Time.time * 2.4f + phase) * 0.07f); }
    }
}
