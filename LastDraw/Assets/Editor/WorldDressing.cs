using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastDraw.Editor
{
    /// <summary>
    /// The second pass over the valley, so that it is a place and not a flat plate with things on it: grass and dry-grass ground,
    /// the telegraph line, rock outcrops, cactus, crows over the farm and the camp, tumbleweed on the wind, a horse grazing at
    /// the burned farm. Everything is generated here (own work).
    /// </summary>
    public static partial class Environment
    {
        static string GrassTex()
        {
            string path = Tex + "gen_grass.png"; const int n = 128;
            if (!System.IO.File.Exists(path))
            {
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false); var px = new Color[n * n];
                for (int i = 0; i < px.Length; i++) px[i] = new Color(0.8f, 0.8f, 0.8f, 0f);
                var rng = new System.Random(4);
                for (int b = 0; b < 26; b++)                       // blades: thin curved strokes, lighter towards the tip
                {
                    float x0 = 6f + (float)rng.NextDouble() * (n - 12f), lean = ((float)rng.NextDouble() - 0.5f) * 34f, h = n * (0.45f + (float)rng.NextDouble() * 0.5f), w = 2.2f + (float)rng.NextDouble() * 2.2f;
                    for (int y = 0; y < (int)h; y++)
                    {
                        float k = y / h, x = x0 + lean * k * k, ww = w * (1f - k) + 0.6f;
                        for (int dx = -(int)ww; dx <= (int)ww; dx++)
                        {
                            int xi = Mathf.RoundToInt(x) + dx; if (xi < 0 || xi >= n) continue;
                            float g = 0.55f + 0.45f * k + ((float)rng.NextDouble() - 0.5f) * 0.08f; px[y * n + xi] = new Color(g, g, g, 1f);
                        }
                    }
                }
                t.SetPixels(px); System.IO.File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return path;
        }

        /// <summary>Grass is merged into one mesh per 24 m square and each square is dropped from drawing when it is far away.</summary>
        static void Grass()
        {
            var dry = Cutout(WesternAssets.Lit("Wild_GrassDry", GrassTex(), null, new Color(0.78f, 0.68f, 0.38f), 0.02f, 0f)); dry.SetFloat("_Cull", 0f);
            var green = Cutout(WesternAssets.Lit("Wild_GrassGreen", GrassTex(), null, new Color(0.40f, 0.52f, 0.24f), 0.02f, 0f)); green.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(dry); EditorUtility.SetDirty(green);
            var rng = new System.Random(2026); const float cell = 24f; int chunks = 0, tufts = 0;
            var holder = new GameObject("Grass").transform; holder.SetParent(wild, false);
            string assetPath = GenDir + "/GrassChunks.asset"; AssetDatabase.DeleteAsset(assetPath); Mesh first = null;
            for (float cz = WorldLayout.Min.y; cz < WorldLayout.Max.y; cz += cell)
                for (float cx = WorldLayout.Min.x; cx < WorldLayout.Max.x; cx += cell)
                {
                    bool forest = cz + cell * 0.5f > WorldLayout.ForestSouth;
                    var v = new List<Vector3>(); var uv = new List<Vector2>(); var nrm = new List<Vector3>(); var tr = new List<int>();
                    int want = forest ? 46 : 26;
                    for (int i = 0; i < want; i++)
                    {
                        var p = new Vector3(cx + (float)rng.NextDouble() * cell, 0f, cz + (float)rng.NextDouble() * cell);
                        p.y = WorldLayout.HillHeight(p);
                        if (WorldLayout.InTown(p) || WorldLayout.RoadDistance(p) < 3.1f || WorldLayout.PathDistance(p) < 1.0f || Vector3.Distance(p, WorldLayout.Camp) < 6f) continue;
                        // sparse out on the open sand, thick along the road verges, the river and under the trees
                        float near = Mathf.Min(WorldLayout.RoadDistance(p), WorldLayout.PathDistance(p));
                        if (!forest && near > 14f && rng.NextDouble() < 0.6) continue;
                        float w = 0.55f + (float)rng.NextDouble() * 0.6f, h = (forest ? 0.42f : 0.5f) + (float)rng.NextDouble() * 0.45f, yaw = (float)rng.NextDouble() * 180f;
                        for (int q = 0; q < 2; q++)
                        {
                            Vector3 side = Quaternion.Euler(0f, yaw + q * 90f, 0f) * Vector3.right * (w * 0.5f); int b = v.Count;
                            v.Add(p - side); v.Add(p + side); v.Add(p + side + Vector3.up * h); v.Add(p - side + Vector3.up * h);
                            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                            for (int k = 0; k < 4; k++) nrm.Add(Vector3.up);        // lit like the ground it stands on
                            tr.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
                        }
                        tufts++;
                    }
                    if (v.Count == 0) continue;
                    var m = new Mesh { name = "Grass_" + chunks }; m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(nrm); m.SetTriangles(tr, 0); m.RecalculateBounds();
                    if (first == null) { AssetDatabase.CreateAsset(m, assetPath); first = m; } else AssetDatabase.AddObjectToAsset(m, first);
                    var g = new GameObject("GrassChunk"); g.transform.SetParent(holder, false);
                    g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = forest ? green : dry; r.shadowCastingMode = ShadowCastingMode.Off;
                    g.AddComponent<LODGroup>().SetLODs(new[] { new LOD(0.16f, new Renderer[] { r }) });
                    chunks++;
                }
            Debug.Log("[LastDraw] grass: " + tufts + " tufts in " + chunks + " chunks");
        }

        static void DryGround()
        {
            // broad patches of straw-coloured scrub and darker earth, so the plain is not one colour from wall to wall
            var straw = Cutout(WesternAssets.Lit("Wild_ScrubPatch", ForestFloorTex(), null, new Color(1.25f, 1.05f, 0.62f), 0.02f, 0f));
            var earth = Cutout(WesternAssets.Lit("Wild_EarthPatch", ForestFloorTex(), null, new Color(0.95f, 0.72f, 0.50f), 0.02f, 0f));
            var rng = new System.Random(99);
            for (int i = 0; i < 16; i++)
            {
                var p = new Vector3(-95f + (float)rng.NextDouble() * 190f, 0f, 36f + (float)rng.NextDouble() * 74f);
                Patch("GroundPatch", p, new Vector2(26f + (float)rng.NextDouble() * 30f, 18f + (float)rng.NextDouble() * 26f), 0.012f + i * 0.0006f, i % 3 == 0 ? earth : straw, (float)rng.NextDouble() * 180f);
            }
        }

        static void TelegraphLine()
        {
            var g = Group("TelegraphLine", Vector3.zero); var pts = new List<Vector3>();
            // from the telegraph office up the west side of the road to the crossroads and on towards the farm, where it ends in a fallen pole
            Vector3[] line = { new Vector3(-4.6f, 0f, -21f), new Vector3(-4.6f, 0f, 2f), new Vector3(3.5f, 0f, 31f), new Vector3(5.2f, 0f, 47f), new Vector3(5.2f, 0f, 63f), new Vector3(2.4f, 0f, 82f), new Vector3(-3.5f, 0f, 98f) };
            for (int i = 0; i + 1 < line.Length; i++) { int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(line[i], line[i + 1]) / 19f)); for (int k = 0; k < n; k++) pts.Add(Vector3.Lerp(line[i], line[i + 1], k / (float)n)); }
            pts.Add(line[line.Length - 1]);
            Vector3 prevL = Vector3.zero, prevR = Vector3.zero; bool has = false;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 p = pts[i]; if (WorldLayout.InTown(p) && Mathf.Abs(p.x) > 6f) continue;
                Vector3 dir = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized, side = new Vector3(-dir.z, 0f, dir.x);
                if (i == pts.Count - 1)
                {   // the last pole is down: the line never got past the Hollis place
                    Beam("PoleDown", g, p + new Vector3(0f, 0.12f, 0f), p + dir * 6.2f + new Vector3(0.6f, 0.35f, 0f), 0.2f, mWoodOld, true);
                    break;
                }
                float lean = (Hash(i, 31) - 0.5f) * 0.5f; Vector3 top = p + new Vector3(lean, 6.4f, 0f);
                Beam("Pole", g, p, top, 0.2f, mWoodOld, true);
                Vector3 l = top - side * 0.7f - Vector3.up * 0.45f, r = top + side * 0.7f - Vector3.up * 0.45f;
                Beam("CrossArm", g, l, r, 0.1f, mWoodOld);
                if (has)
                    foreach (var (a, b) in new[] { (prevL, l), (prevR, r) })
                    {
                        Vector3 mid = (a + b) * 0.5f - Vector3.up * 0.55f;       // the wire sags
                        Beam("Wire", g, a, mid, 0.025f, mChar).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                        Beam("Wire", g, mid, b, 0.025f, mChar).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }
                prevL = l; prevR = r; has = true;
            }
        }

        static void Outcrops()
        {
            var rng = new System.Random(321); var cactus = WesternAssets.Lit("Cactus", null, null, new Color(0.22f, 0.36f, 0.2f), 0.2f, 0f);
            var g = Group("Outcrops", Vector3.zero);
            for (int i = 0; i < 26; i++)
            {
                var c = new Vector3(-98f + (float)rng.NextDouble() * 196f, 0f, -28f + (float)rng.NextDouble() * 142f);
                if (!Clear(c, 4f) || WorldLayout.RoadDistance(c) < 8f) continue;
                int n = 2 + rng.Next(3);
                for (int k = 0; k < n; k++)
                {
                    Vector3 p = c + new Vector3(((float)rng.NextDouble() - 0.5f) * 5f, -0.25f, ((float)rng.NextDouble() - 0.5f) * 5f);
                    float s = k == 0 ? 2.6f + (float)rng.NextDouble() * 2.6f : 1.0f + (float)rng.NextDouble() * 1.4f;
                    Rock(p, new Vector3(s * (0.9f + (float)rng.NextDouble() * 0.6f), s * (0.7f + (float)rng.NextDouble() * 0.7f), s), (float)rng.NextDouble() * 360f, k == 0, null, g);
                }
            }
            for (int i = 0; i < 24; i++)
            {
                var p = new Vector3(-98f + (float)rng.NextDouble() * 196f, 0f, -28f + (float)rng.NextDouble() * 140f);
                if (!Clear(p, 3f) || WorldLayout.RoadDistance(p) < 6f) continue;
                var c = new GameObject("Cactus").transform; c.SetParent(g, false); c.position = p + Vector3.up * WorldLayout.HillHeight(p); float s = 0.8f + (float)rng.NextDouble() * 0.7f; c.localScale = Vector3.one * s; c.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                (Vector3 pos, Vector3 scale, Vector3 rot)[] parts = { (new Vector3(0, 1.4f, 0), new Vector3(0.45f, 1.4f, 0.45f), Vector3.zero), (new Vector3(0.55f, 1.75f, 0), new Vector3(0.26f, 0.6f, 0.26f), Vector3.zero), (new Vector3(0.3f, 1.35f, 0), new Vector3(0.24f, 0.3f, 0.24f), new Vector3(0, 0, 90f)),
                    (new Vector3(-0.5f, 1.3f, 0), new Vector3(0.24f, 0.45f, 0.24f), Vector3.zero), (new Vector3(-0.28f, 1.0f, 0), new Vector3(0.22f, 0.26f, 0.22f), new Vector3(0, 0, 90f)) };
                int take = i % 3 == 0 ? 1 : i % 3 == 1 ? 3 : 5;
                for (int k = 0; k < take; k++)
                {
                    var part = GameObject.CreatePrimitive(PrimitiveType.Capsule); part.name = "CactusPart"; part.transform.SetParent(c, false);
                    part.transform.localPosition = parts[k].pos; part.transform.localScale = parts[k].scale; part.transform.localRotation = Quaternion.Euler(parts[k].rot);
                    part.GetComponent<Renderer>().sharedMaterial = cactus; if (k > 0) Object.DestroyImmediate(part.GetComponent<Collider>());
                }
            }
        }

        static void Wildlife()
        {
            var black = WesternAssets.Lit("Wild_Crow", null, null, new Color(0.04f, 0.04f, 0.05f), 0.1f, 0f); black.SetFloat("_Cull", 0f); EditorUtility.SetDirty(black);
            var bm = new Mesh { name = "Crow" };            // two wings meeting in a shallow V
            bm.SetVertices(new List<Vector3> { new Vector3(0, 0, 0.18f), new Vector3(0, 0, -0.14f), new Vector3(-0.55f, 0.12f, -0.02f), new Vector3(0.55f, 0.12f, -0.02f) });
            bm.SetTriangles(new[] { 0, 1, 2, 0, 3, 1 }, 0); bm.RecalculateNormals(); bm.RecalculateBounds();
            AssetDatabase.DeleteAsset(GenDir + "/Crow.asset"); AssetDatabase.CreateAsset(bm, GenDir + "/Crow.asset");
            foreach (var (centre, count, radius, height) in new[] { (WorldLayout.Farm + new Vector3(4f, 0f, 2f), 4, 13f, 17f), (WorldLayout.Camp + new Vector3(-4f, 0f, 6f), 3, 16f, 21f), (WorldLayout.BurntTree, 3, 9f, 15f), (WorldLayout.Wagon, 2, 10f, 14f) })
            {
                var flock = new GameObject("Crows").AddComponent<CirclingBirds>(); flock.transform.SetParent(root, false); flock.transform.position = centre + Vector3.up * height;
                flock.radius = radius;
                for (int i = 0; i < count; i++)
                {
                    var b = new GameObject("Crow"); b.transform.SetParent(flock.transform, false);
                    b.AddComponent<MeshFilter>().sharedMesh = bm; var r = b.AddComponent<MeshRenderer>(); r.sharedMaterial = black; r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            var straw = WesternAssets.Lit("Wild_Tumbleweed", null, null, new Color(0.62f, 0.50f, 0.30f), 0.02f, 0f);
            var rng = new System.Random(55);
            for (int i = 0; i < 7; i++)
            {
                var t = Place("Tumbleweed", bushMesh, new Vector3(-90f + (float)rng.NextDouble() * 180f, 0.4f, 34f + (float)rng.NextDouble() * 76f), 0f, Vector3.one * (0.55f + (float)rng.NextDouble() * 0.35f), straw, null, 0f, root);
                Object.DestroyImmediate(t.GetComponent<LODGroup>());
                var tw = t.AddComponent<Tumbleweed>(); tw.speed = 1.6f + (float)rng.NextDouble() * 1.8f;
            }
        }

        /// <summary>Walkable hills: a ring-and-spoke dome following WorldLayout.HillHeight, with a collider. The top of the first is a lookout.</summary>
        static void Hills()
        {
            var ground = WesternAssets.Lit("Ground_Mud", SandTex(), null, new Color(1f, 0.97f, 0.9f), 0.05f, 0f, new Vector2(143f, 143f));
            var g = Group("Hills", Vector3.zero); int n = 0;
            foreach (var h in WorldLayout.Hills)
            {
                const int rings = 14, seg = 36; var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
                v.Add(h.centre + Vector3.up * h.height); uv.Add(new Vector2((h.centre.x + 260f) / 520f, (h.centre.z + 200f) / 520f));
                for (int r = 1; r <= rings; r++)
                    for (int s = 0; s < seg; s++)
                    {
                        float d = h.radius * r / rings, a = s * Mathf.PI * 2f / seg;
                        var p = new Vector3(h.centre.x + Mathf.Cos(a) * d, 0f, h.centre.z + Mathf.Sin(a) * d);
                        p.y = r == rings ? -0.06f : h.height * (0.5f + 0.5f * Mathf.Cos(Mathf.PI * d / h.radius));
                        v.Add(p); uv.Add(new Vector2((p.x + 260f) / 520f, (p.z + 200f) / 520f));
                    }
                for (int s = 0; s < seg; s++) tr.AddRange(new[] { 0, 1 + (s + 1) % seg, 1 + s });
                for (int r = 1; r < rings; r++)
                    for (int s = 0; s < seg; s++)
                    {
                        int a0 = 1 + (r - 1) * seg + s, a1 = 1 + (r - 1) * seg + (s + 1) % seg, b0 = a0 + seg, b1 = a1 + seg;
                        tr.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                    }
                var m = new Mesh { name = "Hill_" + n }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateNormals(); m.RecalculateBounds();
                string path = GenDir + "/Hill_" + n + ".asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path);
                var go = new GameObject("Hill_" + n); go.transform.SetParent(g, false);
                go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = ground; mr.shadowCastingMode = ShadowCastingMode.Off;
                go.AddComponent<MeshCollider>().sharedMesh = m;
                n++;
            }
            // the lookout: a cairn and a wind-bent dead tree mark the top from far off
            Vector3 top = WorldLayout.Lookout; var cairn = Group("Lookout_Cairn", top + new Vector3(1.6f, 0f, 0.8f));
            for (int i = 0; i < 6; i++) Rock(cairn.position - Vector3.up * WorldLayout.HillHeight(cairn.position) + new Vector3((i % 2) * 0.3f - 0.15f, WorldLayout.HillHeight(cairn.position) - WorldLayout.HillHeight(cairn.position) + i * 0.28f, (i % 3) * 0.2f - 0.2f), Vector3.one * (1.0f - i * 0.12f), i * 57f, false, mStone, cairn);
            Place("LookoutTree", deadMesh, new Vector3(top.x - 2.2f, 0f, top.z - 1.4f), 70f, new Vector3(1.2f, 1.5f, 1.2f), mTrunk, null, 0.3f, root);
        }

        static void Dress()
        {
            DryGround();
            Grass();
            TelegraphLine();
            Outcrops();
            Wildlife();
        }
    }
}
