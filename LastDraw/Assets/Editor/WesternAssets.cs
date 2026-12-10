using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LastDraw.Editor
{
    /// <summary>Materials, animator controllers, VFX and bullet prefabs for the western duel.</summary>
    public static class WesternAssets
    {
        public const string MatDir = "Assets/Materials/Art";
        public const string PrefabDir = "Assets/Prefabs";
        public const string VfxDir = "Assets/Prefabs/VFX";
        public const string TexDir = "Assets/Art/Environment/Textures";

        public static void EnsureFolder(string path)
        {
            var parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        // ---------------------------------------------------------------- materials
        public static Material Lit(string name, string albedo, string normal, Color tint, float smooth, float metal, Vector2? tiling = null)
        {
            EnsureFolder(MatDir);
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            var a = string.IsNullOrEmpty(albedo) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(albedo);
            m.SetTexture("_BaseMap", a);
            var n = string.IsNullOrEmpty(normal) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
            m.SetTexture("_BumpMap", n);
            if (n != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            if (tiling.HasValue) { m.SetTextureScale("_BaseMap", tiling.Value); m.SetTextureScale("_BumpMap", tiling.Value); }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Particle(string name, Texture2D tex, bool additive)
        {
            EnsureFolder(MatDir);
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", 5f);
            m.SetFloat("_DstBlend", additive ? 1f : 10f);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Texture2D SoftCircle()
        {
            string path = "Assets/Art/VFX/soft_circle.png";
            EnsureFolder("Assets/Art/VFX");
            if (!File.Exists(path))
            {
                const int n = 64;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        float a = d * d * (3f - 2f * d);
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = 64;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>9-sliced rounded-rectangle sprite used for every button and bar background.</summary>
        public static Sprite RoundedSprite()
        {
            const string path = "Assets/Art/UI/rounded_rect.png";
            EnsureFolder("Assets/Art/UI");
            if (!File.Exists(path))
            {
                const int n = 96; const float r = 32f;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float px = Mathf.Abs(x + 0.5f - n / 2f) - (n / 2f - r);
                        float py = Mathf.Abs(y + 0.5f - n / 2f) - (n / 2f - r);
                        float d = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude + Mathf.Min(Mathf.Max(px, py), 0f) - r;
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d)));
                    }
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp.textureType != TextureImporterType.Sprite || imp.spriteBorder.x < 1f)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spriteBorder = new Vector4(32f, 32f, 32f, 32f);
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.filterMode = FilterMode.Bilinear;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ---------------------------------------------------------------- game-style button art (generated, no third-party content)
        static Sprite GenSprite(string name, int n, System.Func<float, float, Color> f)
        {
            string path = "Assets/Art/UI/" + name + ".png";
            EnsureFolder("Assets/Art/UI");
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    t.SetPixel(x, y, f((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f));
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.filterMode = FilterMode.Bilinear;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static float BoxSd(float x, float y, float cx, float cy, float hx, float hy)
        {
            float dx = Mathf.Abs(x - cx) - hx, dy = Mathf.Abs(y - cy) - hy;
            return new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dy), 0f);
        }

        public static Sprite CircleFill() => GenSprite("btn_circle", 256, (x, y) => new Color(1, 1, 1, Mathf.Clamp01((1f - Mathf.Sqrt(x * x + y * y)) * 128f)));
        public static Sprite CircleRing() => GenSprite("btn_ring", 256, (x, y) =>
            new Color(1, 1, 1, Mathf.Clamp01((0.045f - Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.955f)) * 128f)));

        /// <summary>Human silhouette with one zone (0 head, 1 body, 2 legs) highlighted.</summary>
        public static Sprite AimIcon(int zone)
        {
            string[] names = { "icon_aim_head", "icon_aim_body", "icon_aim_legs" };
            return GenSprite(names[zone], 128, (x, y) =>
            {
                float head = (new Vector2(x, y - 0.68f).magnitude - 0.21f);
                float torso = BoxSd(x, y, 0f, 0.22f, 0.27f, 0.33f) - 0.03f;
                float armL = BoxSd(x, y, -0.4f, 0.18f, 0.07f, 0.3f) - 0.03f;
                float armR = BoxSd(x, y, 0.4f, 0.18f, 0.07f, 0.3f) - 0.03f;
                float legL = BoxSd(x, y, -0.13f, -0.55f, 0.1f, 0.38f) - 0.03f;
                float legR = BoxSd(x, y, 0.13f, -0.55f, 0.1f, 0.38f) - 0.03f;
                float body = Mathf.Min(torso, Mathf.Min(armL, armR));
                float legs = Mathf.Min(legL, legR);
                float all = Mathf.Min(Mathf.Min(head, body), legs);
                float zoneSd = zone == 0 ? head : zone == 1 ? body : legs;
                float a = Mathf.Clamp01(0.5f - all * 64f);
                if (a <= 0f) return new Color(0, 0, 0, 0);
                bool hot = Mathf.Clamp01(0.5f - zoneSd * 64f) > 0.5f;
                return hot ? new Color(1f, 0.32f, 0.2f, a) : new Color(0.85f, 0.85f, 0.85f, a * 0.55f);
            });
        }

        public static Sprite DuckIcon() => GenSprite("icon_duck", 128, (x, y) =>
        {
            float a = 0f;
            foreach (float c in new[] { 0.28f, -0.22f })
                if (Mathf.Abs(x) < 0.62f) a = Mathf.Max(a, Mathf.Clamp01((0.11f - Mathf.Abs(y - (c + 0.85f * Mathf.Abs(x)))) * 64f));
            return new Color(1f, 1f, 1f, a);
        });

        public static Sprite JumpIcon() => GenSprite("icon_jump", 128, (x, y) =>
        {
            float head = (Mathf.Abs(x) < 0.62f) ? Mathf.Clamp01((0.1f - Mathf.Abs(y - (0.45f - 0.8f * Mathf.Abs(x)))) * 64f) : 0f;
            float stem = (Mathf.Abs(x) < 0.09f && y > -0.6f && y < 0.4f) ? 1f : 0f;
            return new Color(1f, 1f, 1f, Mathf.Max(head, stem));
        });

        public static Sprite SprintIcon() => GenSprite("icon_sprint", 128, (x, y) =>
        {
            float a = 0f;
            foreach (float cx in new[] { -0.05f, 0.45f })
                if (Mathf.Abs(y) < 0.6f) a = Mathf.Max(a, Mathf.Clamp01((0.1f - Mathf.Abs(x - (cx - 0.8f * Mathf.Abs(y)))) * 64f));
            return new Color(1f, 1f, 1f, a);
        });

        public static Sprite CameraIcon() => GenSprite("icon_camera", 128, (x, y) =>
        {
            float body = BoxSd(x, y, 0f, -0.05f, 0.72f, 0.42f) - 0.08f;
            float bump = BoxSd(x, y, -0.3f, 0.45f, 0.25f, 0.1f) - 0.04f;
            float lens = new Vector2(x, y + 0.05f).magnitude;
            float solid = Mathf.Clamp01(0.5f - Mathf.Min(body, bump) * 64f);
            float hole = Mathf.Clamp01((0.3f - lens) * 64f);
            float ring = Mathf.Clamp01((0.06f - Mathf.Abs(lens - 0.32f)) * 64f);
            return new Color(1, 1, 1, Mathf.Clamp01(solid * (1f - hole) + ring));
        });

        public static Sprite CrosshairIcon() => GenSprite("icon_crosshair", 128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float ring = Mathf.Clamp01((0.075f - Mathf.Abs(r - 0.58f)) * 64f);
            float tickH = (Mathf.Abs(y) < 0.05f && Mathf.Abs(x) > 0.38f && Mathf.Abs(x) < 0.95f) ? 1f : 0f;
            float tickV = (Mathf.Abs(x) < 0.05f && Mathf.Abs(y) > 0.38f && Mathf.Abs(y) < 0.95f) ? 1f : 0f;
            float dot = Mathf.Clamp01((0.09f - r) * 64f);
            return new Color(1, 1, 1, Mathf.Max(Mathf.Max(ring, Mathf.Max(tickH, tickV)), dot));
        });

        public static Material Unlit(string name, Color color)
        {
            EnsureFolder(MatDir);
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- animator controllers
        public static List<AnimationClip> Clips(string fbx) =>
            AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();

        public static AnimatorController BuildController(string prefix, string path)
        {
            var clips = Clips("Assets/Art/Animations/Animations.fbx");
            AnimationClip Get(string n) => clips.FirstOrDefault(c => c.name == prefix + "_" + n);
            var death = Clips("Assets/Art/Animations/Death.fbx").FirstOrDefault(c => c.name == "Death");

            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("DrawSpeed", AnimatorControllerParameterType.Float);
            var ps = ctrl.parameters; ps[0].defaultFloat = 1f; ctrl.parameters = ps;
            foreach (var t in new[] { "FaceOff", "Stance", "NearHolster", "Draw", "Aim", "Shoot", "Hit", "Die", "Victory" })
                ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            AnimatorState Add(string stateName, AnimationClip clip, string trigger, float blend)
            {
                var s = sm.AddState(stateName);
                s.motion = clip;
                s.writeDefaultValues = true;
                var tr = sm.AddAnyStateTransition(s);
                tr.AddCondition(AnimatorConditionMode.If, 0, trigger);
                tr.hasExitTime = false; tr.duration = blend; tr.canTransitionToSelf = false; tr.interruptionSource = TransitionInterruptionSource.None;
                return s;
            }
            var faceOff = Add("FaceOff", Get("FaceOff"), "FaceOff", 0.2f);
            sm.defaultState = faceOff;
            Add("Stance", Get("DuelStance"), "Stance", 0.25f);
            Add("NearHolster", Get("HandNearHolster"), "NearHolster", 0.25f);
            var draw = Add("Draw", Get("Draw"), "Draw", 0.04f);
            draw.speedParameterActive = true; draw.speedParameter = "DrawSpeed";
            var aim = Add("Aim", Get("Aim"), "Aim", 0.1f);
            var shoot = Add("Shoot", Get("Shoot"), "Shoot", 0.03f);
            var hit = Add("Hit", Get("Hit"), "Hit", 0.05f);
            Add("Death", death, "Die", 0.06f);
            Add("Victory", Get("Victory"), "Victory", 0.25f);
            foreach (var s in new[] { draw, shoot })
            {
                var t = s.AddTransition(aim); t.hasExitTime = true; t.exitTime = 0.98f; t.duration = 0.08f;
            }
            var th = hit.AddTransition(aim); th.hasExitTime = true; th.exitTime = 0.95f; th.duration = 0.15f;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        // ---------------------------------------------------------------- VFX
        static ParticleSystem NewPs(string name, Transform parent, Material mat)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = true; main.loop = false; main.useUnscaledTime = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        static Gradient Fade(Color c, float a0, float a1 = 0f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(a0, 0f), new GradientAlphaKey(a0 * 0.6f, 0.4f), new GradientAlphaKey(a1, 1f) });
            return g;
        }

        public static GameObject BuildMuzzleFlash(Texture2D soft)
        {
            EnsureFolder(VfxDir);
            var add = Particle("VFX_Additive", soft, true);
            var root = new GameObject("MuzzleFlash");
            var core = NewPs("Core", root.transform, add);
            var m = core.main; m.duration = 0.1f; m.startLifetime = 0.07f; m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            m.startColor = new Color(1f, 0.82f, 0.45f, 1f); m.startSpeed = 0f; m.maxParticles = 4;
            var e = core.emission; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });
            var sh = core.shape; sh.enabled = false;
            var lights = core.lights; lights.enabled = true;
            var lgo = new GameObject("FlashLightTemplate"); lgo.transform.SetParent(root.transform, false);
            var light = lgo.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(1f, 0.7f, 0.35f); light.range = 6f; light.intensity = 4f; light.shadows = LightShadows.None;
            lights.light = light; lights.ratio = 1f; lights.useParticleColor = false; lights.intensityMultiplier = 1f; lights.rangeMultiplier = 1f; lights.maxLights = 1;
            lgo.SetActive(false);

            var sparks = NewPs("Sparks", root.transform, add);
            var sm = sparks.main; sm.duration = 0.15f; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.2f); sm.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f); sm.startColor = new Color(1f, 0.7f, 0.3f, 1f); sm.maxParticles = 16;
            var se = sparks.emission; se.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
            var ss = sparks.shape; ss.shapeType = ParticleSystemShapeType.Cone; ss.angle = 14f; ss.radius = 0.01f;
            var sr = sparks.GetComponent<ParticleSystemRenderer>(); sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 3f;
            return Save(root, VfxDir + "/MuzzleFlash.prefab");
        }

        public static GameObject BuildSmoke(Texture2D soft)
        {
            var alpha = Particle("VFX_Alpha", soft, false);
            var root = new GameObject("GunSmoke");
            var ps = NewPs("Smoke", root.transform, alpha);
            var m = ps.main; m.duration = 0.3f; m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.0f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f); m.gravityModifier = -0.04f; m.maxParticles = 20;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var e = ps.emission; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 18f; sh.radius = 0.01f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(new Color(0.82f, 0.8f, 0.76f), 0.45f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 2.5f));
            return Save(root, VfxDir + "/GunSmoke.prefab");
        }

        public static GameObject BuildImpact(Texture2D soft, string name, Color dust, Color chips, int dustCount)
        {
            var alpha = Particle("VFX_Alpha", soft, false);
            var root = new GameObject(name);
            var d = NewPs("Dust", root.transform, alpha);
            var m = d.main; m.duration = 0.2f; m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.18f); m.startColor = dust; m.gravityModifier = 0.02f; m.maxParticles = 30;
            var e = d.emission; e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)dustCount) });
            var sh = d.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.08f;
            var col = d.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.8f);
            var sz = d.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 2f));

            var c = NewPs("Chips", root.transform, alpha);
            var cm = c.main; cm.duration = 0.2f; cm.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f); cm.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f); cm.startColor = chips; cm.gravityModifier = 1.6f; cm.maxParticles = 20;
            var ce = c.emission; ce.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
            var cs = c.shape; cs.shapeType = ParticleSystemShapeType.Cone; cs.angle = 35f; cs.radius = 0.04f;
            return Save(root, VfxDir + "/" + name + ".prefab");
        }

        public static GameObject BuildBullet()
        {
            var root = new GameObject("Bullet");
            root.AddComponent<Bullet>();
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Core"; Object.DestroyImmediate(core.GetComponent<Collider>());
            core.transform.SetParent(root.transform, false);
            core.transform.localScale = new Vector3(0.035f, 0.035f, 0.18f);
            core.GetComponent<Renderer>().sharedMaterial = Unlit("Bullet_Glow", new Color(1f, 0.85f, 0.45f));
            core.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var trail = root.AddComponent<TrailRenderer>();
            trail.time = 0.18f; trail.minVertexDistance = 0.05f; trail.widthMultiplier = 0.05f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.sharedMaterial = Particle("VFX_Additive", SoftCircle(), true);
            trail.colorGradient = Fade(new Color(1f, 0.8f, 0.45f), 1f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return Save(root, PrefabDir + "/Bullet.prefab");
        }

        static GameObject Save(GameObject go, string path)
        {
            var p = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return p;
        }
    }
}
