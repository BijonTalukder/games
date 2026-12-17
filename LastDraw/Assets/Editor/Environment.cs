using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastDraw.Editor
{
    /// <summary>Procedural western street built from CC0 Poly Haven textures/props; all static for batching.</summary>
    public static partial class Environment
    {
        const string Tex = WesternAssets.TexDir + "/";
        static Transform root;
        static TMP_FontAsset font;
        static int wallIndex;

        public static void Build()
        {
            root = new GameObject("Environment").transform;
            var existing = Object.FindFirstObjectByType<TextMeshProUGUI>();
            font = existing != null ? existing.font : null;

            Sky();
            Ground();

            string[] names = { "SALOON", "SHERIFF", "HOTEL", "BANK", "GENERAL STORE", "STABLE" };
            float[] zs = { -9.5f, -1f, 8f };
            for (int i = 0; i < 3; i++)
            {
                House(new Vector3(-17f, 0f, zs[i]), 90f, 8.5f + i * 0.8f, 7f, 4.6f + (i % 2) * 0.8f, names[i], i);
                House(new Vector3(17f, 0f, zs[i] + 1.5f), -90f, 8f + (2 - i) * 0.9f, 7f, 4.8f + ((i + 1) % 2) * 0.7f, names[3 + i], i + 3);
            }
            House(new Vector3(-3.5f, 0f, 24f), 180f, 9f, 7f, 5.4f, "CHURCH", 6);
            House(new Vector3(4f, 0f, -25f), 0f, 9f, 7f, 5f, "TELEGRAPH", 7);
            // the Miller place is no longer at the end of the street: it stands in a forest clearing behind a rock ridge
            ImportedHouse("Assets/Art/Environment/Props/quaternius_house.glb", WorldLayout.House, 90f, 10f);

            Props();
            Scenery();
            Wilderness();
            TownLife();
            Dust();
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = !t.GetComponent<ParticleSystem>() && t.GetComponentInParent<Rigidbody>() == null;
        }

        static float PNoise(float x, float y, int px)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int x0 = ((xi % px) + px) % px, x1 = (x0 + 1) % px;
            int y0 = ((yi % px) + px) % px, y1 = (y0 + 1) % px;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0), Hash(x1, y0), fx), Mathf.Lerp(Hash(x0, y1), Hash(x1, y1), fx), fy);
        }

        /// <summary>Own procedural daytime sky panorama: blue zenith, pale horizon, soft cumulus. Replaces the purple dusk HDRI.</summary>
        static void Sky()
        {
            const string path = Tex + "gen_sky.png"; const int W = 1024, H = 512;
            if (!System.IO.File.Exists(path))
            {
                var t = new Texture2D(W, H, TextureFormat.RGB24, false);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float v = y / (float)(H - 1);                       // 0 bottom .. 1 top, horizon at 0.5
                        float up = Mathf.Clamp01((v - 0.5f) * 2f);
                        var col = Color.Lerp(new Color(0.68f, 0.80f, 0.92f), new Color(0.22f, 0.45f, 0.82f), Mathf.Pow(up, 0.35f));
                        if (v < 0.5f) col = new Color(0.72f, 0.74f, 0.74f);  // below horizon (hidden by the ground)
                        float c = 0f, amp = 0.5f, fr = 4f;
                        for (int o = 0; o < 5; o++) { c += amp * PNoise(x / (float)W * fr * 2f, y / (float)H * fr, (int)(fr * 2f)); amp *= 0.5f; fr *= 2f; }
                        float band = Mathf.SmoothStep(0.02f, 0.18f, up) * (1f - Mathf.SmoothStep(0.65f, 1f, up));
                        float cl = Mathf.SmoothStep(0.44f, 0.64f, c) * band;
                        col = Color.Lerp(col, new Color(1f, 0.99f, 0.97f), cl * 0.9f);
                        t.SetPixel(x, y, col);
                    }
                System.IO.File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            var mat = new Material(Shader.Find("Skybox/Panoramic")) { name = "DuskSky" };
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture>(path));
            mat.SetFloat("_Exposure", 1.0f);
            mat.SetFloat("_Rotation", 0f);
            mat.SetColor("_Tint", Color.white);
            AssetDatabase.DeleteAsset("Assets/Materials/Art/DuskSky.mat");
            WesternAssets.EnsureFolder(WesternAssets.MatDir);
            AssetDatabase.CreateAsset(mat, WesternAssets.MatDir + "/DuskSky.mat");
            RenderSettings.skybox = mat;
            RenderSettings.fogColor = new Color(0.76f, 0.78f, 0.80f);   // WesternLook.ApplyLighting sets the final values
            RenderSettings.fogDensity = 0.0045f;
        }

        static float Hash(int x, int y) { unchecked { int h = x * 374761393 + y * 668265263; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        static float Noise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi), Hash(xi + 1, yi), fx), Mathf.Lerp(Hash(xi, yi + 1), Hash(xi + 1, yi + 1), fx), fy);
        }
        /// <summary>Own light, tileable base colour (no third-party content): the dark Poly Haven diffuse maps made everything muddy.</summary>
        static string GenTex(string name, System.Func<float, float, Color> f)
        {
            string path = Tex + name + ".png"; const int n = 256;
            if (!System.IO.File.Exists(path))
            {
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, f(x / (float)n, y / (float)n));
                System.IO.File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return path;
        }
        static string SandTex() => GenTex("gen_sand", (u, v) =>
        {
            float big = PNoise(u * 6, v * 6, 6), mid = PNoise(u * 24, v * 24, 24), fine = Hash((int)(u * 256), (int)(v * 256));
            float k = 0.80f + 0.12f * (big - 0.5f) + 0.10f * (mid - 0.5f) + 0.07f * (fine - 0.5f);
            return new Color(k * 0.93f, k * 0.80f, k * 0.60f, 1f);
        });
        static string PlankTex() => GenTex("gen_planks", (u, v) =>
        {
            int board = Mathf.FloorToInt(u * 8); float bu = u * 8 - board;
            float tone = 0.80f + 0.16f * (Hash(board, 3) - 0.5f);
            float grain = PNoise(u * 16, v * 4 + board * 7, 16) * 0.5f + PNoise(u * 32, v * 2 + board, 32) * 0.5f;
            float seam = bu < 0.04f || bu > 0.96f ? 0.55f : 1f;
            float k = tone * (0.86f + 0.22f * grain) * seam;
            return new Color(k, k * 0.95f, k * 0.88f, 1f);
        });

        static void Ground()
        {
            var g = GameObject.Find("Ground");
            g.transform.SetParent(root, false);
            g.transform.localScale = new Vector3(52f, 1f, 52f); g.transform.position = new Vector3(0f, 0f, 60f);   // 520 m: the whole valley
            g.GetComponent<Renderer>().sharedMaterial = WesternAssets.Lit("Ground_Mud", SandTex(), null,   // no normal map: tiled this far it turned the whole plain dark (and it is cheaper on the phone)
               
                new Color(1f, 0.97f, 0.9f), 0.05f, 0f, new Vector2(143f, 143f));
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        // weathered paint: ochre, sage, dusty blue, oak, faded red-brown, grey, cream
        static readonly Color[] Pal = { new Color(0.85f, 0.68f, 0.42f), new Color(0.50f, 0.64f, 0.52f), new Color(0.46f, 0.60f, 0.72f), new Color(0.72f, 0.52f, 0.34f), new Color(0.68f, 0.38f, 0.30f), new Color(0.72f, 0.70f, 0.64f), new Color(0.90f, 0.84f, 0.68f) };
        /// <summary>Quaternius CC0 house (glb via glTFast): scaled to a target width, sitting on the ground, with one box collider.</summary>
        public static Collider HouseCollider;
        public static Bounds HouseBounds;
        static void ImportedHouse(string path, Vector3 pos, float yaw, float targetWidth)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("Missing model " + path); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = "ImportedHouse"; go.transform.SetParent(root, false);
            var rs = go.GetComponentsInChildren<Renderer>();
            var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
            float k = targetWidth / Mathf.Max(bb.size.x, bb.size.z);
            go.transform.localScale = Vector3.one * k;
            bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.position = pos + new Vector3(0f, -bb.min.y, 0f);
            bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
            foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // 20k tris: keep it out of the shadow pass (Pixel 7 FPS)
            var col = go.AddComponent<BoxCollider>(); HouseCollider = col;
            col.center = go.transform.InverseTransformPoint(bb.center);
            col.size = new Vector3(bb.size.x, bb.size.y, bb.size.z) / k;
            // twelve years of weather and one fire: the bright model is greyed and sooted, with its own material copies
            WesternAssets.EnsureFolder(WesternAssets.MatDir); int mi = 0;
            var aged = new System.Collections.Generic.Dictionary<Material, Material>();
            foreach (var r in rs)
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null) continue;
                    if (!aged.TryGetValue(ms[i], out var copy))
                    {
                        copy = new Material(ms[i]) { name = "House_Aged_" + mi };
                        foreach (var prop in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                            if (copy.HasProperty(prop)) { var c = copy.GetColor(prop); copy.SetColor(prop, new Color(c.r * 0.62f, c.g * 0.58f, c.b * 0.52f, c.a)); }
                        string mp = WesternAssets.MatDir + "/House_Aged_" + mi++ + ".mat"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(copy, mp);
                        aged[ms[i]] = copy;
                    }
                    ms[i] = copy;
                }
                r.sharedMaterials = ms;
            }
            HouseBounds = bb;
            Debug.Log("[ImportedHouse] size " + bb.size);
        }

        static void House(Vector3 pos, float yaw, float width, float depth, float height, string sign, int seed)
        {
            var h = new GameObject("Building_" + sign).transform;
            h.SetParent(root, false); h.position = pos; h.rotation = Quaternion.Euler(0f, yaw, 0f);
            bool b = seed % 2 == 0;
            var wall = WesternAssets.Lit("Wall_" + (wallIndex++), PlankTex(),
                Tex + (b ? "brown_planks_03_nor_gl_1k.jpg" : "brown_planks_05_nor_gl_1k.jpg"),
                Pal[seed % Pal.Length], 0.05f, 0f, new Vector2(width / 2.5f, height / 2.5f));   // tan, weathered grey and faded blue-grey boards
            var trim = WesternAssets.Lit("Trim_" + (b ? "A" : "B"), PlankTex(), null, new Color(0.55f, 0.42f, 0.32f), 0.05f, 0f, new Vector2(2f, 1f));
            var dark = WesternAssets.Lit("Window_Dark", null, null, new Color(0.06f, 0.05f, 0.05f), 0.4f, 0f);

            Box("Body", h, new Vector3(0, height / 2f, 0), new Vector3(width, height, depth), wall);
            Box("FalseFront", h, new Vector3(0, height + height * 0.18f, depth / 2f - 0.15f), new Vector3(width, height * 0.36f, 0.3f), wall);
            Box("Roof", h, new Vector3(0, height + 0.05f, 0), new Vector3(width + 0.4f, 0.12f, depth + 0.4f), trim);
            Box("Deck", h, new Vector3(0, 0.12f, depth / 2f + 1.2f), new Vector3(width, 0.24f, 2.4f), trim);
            Box("PorchRoof", h, new Vector3(0, 3.3f, depth / 2f + 1.3f), new Vector3(width + 0.2f, 0.14f, 2.7f), trim);
            for (int i = 0; i < 4; i++)
            {
                float x = Mathf.Lerp(-width / 2f + 0.3f, width / 2f - 0.3f, i / 3f);
                Box("Post" + i, h, new Vector3(x, 1.7f, depth / 2f + 2.2f), new Vector3(0.2f, 3.2f, 0.2f), trim, true);
            }
            Box("Door", h, new Vector3(0, 1.15f, depth / 2f + 0.02f), new Vector3(1.3f, 2.2f, 0.08f), dark, false);
            for (int i = -1; i <= 1; i += 2)
                Box("Window" + i, h, new Vector3(i * width * 0.3f, 1.8f, depth / 2f + 0.02f), new Vector3(1.4f, 1.3f, 0.08f), dark, false);
            var board = Box("SignBoard", h, new Vector3(0, height + height * 0.18f, depth / 2f + 0.03f), new Vector3(width * 0.7f, height * 0.22f, 0.06f), trim, false);
            if (font != null)
            {
                var tgo = new GameObject("SignText"); tgo.transform.SetParent(board.transform, false);
                tgo.transform.localPosition = new Vector3(0, 0, 0.6f);
                tgo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                tgo.transform.localScale = new Vector3(1f / (width * 0.7f), 1f / (height * 0.22f), 1f / 0.06f);
                var t = tgo.AddComponent<TextMeshPro>();
                t.font = font; t.text = sign; t.fontSize = 7f; t.alignment = TextAlignmentOptions.Center; t.color = new Color(0.95f, 0.85f, 0.6f);
                t.rectTransform.sizeDelta = new Vector2(width * 0.7f, height * 0.22f);
                t.enableWordWrapping = false; t.fontStyle = FontStyles.Bold;
            }
        }

        public static GameObject CoverProp(string fbx, Vector3 pos, float yaw, float scale) => Prop(fbx, pos, yaw, scale);
        static GameObject Prop(string fbx, Vector3 pos, float yaw, float scale)
        {
            string path = "Assets/Art/Environment/Props/" + fbx + ".fbx";
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            go.transform.SetParent(root, false);
            go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0); go.transform.localScale = Vector3.one * scale;
            foreach (var r in go.GetComponentsInChildren<Renderer>().ToArray())
            {
                if (r.name.Contains("_piece")) { Object.DestroyImmediate(r.gameObject); continue; }
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = WesternAssets.Lit(mats[i].name, Tex + mats[i].name + "_diff_1k.jpg", Tex + mats[i].name + "_nor_gl_1k.jpg", Color.white, 0.15f, 0f);
                r.sharedMaterials = mats;
                if (r.GetComponent<Collider>() == null) r.gameObject.AddComponent<BoxCollider>();
            }
            return go;
        }

        /// <summary>Loose things: a barrel, a crate, a bucket can be pushed along and shot about. They must not be marked static (static batching would weld them in place).</summary>
        static GameObject Loose(GameObject g, float mass)
        {
            // The model's mesh sits well away from its root (a barrel's pivot was 2 m from the barrel), so a body on the root pushed an invisible one.
            // Every piece that has a collider gets its own body at the collider, so what you push is what you see.
            foreach (var col in g.GetComponentsInChildren<Collider>())
            {
                var rb = col.gameObject.AddComponent<Rigidbody>(); rb.mass = mass; rb.linearDamping = 1.2f; rb.angularDamping = 0.8f; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                if (col is BoxCollider) rb.maxAngularVelocity = 6f;
            }
            return g;
        }

        static void Props()
        {
            Loose(Prop("wooden_barrels_01", new Vector3(-6.2f, 0, -1.5f), 20f, 1f), 28f);
            Loose(Prop("wooden_barrels_01", new Vector3(-6.6f, 0, 0.1f), 100f, 1f), 28f);
            Loose(Prop("wooden_barrels_01", new Vector3(7.0f, 0, 5.0f), 40f, 1f), 28f);
            Loose(Prop("wooden_barrels_01", new Vector3(-7f, 0, 6.5f), 200f, 1f), 28f);
            Loose(Prop("wooden_crate_01", new Vector3(6.4f, 0, -2.2f), 15f, 1f), 22f);
            Loose(Prop("wooden_crate_01", new Vector3(6.6f, 0, -1.2f), 70f, 0.85f), 16f);
            Loose(Prop("wooden_crate_01", new Vector3(6.5f, 0.85f, -1.9f), 40f, 0.75f), 12f);
            Loose(Prop("wooden_crate_01", new Vector3(-6.4f, 0, -6.4f), 100f, 1f), 22f);
            Loose(Prop("wooden_bucket_01", new Vector3(-5.5f, 0, 2.4f), 0f, 1f), 3f);
            Loose(Prop("wooden_bucket_01", new Vector3(6.0f, 0, 2.0f), 0f, 1f), 3f);

            var wood = WesternAssets.Lit("Trim_A", PlankTex(), null, new Color(0.55f, 0.42f, 0.32f), 0.05f, 0f, new Vector2(2f, 1f));
            foreach (float z in new[] { -8f, 6f })
            {
                var rail = new GameObject("HitchingPost").transform; rail.SetParent(root, false); rail.position = new Vector3(8.8f, 0, z);
                Box("Rail", rail, new Vector3(0, 1.0f, 0), new Vector3(0.12f, 0.12f, 3f), wood);
                Box("PostA", rail, new Vector3(0, 0.55f, -1.3f), new Vector3(0.18f, 1.1f, 0.18f), wood);
                Box("PostB", rail, new Vector3(0, 0.55f, 1.3f), new Vector3(0.18f, 1.1f, 0.18f), wood);
            }
            var trough = new GameObject("WaterTrough").transform; trough.SetParent(root, false); trough.position = new Vector3(-8.6f, 0, 3f);
            Box("Trough", trough, new Vector3(0, 0.4f, 0), new Vector3(0.7f, 0.5f, 3f), wood);
        }

        static void Scenery()
        {
            var rock = WesternAssets.Lit("Rock", null, null, new Color(0.62f, 0.52f, 0.43f), 0.05f, 0f);
            var cactus = WesternAssets.Lit("Cactus", null, null, new Color(0.22f, 0.36f, 0.2f), 0.2f, 0f);
            var mesa = WesternAssets.Lit("Mesa", null, null, new Color(0.72f, 0.50f, 0.38f), 0f, 0f);
            var rng = new System.Random(7);
            for (int i = 0; i < 18; i++)
            {
                float a = (float)rng.NextDouble() * 6.28f, d = 28f + (float)rng.NextDouble() * 40f;
                var r = GameObject.CreatePrimitive(PrimitiveType.Sphere); r.name = "Rock"; r.transform.SetParent(root, false);
                r.transform.position = new Vector3(Mathf.Cos(a) * d, 0.3f, Mathf.Sin(a) * d);
                if (WorldLayout.RoadDistance(r.transform.position) < 6f) r.transform.position += new Vector3(9f, 0f, 0f);
                r.transform.position += Vector3.up * WorldLayout.HillHeight(r.transform.position);
                r.transform.localScale = new Vector3(1.5f + (float)rng.NextDouble() * 3f, 0.8f + (float)rng.NextDouble() * 1.6f, 1.5f + (float)rng.NextDouble() * 3f);
                r.GetComponent<Renderer>().sharedMaterial = rock; Object.DestroyImmediate(r.GetComponent<Collider>());
            }
            for (int i = 0; i < 9; i++)
            {
                float a = (float)rng.NextDouble() * 6.28f, d = 20f + (float)rng.NextDouble() * 30f;
                var c = new GameObject("Cactus").transform; c.SetParent(root, false); c.position = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                if (WorldLayout.RoadDistance(c.position) < 5f) c.position += new Vector3(8f, 0f, 0f);
                c.position += Vector3.up * WorldLayout.HillHeight(c.position);
                var trunk = GameObject.CreatePrimitive(PrimitiveType.Capsule); trunk.transform.SetParent(c, false); trunk.transform.localPosition = new Vector3(0, 1.4f, 0); trunk.transform.localScale = new Vector3(0.45f, 1.4f, 0.45f);
                var arm = GameObject.CreatePrimitive(PrimitiveType.Capsule); arm.transform.SetParent(c, false); arm.transform.localPosition = new Vector3(0.5f, 1.7f, 0); arm.transform.localScale = new Vector3(0.28f, 0.6f, 0.28f);
                foreach (var g in new[] { trunk, arm }) { g.GetComponent<Renderer>().sharedMaterial = cactus; Object.DestroyImmediate(g.GetComponent<Collider>()); }
            }
            for (int i = 0; i < 7; i++)
            {
                float x = -140f + i * 46f;
                var m = GameObject.CreatePrimitive(PrimitiveType.Cube); m.name = "Mesa"; m.transform.SetParent(root, false);
                m.transform.position = new Vector3(x * 1.5f, 10f + (i % 3) * 4f, 275f + (i % 2) * 20f);
                m.transform.localScale = new Vector3(60f + (i % 3) * 14f, 24f + (i % 3) * 8f, 26f);
                m.GetComponent<Renderer>().sharedMaterial = mesa; Object.DestroyImmediate(m.GetComponent<Collider>());
            }
            for (int i = 0; i < 4; i++)
            {
                var m = GameObject.CreatePrimitive(PrimitiveType.Cube); m.name = "MesaBack"; m.transform.SetParent(root, false);
                m.transform.position = new Vector3(-90f + i * 60f, 7f, -130f);
                m.transform.localScale = new Vector3(40f, 14f, 22f);
                m.GetComponent<Renderer>().sharedMaterial = mesa; Object.DestroyImmediate(m.GetComponent<Collider>());
            }
        }

        static void Dust()
        {
            var soft = WesternAssets.SoftCircle();
            var mat = WesternAssets.Particle("VFX_Alpha", soft, false);
            var go = new GameObject("Dust Particles"); go.transform.SetParent(root, false); go.transform.position = new Vector3(0, 2.2f, 0);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = 9f; main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f); main.maxParticles = 160; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(1f, 0.82f, 0.6f, 0.28f);
            var em = ps.emission; em.rateOverTime = 18f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 4f, 26f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.6f, 1.4f); vel.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.15f); vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(1, 0.8f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
        }
    }
}
