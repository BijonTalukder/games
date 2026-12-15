using UnityEngine;

namespace LastDraw
{
    /// <summary>Crows turning slowly over something dead or burned. The children are the birds; they are not drawn when Jack is far away.</summary>
    public class CirclingBirds : MonoBehaviour
    {
        public float radius = 14f, speed = 5.5f;
        private Transform[] birds; private Renderer[] rends; private float[] offset; private bool shown = true;
        private void Awake()
        {
            birds = new Transform[transform.childCount]; rends = new Renderer[birds.Length]; offset = new float[birds.Length];
            for (int i = 0; i < birds.Length; i++) { birds[i] = transform.GetChild(i); rends[i] = birds[i].GetComponent<Renderer>(); offset[i] = i * (Mathf.PI * 2f / Mathf.Max(1, birds.Length)) + Random.value; }
        }
        private void Update()
        {
            var cam = Camera.main; if (cam == null) return;
            bool near = (cam.transform.position - transform.position).sqrMagnitude < 150f * 150f;
            if (near != shown) { shown = near; foreach (var r in rends) if (r != null) r.enabled = near; }
            if (!near) return;
            for (int i = 0; i < birds.Length; i++)
            {
                float r = radius * (0.75f + 0.25f * Mathf.Sin(offset[i] * 3f)), a = Time.time * speed / r + offset[i];
                Vector3 p = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(Time.time * 0.4f + offset[i]) * 1.5f, Mathf.Sin(a) * r);
                birds[i].localPosition = p;
                birds[i].localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a))) * Quaternion.Euler(0f, 0f, -18f + Mathf.Sin(Time.time * 6f + offset[i]) * 14f);
            }
        }
    }
}
