using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// A soft arrow on the ground a little ahead of Jack's feet, pointing the way the stick pushes him. It shows while he is moving and
    /// fades when he stops, aims or rides, so that "which way is he going" is never a guess.
    /// </summary>
    public class DirectionCue : MonoBehaviour
    {
        [SerializeField] private PlayerMover mover;
        private Transform arrow; private Material mat; private float alpha; private Vector3 dir = Vector3.forward;
        public float Alpha => alpha;
        public Vector3 Direction => dir;

        private static Texture2D MakeArrow()
        {
            const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "DirectionArrow" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x - n / 2f + 0.5f) / (n / 2f), v = y / (float)(n - 1);              // u -1..1 across, v 0 (tail) .. 1 (tip)
                    float head = v > 0.45f ? Mathf.Abs(u) - (1f - v) * 1.55f : 9f;                      // a triangle for the head
                    float shaft = (v <= 0.5f && v > 0.08f) ? Mathf.Abs(u) - 0.17f : 9f;                // a short stem
                    float d = Mathf.Min(head, shaft);
                    float edge = Mathf.Clamp01(0.5f - d * 9f);
                    float fade = Mathf.Lerp(0.55f, 1f, v);
                    t.SetPixel(x, y, new Color(1f, 0.96f, 0.82f, edge * fade));
                }
            t.Apply(); return t;
        }

        private void Awake()
        {
            if (mover == null) mover = GetComponent<PlayerMover>();
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad); g.name = "DirectionArrow"; DestroyImmediate(g.GetComponent<Collider>());
            arrow = g.transform; arrow.SetParent(null); arrow.localScale = new Vector3(0.62f, 0.8f, 1f);
            mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = MakeArrow() };
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; g.SetActive(false);
        }
        private void OnDestroy() { if (arrow != null) Destroy(arrow.gameObject); if (mat != null) { Destroy(mat.mainTexture); Destroy(mat); } }

        private void LateUpdate()
        {
            if (mover == null || arrow == null) return;
            var d = MissionDirector.Instance;
            bool show = mover.enabled && mover.IsGrounded && mover.WishDirection != Vector3.zero && !(d != null && (d.IsMounted || d.Hud.DialogueOpen || d.InInterior));
            alpha = Mathf.MoveTowards(alpha, show ? 0.5f : 0f, Time.deltaTime / (show ? 0.1f : 0.18f));
            bool on = alpha > 0.01f; if (arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
            if (!on) return;
            if (show) dir = Vector3.Slerp(dir, mover.WishDirection, 1f - Mathf.Exp(-22f * Time.deltaTime));
            Vector3 p = transform.position + dir * 1.15f + Vector3.up * 1.0f;
            float y = transform.position.y + 0.04f;
            if (Physics.Raycast(p, Vector3.down, out var hit, 2.5f, ~(1 << 2), QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform)) y = hit.point.y + 0.04f;
            arrow.position = new Vector3(p.x, y, p.z);
            arrow.rotation = Quaternion.LookRotation(Vector3.down, dir) * Quaternion.Euler(0f, 0f, 0f);     // lying flat, the tip towards dir
            mat.color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
