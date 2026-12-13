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

        /// <summary>Invisible walls keep the first map small: the player cannot wander into the desert.</summary>
        static void Boundaries()
        {
            var root = new GameObject("Boundaries").transform;
            void Wall(string n, Vector3 pos, Vector3 size)
            {
                var g = new GameObject(n); g.transform.SetParent(root, false); g.transform.position = pos;
                g.AddComponent<BoxCollider>().size = size; g.isStatic = true;
            }
            Wall("North", new Vector3(0, 3, 33), new Vector3(60, 8, 1));
            Wall("South", new Vector3(0, 3, -33), new Vector3(60, 8, 1));
            Wall("West", new Vector3(-26, 3, 0), new Vector3(1, 8, 70));
            Wall("East", new Vector3(26, 3, 0), new Vector3(1, 8, 70));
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
            WesternSceneBuilder.SetRef(mover, "controls", controls);
            var loco = root.AddComponent<ProceduralLocomotion>();
            WesternSceneBuilder.SetRef(loco, "animator", anim);
            WesternSceneBuilder.SetRef(loco, "mover", mover);
            var clips = root.AddComponent<LocomotionAnimator>();
            WesternSceneBuilder.SetRef(clips, "animator", anim); WesternSceneBuilder.SetFloat(clips, "runClipSpeed", RunClipSpeed);
            WesternSceneBuilder.SetRef(loco, "clips", clips); WesternSceneBuilder.SetBool(loco, "clipDriven", true);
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
            return npc;
        }

        static void BuildMission(Canvas canvas, GameObject jack, TMP_FontAsset font)
        {
            var ctrl = BuildNpcController();
            var a = BuildNpc("Outlaw_Saloon", "Outlaw", true, new Vector3(9f, 0f, 4f), -100f, ctrl, "Outlaw", new Color(1f, 0.97f, 0.94f), 1.02f);
            var b = BuildNpc("Outlaw_Well", "Outlaw", true, new Vector3(-7f, 0f, 10f), 80f, ctrl, "Outlaw2", new Color(1f, 0.95f, 0.9f), 0.97f);
            var c = BuildNpc("Outlaw_Stable", "Outlaw", true, new Vector3(8f, 0f, -12f), -80f, ctrl, "Outlaw3", Color.white, 1.05f);
            var silas = BuildNpc("Silas", "Silas Reed", false, new Vector3(1f, 0f, 16f), 180f, ctrl, "Silas", new Color(0.97f, 0.96f, 0.98f), 1.08f);   // taller, grey, all in black
            silas.gameObject.SetActive(false);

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

            var map = new GameObject("MissionMap").AddComponent<MissionMap>();
            map.Setup(WesternAssets.RoundedSprite(), WesternAssets.CircleFill(), jack.transform, Environment.HouseCollider, silas, new[] { a, b, c });

            BuildInterior(out var interiorSpawn, out var interactables);
            var dirGo = new GameObject("MissionDirector"); var dir = dirGo.AddComponent<MissionDirector>();
            WesternSceneBuilder.SetRef(dir, "player", jack.transform);
            WesternSceneBuilder.SetRef(dir, "hud", hud);
            WesternSceneBuilder.SetRef(dir, "houseCollider", Environment.HouseCollider);
            WesternSceneBuilder.SetRef(dir, "silas", silas);
            var so = new SerializedObject(dir); var arr = so.FindProperty("outlaws"); arr.arraySize = 3;
            arr.GetArrayElementAtIndex(0).objectReferenceValue = a; arr.GetArrayElementAtIndex(1).objectReferenceValue = b; arr.GetArrayElementAtIndex(2).objectReferenceValue = c;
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
            var wood = M("Floor", new Color(0.46f, 0.32f, 0.2f)); var wall = M("Wall", new Color(0.36f, 0.3f, 0.26f));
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
            var lamp = lampGo.GetComponent<Light>(); lamp.type = LightType.Point; lamp.range = 9f; lamp.intensity = 2.2f; lamp.color = new Color(1f, 0.82f, 0.55f); lamp.shadows = LightShadows.None;

            var sp = new GameObject("InteriorSpawn").transform; sp.SetParent(root, false); sp.localPosition = new Vector3(0f, 0.02f, -2.1f);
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
            };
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
            ctrl.AddLayer(new AnimatorControllerLayer { name = "UpperBody", stateMachine = upper, avatarMask = mask, defaultWeight = 0f, blendingMode = AnimatorLayerBlendingMode.Override });
        }

        static Camera BuildCamera(Transform jack, ExplorationControls controls)
        {
            var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var cam = go.GetComponent<Camera>(); cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 250f;
            cam.clearFlags = CameraClearFlags.Skybox;
            var data = go.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.None;
            var tp = go.AddComponent<ThirdPersonCamera>();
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
                "Sheriff model: \"Cowboy – western 01\" by ALTEREGO, CC BY 4.0 (decimated, rigged, recoloured) · Animation base: Quaternius UAL2 (CC0) · Poly Haven (CC0)",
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
