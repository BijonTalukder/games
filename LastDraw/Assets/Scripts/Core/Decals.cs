using System.Collections.Generic;
using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Marks the world keeps: bullet holes on whatever was hit, boot prints in the sand. A few dozen at a time; the oldest go first and every
    /// mark fades before it disappears. Made from a generated texture and a shared quad, so nothing here needs an asset.
    /// </summary>
    public static class Decals
    {
        private const int MaxHoles = 40, MaxPrints = 36;
        private static readonly List<Decal> holes = new List<Decal>(), prints = new List<Decal>();
        private static Mesh quad; private static Material holeMat, printMat;
        public static int HoleCount { get { Prune(holes); return holes.Count; } }
        public static int PrintCount { get { Prune(prints); return prints.Count; } }
        public static Vector3 LastHoleNormal { get; private set; }
        /// <summary>Builds the textures, materials and quad now, so the first bullet hole or boot print does not cost a frame.</summary>
        public static void Prewarm() { Quad(); HoleMat(); PrintMat(); }

        private static void Prune(List<Decal> l) { for (int i = l.Count - 1; i >= 0; i--) if (l[i] == null) l.RemoveAt(i); }

        private static Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "DecalQuad" };
            quad.SetVertices(new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) });
            quad.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0); quad.RecalculateNormals(); quad.RecalculateBounds(); return quad;
        }

        private static Texture2D Paint(int w, int h, System.Func<float, float, float> alpha, Color c)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float a = alpha((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / h * 2f - 1f); t.SetPixel(x, y, new Color(c.r, c.g, c.b, Mathf.Clamp01(a))); }
            t.Apply(); return t;
        }

        private static Material HoleMat()
        {
            if (holeMat != null) return holeMat;
            // a dark core, a ragged lighter ring of splinters and chipped paint
            var tex = Paint(48, 48, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u), rag = 1f + 0.35f * Mathf.Sin(ang * 7f + 1f) * Mathf.Sin(ang * 3f);
                float core = Mathf.Clamp01((0.30f * rag - r) * 9f), ring = Mathf.Clamp01((0.72f * rag - r) * 4f) * 0.35f;
                return Mathf.Max(core * 0.95f, ring);
            }, new Color(0.06f, 0.05f, 0.04f));
            holeMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex }; return holeMat;
        }
        private static Material PrintMat()
        {
            if (printMat != null) return printMat;
            // a boot sole (oval) and a heel, pointing up the texture
            var tex = Paint(32, 64, (u, v) =>
            {
                float sole = 1f - (Mathf.Pow((u) / 0.62f, 2f) + Mathf.Pow((v - 0.35f) / 0.55f, 2f));
                float heel = 1f - (Mathf.Pow(u / 0.5f, 2f) + Mathf.Pow((v + 0.72f) / 0.20f, 2f));
                return Mathf.Clamp01(Mathf.Max(sole, heel) * 5f) * 0.75f;
            }, new Color(0.30f, 0.22f, 0.14f));
            printMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex }; return printMat;
        }

        private static Decal Make(string name, Material m, Vector3 pos, Quaternion rot, Vector2 size, float life, float alpha, List<Decal> list, int max)
        {
            Prune(list);
            while (list.Count >= max) { Object.Destroy(list[0].gameObject); list.RemoveAt(0); }
            var go = new GameObject(name); go.transform.SetPositionAndRotation(pos, rot); go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = Quad(); var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            var d = go.AddComponent<Decal>(); d.Setup(r, life, alpha); list.Add(d); return d;
        }

        /// <summary>A bullet hole on a surface (point and the surface's outward normal).</summary>
        public static void BulletHole(Vector3 point, Vector3 normal)
        {
            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up; normal.Normalize(); LastHoleNormal = normal;
            var rot = Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            float s = Random.Range(0.13f, 0.2f);
            Make("BulletHole", HoleMat(), point + normal * 0.012f, rot, new Vector2(s, s), 90f, 0.92f, holes, MaxHoles);
        }

        /// <summary>A boot print on flat ground, the toe pointing the way he walks.</summary>
        public static void Footprint(Vector3 point, Vector3 forward, bool right, float strength)
        {
            forward.y = 0f; if (forward.sqrMagnitude < 0.01f) return; forward.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            Vector3 p = point + side * (right ? 0.09f : -0.09f) + Vector3.up * 0.02f;
            var rot = Quaternion.LookRotation(Vector3.down, forward) * Quaternion.Euler(0f, 0f, right ? 4f : -4f);
            Make("Footprint", PrintMat(), p, rot, new Vector2(0.15f, 0.30f), 26f, 0.5f * Mathf.Clamp01(strength), prints, MaxPrints);
        }

        public static void Clear() { foreach (var d in holes) if (d != null) Object.Destroy(d.gameObject); foreach (var d in prints) if (d != null) Object.Destroy(d.gameObject); holes.Clear(); prints.Clear(); }

        private class Decal : MonoBehaviour
        {
            private Renderer r; private float born, life, alpha; private MaterialPropertyBlock mpb;
            public void Setup(Renderer rend, float seconds, float a) { r = rend; life = seconds; alpha = a; born = Time.time; mpb = new MaterialPropertyBlock(); Apply(a); }
            private void Apply(float a) { r.GetPropertyBlock(mpb); mpb.SetColor("_Color", new Color(1f, 1f, 1f, a)); r.SetPropertyBlock(mpb); }
            private void Update()
            {
                float age = Time.time - born; if (age < life * 0.6f) return;
                if (age >= life) { Destroy(gameObject); return; }
                Apply(alpha * (1f - Mathf.InverseLerp(life * 0.6f, life, age)));
            }
        }
    }
}
