using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastDraw.Editor
{
    /// <summary>
    /// Everything outside the town: wagon road with three branches, pine forest with footpaths, cliffs around the valley and the
    /// landmarks (farm and broken windmill, dry river and bridge, outlaw camp, burnt tree, old well and graves, the ridge that hides
    /// the Miller place). All meshes are generated here (own work, no third-party content).
    /// </summary>
    public static partial class Environment
    {
        const string GenDir = "Assets/Art/Environment/Generated";
        static Material mTrunk, mPine, mLeaf, mBush, mChar, mRockW, mWoodOld, mStone, mCanvas;
        static Mesh pineMesh, oakMesh, bushMesh, deadMesh, rockMesh;
        static Transform wild;
        /// <summary>Crates and logs at the camp that outlaws can fight from (turned into cover points by the mission builder).</summary>
        public static readonly List<GameObject> CampCover = new List<GameObject>();
        public static Transform CampFire;

        // ------------------------------------------------------------------ mesh helpers
        class MB
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int>[] t = { new List<int>(), new List<int>() };
            public int Add(Vector3 p) { v.Add(p); uv.Add(new Vector2(p.x * 0.3f, p.y * 0.3f)); return v.Count - 1; }
            /// <summary>Flat shaded triangle (own vertices), so the low-poly shapes read as facets.</summary>
            public void Tri(int sub, Vector3 a, Vector3 c, Vector3 b) { t[sub].Add(Add(a)); t[sub].Add(Add(b)); t[sub].Add(Add(c)); }   // Unity front faces are clockwise
            public void Cone(int sub, Vector3 baseC, float r, Vector3 tip, int sides, float r2 = 0f)
            {
                Vector3 axis = (tip - baseC).normalized; Vector3 x = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized, z = Vector3.Cross(axis, x);
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 d0 = x * Mathf.Cos(a0) + z * Mathf.Sin(a0), d1 = x * Mathf.Cos(a1) + z * Mathf.Sin(a1);
                    if (r2 <= 0f) Tri(sub, baseC + d0 * r, tip, baseC + d1 * r);
                    else { Tri(sub, baseC + d0 * r, tip + d0 * r2, tip + d1 * r2); Tri(sub, baseC + d0 * r, tip + d1 * r2, baseC + d1 * r); }
                }
            }
            public void Blob(int sub, Vector3 c, Vector3 radii, int seed, float rough, int subdiv = 1)
            {
                float tt = (1f + Mathf.Sqrt(5f)) / 2f;
                var p = new List<Vector3> { new Vector3(-1, tt, 0), new Vector3(1, tt, 0), new Vector3(-1, -tt, 0), new Vector3(1, -tt, 0), new Vector3(0, -1, tt), new Vector3(0, 1, tt), new Vector3(0, -1, -tt), new Vector3(0, 1, -tt), new Vector3(tt, 0, -1), new Vector3(tt, 0, 1), new Vector3(-tt, 0, -1), new Vector3(-tt, 0, 1) };
                for (int i = 0; i < p.Count; i++) p[i] = p[i].normalized;
                var f = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
                for (int s = 0; s < subdiv; s++)
                {
                    var nf = new List<int>(); var cache = new Dictionary<long, int>();
                    int Mid(int a, int b) { long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; if (cache.TryGetValue(k, out int m)) return m; p.Add(((p[a] + p[b]) * 0.5f).normalized); cache[k] = p.Count - 1; return p.Count - 1; }
                    for (int i = 0; i < f.Count; i += 3) { int a = f[i], b = f[i + 1], cc = f[i + 2], ab = Mid(a, b), bc = Mid(b, cc), ca = Mid(cc, a); nf.AddRange(new[] { a, ab, ca, b, bc, ab, cc, ca, bc, ab, bc, ca }); }
                    f = nf;
                }
                var q = new Vector3[p.Count];
                for (int i = 0; i < p.Count; i++) { float k = 1f + rough * (Hash(i * 7 + seed, seed * 13 + i) - 0.5f) * 2f; q[i] = c + Vector3.Scale(p[i] * k, radii); }
                for (int i = 0; i < f.Count; i += 3) Tri(sub, q[f[i]], q[f[i + 1]], q[f[i + 2]]);
            }
            public Mesh Save(string name)
            {
                var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, uv);
                bool two = t[1].Count > 0; m.subMeshCount = two ? 2 : 1; m.SetTriangles(t[0], 0); if (two) m.SetTriangles(t[1], 1);
                m.RecalculateNormals(); m.RecalculateBounds();
                WesternAssets.EnsureFolder(GenDir); string path = GenDir + "/" + name + ".asset";
                AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path); return m;
            }
        }

        static void BuildMeshes()
        {
            var b = new MB();   // pine: trunk + three skirts
            b.Cone(0, Vector3.zero, 0.22f, new Vector3(0, 2.6f, 0), 6, 0.14f);
            b.Cone(1, new Vector3(0, 1.3f, 0), 2.1f, new Vector3(0, 4.4f, 0), 8);
            b.Cone(1, new Vector3(0, 3.1f, 0), 1.6f, new Vector3(0, 6.2f, 0), 8);
            b.Cone(1, new Vector3(0, 4.9f, 0), 1.05f, new Vector3(0, 7.9f, 0), 8);
            pineMesh = b.Save("Tree_Pine");
            b = new MB();       // broadleaf: trunk + two lumpy crowns
            b.Cone(0, Vector3.zero, 0.3f, new Vector3(0.1f, 3.2f, 0), 6, 0.18f);
            b.Blob(1, new Vector3(0, 4.3f, 0), new Vector3(2.5f, 1.8f, 2.4f), 3, 0.16f);
            b.Blob(1, new Vector3(0.9f, 3.3f, 0.5f), new Vector3(1.5f, 1.1f, 1.5f), 5, 0.2f, 0);
            oakMesh = b.Save("Tree_Broadleaf");
            b = new MB(); b.Blob(0, new Vector3(0, 0.55f, 0), new Vector3(1.1f, 0.75f, 1.0f), 9, 0.22f, 0); bushMesh = b.Save("Bush");
            b = new MB();       // dead tree: tapering trunk and bare limbs
            b.Cone(0, Vector3.zero, 0.3f, new Vector3(0.2f, 3.4f, 0), 6, 0.16f);
            b.Cone(0, new Vector3(0.2f, 3.4f, 0), 0.16f, new Vector3(-0.3f, 5.6f, 0.3f), 5);
            b.Cone(0, new Vector3(0.12f, 2.4f, 0), 0.11f, new Vector3(1.7f, 4.2f, 0.4f), 5);
            b.Cone(0, new Vector3(0.1f, 2.9f, 0), 0.1f, new Vector3(-1.4f, 4.0f, -0.7f), 5);
            b.Cone(0, new Vector3(0.9f, 3.35f, 0.2f), 0.06f, new Vector3(1.3f, 4.9f, -0.5f), 4);
            deadMesh = b.Save("Tree_Dead");
            b = new MB(); b.Blob(0, new Vector3(0, 0.35f, 0), new Vector3(0.5f, 0.5f, 0.5f), 21, 0.24f); rockMesh = b.Save("Rock_Lumpy");

            mTrunk = WesternAssets.Lit("Wild_Trunk", null, null, new Color(0.34f, 0.25f, 0.18f), 0.03f, 0f);
            mPine = WesternAssets.Lit("Wild_Pine", null, null, new Color(0.17f, 0.30f, 0.17f), 0.05f, 0f);
            mLeaf = WesternAssets.Lit("Wild_Leaf", null, null, new Color(0.33f, 0.42f, 0.20f), 0.05f, 0f);
            mBush = WesternAssets.Lit("Wild_Bush", null, null, new Color(0.42f, 0.44f, 0.24f), 0.05f, 0f);
            mChar = WesternAssets.Lit("Wild_Charred", null, null, new Color(0.07f, 0.06f, 0.06f), 0.12f, 0f);
            mRockW = WesternAssets.Lit("Wild_Rock", SandTex(), null, new Color(0.64f, 0.55f, 0.47f), 0.04f, 0f, new Vector2(3f, 3f));
            mWoodOld = WesternAssets.Lit("Wild_OldWood", PlankTex(), null, new Color(0.50f, 0.44f, 0.38f), 0.04f, 0f, new Vector2(1f, 1f));
            mStone = WesternAssets.Lit("Wild_Stone", SandTex(), null, new Color(0.58f, 0.57f, 0.55f), 0.05f, 0f, new Vector2(2f, 2f));
            mCanvas = WesternAssets.Lit("Wild_Canvas", null, null, new Color(0.78f, 0.72f, 0.58f), 0.03f, 0f);
            mCanvas.SetFloat("_Cull", 0f);
        }

        static GameObject Place(string name, Mesh mesh, Vector3 pos, float yaw, Vector3 scale, Material m0, Material m1 = null, float trunkRadius = 0f, Transform parent = null)
        {
            var g = new GameObject(name); g.transform.SetParent(parent != null ? parent : wild, false);
            pos.y += WorldLayout.HillHeight(pos);          // things stand on the hill, not inside it
            g.transform.position = pos; g.transform.rotation = Quaternion.Euler(0f, yaw, 0f); g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = m1 != null ? new[] { m0, m1 } : new[] { m0 };
            if (mesh == bushMesh || (mesh == rockMesh && trunkRadius < 0f))
            {   // small things are only drawn when they are big enough on screen to matter
                var lod = g.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(0.035f, new Renderer[] { r }) }); r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (trunkRadius > 0f) { var c = g.AddComponent<CapsuleCollider>(); c.radius = trunkRadius; c.height = 3.2f; c.center = new Vector3(0f, 1.6f, 0f); }
            return g;
        }
        static GameObject Rock(Vector3 pos, Vector3 size, float yaw, bool solid, Material mat = null, Transform parent = null)
        {
            var g = Place("Rock", rockMesh, pos, yaw, size, mat != null ? mat : mRockW, null, size.y < 2.5f ? -1f : 0f, parent);
            if (solid)
            {
                // Not the lumpy shape itself: Jack wedged himself into the creases between rocks and climbed half-way up them and stuck there
                // (owner, phone, 2026-12-15). A plain upright cylinder per rock: nothing to climb, and neighbours overlap into one smooth wall.
                var block = new GameObject("RockBlock"); block.transform.SetParent(g.transform.parent, false); block.transform.position = g.transform.position;
                var cap = block.AddComponent<CapsuleCollider>(); cap.radius = 0.47f * (size.x + size.z) * 0.5f; cap.height = Mathf.Max(cap.radius * 2f, size.y * 0.85f); cap.center = new Vector3(0f, cap.height * 0.5f - cap.radius * 0.5f, 0f);
            }
            return g;
        }
        /// <summary>A square timber from a to b (local to the parent).</summary>
        static GameObject Beam(string name, Transform parent, Vector3 a, Vector3 b, float thick, Material mat, bool collider = false)
        {
            var g = Box(name, parent, (a + b) * 0.5f, new Vector3(thick, thick, Vector3.Distance(a, b)), mat, collider);
            g.transform.localRotation = Quaternion.LookRotation(b - a); return g;
        }
        static GameObject Cyl(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = true)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = name; g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale; g.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            if (collider) g.AddComponent<BoxCollider>();
            return g;
        }
        static Transform Group(string name, Vector3 pos, float yaw = 0f)
        {
            var t = new GameObject(name).transform; t.SetParent(root, false); t.position = pos; t.rotation = Quaternion.Euler(0f, yaw, 0f); return t;
        }
        static void Sign(Transform parent, Vector3 pos, float yaw, string text, float w = 1.5f)
        {
            var board = Box("SignBoard", parent, pos, new Vector3(w, 0.32f, 0.05f), mWoodOld, false); board.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (font == null) return;
            for (int side = -1; side <= 1; side += 2)
            {
                var tg = new GameObject("SignText"); tg.transform.SetParent(board.transform, false);
                tg.transform.localPosition = new Vector3(0, 0, side * 0.6f); tg.transform.localRotation = Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f);
                tg.transform.localScale = new Vector3(1f / w, 1f / 0.32f, 1f / 0.05f);
                var t = tg.AddComponent<TextMeshPro>(); t.font = font; t.text = text; t.fontSize = 2.2f; t.alignment = TextAlignmentOptions.Center;
                t.color = new Color(0.16f, 0.12f, 0.09f); t.rectTransform.sizeDelta = new Vector2(w, 0.32f); t.enableWordWrapping = false; t.fontStyle = FontStyles.Bold;
            }
        }

        // ------------------------------------------------------------------ ground: roads, paths, forest floor
        static void Strip(string name, Vector3[] line, float width, float y, Material mat)
        {
            // resample so bends are rounded a little
            var pts = new List<Vector3>();
            for (int i = 0; i + 1 < line.Length; i++) { int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(line[i], line[i + 1]) / 4f)); for (int k = 0; k < n; k++) pts.Add(Vector3.Lerp(line[i], line[i + 1], k / (float)n)); }
            pts.Add(line[line.Length - 1]);
            for (int pass = 0; pass < 2; pass++) for (int i = 1; i + 1 < pts.Count; i++) pts[i] = (pts[i - 1] + pts[i] * 2f + pts[i + 1]) * 0.25f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>(); float run = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 d = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized; Vector3 side = new Vector3(-d.z, 0f, d.x);
                if (i > 0) run += Vector3.Distance(pts[i], pts[i - 1]);
                float w = width * (0.92f + 0.16f * Hash(i * 3 + (int)(width * 10), name.Length));
                v.Add(pts[i] - side * w * 0.5f + Vector3.up * y); v.Add(pts[i] + side * w * 0.5f + Vector3.up * y);
                uv.Add(new Vector2(0f, run / width)); uv.Add(new Vector2(1f, run / width));
                if (i > 0) { int k = i * 2; tr.AddRange(new[] { k - 2, k - 1, k, k - 1, k + 1, k }); }
            }
            var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateNormals(); m.RecalculateBounds();
            string path = GenDir + "/" + name + ".asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path);
            var g = new GameObject(name); g.transform.SetParent(wild, false); g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static string RoadTex() => GenTex("gen_road", (u, v) =>
        {
            float rut = Mathf.Min(Mathf.Abs(u - 0.27f), Mathf.Abs(u - 0.73f));           // two wheel ruts
            float k = 0.70f + 0.10f * (PNoise(u * 8, v * 8, 8) - 0.5f) + 0.08f * (Hash((int)(u * 256), (int)(v * 256)) - 0.5f) - 0.10f * Mathf.Clamp01(1f - rut / 0.07f);
            float edge = Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.12f); k = Mathf.Lerp(0.80f, k, edge);
            return new Color(k * 0.90f, k * 0.76f, k * 0.58f, 1f);
        });
        static string ForestFloorTex()
        {
            string path = Tex + "gen_forestfloor.png"; const int n = 512;
            if (!System.IO.File.Exists(path))
            {
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float big = Noise(u * 9, v * 9), mid = Noise(u * 40, v * 40), fine = Hash(x, y);
                    float k = 0.55f + 0.30f * (big - 0.5f) + 0.18f * (mid - 0.5f) + 0.10f * (fine - 0.5f);
                    var c = Color.Lerp(new Color(0.42f, 0.36f, 0.24f), new Color(0.36f, 0.44f, 0.24f), Mathf.Clamp01(big * 1.3f - 0.1f)) * (0.75f + k * 0.5f);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) / 0.07f;                // ragged border
                    c.a = Mathf.Clamp01(edge + (mid - 0.5f) * 1.2f + (fine - 0.5f) * 0.5f) > 0.5f ? 1f : 0f;
                    t.SetPixel(x, y, c);
                }
                System.IO.File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return path;
        }
        static Material Cutout(Material m) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)RenderQueue.AlphaTest; m.SetOverrideTag("RenderType", "TransparentCutout"); EditorUtility.SetDirty(m); return m; }
        static void Patch(string name, Vector3 centre, Vector2 size, float y, Material mat, float yaw = 0f)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad); g.name = name; g.transform.SetParent(wild, false);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.position = centre + Vector3.up * y; g.transform.rotation = Quaternion.Euler(90f, yaw, 0f); g.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ the whole outside world
        static void Wilderness()
        {
            wild = new GameObject("Wilderness").transform; wild.SetParent(root, false);
            CampCover.Clear();
            BuildMeshes();

            var road = WesternAssets.Lit("Wild_Road", RoadTex(), Tex + "brown_mud_dry_nor_gl_1k.jpg", new Color(0.92f, 0.86f, 0.78f), 0.04f, 0f);
            var path = WesternAssets.Lit("Wild_Path", SandTex(), null, new Color(0.60f, 0.50f, 0.36f), 0.03f, 0f, new Vector2(1f, 1f));
            var floor = Cutout(WesternAssets.Lit("Wild_ForestFloor", ForestFloorTex(), null, Color.white, 0.02f, 0f));
            var gravel = WesternAssets.Lit("Wild_Riverbed", SandTex(), null, new Color(0.74f, 0.72f, 0.68f), 0.06f, 0f, new Vector2(1f, 1f));

            Patch("ForestFloor", new Vector3(0f, 0f, 176f), new Vector2(290f, 130f), 0.02f, floor);
            for (int i = 0; i < WorldLayout.Roads.Length; i++) Strip("Road_" + i, WorldLayout.Roads[i], WorldLayout.RoadWidth, 0.05f + i * 0.004f, road);
            for (int i = 0; i < WorldLayout.Paths.Length; i++) Strip("Path_" + i, WorldLayout.Paths[i], WorldLayout.PathWidth, 0.07f + i * 0.004f, path);
            Vector3[] river = { new Vector3(70f, 0f, -40f), new Vector3(80f, 0f, 10f), new Vector3(74f, 0f, 48f), new Vector3(79f, 0f, 74f), new Vector3(72f, 0f, 100f), new Vector3(84f, 0f, 124f) };
            Strip("Riverbed", river, 13f, 0.09f, gravel);

            Forest(river);
            Cliffs();
            CrossroadsSign();
            FarmAndWindmill();
            BridgeAndWagon(river);
            OutlawCamp();
            BurntTree();
            WellAndGraves();
            HunterBlind();
            Hills();
            MillerClearing();
            Dress();
        }

        static bool Clear(Vector3 p, float pathGap = 1.7f)
        {
            if (Vector3.Distance(new Vector3(p.x, 0f, p.z), WorldLayout.Hills[0].centre) < 4.5f) return false;      // the top of Lookout Hill stays open
            if (WorldLayout.PathDistance(p) < pathGap || WorldLayout.RoadDistance(p) < 4.5f) return false;
            if (Vector3.Distance(p, WorldLayout.House) < 21f) return false;
            foreach (var (c, r) in new[] { (WorldLayout.BurntTree, 6f), (WorldLayout.Well, 5f), (WorldLayout.Graves, 4.5f), (WorldLayout.HunterBlind, 4.5f), (WorldLayout.Camp, 15f), (WorldLayout.Farm, 9f), (WorldLayout.Windmill, 7f), (WorldLayout.Wagon, 6f), (WorldLayout.Crossroads, 6f) })
                if (Vector3.Distance(p, c) < r) return false;
            return !WorldLayout.InTown(p);
        }

        static void Tree(Vector3 p, System.Random rng, float pineChance)
        {
            float s = 0.85f + (float)rng.NextDouble() * 0.6f, yaw = (float)rng.NextDouble() * 360f;
            if (rng.NextDouble() < pineChance) Place("Pine", pineMesh, p, yaw, new Vector3(s, s * (0.9f + (float)rng.NextDouble() * 0.35f), s), mTrunk, mPine, 0.26f);
            else Place("Tree", oakMesh, p, yaw, Vector3.one * s, mTrunk, mLeaf, 0.3f);
        }

        static void Forest(Vector3[] river)
        {
            var rng = new System.Random(1881);
            // the deep forest: a jittered grid, thinner towards its southern edge, open along the footpaths and at the landmarks
            const float cell = 4.3f;
            for (float z = 114f; z < 232f; z += cell)
                for (float x = -124f; x < 124f; x += cell)
                {
                    var p = new Vector3(x + ((float)rng.NextDouble() - 0.5f) * cell * 0.9f, 0f, z + ((float)rng.NextDouble() - 0.5f) * cell * 0.9f);
                    float edge = Mathf.InverseLerp(112f, 128f, p.z);
                    if (rng.NextDouble() > Mathf.Lerp(0.25f, 0.93f, edge) || !Clear(p)) continue;
                    bool outside = p.x < WorldLayout.Min.x - 2f || p.x > WorldLayout.Max.x + 2f || p.z > WorldLayout.Max.y + 2f;
                    if (outside && rng.NextDouble() > 0.6f) continue;
                    Tree(p, rng, 0.78f);
                    if (rng.NextDouble() < 0.45f)
                    {
                        var q = p + new Vector3(((float)rng.NextDouble() - 0.5f) * 4f, 0f, ((float)rng.NextDouble() - 0.5f) * 4f);
                        if (Clear(q, 1.2f)) Place("Bush", bushMesh, q, (float)rng.NextDouble() * 360f, Vector3.one * (0.8f + (float)rng.NextDouble() * 0.9f), mBush);
                    }
                }
            // the open country between town and forest: lone trees, brush, a line of cottonwoods along the dry river
            for (int i = 0; i < 70; i++)
            {
                var p = new Vector3(-100f + (float)rng.NextDouble() * 200f, 0f, 34f + (float)rng.NextDouble() * 80f);
                if (Clear(p)) { if (rng.NextDouble() < 0.25f) Place("DeadTree", deadMesh, p, (float)rng.NextDouble() * 360f, Vector3.one * (0.9f + (float)rng.NextDouble() * 0.5f), mTrunk, null, 0.3f); else Tree(p, rng, 0.2f); }
            }
            for (int i = 0; i < 260; i++)
            {
                var p = new Vector3(-104f + (float)rng.NextDouble() * 208f, 0f, -30f + (float)rng.NextDouble() * 150f);
                if (Clear(p, 1f) && WorldLayout.RoadDistance(p) > 3.2f) Place("Bush", bushMesh, p, (float)rng.NextDouble() * 360f, new Vector3(0.6f + (float)rng.NextDouble(), 0.5f + (float)rng.NextDouble() * 0.6f, 0.6f + (float)rng.NextDouble()), mBush);
            }
            for (int i = 0; i + 1 < river.Length; i++)
                for (int k = 0; k < 7; k++)
                {
                    Vector3 c = Vector3.Lerp(river[i], river[i + 1], k / 7f); Vector3 d = (river[i + 1] - river[i]).normalized; Vector3 side = new Vector3(-d.z, 0f, d.x);
                    float sgn = rng.NextDouble() < 0.5 ? -1f : 1f;
                    var p = c + side * sgn * (8.5f + (float)rng.NextDouble() * 4f);
                    if (Clear(p) && p.z > -30f && p.z < 118f && rng.NextDouble() < 0.6f) Tree(p, rng, 0f);
                    var rp = c + side * sgn * (6.3f + (float)rng.NextDouble());           // stones along the bank
                    if (WorldLayout.RoadDistance(rp) > 5f) Rock(rp, new Vector3(1.5f + (float)rng.NextDouble() * 2f, 0.8f + (float)rng.NextDouble(), 1.5f + (float)rng.NextDouble() * 2f), (float)rng.NextDouble() * 360f, false, mStone);
                    var inb = c + side * ((float)rng.NextDouble() - 0.5f) * 9f;
                    if (WorldLayout.RoadDistance(inb) > 5f) Rock(inb + Vector3.up * 0.02f, Vector3.one * (0.4f + (float)rng.NextDouble() * 0.7f), (float)rng.NextDouble() * 360f, false, mStone);
                }
        }

        /// <summary>Red rock walls just outside the invisible boundary, so the edge of the map is a cliff and not thin air.</summary>
        static void Cliffs()
        {
            var cliff = WesternAssets.Lit("Wild_Cliff", SandTex(), null, new Color(0.70f, 0.50f, 0.38f), 0.03f, 0f, new Vector2(4f, 4f));
            var rng = new System.Random(77);
            void Wall(Vector3 a, Vector3 b)
            {
                int n = Mathf.CeilToInt(Vector3.Distance(a, b) / 17f);
                for (int i = 0; i <= n; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, i / (float)n) + new Vector3(((float)rng.NextDouble() - 0.5f) * 5f, -1.5f, ((float)rng.NextDouble() - 0.5f) * 5f);
                    Rock(p, new Vector3(24f + (float)rng.NextDouble() * 12f, 22f + (float)rng.NextDouble() * 22f, 24f + (float)rng.NextDouble() * 12f), (float)rng.NextDouble() * 360f, false, cliff);
                }
            }
            // The rocks are up to 22 m across from their centre, so the line of centres stays 26 m outside the invisible wall:
            // found on the phone (2026-12-13), Jack could walk into the picture of a cliff and see nothing but rock.
            const float off = 26f;
            float w = WorldLayout.Min.x - off, e = WorldLayout.Max.x + off, n = WorldLayout.Max.y + off, s = WorldLayout.Min.y - off;
            Wall(new Vector3(w, 0f, s), new Vector3(w, 0f, n));
            Wall(new Vector3(e, 0f, s), new Vector3(e, 0f, n));
            Wall(new Vector3(w, 0f, n), new Vector3(e, 0f, n));
            Wall(new Vector3(w, 0f, s), new Vector3(-36f, 0f, s));
            Wall(new Vector3(36f, 0f, s), new Vector3(e, 0f, s));
        }

        static void CrossroadsSign()
        {
            var g = Group("Crossroads_Sign", WorldLayout.Crossroads + new Vector3(3.6f, 0f, 3.4f), 0f);
            Box("Post", g, new Vector3(0, 1.4f, 0), new Vector3(0.16f, 2.8f, 0.16f), mWoodOld);
            Sign(g, new Vector3(0, 2.5f, 0), 8f, "DUST CREEK  1 MI");
            Sign(g, new Vector3(0, 2.1f, 0), 100f, "HOLLIS FARM");
            Sign(g, new Vector3(0, 1.7f, 0), -78f, "RIVER CROSSING");
            // a fourth board was torn off: the west road is nobody's business
            var torn = Box("TornBoard", g, new Vector3(-0.9f, 0.06f, 0.5f), new Vector3(1.2f, 0.05f, 0.3f), mWoodOld, false); torn.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
        }

        static void Fence(Transform parent, Vector3[] pts, int gapEvery = 0)
        {
            int k = 0;
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(pts[i], pts[i + 1]) / 2.4f));
                for (int j = 0; j < n; j++, k++)
                {
                    Vector3 a = Vector3.Lerp(pts[i], pts[i + 1], j / (float)n), b = Vector3.Lerp(pts[i], pts[i + 1], (j + 1) / (float)n);
                    float lean = (Hash(k, 5) - 0.5f) * 0.25f;
                    Beam("FencePost", parent, a, a + new Vector3(lean, 1.15f, 0f), 0.13f, mWoodOld);
                    if (gapEvery > 0 && k % gapEvery == gapEvery - 1) { Beam("FallenRail", parent, a + Vector3.up * 0.08f, b + new Vector3(0.4f, 0.08f, 0.5f), 0.08f, mWoodOld); continue; }
                    Beam("Rail", parent, a + Vector3.up * 0.95f, b + Vector3.up * 0.95f, 0.08f, mWoodOld, true).GetComponent<BoxCollider>().size = new Vector3(1.5f, 12f, 1f);
                    Beam("Rail", parent, a + Vector3.up * 0.5f, b + Vector3.up * 0.5f, 0.08f, mWoodOld);
                }
            }
        }

        static void FarmAndWindmill()
        {
            // the Hollis farm: burned-out farmhouse, a dry field, and the windmill that lost half its blades
            var farm = Group("Farm", WorldLayout.Farm + new Vector3(11f, 0f, 5f), -12f);
            Box("Foundation", farm, new Vector3(0, 0.2f, 0), new Vector3(8f, 0.4f, 6f), mStone);
            Box("WallBack", farm, new Vector3(0, 1.7f, 2.9f), new Vector3(8f, 2.6f, 0.25f), mWoodOld);
            Box("WallSide", farm, new Vector3(-3.9f, 1.3f, 0.6f), new Vector3(0.25f, 1.8f, 4.6f), mWoodOld);
            Box("WallStub", farm, new Vector3(3.9f, 0.9f, 1.8f), new Vector3(0.25f, 1.0f, 2.2f), mChar);
            Box("Chimney", farm, new Vector3(2.6f, 2.4f, 2.4f), new Vector3(1.2f, 4.4f, 1.0f), mStone);
            Beam("FallenBeam", farm, new Vector3(-3.6f, 2.2f, 0.4f), new Vector3(1.8f, 0.5f, -1.6f), 0.22f, mChar);
            Beam("FallenBeam", farm, new Vector3(-1f, 0.5f, -2.2f), new Vector3(2.9f, 0.5f, -0.4f), 0.2f, mChar);
            var field = Group("Farm_Field", WorldLayout.Farm + new Vector3(-22f, 0f, -12f));
            Fence(field, new[] { new Vector3(-12f, 0, -9f), new Vector3(12f, 0, -9f), new Vector3(12f, 0, 9f), new Vector3(-12f, 0, 9f), new Vector3(-12f, 0, -9f) }, 6);
            var crow = Group("Scarecrow", WorldLayout.Farm + new Vector3(-22f, 0f, -12f), 150f);
            Box("Pole", crow, new Vector3(0, 1.1f, 0), new Vector3(0.1f, 2.2f, 0.1f), mWoodOld);
            Box("Arms", crow, new Vector3(0, 1.6f, 0), new Vector3(1.7f, 0.09f, 0.09f), mWoodOld, false);
            Box("Coat", crow, new Vector3(0, 1.35f, 0), new Vector3(0.6f, 0.75f, 0.2f), mCanvas, false);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere); head.name = "Head"; head.transform.SetParent(crow, false); head.transform.localPosition = new Vector3(0, 2.0f, 0); head.transform.localScale = Vector3.one * 0.34f;
            head.GetComponent<Renderer>().sharedMaterial = mCanvas; Object.DestroyImmediate(head.GetComponent<Collider>());
            Cyl("HatBrim", crow, new Vector3(0, 2.16f, 0), new Vector3(0.62f, 0.015f, 0.62f), mTrunk, false);
            Cyl("HatCrown", crow, new Vector3(0, 2.25f, 0), new Vector3(0.3f, 0.09f, 0.3f), mTrunk, false);

            var mill = Group("Windmill", WorldLayout.Windmill, 20f);
            const float H = 9.5f;
            Vector3[] foot = { new Vector3(-1.7f, 0, -1.7f), new Vector3(1.7f, 0, -1.7f), new Vector3(1.7f, 0, 1.7f), new Vector3(-1.7f, 0, 1.7f) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 top = new Vector3(foot[i].x * 0.22f, H, foot[i].z * 0.22f);
                Beam("Leg", mill, foot[i], top, 0.2f, mWoodOld, true);
                for (int k = 1; k <= 3; k++)
                {
                    float t0 = k / 4f; Vector3 a = Vector3.Lerp(foot[i], top, t0), nx = Vector3.Lerp(foot[(i + 1) % 4], new Vector3(foot[(i + 1) % 4].x * 0.22f, H, foot[(i + 1) % 4].z * 0.22f), t0);
                    if (!(k == 2 && i == 1)) Beam("Brace", mill, a, nx, 0.1f, mWoodOld);
                }
            }
            Box("Platform", mill, new Vector3(0, H, 0), new Vector3(1.5f, 0.12f, 1.5f), mWoodOld, false);
            var wheel = new GameObject("Wheel").transform; wheel.SetParent(mill, false); wheel.localPosition = new Vector3(0, H + 0.9f, 0.8f); wheel.localRotation = Quaternion.Euler(8f, 0f, 14f);
            Cyl("Hub", wheel, Vector3.zero, new Vector3(0.4f, 0.12f, 0.4f), mWoodOld, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 12; i++)
            {
                if (i == 2 || i == 3 || i == 7 || i == 8 || i == 9) continue;            // blades the wind took
                var bl = Box("Blade", wheel, Quaternion.Euler(0, 0, i * 30f) * new Vector3(0, 1.45f, 0), new Vector3(0.5f, 2.1f, 0.04f), mWoodOld, false);
                bl.transform.localRotation = Quaternion.Euler(0, 0, i * 30f) * Quaternion.Euler(0f, 18f, 0f);
            }
            var hang = Box("HangingBlade", mill, new Vector3(0.5f, H - 0.9f, 0.9f), new Vector3(0.5f, 2.1f, 0.04f), mWoodOld, false); hang.transform.localRotation = Quaternion.Euler(10f, 20f, 160f);
            Beam("Tail", mill, new Vector3(0, H + 0.9f, 0.4f), new Vector3(0, H + 1.0f, -2.2f), 0.1f, mWoodOld);
            Box("Vane", mill, new Vector3(0, H + 1.05f, -2.4f), new Vector3(0.04f, 0.9f, 1.2f), mWoodOld, false);
            Cyl("Tank", mill, new Vector3(4.2f, 0.9f, 0.5f), new Vector3(2.6f, 0.9f, 2.6f), mWoodOld);
            Box("BladeOnGround", mill, new Vector3(-2.6f, 0.04f, 2.2f), new Vector3(0.5f, 0.04f, 2.1f), mWoodOld, false).transform.localRotation = Quaternion.Euler(0f, 40f, 0f);
        }

        static void BridgeAndWagon(Vector3[] river)
        {
            Vector3 dir = (WorldLayout.Bridge - new Vector3(40f, 0f, 67f)).normalized; float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            var br = Group("Bridge", WorldLayout.Bridge + dir * 3f, yaw);
            const float L = 15f, Hh = 0.85f, W = 3.8f, R = 5.5f;
            Box("Deck", br, new Vector3(0, Hh - 0.1f, 0), new Vector3(W, 0.2f, L), mWoodOld);
            for (int s = -1; s <= 1; s += 2)
            {
                var ramp = Box("Ramp", br, new Vector3(0, Hh * 0.5f - 0.1f, s * (L * 0.5f + R * 0.5f - 0.05f)), new Vector3(W, 0.2f, Mathf.Sqrt(R * R + Hh * Hh)), mWoodOld);
                ramp.transform.localRotation = Quaternion.Euler(s * Mathf.Atan2(Hh, R) * Mathf.Rad2Deg, 0f, 0f);
                for (int e = -1; e <= 1; e += 2)
                {
                    float x = e * (W * 0.5f - 0.1f);
                    if (!(s > 0 && e > 0)) Beam("Rail", br, new Vector3(x, Hh + 0.95f, s * 0.2f), new Vector3(x, Hh + 0.95f, s * L * 0.5f), 0.1f, mWoodOld, true);   // one length of rail is gone
                    for (int k = 0; k < 3; k++) Box("RailPost", br, new Vector3(x, Hh + 0.45f, s * (0.6f + k * 3.3f)), new Vector3(0.14f, 1.1f, 0.14f), mWoodOld, false);
                }
                for (int k = 0; k < 2; k++) Box("Pile", br, new Vector3((k * 2 - 1) * 1.5f, Hh * 0.5f - 0.2f, s * 4.2f), new Vector3(0.3f, Hh, 0.3f), mWoodOld, false);
            }
            // a wagon that never made the far side
            var wag = Group("Wagon_Wreck", WorldLayout.Wagon, 35f);
            var bed = Box("Bed", wag, new Vector3(0, 0.75f, 0), new Vector3(1.6f, 0.5f, 3.2f), mWoodOld); bed.transform.localRotation = Quaternion.Euler(0f, 0f, 13f);
            Box("Seat", wag, new Vector3(-0.1f, 1.15f, 1.3f), new Vector3(1.5f, 0.12f, 0.5f), mWoodOld, false).transform.localRotation = Quaternion.Euler(0f, 0f, 13f);
            Cyl("Wheel", wag, new Vector3(-0.95f, 0.55f, 1.0f), new Vector3(1.1f, 0.05f, 1.1f), mWoodOld, false).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Cyl("Wheel", wag, new Vector3(-0.95f, 0.55f, -1.0f), new Vector3(1.1f, 0.05f, 1.1f), mWoodOld, false).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Cyl("Wheel", wag, new Vector3(1.0f, 0.75f, -1.0f), new Vector3(1.1f, 0.05f, 1.1f), mWoodOld, false).transform.localRotation = Quaternion.Euler(0f, 0f, 78f);
            Cyl("WheelOff", wag, new Vector3(2.3f, 0.05f, 1.6f), new Vector3(1.1f, 0.05f, 1.1f), mWoodOld, false);
            Beam("Tongue", wag, new Vector3(0, 0.5f, 1.6f), new Vector3(0.3f, 0.08f, 4.2f), 0.1f, mWoodOld);
            Prop("wooden_crate_01", WorldLayout.Wagon + new Vector3(-2.2f, 0f, -1.2f), 30f, 0.9f);
            Prop("wooden_barrels_01", WorldLayout.Wagon + new Vector3(2.4f, 0f, -2.6f), 80f, 0.9f);
        }

        static void OutlawCamp()
        {
            Vector3 c = WorldLayout.Camp;
            var camp = Group("OutlawCamp", c);
            for (int i = 0; i < 9; i++) Rock(c + Quaternion.Euler(0, i * 40f, 0) * new Vector3(0.75f, 0f, 0f), Vector3.one * 0.55f, i * 70f, false, mStone, camp);
            Beam("Log", camp, new Vector3(-0.4f, 0.12f, -0.3f), new Vector3(0.45f, 0.3f, 0.35f), 0.16f, mChar);
            Beam("Log", camp, new Vector3(0.4f, 0.12f, -0.3f), new Vector3(-0.35f, 0.3f, 0.3f), 0.15f, mChar);
            Beam("Log", camp, new Vector3(0f, 0.12f, 0.45f), new Vector3(0.05f, 0.32f, -0.35f), 0.15f, mChar);
            var fire = new GameObject("CampFire").transform; fire.SetParent(camp, false); fire.localPosition = new Vector3(0f, 0.25f, 0f); CampFire = fire;
            Fire(fire);
            for (int i = 0; i < 3; i++)
            {
                var tent = Group("Tent", c + Quaternion.Euler(0, 200f + i * 62f, 0) * new Vector3(8.5f, 0f, 0f), 290f + i * 62f);
                for (int s = -1; s <= 1; s += 2)
                {
                    var side = Box("Canvas", tent, new Vector3(s * 0.85f, 1.0f, 0), new Vector3(0.05f, 2.45f, 3.4f), mCanvas, false);
                    side.transform.localRotation = Quaternion.Euler(0f, 0f, s * 40f);
                }
                Beam("Ridge", tent, new Vector3(0, 1.92f, -1.8f), new Vector3(0, 1.92f, 1.8f), 0.08f, mWoodOld);
                Box("Pole", tent, new Vector3(0, 0.96f, 1.72f), new Vector3(0.08f, 1.92f, 0.08f), mWoodOld, false);
                Box("Pole", tent, new Vector3(0, 0.96f, -1.72f), new Vector3(0.08f, 1.92f, 0.08f), mWoodOld, false);
                Box("TentBlock", tent, new Vector3(0, 0.9f, 0), new Vector3(2.4f, 1.8f, 3.2f), mCanvas).GetComponent<Renderer>().enabled = false;
                Box("Bedroll", tent, new Vector3(0.2f, 0.08f, 0.2f), new Vector3(0.6f, 0.14f, 1.8f), mTrunk, false);
            }
            // things to sit on and to fight from
            (string, Vector3, float, float)[] cover = { ("wooden_crate_01", new Vector3(2.3f, 0f, 0.6f), 20f, 0.6f), ("wooden_crate_01", new Vector3(-1.6f, 0f, 2.0f), 70f, 0.6f), ("wooden_crate_01", new Vector3(5.5f, 0f, -4.5f), 15f, 1.3f), ("wooden_barrels_01", new Vector3(-6f, 0f, -4f), 0f, 1.2f), ("wooden_crate_01", new Vector3(-4.5f, 0f, 6f), 50f, 1.3f), ("wooden_barrels_01", new Vector3(6.5f, 0f, 5f), 120f, 1.2f) };
            foreach (var (fbx, p, yaw, sc) in cover)
            {
                var g = Prop(fbx, c + p, yaw, sc); g.name = "Camp_" + fbx;
                if (sc > 1f) CampCover.Add(g); else foreach (var col in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);   // seats: the men sit on these
            }
            var rail = Group("Camp_Hitch", c + new Vector3(9f, 0f, -7f), 40f);
            Box("Rail", rail, new Vector3(0, 1.0f, 0), new Vector3(0.12f, 0.12f, 3f), mWoodOld);
            Box("PostA", rail, new Vector3(0, 0.55f, -1.3f), new Vector3(0.18f, 1.1f, 0.18f), mWoodOld);
            Box("PostB", rail, new Vector3(0, 0.55f, 1.3f), new Vector3(0.18f, 1.1f, 0.18f), mWoodOld);
        }

        static void Fire(Transform at)
        {
            var mat = WesternAssets.Particle("VFX_Fire", WesternAssets.SoftCircle(), true);
            var ps = at.gameObject.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f); main.maxParticles = 40; main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f, 0.85f), new Color(1f, 0.8f, 0.3f, 0.85f));
            var em = ps.emission; em.rateOverTime = 26f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12f; sh.radius = 0.25f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f, 0.35f, 0.1f), 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = at.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            var smokeGo = new GameObject("Smoke"); smokeGo.transform.SetParent(at, false); smokeGo.transform.localPosition = new Vector3(0, 0.6f, 0);
            var sm = smokeGo.AddComponent<ParticleSystem>(); sm.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m2 = sm.main; m2.loop = true; m2.prewarm = true; m2.startLifetime = 7f; m2.startSpeed = 1.1f; m2.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.1f); m2.maxParticles = 40;
            m2.startColor = new Color(0.5f, 0.5f, 0.5f, 0.32f); m2.simulationSpace = ParticleSystemSimulationSpace.World;
            var e2 = sm.emission; e2.rateOverTime = 4f;
            var s2 = sm.shape; s2.shapeType = ParticleSystemShapeType.Cone; s2.angle = 6f; s2.radius = 0.15f; s2.rotation = new Vector3(-90f, 0f, 0f);
            var z2 = sm.sizeOverLifetime; z2.enabled = true; z2.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 4.5f));
            var c2 = sm.colorOverLifetime; c2.enabled = true; var g2 = new Gradient();
            g2.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0, 1) });
            c2.color = g2;
            var v2 = sm.velocityOverLifetime; v2.enabled = true; v2.space = ParticleSystemSimulationSpace.World; v2.x = new ParticleSystem.MinMaxCurve(0.3f, 0.7f); v2.y = new ParticleSystem.MinMaxCurve(0f, 0f); v2.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var r2 = smokeGo.GetComponent<ParticleSystemRenderer>(); r2.sharedMaterial = WesternAssets.Particle("VFX_Alpha", WesternAssets.SoftCircle(), false); r2.shadowCastingMode = ShadowCastingMode.Off;
            sm.Play();
            var lg = new GameObject("FireLight", typeof(Light)); lg.transform.SetParent(at, false); lg.transform.localPosition = new Vector3(0, 0.6f, 0);
            var l = lg.GetComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.3f); l.range = 9f; l.intensity = 5f; l.shadows = LightShadows.None;
            lg.AddComponent<FireFlicker>();
        }

        static void BurntTree()
        {
            Vector3 c = WorldLayout.BurntTree;
            Place("BurntTree", deadMesh, c, 40f, new Vector3(2.3f, 2.6f, 2.3f), mChar, null, 0.3f, root);
            var g = Group("BurntTree_Ground", c);
            Cyl("Scorch", g, new Vector3(0, 0.03f, 0), new Vector3(7f, 0.01f, 7f), mChar, false).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Beam("BurntLimb", g, new Vector3(1.5f, 0.15f, 1f), new Vector3(4.2f, 0.25f, -0.6f), 0.28f, mChar, true);
            Beam("BurntLimb", g, new Vector3(-2.2f, 0.1f, -1.4f), new Vector3(-3.6f, 0.2f, 1.0f), 0.18f, mChar);
        }

        static void WellAndGraves()
        {
            var well = Group("OldWell", WorldLayout.Well);
            Cyl("Ring", well, new Vector3(0, 0.45f, 0), new Vector3(2.1f, 0.45f, 2.1f), mStone);
            Cyl("Dark", well, new Vector3(0, 0.905f, 0), new Vector3(1.6f, 0.005f, 1.6f), mChar, false);
            Box("PostA", well, new Vector3(-1.15f, 1.3f, 0), new Vector3(0.16f, 2.6f, 0.16f), mWoodOld, false);
            Box("PostB", well, new Vector3(1.15f, 1.3f, 0), new Vector3(0.16f, 2.6f, 0.16f), mWoodOld, false);
            Beam("Axle", well, new Vector3(-1.3f, 2.3f, 0), new Vector3(1.3f, 2.3f, 0), 0.12f, mWoodOld);
            Box("RoofL", well, new Vector3(0, 2.85f, -0.45f), new Vector3(2.9f, 0.06f, 1.1f), mWoodOld, false).transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            Box("RoofR", well, new Vector3(0, 2.85f, 0.45f), new Vector3(2.9f, 0.06f, 1.1f), mWoodOld, false).transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            Prop("wooden_bucket_01", WorldLayout.Well + new Vector3(1.7f, 0f, 1.2f), 40f, 1f);

            var gr = Group("FamilyGraves", WorldLayout.Graves, 25f);
            Fence(gr, new[] { new Vector3(-3.2f, 0, -2.6f), new Vector3(3.2f, 0, -2.6f), new Vector3(3.2f, 0, 2.6f), new Vector3(-3.2f, 0, 2.6f), new Vector3(-3.2f, 0, 0.4f) });
            Box("Mound", gr, new Vector3(2.5f, 0.07f, -0.5f), new Vector3(0.8f, 0.14f, 1.6f), mStone, false);          // a third marker, newer and smaller
            Box("CrossPost", gr, new Vector3(2.5f, 0.55f, 0.5f), new Vector3(0.1f, 1.1f, 0.08f), mTrunk, false);
            Box("CrossArm", gr, new Vector3(2.5f, 0.8f, 0.5f), new Vector3(0.55f, 0.1f, 0.08f), mTrunk, false);
            var flower = WesternAssets.Lit("Wild_Flower", null, null, new Color(0.95f, 0.85f, 0.35f), 0.1f, 0f);
            for (int i = 0; i < 2; i++)
            {
                float x = -1.1f + i * 2.2f;
                Box("Mound", gr, new Vector3(x, 0.1f, -0.2f), new Vector3(1.0f, 0.22f, 2.1f), mStone, false);
                Box("CrossPost", gr, new Vector3(x, 0.75f, 1.1f), new Vector3(0.12f, 1.5f, 0.1f), mWoodOld, false).transform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 4f : -3f);
                Box("CrossArm", gr, new Vector3(x, 1.1f, 1.1f), new Vector3(0.75f, 0.12f, 0.1f), mWoodOld, false).transform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 4f : -3f);
                for (int k = 0; k < 4; k++)       // somebody still brings flowers
                {
                    var f = GameObject.CreatePrimitive(PrimitiveType.Sphere); f.name = "Flower"; f.transform.SetParent(gr, false); Object.DestroyImmediate(f.GetComponent<Collider>());
                    f.transform.localPosition = new Vector3(x - 0.2f + k * 0.13f, 0.27f, 0.55f + (k % 2) * 0.1f); f.transform.localScale = Vector3.one * 0.09f; f.GetComponent<Renderer>().sharedMaterial = flower;
                }
            }
        }

        static void HunterBlind()
        {
            var g = Group("HunterBlind", WorldLayout.HunterBlind, 215f);
            Box("PostA", g, new Vector3(-1.3f, 0.9f, 0.9f), new Vector3(0.12f, 1.8f, 0.12f), mWoodOld, false);
            Box("PostB", g, new Vector3(1.3f, 0.9f, 0.9f), new Vector3(0.12f, 1.8f, 0.12f), mWoodOld, false);
            var roof = Box("LeanTo", g, new Vector3(0, 0.95f, -0.1f), new Vector3(3f, 0.06f, 2.8f), mTrunk, true); roof.transform.localRotation = Quaternion.Euler(-40f, 0f, 0f);
            Box("Bedroll", g, new Vector3(0.3f, 0.08f, 0.9f), new Vector3(0.6f, 0.14f, 1.7f), mCanvas, false).transform.localRotation = Quaternion.Euler(0f, 80f, 0f);
            for (int i = 0; i < 6; i++) Rock(WorldLayout.HunterBlind + Quaternion.Euler(0, i * 60f, 0) * new Vector3(0.5f, 0f, 0f) + g.forward * 2.4f, Vector3.one * 0.4f, i * 50f, false, mStone, g);
        }

        /// <summary>The ridge of rock around the clearing: the house cannot be seen until Jack comes through the one gap on the east side.</summary>
        static void MillerClearing()
        {
            Vector3 c = WorldLayout.House; var rng = new System.Random(12);
            var ridge = Group("MillerRidge", Vector3.zero);
            for (float a = 0f; a < 360f; a += 11f)
            {
                // a = 0 points east (+X); the gap faces the last bend of the footpath
                if (Mathf.Abs(Mathf.DeltaAngle(a, 5f)) < 25f) continue;
                Vector3 dir = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad));
                float rr = 18.5f + (float)rng.NextDouble() * 2.5f;
                Rock(c + dir * rr + Vector3.down * 1.2f, new Vector3(9f + (float)rng.NextDouble() * 4f, 15f + (float)rng.NextDouble() * 9f, 9f + (float)rng.NextDouble() * 4f), (float)rng.NextDouble() * 360f, true, null, ridge);
            }
            // the porch Pa built on the door side (east): grey boards, a sagging roof, one step missing. Visual only, so the door stays easy to reach.
            var bbh = HouseBounds; float px = bbh.max.x, pw = Mathf.Max(5f, bbh.size.z * 0.86f);
            var porch = Group("MillerPorch", new Vector3(px, 0f, c.z));
            Box("Deck", porch, new Vector3(1.15f, 0.11f, 0f), new Vector3(2.3f, 0.12f, pw), mWoodOld, false);
            for (int i = 0; i < 9; i++) if (i != 3) Box("Board", porch, new Vector3(1.15f, 0.18f, -pw * 0.5f + (i + 0.5f) * pw / 9f), new Vector3(2.3f, 0.03f, pw / 9f - 0.04f), mWoodOld, false);
            foreach (float z in new[] { -pw * 0.5f + 0.15f, -2.4f, 2.4f, pw * 0.5f - 0.15f })
                Box("PorchPost", porch, new Vector3(2.15f, 1.3f, z), new Vector3(0.14f, 2.4f, 0.14f), mWoodOld, Mathf.Abs(z) > 3f);
            Box("PorchRoof", porch, new Vector3(1.1f, 2.56f, 0f), new Vector3(2.7f, 0.07f, pw + 0.4f), mWoodOld, false).transform.localRotation = Quaternion.Euler(0f, 0f, -9f);
            Box("RoofSag", porch, new Vector3(1.5f, 2.3f, pw * 0.32f), new Vector3(1.6f, 0.06f, 1.5f), mChar, false).transform.localRotation = Quaternion.Euler(14f, 0f, -24f);
            Box("StepTop", porch, new Vector3(2.5f, 0.09f, 0f), new Vector3(0.4f, 0.1f, 1.6f), mWoodOld, false);
            Box("StepBroken", porch, new Vector3(3.0f, 0.03f, 0.5f), new Vector3(0.4f, 0.05f, 1.2f), mWoodOld, false).transform.localRotation = Quaternion.Euler(0f, 22f, 0f);   // the missing step lies beside the porch
            Box("Rocker", porch, new Vector3(1.0f, 0.5f, -pw * 0.3f), new Vector3(0.55f, 0.7f, 0.55f), mWoodOld, false).transform.localRotation = Quaternion.Euler(-8f, 20f, 0f);
            Box("SootDoor", porch, new Vector3(0.03f, 1.9f, 0.9f), new Vector3(0.04f, 1.6f, 1.9f), mChar, false).transform.localRotation = Quaternion.Euler(12f, 0f, 0f);    // smoke stain above a window

            // inside: the yard. A broken fence, the tree with the rope swing, weeds
            var yard = Group("MillerYard", c);
            Fence(yard, new[] { new Vector3(7.5f, 0, -7f), new Vector3(11f, 0, -7f), new Vector3(11f, 0, -2.4f) }, 3);
            Fence(yard, new[] { new Vector3(11f, 0, 2.6f), new Vector3(11f, 0, 7f), new Vector3(6f, 0, 7f) }, 4);
            Place("YardTree", oakMesh, c + new Vector3(9f, 0f, -11f), 30f, Vector3.one * 1.5f, mTrunk, mLeaf, 0.3f, root);
            var swing = Group("RopeSwing", c + new Vector3(10.6f, 0f, -9.2f), 20f);
            Beam("RopeA", swing, new Vector3(-0.3f, 4.4f, 0), new Vector3(-0.3f, 0.7f, 0.3f), 0.03f, mCanvas);
            Beam("RopeB", swing, new Vector3(0.3f, 4.4f, 0), new Vector3(0.3f, 1.5f, 0.1f), 0.03f, mCanvas);        // one rope has snapped short
            Box("SwingSeat", swing, new Vector3(-0.1f, 0.62f, 0.3f), new Vector3(0.7f, 0.05f, 0.24f), mWoodOld, false).transform.localRotation = Quaternion.Euler(0f, 0f, -28f);
            for (int i = 0; i < 14; i++)
            {
                Vector3 p = c + Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0) * new Vector3(8f + (float)rng.NextDouble() * 7f, 0f, 0f);
                if (WorldLayout.PathDistance(p) > 2f) Place("Bush", bushMesh, p, (float)rng.NextDouble() * 360f, Vector3.one * (0.6f + (float)rng.NextDouble() * 0.7f), mBush);
            }
        }
    }
}
