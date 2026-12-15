using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// What one of Kane's men can see, drawn on the ground in front of him when Jack is creeping (crouched) nearby: a fan as wide as
    /// his eyes reach and as long as he would notice a man today (shorter at night, in dust, and against a man who keeps low).
    /// Pale when he suspects nothing, orange when he is looking, red when he is after Jack.
    /// </summary>
    public class VisionCone : MonoBehaviour
    {
        [SerializeField] private MissionNpc owner;
        private Mesh mesh; private MeshRenderer rend; private Material mat; private float shownRange = -1f;
        public bool Visible => rend != null && rend.enabled;
        public float Range => shownRange;

        private void Awake()
        {
            if (owner == null) owner = GetComponentInParent<MissionNpc>();
            var mf = gameObject.AddComponent<MeshFilter>(); rend = gameObject.AddComponent<MeshRenderer>();
            mesh = new Mesh { name = "VisionCone" }; mf.sharedMesh = mesh;
            mat = new Material(Shader.Find("Sprites/Default")); rend.sharedMaterial = mat; rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rend.receiveShadows = false; rend.enabled = false;
        }
        private void OnDestroy() { if (mat != null) Destroy(mat); if (mesh != null) Destroy(mesh); }

        private void Rebuild(float range)
        {
            const int seg = 18; float half = MissionNpc.ViewHalfAngle * Mathf.Deg2Rad;
            var v = new Vector3[seg + 2]; var c = new Color[seg + 2]; var t = new int[seg * 3];
            v[0] = Vector3.zero; c[0] = new Color(1f, 1f, 1f, 0.55f);
            for (int i = 0; i <= seg; i++) { float a = Mathf.Lerp(-half, half, i / (float)seg); v[i + 1] = new Vector3(Mathf.Sin(a) * range, 0f, Mathf.Cos(a) * range); c[i + 1] = new Color(1f, 1f, 1f, 0.12f); }
            for (int i = 0; i < seg; i++) { t[i * 3] = 0; t[i * 3 + 1] = i + 1; t[i * 3 + 2] = i + 2; }
            mesh.Clear(); mesh.vertices = v; mesh.colors = c; mesh.triangles = t; mesh.RecalculateBounds(); shownRange = range;
        }

        private void LateUpdate()
        {
            var dir = MissionDirector.Instance; if (owner == null || dir == null || dir.Player == null) return;
            bool show = dir.PlayerCrouched && !owner.IsDead && !owner.Riding && owner.FlatDistance < 40f && !dir.InInterior;
            if (rend.enabled != show) rend.enabled = show;
            if (!show) return;
            float range = owner.NoticeRangeNow(dir);
            if (Mathf.Abs(range - shownRange) > 0.15f) Rebuild(range);
            transform.position = owner.transform.position + Vector3.up * (0.08f + WorldLayout.HillHeight(owner.transform.position) * 0f);
            transform.rotation = Quaternion.Euler(0f, owner.transform.eulerAngles.y, 0f);
            mat.color = owner.State == Awareness.Idle ? new Color(1f, 0.95f, 0.6f, 0.55f) : owner.State == Awareness.Suspicious || owner.State == Awareness.Warned ? new Color(1f, 0.6f, 0.2f, 0.7f) : new Color(1f, 0.2f, 0.15f, 0.75f);
        }
    }
}
