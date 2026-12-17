using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace LastDraw.Editor
{
    /// <summary>
    /// Step 2: builds ExplorationScene, a small Dust Creek street with Jack Miller (the Sheriff model, temporarily),
    /// third-person camera and the touch HUD. It does not touch DuelScene or its builders.
    /// </summary>
    public static class ExplorationSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/ExplorationScene.unity";
        const string Art = "Assets/Art/";

        [MenuItem("LastDraw/Build Exploration Scene")]
        public static void Build()
        {
            CharacterImporter.Run();
            WesternAssets.EnsureFolder("Assets/Scenes");
            WesternAssets.EnsureFolder("Assets/Settings");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // HUD first so the street signs pick up the TMP font
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 0.5f;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "Ground";
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional; RenderSettings.sun = sun;
            var font = BuildFontProbe(canvas.transform);
            Environment.Build();
            LightingAndPost(sun);
            Boundaries();

            var jack = BuildJack(out var controls);
            var cam = BuildCamera(jack.transform, controls);
            BuildHud(canvas, controls, font);
            BuildMission(canvas, jack, font);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            SetBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[LastDraw] Exploration scene built: " + ScenePath);
        }

        // ------------------------------------------------------------------ world
        static TMP_FontAsset BuildFontProbe(Transform parent)
        {
            var go = new GameObject("FontProbe", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>(); t.text = ""; t.raycastTarget = false;
            return t.font;
        }

        static void LightingAndPost(Light sun)
        {
            WesternLook.ApplyLighting(sun);
            string path = "Assets/Settings/ExplorePostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            WesternLook.AddGrade(profile);
            EditorUtility.SetDirty(profile);
            var vol = new GameObject("PostFX Volume").AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile; vol.priority = 10;
        }

        /// <summary>Invisible walls at the edge of the valley (behind the cliffs and the deep forest).</summary>
        static void Boundaries()
        {
            var root = new GameObject("Boundaries").transform;
            void Wall(string n, Vector3 pos, Vector3 size)
            {
                var g = new GameObject(n); g.transform.SetParent(root, false); g.transform.position = pos;
                g.AddComponent<BoxCollider>().size = size; g.isStatic = true;
                g.layer = 2;     // Ignore Raycast: Jack is stopped by it, but the camera, bullets and people's eyes are not
            }
            Vector2 a = WorldLayout.Min, b = WorldLayout.Max; float cx = (a.x + b.x) * 0.5f, cz = (a.y + b.y) * 0.5f, w = b.x - a.x + 2f, d = b.y - a.y + 2f;
            Wall("North", new Vector3(cx, 3, b.y), new Vector3(w, 8, 1));
            Wall("South", new Vector3(cx, 3, a.y), new Vector3(w, 8, 1));
            Wall("West", new Vector3(a.x, 3, cz), new Vector3(1, 8, d));
            Wall("East", new Vector3(b.x, 3, cz), new Vector3(1, 8, d));
        }

        // ------------------------------------------------------------------ Jack
        static GameObject BuildJack(out ExplorationControls controls)
        {
            var ctrl = BuildJackController();
            var root = new GameObject("Jack");
            root.transform.position = new Vector3(-8f, 0.02f, -18f);
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.875f, 0); cc.stepOffset = 0.3f; cc.slopeLimit = 50f; cc.skinWidth = 0.04f;

            var model = CastKit.Spawn("Jack", "Jack", Color.white, root.transform, "JackModel");
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            controls = new GameObject("ExplorationControls").AddComponent<ExplorationControls>();
            var mover = root.AddComponent<PlayerMover>();
            var gun = root.AddComponent<JackGun>(); WesternSceneBuilder.SetRef(gun, "controls", controls);
            {   // the shot: flash, smoke, dust, blood and the sounds of a hit (duel VFX prefabs; Kenney impact samples, CC0)
                var gso = new SerializedObject(gun);
                foreach (var (field, prefab) in new[] { ("muzzleFx", "MuzzleFlash"), ("smokeFx", "GunSmoke"), ("bodyFx", "BodyImpact"), ("dirtFx", "DirtImpact") })
                    gso.FindProperty(field).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/" + prefab + ".prefab");
                foreach (var (field, file) in new[] { ("hitBody", "impactSoft_heavy"), ("hitHead", "impactPunch_heavy"), ("hitWood", "impactWood_medium"), ("hammer", "impactMetal_light") })
                {
                    var arr = gso.FindProperty(field); arr.arraySize = 5;
                    for (int i = 0; i < 5; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Impacts/" + file + "_00" + i + ".ogg");
                }
                gso.ApplyModifiedPropertiesWithoutUndo();
            }
            WesternSceneBuilder.SetRef(mover, "controls", controls);
            var loco = root.AddComponent<ProceduralLocomotion>();
            WesternSceneBuilder.SetRef(loco, "animator", anim);
            WesternSceneBuilder.SetRef(loco, "mover", mover);
            var clips = root.AddComponent<LocomotionAnimator>();
            WesternSceneBuilder.SetRef(clips, "animator", anim); WesternSceneBuilder.SetFloat(clips, "runClipSpeed", RunClipSpeed);
            WesternSceneBuilder.SetRef(loco, "clips", clips); WesternSceneBuilder.SetBool(loco, "clipDriven", true);
            AttachRevolver(root, anim, clips);
            var face = new GameObject("FaceCam").AddComponent<FaceCam>(); WesternSceneBuilder.SetRef(face, "subject", root.transform);
            WesternSceneBuilder.SetRef(root.AddComponent<DirectionCue>(), "mover", mover);
            var steps = root.AddComponent<Footsteps>(); WesternSceneBuilder.SetRef(steps, "mover", mover);
            {   // dust at the feet: one particle system, particles emitted by hand at each step
                var dg = new GameObject("FootDustPuffs"); dg.transform.SetParent(root.transform, false);
                var dps = dg.AddComponent<ParticleSystem>(); dps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var dm = dps.main; dm.loop = true; dm.playOnAwake = true; dm.startLifetime = 0.9f; dm.startSpeed = 0f; dm.startSize = 0.25f; dm.maxParticles = 160; dm.simulationSpace = ParticleSystemSimulationSpace.World; dm.gravityModifier = 0f;
                var dem = dps.emission; dem.rateOverTime = 0f; var dsh = dps.shape; dsh.enabled = false;
                var dsz = dps.sizeOverLifetime; dsz.enabled = true; dsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
                var dcl = dps.colorOverLifetime; dcl.enabled = true; var dgr = new Gradient();
                dgr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0, 1) }); dcl.color = dgr;
                var dlv = dps.limitVelocityOverLifetime; dlv.enabled = true; dlv.dampen = 0.2f; dlv.limit = 0.3f;
                var drr = dg.GetComponent<ParticleSystemRenderer>(); drr.sharedMaterial = WesternAssets.Particle("VFX_Alpha", WesternAssets.SoftCircle(), false); drr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; drr.receiveShadows = false;
                var fd = root.AddComponent<FootDust>(); WesternSceneBuilder.SetRef(fd, "puffs", dps); WesternSceneBuilder.SetRef(fd, "steps", steps); WesternSceneBuilder.SetRef(fd, "mover", mover);
            }
            {   // recorded footsteps (Kenney, CC0): the "snow" set is a dry crunch that reads as sand and grit
                var fso = new SerializedObject(steps);
                foreach (var (field, file) in new[] { ("sand", "snow"), ("grass", "grass"), ("wood", "wood") })
                {
                    var arr = fso.FindProperty(field); arr.arraySize = 5;
                    for (int i = 0; i < 5; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Footsteps/footstep_" + file + "_00" + i + ".ogg");
                }
                fso.ApplyModifiedPropertiesWithoutUndo();
            }
            return root;
        }

        // ------------------------------------------------------------------ Mission 01 (Homecoming)
        static AnimatorController BuildNpcController()
        {
            const string path = "Assets/Art/Animations/Npc.controller";
            var idle = WesternAssets.Clips("Assets/Art/Animations/Animations.fbx").FirstOrDefault(c => c.name == "Sheriff_Idle");
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            AddLocomotion(ctrl, idle);
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static MissionNpc BuildNpc(string name, string display, bool outlaw, Vector3 pos, float yaw, RuntimeAnimatorController ctrl, string cast, Color skinTint, float scale = 1f)
        {
            var root = new GameObject(name); root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.875f, 0); cc.stepOffset = 0.3f; cc.skinWidth = 0.04f;
            // every man is his own model (face, build, hat, clothes), so nobody is a clone
            var model = CastKit.Spawn(cast, name, skinTint, root.transform, "Model", false);
            model.transform.localScale = Vector3.one * scale;
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var walkAnim = root.AddComponent<LocomotionAnimator>();   // outlaws really walk and run when they come for Jack
            WesternSceneBuilder.SetRef(walkAnim, "animator", anim); WesternSceneBuilder.SetFloat(walkAnim, "runClipSpeed", RunClipSpeed);
            var npc = root.AddComponent<MissionNpc>(); npc.npcName = display; npc.isOutlaw = outlaw;
            if (outlaw) { var cone = new GameObject("VisionCone").AddComponent<VisionCone>(); cone.transform.SetParent(root.transform, false); WesternSceneBuilder.SetRef(cone, "owner", npc); }
            return npc;
        }

        static AnimatorController BuildHorseController()
        {
            const string path = "Assets/Art/Animations/Horse.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimationClip idle = CharacterImporter.HorseClip("H_Idle"), walk = CharacterImporter.HorseClip("H_Walk"), gallop = CharacterImporter.HorseClip("H_Gallop"), eat = CharacterImporter.HorseClip("H_Eating");
            if (idle == null || walk == null || gallop == null) { Debug.LogWarning("[LastDraw] horse clips missing"); return ctrl; }
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float); ctrl.AddParameter("Rate", AnimatorControllerParameterType.Float); ctrl.AddParameter("Eat", AnimatorControllerParameterType.Bool);
            var ps = ctrl.parameters; ps[1].defaultFloat = 1f; ctrl.parameters = ps;
            var move = ctrl.CreateBlendTreeInController("Move", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f); tree.AddChild(walk, 2.3f); tree.AddChild(gallop, 6.5f);
            move.speedParameterActive = true; move.speedParameter = "Rate"; move.writeDefaultValues = true;
            var sm = ctrl.layers[0].stateMachine; sm.defaultState = move;
            if (eat != null)
            {
                var graze = sm.AddState("Eat"); graze.motion = eat; graze.writeDefaultValues = true;
                var t1 = move.AddTransition(graze); t1.hasExitTime = false; t1.duration = 0.5f; t1.AddCondition(AnimatorConditionMode.If, 0, "Eat");
                var t2 = graze.AddTransition(move); t2.hasExitTime = false; t2.duration = 0.4f; t2.AddCondition(AnimatorConditionMode.IfNot, 0, "Eat");
            }
            EditorUtility.SetDirty(tree); EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        /// <summary>A saddle horse from the Quaternius model (CC0): scaled to a real horse, its own coat colours, a saddle and a seat for Jack.</summary>
        static Horse BuildHorse(string name, Vector3 pos, float yaw, RuntimeAnimatorController ctrl, Color coat, Color mane)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterImporter.HorseFbx);
            if (prefab == null) { Debug.LogWarning("[LastDraw] no horse model"); return null; }
            var root = new GameObject("Horse_" + name); root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab); model.name = "Model"; model.transform.SetParent(root.transform, false);
            var smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
            float k = 2.2f / Mathf.Max(0.01f, smr.bounds.size.y); model.transform.localScale *= k;           // ears about 2.2 m off the ground
            Transform Find(string n) { foreach (var t in model.GetComponentsInChildren<Transform>()) if (t.name == n || t.name == n.Replace(".", "_")) return t; return null; }
            Transform head = Find("Head"), back = Find("Torso") ?? Find("Back") ?? Find("Body");
            if (head != null && root.transform.InverseTransformPoint(head.position).z < 0f) model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;   // nose to +Z
            model.transform.position += Vector3.up * (root.transform.position.y - smr.bounds.min.y);
            var mats = smr.sharedMaterials;
            Color Shade(float f) => new Color(coat.r * f, coat.g * f, coat.b * f);
            for (int i = 0; i < mats.Length; i++)
            {
                // materials are not imported with the model, so the slots are named by their order in the source file
                string[] slots = { "Main", "Hair", "Main_Dark", "Muzzle", "Hooves", "Main_Light", "Eye_Black", "Eye_White" };
                string mn = i < slots.Length ? slots[i] : "Main";
                Color c = mn.StartsWith("Main_Dark") ? Shade(0.72f) : mn.StartsWith("Main_Light") ? Shade(1.22f) : mn.StartsWith("Main") ? coat : mn.StartsWith("Hair") ? mane
                        : mn.StartsWith("Muzzle") ? Shade(0.5f) : mn.StartsWith("Hooves") ? new Color(0.25f, 0.23f, 0.2f) : mn.StartsWith("Eye_White") ? new Color(0.8f, 0.8f, 0.78f) : new Color(0.03f, 0.03f, 0.03f);
                mats[i] = WesternAssets.Lit("Horse_" + name + "_" + mn.Replace(" (Instance)", ""), null, null, c, mn.StartsWith("Eye") ? 0.7f : 0.2f, 0f);
            }
            smr.sharedMaterials = mats; smr.updateWhenOffscreen = false;
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var cc = root.AddComponent<CharacterController>(); cc.height = 1.7f; cc.radius = 0.5f; cc.center = new Vector3(0f, 0.9f, 0.1f); cc.stepOffset = 0.35f; cc.slopeLimit = 50f; cc.skinWidth = 0.05f;
            Vector3 backLocal = back != null ? root.transform.InverseTransformPoint(back.position) : new Vector3(0f, 1.45f, 0f);
            // saddle and blanket, on the back bone so they ride with the animation
            var leather = WesternAssets.Lit("Horse_Saddle", null, null, new Color(0.30f, 0.17f, 0.09f), 0.3f, 0f);
            var blanket = WesternAssets.Lit("Horse_Blanket", null, null, new Color(0.55f, 0.16f, 0.12f), 0.05f, 0f);
            GameObject Part(string n, Vector3 local, Vector3 size, Material m, Vector3 euler)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false); g.transform.localPosition = local; g.transform.localRotation = Quaternion.Euler(euler); g.transform.localScale = size;
                g.GetComponent<Renderer>().sharedMaterial = m; if (back != null) g.transform.SetParent(back, true); return g;
            }
            float by = backLocal.y, bz = backLocal.z;
            Part("Blanket", new Vector3(0f, by + 0.13f, bz - 0.05f), new Vector3(0.74f, 0.05f, 0.8f), blanket, Vector3.zero);
            Part("SaddleSeat", new Vector3(0f, by + 0.19f, bz - 0.05f), new Vector3(0.5f, 0.09f, 0.6f), leather, Vector3.zero);
            Part("SaddleHorn", new Vector3(0f, by + 0.3f, bz + 0.26f), new Vector3(0.08f, 0.18f, 0.08f), leather, new Vector3(20f, 0f, 0f));
            Part("SaddleCantle", new Vector3(0f, by + 0.28f, bz - 0.34f), new Vector3(0.44f, 0.16f, 0.06f), leather, new Vector3(-15f, 0f, 0f));
            Part("FlapL", new Vector3(-0.37f, by - 0.08f, bz - 0.02f), new Vector3(0.04f, 0.5f, 0.42f), leather, new Vector3(0f, 0f, -8f));
            Part("FlapR", new Vector3(0.37f, by - 0.08f, bz - 0.02f), new Vector3(0.04f, 0.5f, 0.42f), leather, new Vector3(0f, 0f, 8f));
            var seat = new GameObject("Seat").transform; seat.SetParent(root.transform, false); seat.localPosition = new Vector3(0f, by, bz - 0.05f);
            var h = root.AddComponent<Horse>(); h.horseName = name;
            WesternSceneBuilder.SetRef(h, "animator", anim); WesternSceneBuilder.SetRef(h, "seat", seat); WesternSceneBuilder.SetRef(h, "backBone", back);
            // Jack's hips sit about 0.52 m above his feet in the sitting clip; put them just above the saddle
            WesternSceneBuilder.SetFloat(h, "seatLift", 0.24f - 0.52f);
            Debug.Log("[LastDraw] horse " + name + " scale " + k.ToString("F3") + " back " + backLocal + " head " + (head != null ? root.transform.InverseTransformPoint(head.position).ToString() : "?"));
            return h;
        }

        /// <summary>A citizen: same body and animation set-up as an outlaw, with a Townsfolk brain. Falls back to another model while one is missing.</summary>
        static Townsfolk BuildCitizen(string id, string display, string cast, Vector3 pos, float yaw, RuntimeAnimatorController ctrl, float scale = 1f)
        {
            if (!CharacterImporter.HasCast(cast)) { Debug.LogWarning("[LastDraw] cast model missing: " + cast); cast = CharacterImporter.HasCast("Hank") ? "Hank" : "Outlaw2"; }
            var root = new GameObject("Citizen_" + display.Replace(" ", "")); root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = 0.32f; cc.center = new Vector3(0, 0.875f, 0); cc.stepOffset = 0.3f; cc.skinWidth = 0.04f;
            var model = CastKit.Spawn(cast, cast, Color.white, root.transform, "Model", false);
            model.transform.localScale = Vector3.one * scale;
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var walk = root.AddComponent<LocomotionAnimator>();
            WesternSceneBuilder.SetRef(walk, "animator", anim); WesternSceneBuilder.SetFloat(walk, "runClipSpeed", RunClipSpeed);
            var t = root.AddComponent<Townsfolk>(); t.id = id; t.displayName = display;
            return t;
        }
        static void Lines(Townsfolk t, string greeting, params (string option, string reply, string flags)[] talk)
        {
            t.greeting = greeting; t.options = new string[talk.Length]; t.replies = new string[talk.Length]; t.flags = new string[talk.Length];
            for (int i = 0; i < talk.Length; i++) { t.options[i] = talk[i].option; t.replies[i] = talk[i].reply; t.flags[i] = talk[i].flags; }
        }
        static MissionInteractable WorldItem(string id, string label, string flag, Vector3 pos, float range, string line, bool memory = false)
        {
            var g = new GameObject("WorldItem_" + id); g.transform.position = pos;
            var mi = g.AddComponent<MissionInteractable>(); mi.id = id; mi.label = label; mi.flag = flag; mi.range = range; mi.line = line; mi.memory = memory; mi.optional = true; return mi;
        }

        /// <summary>Dust Creek's people. Each has a place, a manner and one thing they know.</summary>
        static void BuildCitizens(RuntimeAnimatorController ctrl)
        {
            const float deck = 0.26f;
            var eli = BuildCitizen("josiah", "Old Josiah", "Eli", new Vector3(-6.5f, deck, 19.3f), 180f, ctrl, 0.97f); eli.sits = true; eli.hasDoor = true; eli.door = new Vector3(-3.5f, deck, 20.2f);
            eli.firstBark = "Spare a moment for an old man, son?";
            {   // a gold "!" over his head, so a man sitting in a church porch can be found from the street
                var mk = new GameObject("QuestMarker"); mk.transform.SetParent(eli.transform, false);
                var tg = new GameObject("Mark"); tg.transform.SetParent(mk.transform, false);
                var tt = tg.AddComponent<TextMeshPro>(); tt.font = TMP_Settings.defaultFontAsset; tt.text = "!"; tt.fontSize = 6f; tt.fontStyle = FontStyles.Bold; tt.alignment = TextAlignmentOptions.Center; tt.color = new Color(1f, 0.82f, 0.25f);
                tt.rectTransform.sizeDelta = new Vector2(2f, 2f); tt.enableWordWrapping = false; tt.outlineWidth = 0.22f; tt.outlineColor = new Color32(40, 20, 0, 255);
                var q = mk.AddComponent<QuestMarker>(); WesternSceneBuilder.SetRef(q, "text", tt); var qso = new SerializedObject(q); qso.FindProperty("untilFlag").stringValue = "clue_josiah"; qso.ApplyModifiedPropertiesWithoutUndo();
            }
            eli.scaredLine = "Twelve years of quiet and you bring the guns back. Go away, boy.";
            Lines(eli, "Spare a moment for an old man? These legs won't carry me up the valley any more, and somebody ought to go.",
                ("I'm looking for the Miller place", "Henry Miller's boy. I knew it by the walk. I dug Henry's grave myself, beside Ruth's, up by the old well. North road, past Hollis's broken windmill. Where the road gives out, look for the tree the fire took.", "clue_josiah;knows_jack_josiah"),
                ("What happened here?", "Kane happened. Henry Miller would not sell him the water, and Henry burned. Then Hollis would not sell, and Hollis burned. Hale wrote \"accident\" both times. After that nobody asked.", "heard_about_kane"),
                ("Take care, old-timer", "You too, son. Keep off the west road. That's theirs.", ""));

            var amos = BuildCitizen("amos", "Amos Pike", "Amos", new Vector3(12.3f, deck, 0.6f), -90f, ctrl, 1.02f); amos.hasDoor = true; amos.door = new Vector3(13.3f, deck, 0.5f);
            amos.firstBark = "Flour, beans, lamp oil. Cash only.";
            amos.scaredLine = "We're closed. We are closed!";
            Lines(amos, "Flour, beans, lamp oil, cartridges if you're quiet about it. What'll it be?",
                ("Tell me about the Millers", "I... I sell flour, mister. I don't sell talk. Not about them. I keep some old photographs in the back, and that is all I will say. You want talk, ask Old Josiah at the church. He's too old to be scared.", "amos_uneasy"),
                ("Who runs this town?", "Mr. Kane keeps the peace. That's what we say. You'd do well to say it too, where his men can hear.", "heard_about_kane"),
                ("Nothing today", "Then don't stand in my door. They count who talks to strangers.", ""));

            var gus = BuildCitizen("gus", "Gus", "Gus", new Vector3(-12.3f, deck, -8.0f), 90f, ctrl, 1f); gus.hasDoor = true; gus.door = new Vector3(-13.3f, deck, -9.5f);
            gus.scaredLine = "Bar's shut. Whatever you started, finish it somewhere else.";
            Lines(gus, "Mabel owns the place, I only pour. Whiskey's two bits. Answers cost more, and I'm fresh out.",
                ("The Miller place?", "Never heard of it. ...That's what I tell everybody. But you've got Henry Miller's jaw. Ask Josiah, by the church. He buried him.", "gus_lead"),
                ("Who are the men on the street?", "Kane's. Three in town, two walking the north road, the rest at their camp out west. They drink free and they don't shoot unless somebody gives them cause. Don't give them cause.", "knows_outlaw_posts"),
                ("Just looking", "Look quietly.", ""));

            var billy = BuildCitizen("billy", "Kid Billy", "Billy", new Vector3(-12.25f, deck, -11.5f), 180f, ctrl, 0.96f); billy.sits = true; billy.hasDoor = true; billy.door = new Vector3(-13.3f, deck, -9.5f);
            billy.scaredLine = "I didn't see nothing! I was looking at my cards!";
            Lines(billy, "You play cards, mister? Nobody here will play me any more.",
                ("What's out west?", "Kane's camp. Tents and a fire, past where the sign got tore off. I crawled up close once, on my belly, and they never saw me. Heard every word they said.", "billy_camp_hint"),
                ("What's out east?", "The dry river and the old bridge. There's a wagon wrecked on the far side. Been there since I was small.", ""),
                ("Not today, kid", "Nobody ever does.", ""));

            var martha = BuildCitizen("martha", "Widow Hart", "Martha", new Vector3(-12.3f, deck, 8.2f), 90f, ctrl, 0.95f); martha.hasDoor = true; martha.door = new Vector3(-13.3f, deck, 8f);
            martha.scaredLine = "No more. I have buried enough of this town.";
            Lines(martha, "I sit here and I watch the road. It is all there is left to do.",
                ("Is the north road safe?", "", ""),
                ("You knew the Millers?", "Ruth Miller sewed my wedding dress, God rest her. Don't say that name loud. Henry would not sell his water, and one night the sky was red to the north. Deputy Hale wrote \"accident\". That was the end of asking.", "martha_memory"),
                ("Good day, ma'am", "It is not. But thank you for saying it.", ""));

            var clara = BuildCitizen("clara", "Clara", "Clara", new Vector3(4f, 0f, -6f), 0f, ctrl, 0.93f); clara.hasDoor = true; clara.door = new Vector3(13.3f, deck, 0.5f);
            clara.route = new[] { new Vector3(4f, 0f, -6f), new Vector3(4f, 0f, 9f), new Vector3(-4.6f, 0f, 12.4f), new Vector3(4f, 0f, 9f) }; clara.pause = 5f;
            clara.scaredLine = "Please. They'll think I helped you.";
            Lines(clara, "You shouldn't be seen talking to me. They watch who talks.",
                ("Are you all right?", "Nobody has asked me that in a long time. ...The one by the hotel follows me to the store and back. Every day.", "clara_trust"),
                ("I'm looking for a house", "North is all I know. My father used to say the Miller boys had a swing on a big tree. I never saw it. We weren't allowed up there after.", ""),
                ("I'll go", "Go on, then. Quickly.", ""));

            var vance = BuildCitizen("vance", "Mr. Vance", "Vance", new Vector3(-2.5f, 0f, -15f), 200f, ctrl, 1.01f); vance.follows = true;
            vance.firstBark = "New in Dust Creek? Let me help you, friend.";
            vance.scaredLine = "You've made a mistake, friend. Mr. Kane will hear of it.";
            Lines(vance, "A new face! We get so few. Vance. I know every stone in this valley. What are you looking for, friend?",
                ("The old Miller house", "The Miller house! Easy. Take the east road, over the river crossing, and keep on past the wagon. You can't miss it.", "lied_to_m01"),
                ("Nothing in particular", "Of course, of course. Well. I'm sure we'll see each other again.", ""),
                ("Who's asking?", "Only a friend. Dust Creek is full of friends.", ""));

            var hank = BuildCitizen("hank", "Hank", "Hank", new Vector3(2f, 0f, 20f), 0f, ctrl, 1.03f);
            hank.route = new[] { new Vector3(1.5f, 0f, 14f), new Vector3(8.5f, 0f, 31f), new Vector3(11.5f, 0f, 44f), new Vector3(8.5f, 0f, 31f), new Vector3(1.5f, 0f, -4f) }; hank.pause = 7f; hank.hasDoor = true; hank.door = new Vector3(13.3f, deck, 10f);
            hank.scaredLine = "I've got a family. Don't look at me.";
            Lines(hank, "Hollis farm's burned and I still walk out there most days. Habit. Don't know what else to do with my feet.",
                ("What's at the farm?", "Ashes, a dry field and a windmill with half its blades. Past it the road just stops, and the pines start. Nobody goes in the pines.", "hank_farm"),
                ("Seen anyone on the road?", "Two of Kane's, walking it up and down. They let me by because I never look at them. You look at them, they'll remember you.", ""),
                ("Good luck to you", "Luck left this valley. But thanks.", ""));

            var bram = BuildCitizen("bram", "Bram", "Bram", new Vector3(15.2f, 0f, 16.8f), 200f, ctrl, 1.06f); bram.hasDoor = true; bram.door = new Vector3(13.3f, deck, 10f);
            bram.scaredLine = "I shoe horses. That's all I do.";
            Lines(bram, "Shoes, hinges, wagon tyres. Not guns. They took the gun work off me years back.",
                ("You shoe Kane's horses?", "Every one. He pays on the nail and never says thank you. I shod the four that rode north the night the Miller place burned, too. I have had twelve years to think about that.", "bram_guilt"),
                ("Can I get a horse here?", "Kane's men took the good ones. There's old Bess and Dusty at the rails across the street. Take one. Bring her back if you're alive to.", "bram_horse"),
                ("Carry on", "Always do.", ""));

            var tobias = BuildCitizen("tobias", "Tobias", "Tobias", WorldLayout.HunterBlind + new Vector3(-1.2f, 0f, -1.4f), 215f, ctrl, 0.98f);
            tobias.firstBark = "Don't shoot! I've got nothing, I swear it!";
            tobias.scaredLine = "No more guns, please. Please.";
            Lines(tobias, "You're not one of them? Lord. I've been lying in these pines two days. I saw something I shouldn't.",
                ("What did you see?", "A man of Kane's. Every Sunday he goes up behind the rock ridge, north-west of the old well, and comes back down. I followed once. There's a house in there. A whole house, hidden.", "clue_hunter"),
                ("Are you hurt?", "Turned my ankle running. I'll live. I'll crawl back to town once it's dark.", "helped_tobias"),
                ("Stay hidden", "I mean to.", ""));
        }

        /// <summary>Things to look at out in the valley: a line of story each, three of them real clues.</summary>
        static void BuildWorldItems()
        {
            WorldItem("graves", "READ THE CROSSES", "clue_graves", WorldLayout.Graves + new Vector3(0.6f, 0f, -0.6f), 2.6f,
                "RUTH MILLER 1862. HENRY MILLER 1872. Two crosses, cut with a knife, not by a mason. Somebody still brings flowers; these are not three days old. And a third, smaller and newer: DANIEL MILLER 1860-1877. You were told. You had never seen it written. Behind the fence a footpath goes on north-west, towards the rocks.", true);
            WorldItem("windmill", "LOOK AT THE CARVING", "saw_windmill_carving", WorldLayout.Windmill + new Vector3(1.8f, 0f, -1.9f), 2.4f,
                "Cut into the leg of the windmill, low down, where a boy could reach: J.M. and D.M. You held the knife. Daniel was six and wanted his letters bigger than yours.", true);
            WorldItem("burnt_tree", "TOUCH THE BURNED TREE", "saw_burnt_tree", WorldLayout.BurntTree + new Vector3(0.9f, 0f, -0.9f), 2.4f,
                "Lightning, people will have said. But the scorch runs along the ground in a line, the way lamp oil runs. Somebody lit this.");
            WorldItem("well", "LOOK DOWN THE WELL", "saw_well", WorldLayout.Well + new Vector3(0f, 0f, -1.7f), 2.0f,
                "Dry, a long way down. Pa sent you here with two buckets and you always came back with one and a half.", true);
            WorldItem("wagon", "SEARCH THE WAGON", "found_wagon_m01", WorldLayout.Wagon + new Vector3(-1.5f, 0f, 0.6f), 2.6f,
                "HOLLIS, burned into the tailboard. Four bullet holes in the bed, all from behind. They were running. Nothing here about any house: whoever sent you east wanted you out of the way.");
            WorldItem("camp_note", "READ THE NOTE", "clue_camp", WorldLayout.Camp + new Vector3(5.5f, 0f, -3.4f), 1.8f,
                "Pinned to a crate with a knife: \"Sundays. Past the well, behind the rocks. Anybody at the Miller house, you ride for me the same hour. K.\"");
            WorldItem("sheriff_notice", "READ THE NOTICES", "read_sheriff_notice", new Vector3(-11.6f, 0.26f, -2.4f), 2.2f,
                "A yellowed sheet behind the others: \"Inquest, 1872. Fire at the Miller ranch. Cause: ACCIDENT. Signed, T. Hale, Deputy.\" Through the dirty window a grey man sleeps at the desk beside a bottle. The star is still pinned to him.");
            WorldItem("lookout", "LOOK OVER THE VALLEY", "saw_lookout", WorldLayout.Lookout + new Vector3(0.4f, 0f, 0.2f), 3.2f,
                "From up here the valley is a map. North, the Hollis windmill, and beyond it the dark of the pines. West, a thread of camp smoke where the road has no signboard. East, the white scar of the dry river. And behind the pines, north-west, a wall of bare rock with nothing on any map behind it.");
            // Widow Hart's letter (only once she has given it to him)
            var letter = WorldItem("widow_letter", "LEAVE THE WIDOW'S LETTER", "jobdone_martha", WorldLayout.Graves + new Vector3(-1.4f, 0f, 0.4f), 2.4f,
                "You set the letter against Ruth Miller's cross and put a stone on it. The wax seal is cracked with age. You do not read it. Whatever one woman waited twenty-two years to tell another is theirs.", true);
            letter.requires = "job_martha";
            WorldItem("tracks", "LOOK AT THE TRACKS", "saw_silas_tracks", WorldLayout.Crossroads + new Vector3(-2.6f, 0f, 2.2f), 2.2f,
                "Boot prints beside the signpost, deep at the heel: a tall man in town boots who stood here a long time and did not care who saw. He was facing the north road. He was waiting for somebody to take it.");
            // the eight keepsakes of the Miller family
            (string id, string label, Vector3 pos, string line)[] relics =
            {
                ("tin", "PICK UP THE TIN", WorldLayout.Farm + new Vector3(13.4f, 0f, 7.6f), "Pa's tobacco tin, scorched black. He traded Hollis a day's fencing for the tobacco in it and they smoked it on this hearth."),
                ("marbles", "PICK UP THE MARBLES", WorldLayout.Bridge + new Vector3(4.5f, 0f, -3.2f), "Five clay marbles in the gravel under the bridge. Daniel's. He cried for an hour when the bag split and would not say where."),
                ("thimble", "PICK UP THE THIMBLE", WorldLayout.Well + new Vector3(-1.9f, 0f, 1.0f), "A brass thimble by the well, green with weather. Ma's. She wore it on a string so she would not lose it. She lost it."),
                ("spur", "PICK UP THE SPUR", WorldLayout.Lookout + new Vector3(2.4f, 0f, 1.6f), "One spur, the rowel bent. Yours. You threw it off this hill the day Kane gave you your first pair of his."),
                ("ribbon", "PICK UP THE RIBBON", WorldLayout.House + new Vector3(12.0f, 0f, 3.4f), "A blue ribbon tied to the fence, faded nearly white. Ma tied it there so Pa could find the gate in the dark."),
                ("knife", "PICK UP THE KNIFE", WorldLayout.BurntTree + new Vector3(-2.0f, 0f, 1.8f), "A boy's pocket knife in the ash, the blade snapped. The same one that cut J.M. and D.M. into the windmill."),
                ("button", "PICK UP THE BUTTON", WorldLayout.Hills[2].centre + new Vector3(1.5f, WorldLayout.Hills[2].height, 0.8f), "A horn button off a good coat. Not Pa's. Somebody stood on this hill that night and watched the house burn."),
                ("page", "PICK UP THE PAGE", WorldLayout.HunterBlind + new Vector3(2.6f, 0f, -1.2f), "A page from a family Bible, births written in the margin: Jack, 1853. Daniel, 1860. Under them, in another hand and newer ink: \"both living\"."),
            };
            var relicMat = WesternAssets.Lit("Relic_Glint", null, null, new Color(0.95f, 0.78f, 0.30f), 0.85f, 0.6f);
            foreach (var r in relics)
            {
                var it = WorldItem("relic_" + r.id, r.label, "relic_" + r.id, r.pos, 1.9f, r.line, true); it.keepsake = true;
                var glint = GameObject.CreatePrimitive(PrimitiveType.Cube); glint.name = "Glint"; Object.DestroyImmediate(glint.GetComponent<Collider>());
                glint.transform.SetParent(it.transform, false); glint.transform.localPosition = new Vector3(0f, 0.09f, 0f); glint.transform.localScale = new Vector3(0.16f, 0.1f, 0.12f); glint.transform.localRotation = Quaternion.Euler(0f, 35f, 12f);
                glint.GetComponent<Renderer>().sharedMaterial = relicMat;
            }
            WorldItem("swing", "TOUCH THE SWING", "saw_swing", WorldLayout.House + new Vector3(10.6f, 0f, -8.2f), 2.0f,
                "One rope has rotted through. Daniel went so high on this he swore he could see the town. You told him he was lying. He wasn't.", true);
        }

        static void BuildMission(Canvas canvas, GameObject jack, TMP_FontAsset font)
        {
            var ctrl = BuildNpcController();
            var a = BuildNpc("Outlaw_Saloon", "Outlaw", true, new Vector3(9f, 0f, 4f), -100f, ctrl, "Outlaw", new Color(1f, 0.97f, 0.94f), 1.02f);
            var b = BuildNpc("Outlaw_Well", "Outlaw", true, new Vector3(-7f, 0f, 10f), 80f, ctrl, "Outlaw2", new Color(1f, 0.95f, 0.9f), 0.97f);
            var c = BuildNpc("Outlaw_Stable", "Outlaw", true, new Vector3(8f, 0f, -12f), -80f, ctrl, "Outlaw3", Color.white, 1.05f);
            var silas = BuildNpc("Silas", "Silas Reed", false, new Vector3(1f, 0f, 16f), 180f, ctrl, "Silas", new Color(0.97f, 0.96f, 0.98f), 1.08f);   // taller, grey, all in black
            silas.gameObject.SetActive(false);

            // Kane's men outside town. Two walk the roads, three keep the camp. None of them starts anything.
            var extra = new System.Collections.Generic.List<MissionNpc>();
            MissionNpc Extra(string name, string display, string cast, string fallback, Vector3 pos, float yaw, string group, float scale)
            {
                var n = BuildNpc(name, display, true, pos, yaw, ctrl, CharacterImporter.HasCast(cast) ? cast : fallback, new Color(1f, 0.99f - extra.Count * 0.012f, 0.98f - extra.Count * 0.017f), scale);
                n.group = group; extra.Add(n); return n;
            }
            var r1 = Extra("Outlaw_RoadNorth", "Kane's Rider", "Rider1", "Outlaw2", new Vector3(10f, 0f, 52f), 0f, "Road", 1.03f);
            r1.route = new[] { new Vector3(10f, 0f, 52f), new Vector3(9.2f, 0f, 70f), new Vector3(6.8f, 0f, 86f), new Vector3(2f, 0f, 100f) };
            var r2 = Extra("Outlaw_RoadEast", "Kane's Rider", "Rider2", "Outlaw3", new Vector3(16f, 0f, 63.4f), 90f, "Road", 0.99f);
            r2.route = new[] { new Vector3(16f, 0f, 63.4f), new Vector3(40f, 0f, 67.6f), new Vector3(62f, 0f, 71.8f) };
            Vector3 camp = WorldLayout.Camp;
            Vector3 SeatYaw(Vector3 seat) => new Vector3(0f, Mathf.Atan2(camp.x - seat.x, camp.z - seat.z) * Mathf.Rad2Deg, 0f);
            Vector3 s1 = camp + new Vector3(2.3f, 0f, 0.6f), s2 = camp + new Vector3(-1.6f, 0f, 2.0f);
            var ca = Extra("Outlaw_CampA", "Outlaw", "Rider3", "Outlaw", s1, SeatYaw(s1).y, "Camp", 1.0f); ca.sits = true;
            var cb = Extra("Outlaw_CampB", "Kane's man", "Rider4", "Outlaw2", s2, SeatYaw(s2).y, "Camp", 1.04f); cb.sits = true;
            var cg = Extra("Outlaw_CampGuard", "Outlaw", "Outlaw3", "Outlaw3", camp + new Vector3(7.5f, 0f, -2.5f), 100f, "Camp", 1.0f);
            BuildCitizens(ctrl);
            BuildWorldItems();
            // horses: two at the rails in town (Bram lets Jack take one), one at the camp that belongs to Kane's men
            var hc = BuildHorseController();
            BuildHorse("Bess", new Vector3(7.5f, 0.02f, -6.6f), 90f, hc, new Color(0.45f, 0.29f, 0.17f), new Color(0.10f, 0.08f, 0.07f));
            BuildHorse("Dusty", new Vector3(7.5f, 0.02f, 7.5f), 90f, hc, new Color(0.62f, 0.52f, 0.38f), new Color(0.82f, 0.78f, 0.68f));
            BuildHorse("Rusty", WorldLayout.Farm + new Vector3(-9f, 0f, -6f), 130f, hc, new Color(0.52f, 0.27f, 0.14f), new Color(0.30f, 0.16f, 0.09f));   // left behind at the burned farm, half wild
            // Kane's men have horses too: the camp's at the hitching rail, the road riders' tied by the crossroads sign. On foot they cannot catch a rider; mounted they can.
            cg.horse = BuildHorse("Ghost", WorldLayout.Camp + new Vector3(10.4f, 0f, -8.2f), 220f, hc, new Color(0.80f, 0.79f, 0.76f), new Color(0.55f, 0.55f, 0.55f));
            ca.horse = BuildHorse("Smoke", WorldLayout.Camp + new Vector3(12.6f, 0f, -5.6f), 215f, hc, new Color(0.30f, 0.28f, 0.27f), new Color(0.08f, 0.08f, 0.08f));
            cb.horse = BuildHorse("Penny", WorldLayout.Camp + new Vector3(8.2f, 0f, -10.6f), 225f, hc, new Color(0.60f, 0.36f, 0.18f), new Color(0.20f, 0.12f, 0.07f));
            r1.horse = BuildHorse("Rook", WorldLayout.Crossroads + new Vector3(6.5f, 0f, 5.5f), -150f, hc, new Color(0.16f, 0.13f, 0.12f), new Color(0.05f, 0.05f, 0.05f));
            r2.horse = BuildHorse("Sorrel", WorldLayout.Crossroads + new Vector3(8.8f, 0f, 2.6f), -130f, hc, new Color(0.56f, 0.30f, 0.16f), new Color(0.78f, 0.62f, 0.40f));

            var hudGo = new GameObject("MissionHud"); hudGo.transform.SetParent(canvas.transform, false);
            hudGo.SetActive(false);
            var hud = hudGo.AddComponent<MissionHud>(); hud.Setup(WesternAssets.RoundedSprite(), font);
            hudGo.SetActive(true);

            // marked cover points: crates and barrels with colliders around the three outlaw spots
            var covers = new System.Collections.Generic.List<CoverPoint>();
            void Cover(string fbx, Vector3 p, float yaw, float scale)
            {
                var g = Environment.CoverProp(fbx, p, yaw, scale); g.name = "Cover_" + covers.Count;
                var cp = g.AddComponent<CoverPoint>(); covers.Add(cp);
            }
            Cover("wooden_crate_01", new Vector3(5.5f, 0f, 0f), 20f, 1.3f);
            Cover("wooden_barrels_01", new Vector3(11f, 0f, 9f), 0f, 1.2f);
            Cover("wooden_crate_01", new Vector3(-3.5f, 0f, 7f), 60f, 1.3f);
            Cover("wooden_barrels_01", new Vector3(-10f, 0f, 14f), 0f, 1.2f);
            Cover("wooden_crate_01", new Vector3(4f, 0f, -9f), 10f, 1.3f);
            Cover("wooden_barrels_01", new Vector3(11f, 0f, -8f), 30f, 1.2f);
            Cover("wooden_crate_01", new Vector3(-1f, 0f, 3f), 80f, 1.3f);

            foreach (var g in Environment.CampCover) { g.name = "Cover_" + covers.Count; covers.Add(g.AddComponent<CoverPoint>()); }

            var all = new System.Collections.Generic.List<MissionNpc> { a, b, c }; all.AddRange(extra);
            var map = new GameObject("MissionMap").AddComponent<MissionMap>();
            map.Setup(WesternAssets.RoundedSprite(), WesternAssets.CircleFill(), jack.transform, Environment.HouseCollider, silas, all.ToArray());

            // the clock and the weather: sun, lamps on the porches after dark, the dust that blows in
            var day = new GameObject("DayCycle").AddComponent<DayCycle>(); WesternSceneBuilder.SetRef(day, "sun", RenderSettings.sun);
            Vector3[] lampAt = { new Vector3(-12.6f, 2.9f, -9.5f), new Vector3(-12.6f, 2.9f, -1f), new Vector3(-12.6f, 2.9f, 8f), new Vector3(12.6f, 2.9f, 0.5f), new Vector3(12.6f, 2.9f, 9.5f), new Vector3(-3.5f, 2.9f, 19.4f) };
            var dso = new SerializedObject(day); var lampArr = dso.FindProperty("lamps"); lampArr.arraySize = lampAt.Length;
            for (int i = 0; i < lampAt.Length; i++)
            {
                var lg = new GameObject("PorchLamp", typeof(Light)); lg.transform.SetParent(day.transform, false); lg.transform.position = lampAt[i];
                var l = lg.GetComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.72f, 0.4f); l.range = 10f; l.intensity = 3.2f; l.shadows = LightShadows.None; l.enabled = false;
                lampArr.GetArrayElementAtIndex(i).objectReferenceValue = l;
            }
            var dustGo = new GameObject("DustStorm"); dustGo.transform.SetParent(day.transform, false);
            var dps = dustGo.AddComponent<ParticleSystem>(); dps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var dm = dps.main; dm.loop = true; dm.playOnAwake = false; dm.startLifetime = 2.4f; dm.startSpeed = 0f; dm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f); dm.maxParticles = 700;
            dm.simulationSpace = ParticleSystemSimulationSpace.World; dm.startColor = new Color(0.92f, 0.78f, 0.55f, 0.42f);
            var de = dps.emission; de.rateOverTime = 0f;
            var dsh = dps.shape; dsh.shapeType = ParticleSystemShapeType.Box; dsh.scale = new Vector3(2f, 7f, 44f);
            var dv = dps.velocityOverLifetime; dv.enabled = true; dv.space = ParticleSystemSimulationSpace.World; dv.x = new ParticleSystem.MinMaxCurve(11f, 17f); dv.y = new ParticleSystem.MinMaxCurve(-0.6f, 0.9f); dv.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            var dr = dustGo.GetComponent<ParticleSystemRenderer>(); dr.sharedMaterial = WesternAssets.Particle("VFX_Alpha", WesternAssets.SoftCircle(), false); dr.renderMode = ParticleSystemRenderMode.Stretch; dr.lengthScale = 5f; dr.velocityScale = 0.03f; dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dso.FindProperty("dust").objectReferenceValue = dps; dso.ApplyModifiedPropertiesWithoutUndo();

            var amb = new GameObject("Ambience").AddComponent<Ambience>();
            WesternSceneBuilder.SetRef(amb, "listener", jack.transform); WesternSceneBuilder.SetRef(amb, "fire", Environment.CampFire);
            // frame rate: the existing PerfProbe already shows it at the top and logs "[FPS]" to logcat

            BuildInterior(out var interiorSpawn, out var interactables);
            var dirGo = new GameObject("MissionDirector"); var dir = dirGo.AddComponent<MissionDirector>();
            // jobs, keepsakes, notoriety, and Silas watching from the hills (a figure only, no MissionNpc, so he cannot be talked to or shot)
            var jobs = dirGo.AddComponent<MissionJobs>();
            var watcher = new GameObject("SilasWatcher"); watcher.transform.position = WorldLayout.Hills[2].centre + Vector3.up * WorldLayout.Hills[2].height;
            var wm = CastKit.Spawn("Silas", "Silas", new Color(0.97f, 0.96f, 0.98f), watcher.transform, "Model", false); wm.transform.localScale = Vector3.one * 1.08f;
            var wa = wm.GetComponent<Animator>() ?? wm.AddComponent<Animator>(); wa.runtimeAnimatorController = ctrl; wa.applyRootMotion = false;
            WesternSceneBuilder.SetRef(jobs, "watcher", watcher.transform);

            WesternSceneBuilder.SetRef(dir, "player", jack.transform);
            WesternSceneBuilder.SetRef(dir, "hud", hud);
            WesternSceneBuilder.SetRef(dir, "houseCollider", Environment.HouseCollider);
            WesternSceneBuilder.SetRef(dir, "silas", silas);
            var so = new SerializedObject(dir); var arr = so.FindProperty("outlaws"); arr.arraySize = 3;
            arr.GetArrayElementAtIndex(0).objectReferenceValue = a; arr.GetArrayElementAtIndex(1).objectReferenceValue = b; arr.GetArrayElementAtIndex(2).objectReferenceValue = c;
            var ex = so.FindProperty("extraOutlaws"); ex.arraySize = extra.Count;
            for (int i = 0; i < extra.Count; i++) ex.GetArrayElementAtIndex(i).objectReferenceValue = extra[i];
            so.FindProperty("birds").objectReferenceValue = Environment.Birds;
            so.FindProperty("interiorSpawn").objectReferenceValue = interiorSpawn;
            var itArr = so.FindProperty("interactables"); itArr.arraySize = interactables.Length;
            for (int i = 0; i < interactables.Length; i++) itArr.GetArrayElementAtIndex(i).objectReferenceValue = interactables[i];
            var coverArr = so.FindProperty("covers"); coverArr.arraySize = covers.Count;
            for (int i = 0; i < covers.Count; i++) coverArr.GetArrayElementAtIndex(i).objectReferenceValue = covers[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Jack's burned-out house: one small room far from the street (x = 300), reached through the door.</summary>
        static void BuildInterior(out Transform spawn, out MissionInteractable[] items)
        {
            var root = new GameObject("HouseInterior").transform; root.position = new Vector3(300f, 0f, 300f);
            Material M(string n, Color c, float smooth = 0.1f) => WesternAssets.Lit("House_" + n, null, null, c, smooth, 0f);
            var wood = M("Floor", new Color(0.58f, 0.42f, 0.28f)); var wall = M("Wall", new Color(0.52f, 0.44f, 0.37f));
            var soot = M("Soot", new Color(0.12f, 0.1f, 0.09f)); var cloth = M("Paper", new Color(0.92f, 0.88f, 0.78f));
            var photo = M("Photo", new Color(0.7f, 0.6f, 0.45f)); var light = M("DoorLight", new Color(1f, 0.93f, 0.75f));
            var fur = M("Furniture", new Color(0.4f, 0.27f, 0.17f)); var board = M("Board", new Color(0.62f, 0.46f, 0.3f));
            GameObject Box(string n, Vector3 pos, Vector3 size, Material m, bool collide = true, float yaw = 0f, float roll = 0f)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.transform.SetParent(root, false);
                g.transform.localPosition = pos; g.transform.localScale = size; g.transform.localRotation = Quaternion.Euler(0f, yaw, roll);
                g.GetComponent<Renderer>().sharedMaterial = m;
                if (!collide) Object.DestroyImmediate(g.GetComponent<Collider>());
                return g;
            }
            Box("Floor", new Vector3(0, -0.05f, 0), new Vector3(7.4f, 0.1f, 6.4f), wood);
            Box("Ceiling", new Vector3(0, 3.25f, 0), new Vector3(7.4f, 0.1f, 6.4f), soot);
            Box("WallN", new Vector3(0, 1.6f, 3.1f), new Vector3(7.4f, 3.2f, 0.2f), wall);
            Box("WallE", new Vector3(3.6f, 1.6f, 0), new Vector3(0.2f, 3.2f, 6.4f), wall);
            Box("WallW", new Vector3(-3.6f, 1.6f, 0), new Vector3(0.2f, 3.2f, 6.4f), wall);
            Box("WallS_L", new Vector3(-2.3f, 1.6f, -3.1f), new Vector3(2.8f, 3.2f, 0.2f), wall);
            Box("WallS_R", new Vector3(2.3f, 1.6f, -3.1f), new Vector3(2.8f, 3.2f, 0.2f), wall);
            Box("DoorLintel", new Vector3(0, 2.7f, -3.1f), new Vector3(1.8f, 1f, 0.2f), wall);
            Box("DoorLight", new Vector3(0, 1.1f, -3.55f), new Vector3(1.8f, 2.2f, 0.05f), light, false);   // bright daylight outside the door
            Box("DoorStop", new Vector3(0, 1f, -3.9f), new Vector3(3f, 2f, 0.2f), wall);                     // closes the gap behind the light
            Box("BurnedBeam", new Vector3(1.6f, 2.5f, 0.2f), new Vector3(0.3f, 0.3f, 5.5f), soot, false, 18f, 12f);
            Box("Fireplace", new Vector3(0f, 0.9f, 2.85f), new Vector3(2f, 1.8f, 0.4f), soot);
            Box("Table", new Vector3(-2.0f, 0.4f, 1.7f), new Vector3(1.7f, 0.8f, 0.95f), fur);
            Box("Photograph", new Vector3(-2.3f, 0.82f, 1.7f), new Vector3(0.22f, 0.02f, 0.3f), photo, false, 15f);
            Box("Letter", new Vector3(-1.7f, 0.82f, 1.75f), new Vector3(0.26f, 0.02f, 0.34f), cloth, false, -10f);
            Box("BrokenChair", new Vector3(-2.7f, 0.25f, -1.4f), new Vector3(0.5f, 0.5f, 0.5f), fur, true, 30f, 18f);
            Box("LooseBoard", new Vector3(2.1f, 0.012f, -1.6f), new Vector3(1.3f, 0.02f, 0.22f), board, false, 8f);
            Box("BoardGap", new Vector3(2.1f, 0.001f, -1.45f), new Vector3(1.3f, 0.005f, 0.06f), soot, false, 8f);
            var lampGo = new GameObject("Lamp", typeof(Light)); lampGo.transform.SetParent(root, false); lampGo.transform.localPosition = new Vector3(0f, 2.7f, 0f);
            var lamp = lampGo.GetComponent<Light>(); lamp.type = LightType.Point; lamp.range = 14f; lamp.intensity = 5.5f; lamp.color = new Color(1f, 0.84f, 0.6f); lamp.shadows = LightShadows.None;
            // the room was too dark to read (owner, 2026-12-17: the three things to find could not be seen): two more lights, one over the table, one from the door
            foreach (var (lp, lc, li, lr) in new[] { (new Vector3(-2.0f, 2.3f, 1.6f), new Color(1f, 0.82f, 0.55f), 4f, 7f), (new Vector3(0f, 2.4f, -2.2f), new Color(0.92f, 0.96f, 1f), 3.2f, 7f), (new Vector3(2.2f, 2.2f, -1.0f), new Color(1f, 0.85f, 0.65f), 3f, 6f) })
            {
                var fl = new GameObject("FillLamp", typeof(Light)); fl.transform.SetParent(root, false); fl.transform.localPosition = lp;
                var fli = fl.GetComponent<Light>(); fli.type = LightType.Point; fli.color = lc; fli.intensity = li; fli.range = lr; fli.shadows = LightShadows.None;
            }

            var sp = new GameObject("InteriorSpawn").transform; sp.SetParent(root, false); sp.localPosition = new Vector3(0f, 0.02f, -2.1f);
            // what the years and that night left behind
            var holeMat = M("Hole", new Color(0.03f, 0.03f, 0.03f), 0.2f);
            foreach (var hp in new[] { new Vector3(3.49f, 1.35f, 0.1f), new Vector3(3.49f, 1.5f, 0.55f), new Vector3(3.49f, 1.22f, -0.3f), new Vector3(3.49f, 0.3f, 0.4f) })
                Box("BulletHole", hp, new Vector3(0.02f, 0.07f, 0.07f), holeMat, false, 0f, 45f);
            Box("ToyHorseBody", new Vector3(2.6f, 0.09f, 2.3f), new Vector3(0.26f, 0.1f, 0.08f), fur, false, 25f, 14f);
            Box("ToyHorseHead", new Vector3(2.72f, 0.17f, 2.36f), new Vector3(0.07f, 0.12f, 0.07f), fur, false, 25f, 30f);
            Box("ToyHorseLeg", new Vector3(2.45f, 0.03f, 2.1f), new Vector3(0.03f, 0.03f, 0.1f), fur, false, 70f);
            Box("WallPortraitFrame", new Vector3(-1.2f, 1.75f, 2.98f), new Vector3(0.62f, 0.78f, 0.04f), fur, false);
            Box("WallPortrait", new Vector3(-1.2f, 1.75f, 2.955f), new Vector3(0.5f, 0.66f, 0.02f), photo, false);
            Box("DustSheet", new Vector3(2.4f, 0.45f, 2.5f), new Vector3(1.4f, 0.9f, 0.7f), cloth, true, 6f);
            MissionInteractable Memory(string id, string label, string flag, Vector3 pos, float range, string line)
            { var mi = It(id, label, flag, pos, range, line); mi.optional = true; mi.memory = true; return mi; }
            MissionInteractable It(string id, string label, string flag, Vector3 pos, float range, string line, bool exit = false)
            {
                var g = new GameObject("Item_" + id); g.transform.SetParent(root, false); g.transform.localPosition = pos;
                var mi = g.AddComponent<MissionInteractable>(); mi.id = id; mi.label = label; mi.flag = flag; mi.range = range; mi.line = line; mi.isExit = exit; return mi;
            }
            items = new[]
            {
                It("photo", "LOOK: PHOTOGRAPH", "found_evidence_photo", new Vector3(-2.3f, 0f, 0.9f), 1.1f, "Mother, Father, you, and a small boy squinting into the sun: Daniel. On the back, in pencil: two notes of a whistle."),
                It("letter", "READ LETTER", "read_letter_m01", new Vector3(-1.2f, 0f, 1.0f), 1.0f, "A letter, still sealed with wax: \"The house is still standing. Come home. \u2014 D.\""),
                It("box", "LIFT FLOORBOARD", "has_locked_box", new Vector3(2.1f, 0f, -1.1f), 1.3f, "Under the loose board, a locked metal box. It is heavy. You take it."),
                It("exit", "LEAVE HOUSE", "", new Vector3(0f, 0f, -2.7f), 1.0f, "", true),
                // (the three finds glow below)
                Memory("toy", "PICK UP THE TOY", "saw_toy_horse", new Vector3(2.6f, 0f, 1.9f), 1.0f, "A wooden horse with one leg snapped off. Pa whittled it the winter Daniel had the croup. He would not sleep without it."),
                Memory("holes", "LOOK AT THE WALL", "saw_bullet_holes", new Vector3(3.0f, 0f, 0.2f), 1.1f, "Three bullet holes, breast high, and one low, by the floor. That night Pa pushed Daniel under the table and put the Colt in your hand. You were nineteen. You did not fire it."),
                Memory("chair", "TOUCH THE CHAIR", "saw_chair", new Vector3(-2.4f, 0f, -1.0f), 1.0f, "Ma's chair. Dust a finger deep. She died in it of the fever when you were nine, and Pa never let anyone move it."),
            };
            // a soft gold glow over each of the three things to find, which goes out once it is taken
            var glowMat = WesternAssets.Lit("House_Glow", null, null, new Color(1f, 0.82f, 0.35f), 0.2f, 0f); glowMat.EnableKeyword("_EMISSION"); glowMat.SetColor("_EmissionColor", new Color(1f, 0.75f, 0.25f) * 2.2f); EditorUtility.SetDirty(glowMat);
            foreach (var it in items)
            {
                if (it.isExit || it.optional) continue;
                var gl = new GameObject("FindGlow"); gl.transform.SetParent(it.transform, false); gl.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere); orb.name = "Orb"; Object.DestroyImmediate(orb.GetComponent<Collider>()); orb.transform.SetParent(gl.transform, false); orb.transform.localScale = Vector3.one * 0.16f;
                orb.GetComponent<Renderer>().sharedMaterial = glowMat; orb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var gli = gl.AddComponent<Light>(); gli.type = LightType.Point; gli.color = new Color(1f, 0.8f, 0.4f); gli.intensity = 2.4f; gli.range = 3f; gli.shadows = LightShadows.None;
                gl.AddComponent<Bob>();
                WesternSceneBuilder.SetRef(it, "glow", gl);
            }
            spawn = sp;
        }

        static AnimatorController BuildJackController()
        {
            const string path = "Assets/Art/Animations/Jack.controller";
            var idle = WesternAssets.Clips("Assets/Art/Animations/Animations.fbx").FirstOrDefault(c => c.name == "Sheriff_Idle");
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            AddLocomotion(ctrl, idle);
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        /// <summary>The duel revolver for a town character: holstered on the right hip, moved to the hand by LocomotionAnimator while aiming.</summary>
        static void AttachRevolver(GameObject root, Animator anim, LocomotionAnimator clips)
        {
            Transform hand = anim.GetBoneTransform(HumanBodyBones.RightHand), mid = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal), hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Weapons/Revolver/Revolver.fbx");
            if (hand == null || hips == null || prefab == null) { Debug.LogWarning("[LastDraw] no revolver for " + root.name); return; }
            var handSock = new GameObject("HandSocket_R").transform; handSock.SetParent(hand, false);
            handSock.position = mid != null ? Vector3.Lerp(hand.position, mid.position, 0.5f) : hand.position;
            var holster = new GameObject("HolsterSocket_R").transform; holster.SetParent(hips, false);
            holster.position = hips.position + Vector3.down * 0.06f + root.transform.right * 0.2f + root.transform.forward * 0.03f;
            holster.rotation = Quaternion.LookRotation(Vector3.down, -root.transform.forward);
            var gun = new GameObject("Revolver").transform; gun.SetParent(holster, false);
            var gm = (GameObject)PrefabUtility.InstantiatePrefab(prefab); gm.transform.SetParent(gun, false);
            gm.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * gm.transform.localRotation;   // barrel +Z, grip at the pivot
            var mats = WesternSceneBuilder.BuildGunMaterials();
            foreach (var r in gm.GetComponentsInChildren<MeshRenderer>()) { r.sharedMaterials = mats; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            WesternSceneBuilder.SetRef(clips, "gun", gun); WesternSceneBuilder.SetRef(clips, "holsterSocket", holster); WesternSceneBuilder.SetRef(clips, "handSocket", handSock);
        }

        /// <summary>Ground speed of the Mixamo walk and run clips on the cast rig (clip speed on X Bot x leg-length ratio 0.93), m/s.</summary>
        public const float WalkClipSpeed = 1.66f, RunClipSpeed = 5.27f, CrouchClipSpeed = 0.88f;

        /// <summary>One state: a 1D blend tree Idle - Walk - Run on "Speed" (m/s), played at "Rate". Falls back to the old idle clip if the Mixamo clips are missing.</summary>
        static void AddLocomotion(AnimatorController ctrl, AnimationClip fallbackIdle)
        {
            var sm = ctrl.layers[0].stateMachine;
            AnimationClip idle = CharacterImporter.MixamoClip("M_Idle"), walk = CharacterImporter.MixamoClip("M_Walk"), run = CharacterImporter.MixamoClip("M_Run");
            if (idle == null || walk == null || run == null)
            {
                Debug.LogWarning("[LastDraw] Mixamo locomotion clips missing: using the single idle clip");
                var s0 = sm.AddState("Idle"); s0.motion = fallbackIdle; s0.writeDefaultValues = true; sm.defaultState = s0; return;
            }
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Rate", AnimatorControllerParameterType.Float);
            var ps = ctrl.parameters; ps[1].defaultFloat = 1f; ctrl.parameters = ps;
            var s = ctrl.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f); tree.AddChild(walk, WalkClipSpeed); tree.AddChild(run, RunClipSpeed);
            s.writeDefaultValues = true; s.speedParameterActive = true; s.speedParameter = "Rate"; s.iKOnFeet = true;
            sm.defaultState = s;
            EditorUtility.SetDirty(tree);

            // ---- falling, crouch, dying (base layer) and the gun arm (upper-body layer); each part is skipped if its clips are missing
            AnimationClip fall = CharacterImporter.MixamoClip("M_Fall"), cIdle = CharacterImporter.MixamoClip("M_CrouchIdle"), cWalk = CharacterImporter.MixamoClip("M_CrouchWalk");
            AnimationClip die = CharacterImporter.MixamoClip("M_Die"), aim = CharacterImporter.MixamoClip("M_Aim"), shoot = CharacterImporter.MixamoClip("M_Shoot");
            if (fall == null || cIdle == null || cWalk == null || die == null) { Debug.LogWarning("[LastDraw] Mixamo fall/crouch/die clips missing: code-made poses stay in use"); return; }
            ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
            var sitClip = CharacterImporter.MixamoClip("M_Sit");
            if (sitClip != null) ctrl.AddParameter("Sit", AnimatorControllerParameterType.Bool);
            ps = ctrl.parameters; foreach (var p in ps) if (p.name == "Grounded") p.defaultBool = true; ctrl.parameters = ps;
            var crouch = ctrl.CreateBlendTreeInController("Crouch", out BlendTree ctree, 0);
            ctree.blendType = BlendTreeType.Simple1D; ctree.blendParameter = "Speed"; ctree.useAutomaticThresholds = false;
            ctree.AddChild(cIdle, 0f); ctree.AddChild(cWalk, CrouchClipSpeed);
            crouch.writeDefaultValues = true; crouch.speedParameterActive = true; crouch.speedParameter = "Rate";
            var air = sm.AddState("Air"); air.motion = fall; air.writeDefaultValues = true;
            var dead = sm.AddState("Dead"); dead.motion = die; dead.writeDefaultValues = true;
            void Link(AnimatorState from, AnimatorState to, float blend, string param, bool value, string param2 = null, bool value2 = false)
            {
                var t = from.AddTransition(to); t.hasExitTime = false; t.duration = blend; t.hasFixedDuration = true; t.interruptionSource = TransitionInterruptionSource.Destination;
                t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, param);
                if (param2 != null) t.AddCondition(value2 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, param2);
            }
            Link(s, crouch, 0.22f, "Crouch", true); Link(crouch, s, 0.22f, "Crouch", false);
            Link(s, air, 0.12f, "Grounded", false); Link(crouch, air, 0.12f, "Grounded", false);
            Link(air, s, 0.16f, "Grounded", true, "Crouch", false); Link(air, crouch, 0.16f, "Grounded", true, "Crouch", true);
            var toDead = sm.AddAnyStateTransition(dead); toDead.hasExitTime = false; toDead.duration = 0.12f; toDead.canTransitionToSelf = false;
            toDead.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            Link(dead, s, 0.15f, "Dead", false);
            if (sitClip != null)
            {
                var sit = sm.AddState("Sit"); sit.motion = sitClip; sit.writeDefaultValues = true;
                Link(s, sit, 0.35f, "Sit", true); Link(sit, s, 0.3f, "Sit", false);
            }
            EditorUtility.SetDirty(ctree);
            if (aim == null || shoot == null) return;
            const string maskPath = "Assets/Art/Animations/UpperBody.mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
            if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, maskPath); }
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
            }
            EditorUtility.SetDirty(mask);
            var upper = new AnimatorStateMachine { name = "UpperBody", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(upper, ctrl);
            var aimState = upper.AddState("Aim"); aimState.motion = aim; aimState.writeDefaultValues = true; upper.defaultState = aimState;
            var shootState = upper.AddState("Shoot"); shootState.motion = shoot; shootState.writeDefaultValues = true;
            var fire = upper.AddAnyStateTransition(shootState); fire.hasExitTime = false; fire.duration = 0.04f; fire.canTransitionToSelf = true; fire.AddCondition(AnimatorConditionMode.If, 0, "Shoot");
            var back = shootState.AddTransition(aimState); back.hasExitTime = true; back.exitTime = 0.6f; back.duration = 0.15f;
            var reloadClip = CharacterImporter.MixamoClip("M_Reload");
            if (reloadClip != null)
            {
                ctrl.AddParameter("Reload", AnimatorControllerParameterType.Trigger);
                var reloadState = upper.AddState("Reload"); reloadState.motion = reloadClip; reloadState.writeDefaultValues = true;
                var toReload = upper.AddAnyStateTransition(reloadState); toReload.hasExitTime = false; toReload.duration = 0.12f; toReload.canTransitionToSelf = false; toReload.AddCondition(AnimatorConditionMode.If, 0, "Reload");
                var done = reloadState.AddTransition(aimState); done.hasExitTime = true; done.exitTime = 0.92f; done.duration = 0.15f;
            }
            ctrl.AddLayer(new AnimatorControllerLayer { name = "UpperBody", stateMachine = upper, avatarMask = mask, defaultWeight = 0f, blendingMode = AnimatorLayerBlendingMode.Override });
        }

        static Camera BuildCamera(Transform jack, ExplorationControls controls)
        {
            var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var cam = go.GetComponent<Camera>(); cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 250f;
            cam.clearFlags = CameraClearFlags.Skybox;
            var data = go.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.None;
            var tp = go.AddComponent<ThirdPersonCamera>();
            { var cso = new SerializedObject(tp); cso.FindProperty("obstacleMask").intValue = ~(1 << 2); cso.ApplyModifiedPropertiesWithoutUndo(); }   // the invisible valley wall must not push the camera into Jack's hat
            WesternSceneBuilder.SetRef(tp, "target", jack);
            WesternSceneBuilder.SetRef(tp, "controls", controls);
            go.transform.position = jack.position + new Vector3(0.4f, 2.2f, -3.6f);
            go.transform.rotation = Quaternion.Euler(14f, 0f, 0f);
            return cam;
        }

        // ------------------------------------------------------------------ HUD
        static void BuildHud(Canvas canvas, ExplorationControls controls, TMP_FontAsset font)
        {
            var circle = WesternAssets.CircleFill(); var ring = WesternAssets.CircleRing();

            RectTransform Rect(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 size, Vector2 pivot)
            {
                var g = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false);
                r.anchorMin = amin; r.anchorMax = amax; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; return r;
            }
            Image Img(RectTransform r, Sprite sp, Color c, bool raycast)
            {
                var im = r.gameObject.AddComponent<Image>(); im.sprite = sp; im.color = c; im.raycastTarget = raycast; im.preserveAspect = true; return im;
            }
            TMP_Text Label(string name, Transform parent, string text, float size, Vector2 anchor, Vector2 pos, Vector2 sz, TextAlignmentOptions al, Color c)
            {
                var r = Rect(name, parent, anchor, anchor, pos, sz, new Vector2(0.5f, 0.5f));
                var t = r.gameObject.AddComponent<TextMeshProUGUI>();
                t.font = font; t.text = text; t.fontSize = size; t.alignment = al; t.color = c; t.raycastTarget = false; t.enableWordWrapping = true; return t;
            }

            // touch areas (behind the buttons): left half = joystick, right half = look
            var joyArea = Rect("JoystickArea", canvas.transform, new Vector2(0, 0), new Vector2(0.5f, 0.85f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            joyArea.offsetMin = joyArea.offsetMax = Vector2.zero;
            Img(joyArea, null, new Color(1, 1, 1, 0.001f), true);
            var joyBase = Rect("JoystickBase", joyArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 300), new Vector2(0.5f, 0.5f));
            Img(joyBase, circle, new Color(0, 0, 0, 0.28f), false);
            var baseRing = Rect("Ring", joyBase, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f)); baseRing.offsetMin = baseRing.offsetMax = Vector2.zero;
            Img(baseRing, ring, new Color(1, 1, 1, 0.7f), false);
            var knob = Rect("Knob", joyBase, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120), new Vector2(0.5f, 0.5f));
            Img(knob, circle, new Color(1f, 0.9f, 0.7f, 0.85f), false);
            var cg = joyBase.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; cg.interactable = false;
            var joystick = joyArea.gameObject.AddComponent<VirtualJoystick>();
            WesternSceneBuilder.SetRef(joystick, "baseRing", joyBase); WesternSceneBuilder.SetRef(joystick, "knob", knob); WesternSceneBuilder.SetRef(joystick, "visual", cg);

            var lookRect = Rect("LookArea", canvas.transform, new Vector2(0.5f, 0), new Vector2(1, 0.85f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            lookRect.offsetMin = lookRect.offsetMax = Vector2.zero;
            Img(lookRect, null, new Color(1, 1, 1, 0.001f), true);
            var look = lookRect.gameObject.AddComponent<LookArea>();
            // crosshair: the bullet goes exactly here
            var ch = Rect("Crosshair", canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f), new Vector2(0.5f, 0.5f));
            var chi = ch.gameObject.AddComponent<Image>(); chi.sprite = WesternAssets.CircleRing(); chi.color = new Color(1f, 1f, 1f, 0.55f); chi.raycastTarget = false;
            var chd = Rect("Dot", ch, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5f, 5f), new Vector2(0.5f, 0.5f));
            var chdi = chd.gameObject.AddComponent<Image>(); chdi.sprite = WesternAssets.CircleFill(); chdi.color = new Color(1f, 0.95f, 0.8f, 0.9f); chdi.raycastTarget = false;
            var ticks = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                float ang = 45f + i * 90f; var tk = Rect("HitTick" + i, canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Quaternion.Euler(0, 0, ang) * new Vector2(22f, 0f), new Vector2(18f, 5f), new Vector2(0.5f, 0.5f));
                tk.localRotation = Quaternion.Euler(0f, 0f, ang); var ti = tk.gameObject.AddComponent<Image>(); ti.color = Color.white; ti.raycastTarget = false; tk.gameObject.SetActive(false); ticks[i] = tk;
            }
            var fb = ch.gameObject.AddComponent<CrosshairFeedback>(); WesternSceneBuilder.SetRef(fb, "ring", chi); WesternSceneBuilder.SetRef(fb, "dot", chdi);
            { var fso = new SerializedObject(fb); var arr = fso.FindProperty("ticks"); arr.arraySize = 4; for (int i = 0; i < 4; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = ticks[i]; fso.ApplyModifiedPropertiesWithoutUndo(); }
            var jg = Object.FindFirstObjectByType<JackGun>(); if (jg != null) WesternSceneBuilder.SetRef(jg, "crosshair", fb);

            WesternSceneBuilder.SetRef(controls, "joystick", joystick);
            WesternSceneBuilder.SetRef(controls, "lookArea", look);

            // buttons (right side, above the look area)
            void Button(string name, ExplorationButton.Kind kind, Vector2 pos, float size, Color fill, Color rimColor, Sprite icon, string caption)
            {
                var r = Rect(name, canvas.transform, new Vector2(1, 0), new Vector2(1, 0), pos, new Vector2(size, size), new Vector2(1, 0));
                var im = Img(r, circle, fill, true);
                var rr = Rect("Ring", r, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f)); rr.offsetMin = rr.offsetMax = Vector2.zero;
                Img(rr, ring, rimColor, false);
                var ic = Rect("Icon", r, new Vector2(0.2f, 0.27f), new Vector2(0.8f, 0.87f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f)); ic.offsetMin = ic.offsetMax = Vector2.zero;
                Img(ic, icon, Color.white, false);
                var t = Label("Caption", r, caption, 26, new Vector2(0.5f, 0.15f), Vector2.zero, new Vector2(size, 40), TextAlignmentOptions.Center, Color.white);
                t.fontStyle = FontStyles.Bold;
                var b = r.gameObject.AddComponent<ExplorationButton>();
                var so = new SerializedObject(b);
                so.FindProperty("kind").enumValueIndex = (int)kind;
                so.FindProperty("controls").objectReferenceValue = controls;
                so.FindProperty("tintTarget").objectReferenceValue = im;
                so.FindProperty("idleTint").colorValue = fill;                       // the button keeps its own colour when idle
                so.FindProperty("activeTint").colorValue = new Color(0.95f, 0.72f, 0.25f, 0.95f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Button("JumpButton", ExplorationButton.Kind.Jump, new Vector2(-90f, 70f), 230f, new Color(0.08f, 0.14f, 0.22f, 0.7f), new Color(0.6f, 0.85f, 1f, 1f), WesternAssets.JumpIcon(), "JUMP");
            Button("SprintButton", ExplorationButton.Kind.Sprint, new Vector2(-330f, 70f), 172f, new Color(0.22f, 0.14f, 0.04f, 0.7f), new Color(1f, 0.8f, 0.4f, 1f), WesternAssets.SprintIcon(), "SPRINT");
            Button("FireButton", ExplorationButton.Kind.Fire, new Vector2(-330f, 280f), 190f, new Color(0.28f, 0.05f, 0.05f, 0.7f), new Color(1f, 0.45f, 0.35f, 1f), WesternAssets.CrosshairIcon(), "FIRE");
            Button("AutoRunButton", ExplorationButton.Kind.AutoRun, new Vector2(-545f, 70f), 150f, new Color(0.10f, 0.18f, 0.08f, 0.7f), new Color(0.65f, 0.95f, 0.55f, 1f), WesternAssets.SprintIcon(), "AUTO RUN");
            Button("AimButton", ExplorationButton.Kind.Aim, new Vector2(-545f, 250f), 150f, new Color(0.20f, 0.08f, 0.16f, 0.7f), new Color(1f, 0.6f, 0.85f, 1f), WesternAssets.CrosshairIcon(), "AIM");
            Button("ReloadButton", ExplorationButton.Kind.Reload, new Vector2(-545f, 420f), 130f, new Color(0.16f, 0.14f, 0.06f, 0.7f), new Color(1f, 0.9f, 0.5f, 1f), WesternAssets.CrosshairIcon(), "RELOAD");
            var ammo = Label("AmmoLabel", canvas.transform, "6 / 6", 34, new Vector2(1, 0), new Vector2(-330f, 412f), new Vector2(260, 44), TextAlignmentOptions.Center, new Color(1f, 0.93f, 0.7f)); ammo.fontStyle = FontStyles.Bold;
            { var jg0 = Object.FindFirstObjectByType<JackGun>(); if (jg0 != null) { var holder = ammo.gameObject.AddComponent<AmmoLabelLink>(); WesternSceneBuilder.SetRef(holder, "gun", jg0); WesternSceneBuilder.SetRef(holder, "label", ammo); } }
            Button("ThrowButton", ExplorationButton.Kind.Throw, new Vector2(-95f, 520f), 130f, new Color(0.14f, 0.12f, 0.10f, 0.7f), new Color(0.85f, 0.8f, 0.7f, 1f), WesternAssets.JumpIcon(), "STONE");
            Button("DuckButton", ExplorationButton.Kind.Duck, new Vector2(-95f, 320f), 172f, new Color(0.05f, 0.12f, 0.2f, 0.65f), new Color(0.55f, 0.8f, 1f, 1f), WesternAssets.DuckIcon(), "DUCK");

            // header, controls hint, duel demo shortcut, credits
            var title = Label("Title", canvas.transform, "DUST CREEK", 54, new Vector2(0, 1), new Vector2(330, -70), new Vector2(480, 80), TextAlignmentOptions.MidlineLeft, new Color(1f, 0.92f, 0.75f)); title.fontStyle = FontStyles.Bold;
            Label("Hint", canvas.transform, "Left thumb: move   ·   Right thumb: look", 28, new Vector2(0, 1), new Vector2(420, -125), new Vector2(660, 44), TextAlignmentOptions.MidlineLeft, new Color(1f, 0.92f, 0.75f, 0.8f));
            var duel = Rect("DuelDemoButton", canvas.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-70, -40), new Vector2(300, 80), new Vector2(1, 1));
            Img(duel, WesternAssets.RoundedSprite(), new Color(0.25f, 0.17f, 0.08f, 0.85f), true).type = Image.Type.Sliced;
            duel.gameObject.AddComponent<Button>().targetGraphic = duel.GetComponent<Image>();
            duel.gameObject.AddComponent<SceneButton>();
            var dl = Label("Label", duel, "QUICK DRAW DEMO", 26, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 80), TextAlignmentOptions.Center, Color.white); dl.fontStyle = FontStyles.Bold;
            var perf = Label("PerfLabel", canvas.transform, "", 24, new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(520, 40), TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.75f));
            var probe = perf.gameObject.AddComponent<PerfProbe>(); WesternSceneBuilder.SetRef(probe, "label", perf);
            Label("Credits", canvas.transform,
                "Characters: MakeHuman / MPFB (CC0) · Animation: Mixamo (Adobe) · Props: Poly Haven (CC0) · House: Quaternius (CC0) · Revolver: see CREDITS",
                16, new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(1700, 36), TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.75f, 0.7f));
        }

        static void SetBuildScenes()
        {
            const string duel = "Assets/Scenes/DuelScene.unity";
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            if (System.IO.File.Exists(duel)) list.Add(new EditorBuildSettingsScene(duel, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
