using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastDraw.Editor
{
    /// <summary>Procedural western street built from CC0 Poly Haven textures/props; all static for batching.</summary>
    public static class Environment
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

            Props();
            Scenery();
            Dust();
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = !t.GetComponent<ParticleSystem>();
        }

        static void Sky()
        {
            var mat = new Material(Shader.Find("Skybox/Panoramic")) { name = "DuskSky" };
            var tex = AssetDatabase.LoadAssetAtPath<Texture>("Assets/Art/Environment/Sky/qwantani_dusk_2_1k.hdr");
            mat.SetTexture("_MainTex", tex);
            mat.SetFloat("_Exposure", 0.3f);
            mat.SetFloat("_Rotation", 200f);
            mat.SetColor("_Tint", new Color(1f, 0.9f, 0.82f));
            AssetDatabase.DeleteAsset("Assets/Materials/Art/DuskSky.mat");
            WesternAssets.EnsureFolder(WesternAssets.MatDir);
            AssetDatabase.CreateAsset(mat, WesternAssets.MatDir + "/DuskSky.mat");
            RenderSettings.skybox = mat;
            RenderSettings.fogColor = new Color(0.72f, 0.5f, 0.36f);
            RenderSettings.fogDensity = 0.0075f;
        }

        static void Ground()
        {
            var g = GameObject.Find("Ground");
            g.transform.SetParent(root, false);
            g.transform.localScale = new Vector3(40f, 1f, 40f);
            g.GetComponent<Renderer>().sharedMaterial = WesternAssets.Lit("Ground_Mud", Tex + "brown_mud_dry_Diffuse_1k.jpg", Tex + "brown_mud_dry_nor_gl_1k.jpg",
                new Color(1f, 0.88f, 0.75f), 0.05f, 0f, new Vector2(110f, 110f));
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

        static void House(Vector3 pos, float yaw, float width, float depth, float height, string sign, int seed)
        {
            var h = new GameObject("Building_" + sign).transform;
            h.SetParent(root, false); h.position = pos; h.rotation = Quaternion.Euler(0f, yaw, 0f);
            bool b = seed % 2 == 0;
            var wall = WesternAssets.Lit("Wall_" + (wallIndex++), Tex + (b ? "brown_planks_03_Diffuse_1k.jpg" : "brown_planks_05_Diffuse_1k.jpg"),
                Tex + (b ? "brown_planks_03_nor_gl_1k.jpg" : "brown_planks_05_nor_gl_1k.jpg"),
                b ? new Color(0.95f, 0.8f, 0.65f) : new Color(0.85f, 0.7f, 0.6f), 0.05f, 0f, new Vector2(width / 2.5f, height / 2.5f));
            var trim = WesternAssets.Lit("Trim_" + (b ? "A" : "B"), Tex + "brown_planks_05_Diffuse_1k.jpg", null, new Color(0.55f, 0.4f, 0.3f), 0.05f, 0f, new Vector2(2f, 1f));
            var dark = WesternAssets.Lit("Window_Dark", null, null, new Color(0.06f, 0.05f, 0.05f), 0.4f, 0f);

            Box("Body", h, new Vector3(0, height / 2f, 0), new Vector3(width, height, depth), wall);
            Box("FalseFront", h, new Vector3(0, height + height * 0.18f, depth / 2f - 0.15f), new Vector3(width, height * 0.36f, 0.3f), wall);
            Box("Roof", h, new Vector3(0, height + 0.05f, 0), new Vector3(width + 0.4f, 0.12f, depth + 0.4f), trim);
            Box("Deck", h, new Vector3(0, 0.12f, depth / 2f + 1.2f), new Vector3(width, 0.24f, 2.4f), trim);
            Box("PorchRoof", h, new Vector3(0, 3.3f, depth / 2f + 1.3f), new Vector3(width + 0.2f, 0.14f, 2.7f), trim);
            for (int i = 0; i < 4; i++)
            {
                float x = Mathf.Lerp(-width / 2f + 0.3f, width / 2f - 0.3f, i / 3f);
                Box("Post" + i, h, new Vector3(x, 1.7f, depth / 2f + 2.2f), new Vector3(0.2f, 3.2f, 0.2f), trim, false);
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

        static void Props()
        {
            Prop("wooden_barrels_01", new Vector3(-6.2f, 0, -1.5f), 20f, 1f);
            Prop("wooden_barrels_01", new Vector3(-6.6f, 0, 0.1f), 100f, 1f);
            Prop("wooden_barrels_01", new Vector3(7.0f, 0, 5.0f), 40f, 1f);
            Prop("wooden_barrels_01", new Vector3(-7f, 0, 6.5f), 200f, 1f);
            Prop("wooden_crate_01", new Vector3(6.4f, 0, -2.2f), 15f, 1f);
            Prop("wooden_crate_01", new Vector3(6.6f, 0, -1.2f), 70f, 0.85f);
            Prop("wooden_crate_01", new Vector3(6.5f, 0.85f, -1.9f), 40f, 0.75f);
            Prop("wooden_crate_01", new Vector3(-6.4f, 0, -6.4f), 100f, 1f);
            Prop("wooden_bucket_01", new Vector3(-5.5f, 0, 2.4f), 0f, 1f);
            Prop("wooden_bucket_01", new Vector3(6.0f, 0, 2.0f), 0f, 1f);

            var wood = WesternAssets.Lit("Trim_A", Tex + "brown_planks_05_Diffuse_1k.jpg", null, new Color(0.55f, 0.4f, 0.3f), 0.05f, 0f, new Vector2(2f, 1f));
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
            var rock = WesternAssets.Lit("Rock", null, null, new Color(0.45f, 0.33f, 0.26f), 0.05f, 0f);
            var cactus = WesternAssets.Lit("Cactus", null, null, new Color(0.22f, 0.36f, 0.2f), 0.2f, 0f);
            var mesa = WesternAssets.Lit("Mesa", null, null, new Color(0.5f, 0.27f, 0.17f), 0f, 0f);
            var rng = new System.Random(7);
            for (int i = 0; i < 18; i++)
            {
                float a = (float)rng.NextDouble() * 6.28f, d = 28f + (float)rng.NextDouble() * 40f;
                var r = GameObject.CreatePrimitive(PrimitiveType.Sphere); r.name = "Rock"; r.transform.SetParent(root, false);
                r.transform.position = new Vector3(Mathf.Cos(a) * d, 0.3f, Mathf.Sin(a) * d);
                r.transform.localScale = new Vector3(1.5f + (float)rng.NextDouble() * 3f, 0.8f + (float)rng.NextDouble() * 1.6f, 1.5f + (float)rng.NextDouble() * 3f);
                r.GetComponent<Renderer>().sharedMaterial = rock; Object.DestroyImmediate(r.GetComponent<Collider>());
            }
            for (int i = 0; i < 9; i++)
            {
                float a = (float)rng.NextDouble() * 6.28f, d = 20f + (float)rng.NextDouble() * 30f;
                var c = new GameObject("Cactus").transform; c.SetParent(root, false); c.position = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                var trunk = GameObject.CreatePrimitive(PrimitiveType.Capsule); trunk.transform.SetParent(c, false); trunk.transform.localPosition = new Vector3(0, 1.4f, 0); trunk.transform.localScale = new Vector3(0.45f, 1.4f, 0.45f);
                var arm = GameObject.CreatePrimitive(PrimitiveType.Capsule); arm.transform.SetParent(c, false); arm.transform.localPosition = new Vector3(0.5f, 1.7f, 0); arm.transform.localScale = new Vector3(0.28f, 0.6f, 0.28f);
                foreach (var g in new[] { trunk, arm }) { g.GetComponent<Renderer>().sharedMaterial = cactus; Object.DestroyImmediate(g.GetComponent<Collider>()); }
            }
            for (int i = 0; i < 7; i++)
            {
                float x = -140f + i * 46f;
                var m = GameObject.CreatePrimitive(PrimitiveType.Cube); m.name = "Mesa"; m.transform.SetParent(root, false);
                m.transform.position = new Vector3(x, 8f + (i % 3) * 3f, 130f + (i % 2) * 20f);
                m.transform.localScale = new Vector3(34f + (i % 3) * 10f, 16f + (i % 3) * 6f, 22f);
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
