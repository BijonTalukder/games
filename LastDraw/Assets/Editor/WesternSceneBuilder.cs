using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace LastDraw.Editor
{
    /// <summary>
    /// Upgrades the greybox DuelScene: real Sheriff/Outlaw characters, revolvers, western town, lighting,
    /// camera director, VFX and HUD. The greybox builder runs first so every existing reference/validator rule stays intact.
    /// </summary>
    public static class WesternSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/DuelScene.unity";
        const string Art = "Assets/Art/";

        [MenuItem("LastDraw/Build Western Duel Scene")]
        public static void Build()
        {
            CharacterImporter.Run();
            DuelSceneBuilder.BuildScene();
            var scene = EditorSceneManager.OpenScene(ScenePath);

            var soft = WesternAssets.SoftCircle();
            var flash = WesternAssets.BuildMuzzleFlash(soft);
            var smoke = WesternAssets.BuildSmoke(soft);
            var body = WesternAssets.BuildImpact(soft, "BodyImpact", new Color(0.55f, 0.3f, 0.2f, 1f), new Color(0.5f, 0.07f, 0.05f, 1f), 10);
            var dirt = WesternAssets.BuildImpact(soft, "DirtImpact", new Color(0.78f, 0.6f, 0.4f, 1f), new Color(0.35f, 0.25f, 0.15f, 1f), 14);
            var bulletPrefab = WesternAssets.BuildBullet().GetComponent<Bullet>();
            var sheriffCtrl = WesternAssets.BuildController("Sheriff", "Assets/Art/Animations/Sheriff.controller");
            var outlawCtrl = WesternAssets.BuildController("Outlaw", "Assets/Art/Animations/Outlaw.controller");

            var gunMats = BuildGunMaterials();

            var player = GameObject.Find("Player");
            var enemy = GameObject.Find("Enemy");
            var jackMats = CastKit.Materials("Jack", "Jack", Color.white);
            var foeMats = CastKit.Materials("Outlaw", "Outlaw", Color.white);
            var pf = BuildFighter(player, CharacterImporter.CastFbx("Jack"), "Sheriff", sheriffCtrl, bulletPrefab, gunMats, false,
                r => r.sharedMaterials = jackMats, new Vector3(0f, 0f, -3.5f), 0f);
            var ef = BuildFighter(enemy, CharacterImporter.CastFbx("Outlaw"), "Outlaw", outlawCtrl, bulletPrefab, gunMats, true,
                r => r.sharedMaterials = foeMats, new Vector3(0f, 0f, 3.5f), 180f);

            var manager = Object.FindFirstObjectByType<DuelManager>();
            SetRef(manager, "playerFighter", pf);
            SetRef(manager, "enemyFighter", ef);
            SetFloat(manager, "playerAccuracy", 0.8f);
            SetFloat(manager, "enemyAccuracy", 0.55f);
            SetFloat(manager, "damagePerHit", 100f);
            SetFloat(manager, "resultDelay", 3.4f);
            SetFloat(manager, "prepareDuration", 3.5f);
            SetBool(manager, "cinematicIntro", true);
            SetBool(manager, "showCountdownNumbers", true);
            var cdSo = new SerializedObject(manager); cdSo.FindProperty("countdownDelayRange").vector2Value = new Vector2(3f, 3f); cdSo.ApplyModifiedPropertiesWithoutUndo();
            var enemyAiComp = enemy.GetComponent<EnemyAI>();
            var eso = new SerializedObject(enemyAiComp);
            eso.FindProperty("reactionTimeRange").vector2Value = new Vector2(1.0f, 1.6f);   // phone-friendly: time to pick an aim zone and tap
            eso.ApplyModifiedPropertiesWithoutUndo();
            var pso = new SerializedObject(player.GetComponent<PlayerController>());
            pso.FindProperty("tapAnywhere").boolValue = false;
            pso.ApplyModifiedPropertiesWithoutUndo();

            var vfxGo = new GameObject("DuelVfx");
            var vfx = vfxGo.AddComponent<DuelVfx>();
            SetRef(vfx, "muzzleFlashPrefab", flash); SetRef(vfx, "gunSmokePrefab", smoke);
            SetRef(vfx, "bodyImpactPrefab", body); SetRef(vfx, "dirtImpactPrefab", dirt);

            Environment.Build();
            SetupCameraAndLook(manager, pf, ef);
            SetupHud(manager, pf, ef);
            {
                var hookUi = Object.FindFirstObjectByType<DuelUI>();
                var hookFont = ((TMP_Text)new SerializedObject(hookUi).FindProperty("titleLabel").objectReferenceValue).font;
                var hook = new GameObject("MissionHook").AddComponent<DuelMissionHook>();
                hook.Setup(manager, WesternAssets.RoundedSprite(), hookFont);
            }
            TuneUrp();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            PrefabUtility.SaveAsPrefabAsset(player, "Assets/Prefabs/Player.prefab");
            PrefabUtility.SaveAsPrefabAsset(enemy, "Assets/Prefabs/Enemy.prefab");
            AssetDatabase.SaveAssets();
            Debug.Log("[LastDraw] Western duel scene built: " + ScenePath);
        }

        public static Material[] BuildGunMaterials()
        {
            string d = Art + "Weapons/Revolver/Textures/Revolver_Image_";
            // slot order of the FBX: Set2, Set1, Set3 (see build_revolver.py)
            return new[]
            {
                WesternAssets.Lit("Revolver_Set2", d + "3.png", d + "5.png", Color.white, 0.5f, 0.75f),
                WesternAssets.Lit("Revolver_Set1", d + "0.png", d + "2.png", Color.white, 0.5f, 0.75f),
                WesternAssets.Lit("Revolver_Set3", d + "6.png", d + "8.png", Color.white, 0.35f, 0.4f)
            };
        }

        // ------------------------------------------------------------------ fighters
        static Gunfighter BuildFighter(GameObject root, string fbx, string display, AnimatorController ctrl, Bullet bullet, Material[] gunMats,
                                       bool dual, System.Action<Renderer> assignMats, Vector3 pos, float yaw)
        {
            foreach (var c in root.GetComponents<Component>().ToArray())
                if (c is MeshFilter || c is MeshRenderer || c is Collider) Object.DestroyImmediate(c);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            root.transform.localScale = Vector3.one;

            var pivot = new GameObject("FxPivot"); pivot.transform.SetParent(root.transform, false);
            SetRef(root.GetComponent<MonoBehaviour>(), "visual", pivot.transform);

            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            model.name = display + "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // the rigged FBX faces -Z; duelists face +Z
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                assignMats(r);
                r.updateWhenOffscreen = false;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var fighter = root.AddComponent<Gunfighter>();
            SetString(fighter, "displayName", display);
            SetRef(fighter, "animator", anim);
            SetRef(fighter, "bulletPrefab", bullet);

            // sample poses so the gun sockets line up with the animated hands
            var hands = new List<(HumanBodyBones hand, HumanBodyBones mid, float side)> { (HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, 1f) };
            if (dual) hands.Add((HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, -1f));

            var slots = new List<(Transform gun, Transform hand, Transform holster, Transform muzzle)>();
            Pose(anim, "Aim");
            var handSocks = new List<Transform>();
            foreach (var h in hands)
            {
                var hb = anim.GetBoneTransform(h.hand); var mb = anim.GetBoneTransform(h.mid);
                var sock = new GameObject("HandSocket_" + (h.side > 0 ? "R" : "L")).transform;
                sock.SetParent(hb, false);
                sock.position = (hb.position + mb.position) * 0.5f;
                sock.rotation = root.transform.rotation;
                handSocks.Add(sock);
            }
            Pose(anim, "Stance");
            var pelvis = anim.GetBoneTransform(HumanBodyBones.Hips);
            var holsters = new List<Transform>();
            foreach (var h in hands)
            {
                var hs = new GameObject("HolsterSocket_" + (h.side > 0 ? "R" : "L")).transform;
                hs.SetParent(pelvis, false);
                hs.position = new Vector3(pelvis.position.x, pelvis.position.y - 0.06f, pelvis.position.z) + root.transform.right * (0.2f * h.side) + root.transform.forward * 0.03f;
                hs.rotation = Quaternion.LookRotation(Vector3.down, -root.transform.forward);
                holsters.Add(hs);
            }
            Pose(anim, "FaceOff");

            var gunPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Weapons/Revolver/Revolver.fbx");
            var slotProp = new SerializedObject(fighter).FindProperty("revolvers");
            var so = new SerializedObject(fighter);
            slotProp = so.FindProperty("revolvers");
            slotProp.arraySize = hands.Count;
            for (int i = 0; i < hands.Count; i++)
            {
                var gun = new GameObject("Revolver_" + (i == 0 ? "R" : "L")).transform;
                gun.SetParent(root.transform, false);
                var gm = (GameObject)PrefabUtility.InstantiatePrefab(gunPrefab);
                gm.transform.SetParent(gun, false);
                gm.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * gm.transform.localRotation; // barrel +Z, grip at the pivot
                foreach (var r in gm.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterials = gunMats;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                var muzzle = gm.GetComponentsInChildren<Transform>().First(t => t.name == "Muzzle");
                var mz = new GameObject("MuzzlePoint").transform;
                mz.SetParent(gun, false);
                mz.position = muzzle.position;
                mz.rotation = gun.rotation;
                gun.SetParent(holsters[i], false);
                gun.localPosition = Vector3.zero; gun.localRotation = Quaternion.identity;
                var e = slotProp.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("gun").objectReferenceValue = gun;
                e.FindPropertyRelative("holsterSocket").objectReferenceValue = holsters[i];
                e.FindPropertyRelative("handSocket").objectReferenceValue = handSocks[i];
                e.FindPropertyRelative("muzzle").objectReferenceValue = mz;
            }
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            var headPt = new GameObject("HeadPoint").transform; headPt.SetParent(head, false); headPt.position = head.position + Vector3.up * 0.1f;
            var chestBone = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
            var chestPt = new GameObject("ChestPoint").transform; chestPt.SetParent(chestBone, false);
            // the aim point is the sternum (between the chest bone and the neck), not the bone joint, which sits near the belly on some rigs
            var neckBone = anim.GetBoneTransform(HumanBodyBones.Neck) ?? head;
            chestPt.position = Vector3.Lerp(chestBone.position, neckBone.position, 0.5f);
            so.FindProperty("headPoint").objectReferenceValue = headPt;
            so.FindProperty("chestPoint").objectReferenceValue = chestPt;
            so.ApplyModifiedPropertiesWithoutUndo();

            AddHurtbox(anim, HumanBodyBones.Head, 0.13f, 1f, fighter, Vector3.up * 0.08f);
            AddHurtbox(anim, HumanBodyBones.Chest, 0.21f, 1f, fighter, Vector3.zero);
            if (anim.GetBoneTransform(HumanBodyBones.UpperChest) != null) AddHurtbox(anim, HumanBodyBones.UpperChest, 0.2f, 1f, fighter, chestPt.position - chestBone.position);
            AddHurtbox(anim, HumanBodyBones.Spine, 0.2f, 1f, fighter, Vector3.zero);
            AddHurtbox(anim, HumanBodyBones.Hips, 0.2f, 1f, fighter, Vector3.zero);
            AddHurtbox(anim, HumanBodyBones.RightUpperLeg, 0.12f, 1f, fighter, Vector3.zero);
            AddHurtbox(anim, HumanBodyBones.LeftUpperLeg, 0.12f, 1f, fighter, Vector3.zero);
            AddHurtbox(anim, HumanBodyBones.RightLowerLeg, 0.13f, 1f, fighter, Vector3.zero);
            AddHurtbox(anim, HumanBodyBones.LeftLowerLeg, 0.13f, 1f, fighter, Vector3.zero);
            Debug.Log("[LastDraw] " + display + " built; chestPt=" + chestPt.position + " head=" + headPt.position + " handSock=" + handSocks[0].position);
            return fighter;
        }

        static void Pose(Animator anim, string state)
        {
            anim.Rebind();
            anim.Play(state, 0, 0.6f);
            anim.Update(0f);
            anim.Update(0.01f);
        }

        static void AddHurtbox(Animator anim, HumanBodyBones bone, float radius, float mult, Gunfighter owner, Vector3 offset)
        {
            var t = anim.GetBoneTransform(bone);
            if (t == null) { Debug.LogWarning("[LastDraw] missing bone " + bone); return; }
            var go = new GameObject("Hurtbox_" + bone);
            go.transform.SetParent(t, false);
            go.transform.position = t.position + offset;
            var col = go.AddComponent<SphereCollider>();
            col.radius = radius; col.isTrigger = true;
            var hb = go.AddComponent<Hurtbox>();
            SetRef(hb, "owner", owner);
            SetFloat(hb, "damageMultiplier", mult);
        }

        // ------------------------------------------------------------------ camera, light, volume
        static void SetupCameraAndLook(DuelManager manager, Gunfighter pf, Gunfighter ef)
        {
            var camGo = GameObject.Find("Main Camera");
            var cam = camGo.GetComponent<Camera>();
            cam.farClipPlane = 250f;
            var data = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;

            var shaker = camGo.AddComponent<CameraShaker>();
            var center = new GameObject("ArenaCenter").transform;
            center.position = Vector3.zero;
            var dir = camGo.AddComponent<DuelCinematics>();
            SetRef(dir, "cam", cam); SetRef(dir, "manager", manager); SetRef(dir, "shaker", shaker);
            SetRef(dir, "audioManager", Object.FindFirstObjectByType<AudioManager>()); SetRef(dir, "arenaCenter", center);

            var sun = RenderSettings.sun != null ? RenderSettings.sun : Object.FindFirstObjectByType<Light>();
            WesternLook.ApplyLighting(sun);

            WesternAssets.EnsureFolder("Assets/Settings");
            string path = "Assets/Settings/DuelPostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Gaussian); dof.gaussianStart.Override(9f); dof.gaussianEnd.Override(40f); dof.gaussianMaxRadius.Override(1.2f);
            WesternLook.AddGrade(profile);
            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("PostFX Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile; vol.priority = 10;
        }

        // ------------------------------------------------------------------ HUD
        static void SetupHud(DuelManager manager, Gunfighter pf, Gunfighter ef)
        {
            var ui = Object.FindFirstObjectByType<DuelUI>();
            var canvas = ui.GetComponentInParent<Canvas>() ?? ui.GetComponent<Canvas>();
            var font = ((TMP_Text)new SerializedObject(ui).FindProperty("titleLabel").objectReferenceValue).font;

            RectTransform Box(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 size, Color c)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
                rt.anchorMin = amin; rt.anchorMax = amax; rt.pivot = new Vector2(amin.x == 1 ? 1 : 0, 1); rt.anchoredPosition = pos; rt.sizeDelta = size;
                go.GetComponent<Image>().color = c;
                return rt;
            }
            TMP_Text Label(string name, Transform parent, string text, float size, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 sz, TextAlignmentOptions al, Color c)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
                var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
                rt.anchorMin = amin; rt.anchorMax = amax; rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = sz;
                var t = go.GetComponent<TextMeshProUGUI>();
                t.font = font; t.text = text; t.fontSize = size; t.alignment = al; t.color = c; t.raycastTarget = false; t.enableWordWrapping = true;
                return t;
            }

            var hud = new GameObject("HealthHud", typeof(RectTransform)).GetComponent<RectTransform>();
            hud.SetParent(canvas.transform, false);
            hud.anchorMin = Vector2.zero; hud.anchorMax = Vector2.one; hud.offsetMin = hud.offsetMax = Vector2.zero;
            hud.SetAsFirstSibling();
            var h = hud.gameObject.AddComponent<HealthHud>();

            Image Bar(string name, bool left, Color col)
            {
                Vector2 a = left ? new Vector2(0, 1) : new Vector2(1, 1);
                var bg = Box(name + "Bg", hud, a, a, new Vector2(left ? 60 : -60, -120), new Vector2(520, 28), new Color(0, 0, 0, 0.55f));
                var fillRt = Box(name + "Fill", bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, col);
                fillRt.pivot = new Vector2(left ? 0 : 1, 0.5f); fillRt.offsetMin = new Vector2(3, 3); fillRt.offsetMax = new Vector2(-3, -3);
                var img = fillRt.GetComponent<Image>();
                img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal; img.fillOrigin = left ? 0 : 1; img.fillAmount = 1f;
                var white = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                img.sprite = white; img.type = Image.Type.Filled;
                return img;
            }
            var pFill = Bar("PlayerHealth", true, new Color(0.35f, 0.75f, 0.4f));
            var eFill = Bar("EnemyHealth", false, new Color(0.85f, 0.3f, 0.2f));
            Label("PlayerName", hud, "SHERIFF", 30, new Vector2(0, 1), new Vector2(0, 1), new Vector2(190, -90), new Vector2(300, 40), TextAlignmentOptions.MidlineLeft, new Color(1f, 0.92f, 0.75f));
            Label("EnemyName", hud, "OUTLAW", 30, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-190, -90), new Vector2(300, 40), TextAlignmentOptions.MidlineRight, new Color(1f, 0.92f, 0.75f));
            SetRef(h, "player", pf); SetRef(h, "enemy", ef); SetRef(h, "playerFill", pFill); SetRef(h, "enemyFill", eFill);

            // Game-style circular buttons: aim selector (left) and a big SHOOT button (right), like mobile action games.
            var fillSprite = WesternAssets.CircleFill(); var ringSprite = WesternAssets.CircleRing();
            var shootRt = (RectTransform)FindDeep(ui.transform, "ShootButton");
            var bar = shootRt.parent;
            Image Child(string name, Transform parent, Sprite sp, Color c, Vector2 amin, Vector2 amax)
            {
                var g = new GameObject(name, typeof(RectTransform), typeof(Image));
                var r = (RectTransform)g.transform; r.SetParent(parent, false);
                r.anchorMin = amin; r.anchorMax = amax; r.offsetMin = r.offsetMax = Vector2.zero;
                var im = g.GetComponent<Image>(); im.sprite = sp; im.color = c; im.raycastTarget = false; im.preserveAspect = true;
                return im;
            }
            void Circle(RectTransform rt, Vector2 anchor, Vector2 pos, float size, Color fill, Color ring, Sprite icon, float iconFrac, string caption, float capSize)
            {
                for (int i = rt.childCount - 1; i >= 0; i--) Object.DestroyImmediate(rt.GetChild(i).gameObject);
                rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(size, size);
                var im = rt.GetComponent<Image>(); im.sprite = fillSprite; im.type = Image.Type.Simple; im.color = fill; im.preserveAspect = true;
                var sh = rt.GetComponent<Shadow>(); if (sh != null) Object.DestroyImmediate(sh);
                var btn = rt.GetComponent<Button>(); var cols = btn.colors; cols.highlightedColor = new Color(1.1f, 1.1f, 1.1f); cols.pressedColor = new Color(0.7f, 0.7f, 0.7f); btn.colors = cols;
                Child("Ring", rt, ringSprite, ring, Vector2.zero, Vector2.one);
                if (icon != null)
                {
                    float m = (1f - iconFrac) * 0.5f;
                    float yOff = string.IsNullOrEmpty(caption) ? 0f : 0.07f;
                    Child("Icon", rt, icon, Color.white, new Vector2(m, m + yOff), new Vector2(1f - m, 1f - m + yOff));
                }
                if (!string.IsNullOrEmpty(caption))
                {
                    var t = Label("Caption", rt, caption, capSize, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, capSize * 0.9f), new Vector2(0, capSize * 1.4f), TextAlignmentOptions.Center, Color.white);
                    t.fontStyle = FontStyles.Bold;
                }
            }
            Circle(shootRt, new Vector2(1f, 0f), new Vector2(-70f, 50f), 250f, new Color(0.45f, 0.06f, 0.04f, 0.8f), new Color(1f, 0.55f, 0.4f, 1f), WesternAssets.CrosshairIcon(), 0.6f, null, 0);
            var shootLabel = shootRt.Find("Label"); if (shootLabel != null) shootLabel.gameObject.SetActive(false);

            var aimButtons = new Button[3];
            string[] aimNames = { "HEAD", "BODY", "LEGS" };
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Aim" + aimNames[i], typeof(RectTransform), typeof(Image), typeof(Button));
                var rt = (RectTransform)go.transform; rt.SetParent(bar, false);
                go.GetComponent<Button>().targetGraphic = go.GetComponent<Image>();
                Circle(rt, new Vector2(0f, 0f), new Vector2(60f + i * 190f, 60f), 172f, new Color(0f, 0f, 0f, 0.5f), new Color(1f, 1f, 1f, 0.85f), WesternAssets.AimIcon(i), 0.62f, aimNames[i], 26f);
                aimButtons[i] = go.GetComponent<Button>();
            }
            var duckGo = new GameObject("DuckButton", typeof(RectTransform), typeof(Image), typeof(Button));
            var duckRt = (RectTransform)duckGo.transform; duckRt.SetParent(bar, false);
            duckGo.GetComponent<Button>().targetGraphic = duckGo.GetComponent<Image>();
            Circle(duckRt, new Vector2(1f, 0f), new Vector2(-360f, 60f), 172f, new Color(0.05f, 0.12f, 0.2f, 0.65f), new Color(0.55f, 0.8f, 1f, 1f), WesternAssets.DuckIcon(), 0.55f, "DUCK", 26f);
            var duckSo = new SerializedObject(ui); duckSo.FindProperty("duckButton").objectReferenceValue = duckGo.GetComponent<Button>(); duckSo.ApplyModifiedPropertiesWithoutUndo();
            duckGo.SetActive(false);
            var markerGo = new GameObject("AimMarker", typeof(RectTransform), typeof(Image));
            var markerRt = (RectTransform)markerGo.transform; markerRt.SetParent(ui.transform, false);
            markerRt.anchorMin = markerRt.anchorMax = Vector2.zero; markerRt.pivot = new Vector2(0.5f, 0.5f); markerRt.sizeDelta = new Vector2(120f, 120f);
            var markerImg = markerGo.GetComponent<Image>(); markerImg.sprite = WesternAssets.CrosshairIcon(); markerImg.color = new Color(1f, 0.25f, 0.18f, 0.95f); markerImg.raycastTarget = false;
            markerGo.transform.SetAsFirstSibling();
            var markerSo = new SerializedObject(ui); markerSo.FindProperty("aimMarker").objectReferenceValue = markerRt; markerSo.ApplyModifiedPropertiesWithoutUndo();
            markerGo.SetActive(false);
            var camGo = new GameObject("CamButton", typeof(RectTransform), typeof(Image), typeof(Button));
            var camRt = (RectTransform)camGo.transform; camRt.SetParent(bar, false);
            camGo.GetComponent<Button>().targetGraphic = camGo.GetComponent<Image>();
            Circle(camRt, new Vector2(1f, 0f), new Vector2(-95f, 320f), 140f, new Color(0f, 0f, 0f, 0.5f), new Color(1f, 1f, 1f, 0.85f), WesternAssets.CameraIcon(), 0.5f, "AUTO", 22f);
            var camSo = new SerializedObject(ui); camSo.FindProperty("camButton").objectReferenceValue = camGo.GetComponent<Button>(); camSo.ApplyModifiedPropertiesWithoutUndo();
            camGo.SetActive(false);
            var restartRt = (RectTransform)FindDeep(ui.transform, "RestartButton");
            Circle(restartRt, new Vector2(1f, 0f), new Vector2(-70f, 50f), 210f, new Color(0.25f, 0.17f, 0.08f, 0.85f), new Color(1f, 0.85f, 0.5f, 1f), null, 0f, null, 0);
            var restartLabel = restartRt.GetComponentInChildren<TMP_Text>(true);
            if (restartLabel == null) restartLabel = Label("Label", restartRt, "RESTART", 36, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Color.white);
            restartLabel.text = "RESTART"; restartLabel.fontSize = 36; restartLabel.alignment = TextAlignmentOptions.Center;
            var barImg = bar.GetComponent<Image>(); if (barImg != null) barImg.color = new Color(0f, 0f, 0f, 0f);

            var uiSo = new SerializedObject(ui);
            var arr = uiSo.FindProperty("aimButtons"); arr.arraySize = 3;
            for (int i = 0; i < 3; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = aimButtons[i];
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            var rounded = WesternAssets.RoundedSprite();
            foreach (var bg in hud.GetComponentsInChildren<Image>(true))
                if (bg.name.EndsWith("Bg")) { bg.sprite = rounded; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 5f; }

            var feedback = Label("FeedbackLabel", canvas.transform, "", 72, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(1200, 120), TextAlignmentOptions.Center, Color.white);
            feedback.fontStyle = FontStyles.Bold;
            SetRef(ui, "feedbackLabel", feedback);

            // way back to the exploration scene (bottom centre, away from the aim / shoot thumbs)
            var exploreGo = new GameObject("ExploreButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(SceneButton));
            var exploreRt = (RectTransform)exploreGo.transform; exploreRt.SetParent(canvas.transform, false);
            exploreRt.anchorMin = exploreRt.anchorMax = new Vector2(0.5f, 0f); exploreRt.pivot = new Vector2(0.5f, 0f);
            exploreRt.anchoredPosition = new Vector2(0f, 90f); exploreRt.sizeDelta = new Vector2(320f, 76f);
            var exploreImg = exploreGo.GetComponent<Image>(); exploreImg.sprite = WesternAssets.RoundedSprite(); exploreImg.type = Image.Type.Sliced; exploreImg.pixelsPerUnitMultiplier = 5f;
            exploreImg.color = new Color(0.25f, 0.17f, 0.08f, 0.8f);
            exploreGo.GetComponent<Button>().targetGraphic = exploreImg;
            var exploreSo = new SerializedObject(exploreGo.GetComponent<SceneButton>()); exploreSo.FindProperty("sceneName").stringValue = "ExplorationScene"; exploreSo.ApplyModifiedPropertiesWithoutUndo();
            var exploreLabel = Label("Label", exploreRt, "BACK TO TOWN", 28, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, Color.white);
            exploreLabel.fontStyle = FontStyles.Bold;

            Label("Credits", canvas.transform,
                "Characters: MakeHuman / MPFB base and assets (CC0), outfits made for this game · Colt Navy by Steven Jurriaans, CC BY 4.0 (decimated, re-oriented) · Animation base: Quaternius UAL2 (CC0) · Poly Haven (CC0)",
                16, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 16), new Vector2(-40, 36), TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.75f, 0.7f));
        }

        static Transform FindDeep(Transform t, string name)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
            return null;
        }

        // ------------------------------------------------------------------ URP
        static void TuneUrp()
        {
            foreach (var p in new[] { "Assets/Settings/Mobile_RPAsset.asset", "Assets/Settings/PC_RPAsset.asset" })
            {
                var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(p);
                if (a == null) continue;
                a.shadowDistance = 28f;
                a.shadowCascadeCount = 2;
                EditorUtility.SetDirty(a);
            }
        }

        // ------------------------------------------------------------------ helpers
        public static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target); var p = so.FindProperty(field);
            if (p == null) { Debug.LogError("[LastDraw] missing field " + field + " on " + target.name); return; }
            p.objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo();
        }
        public static void SetFloat(Object target, string field, float v)
        {
            var so = new SerializedObject(target); var p = so.FindProperty(field);
            if (p == null) { Debug.LogError("[LastDraw] missing field " + field); return; }
            p.floatValue = v; so.ApplyModifiedPropertiesWithoutUndo();
        }
        public static void SetBool(Object target, string field, bool v)
        {
            var so = new SerializedObject(target); var p = so.FindProperty(field);
            if (p == null) { Debug.LogError("[LastDraw] missing field " + field); return; }
            p.boolValue = v; so.ApplyModifiedPropertiesWithoutUndo();
        }
        public static void SetString(Object target, string field, string v)
        {
            var so = new SerializedObject(target); var p = so.FindProperty(field);
            if (p != null) { p.stringValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
    }
}
