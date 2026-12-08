using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace LastDraw.Editor
{
    public static class DuelSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/DuelScene.unity";
        private const string MaterialsFolder = "Assets/Materials";
        private const string PrefabsFolder = "Assets/Prefabs";
        private const string AudioFolder = "Assets/Audio";
        private const string SettingsFolder = "Assets/Settings";
        private const string ScenesFolder = "Assets/Scenes";

        [MenuItem("LastDraw/Build Greybox Duel Scene")]
        public static void BuildScene()
        {
            EnsureFolders();
            EnsureTmpResources();
            ConfigurePlayerSettings();
            AssetDatabase.Refresh();

            TMP_FontAsset font = FindDefaultFont();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureEnvironment();
            CreateGround();
            var player = CreateCharacter("Player", new Vector3(0f, 1f, -4f), new Color(0.2f, 0.34f, 0.55f), true);
            var enemy = CreateCharacter("Enemy", new Vector3(0f, 1f, 4f), new Color(0.58f, 0.16f, 0.11f), false);
            CreateCamera();
            var sun = CreateSun();
            var manager = CreateSystems(player, enemy, font, out var canvas);
            CreateEventSystem();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            CreatePrefabs(player, enemy);
            AddSceneToBuildSettings();

            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(canvas);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[LastDraw] Greybox DuelScene created at " + ScenePath);
        }

        private static void EnsureFolders()
        {
            CreateFolderIfMissing("Assets", "Scenes");
            CreateFolderIfMissing("Assets", "Scripts");
            CreateFolderIfMissing("Assets", "Materials");
            CreateFolderIfMissing("Assets", "Prefabs");
            CreateFolderIfMissing("Assets", "Audio");
            CreateFolderIfMissing("Assets", "Settings");
        }

        private static void CreateFolderIfMissing(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static void EnsureTmpResources()
        {
            const string settingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(settingsPath) != null) return;

            foreach (var package in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
            {
                if (package.name != "com.unity.ugui" && package.name != "com.unity.textmeshpro") continue;

                string packagePath = Path.Combine(package.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
                if (!File.Exists(packagePath)) continue;

                AssetDatabase.ImportPackage(packagePath, false);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                return;
            }
        }

        private static TMP_FontAsset FindDefaultFont()
        {
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (settings != null && TMP_Settings.defaultFontAsset != null)
            {
                return TMP_Settings.defaultFontAsset;
            }

            string[] guids = AssetDatabase.FindAssets("LiberationSans SDF t:TMP_FontAsset");
            foreach (string guid in guids)
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (font != null) return font;
            }

            return CreateFallbackFont();
        }

        private static TMP_FontAsset CreateFallbackFont()
        {
            const string fontPath = "Assets/Settings/LastDraw Default SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath);
            if (existing != null) return existing;

            Font source = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (source == null) source = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (source == null)
            {
                Debug.LogError("[LastDraw] No built-in font available for TextMeshPro fallback.");
                return null;
            }

            var fontAsset = TMP_FontAsset.CreateFontAsset(source);
            fontAsset.name = "LastDraw Default SDF";
            AssetDatabase.CreateAsset(fontAsset, fontPath);

            if (fontAsset.material != null)
            {
                fontAsset.material.name = "LastDraw Default SDF Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            if (fontAsset.atlasTextures != null)
            {
                foreach (var texture in fontAsset.atlasTextures)
                {
                    if (texture == null) continue;
                    texture.name = "LastDraw Default SDF Atlas";
                    AssetDatabase.AddObjectToAsset(texture, fontAsset);
                }
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "Last Draw Studio";
            PlayerSettings.productName = "Last Draw";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.lastdraw.prototype");
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.forceSDCardPermission = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

            var projectSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (projectSettings.Length > 0)
            {
                var serialized = new SerializedObject(projectSettings[0]);
                var inputHandler = serialized.FindProperty("activeInputHandler");
                if (inputHandler != null && inputHandler.intValue != 2)
                {
                    inputHandler.intValue = 2;
                    serialized.ApplyModifiedProperties();
                }
            }

            AssetDatabase.SaveAssets();
        }

        private static void ConfigureEnvironment()
        {
            var skyMaterial = CreateSkyboxMaterial();
            RenderSettings.skybox = skyMaterial;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.35f, 0.26f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.22f, 0.16f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.08f, 0.06f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.68f, 0.44f, 0.29f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.006f;
        }

        private static Material CreateSkyboxMaterial()
        {
            string path = MaterialsFolder + "/SunsetSky.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Skybox/Procedural");
            var material = new Material(shader) { name = "SunsetSky" };
            material.SetColor("_SkyTint", new Color(0.74f, 0.43f, 0.27f));
            material.SetColor("_GroundColor", new Color(0.22f, 0.15f, 0.1f));
            material.SetFloat("_Exposure", 1.15f);
            material.SetFloat("_AtmosphereThickness", 1.1f);
            material.SetFloat("_SunSize", 0.06f);
            material.SetFloat("_SunSizeConvergence", 5f);
            material.SetFloat("_SunDisk", 2f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void CreateGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(4f, 1f, 4f);
            ground.isStatic = true;

            var renderer = ground.GetComponent<Renderer>();
            renderer.sharedMaterial = CreateLitMaterial("Ground_Sand", new Color(0.56f, 0.38f, 0.22f), 0.12f);
        }

        private static GameObject CreateCharacter(string name, Vector3 position, Color color, bool isPlayer)
        {
            var character = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            character.name = name;
            character.transform.position = position;
            character.transform.localScale = new Vector3(1.05f, 1.05f, 1.05f);
            character.GetComponent<Renderer>().sharedMaterial = CreateLitMaterial(name + "_Material", color, 0.2f);

            Vector3 lookTarget = isPlayer ? new Vector3(0f, 1f, 4f) : new Vector3(0f, 1f, -4f);
            character.transform.LookAt(lookTarget, Vector3.up);

            if (isPlayer)
            {
                var controller = character.AddComponent<PlayerController>();
                SetPrivateReference(controller, "visual", character.transform);
            }
            else
            {
                var ai = character.AddComponent<EnemyAI>();
                SetPrivateReference(ai, "visual", character.transform);
            }

            return character;
        }

        private static Material CreateLitMaterial(string name, Color color, float smoothness)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void CreateCamera()
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";

            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 46f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 150f;
            camera.clearFlags = CameraClearFlags.Skybox;

            cameraObject.AddComponent<AudioListener>();
            cameraObject.transform.position = new Vector3(2.4f, 2.9f, -9.5f);
            cameraObject.transform.LookAt(new Vector3(0f, 1.4f, 0f));
        }

        private static Light CreateSun()
        {
            var sunObject = new GameObject("Sunset Directional Light");
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.63f, 0.4f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sunObject.transform.rotation = Quaternion.Euler(28f, 150f, 0f);
            RenderSettings.sun = sun;
            return sun;
        }

        private static DuelManager CreateSystems(GameObject player, GameObject enemy, TMP_FontAsset font, out Canvas canvas)
        {
            var managerObject = new GameObject("DuelManager");
            var audio = managerObject.AddComponent<AudioManager>();
            var audioSource = managerObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            SetPrivateReference(audio, "source", audioSource);

            var manager = managerObject.AddComponent<DuelManager>();
            SetPrivateReference(manager, "player", player.GetComponent<PlayerController>());
            SetPrivateReference(manager, "enemy", enemy.GetComponent<EnemyAI>());
            SetPrivateReference(manager, "audioManager", audio);

            var playerController = player.GetComponent<PlayerController>();
            var enemyAi = enemy.GetComponent<EnemyAI>();
            SetPrivateReference(playerController, "duelManager", manager);
            SetPrivateReference(enemyAi, "duelManager", manager);

            canvas = CreateCanvas(font, out var ui);
            SetPrivateReference(manager, "ui", ui);

            return manager;
        }

        private static Canvas CreateCanvas(TMP_FontAsset font, out DuelUI ui)
        {
            var canvasObject = new GameObject("DuelUI");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObject.AddComponent<GraphicRaycaster>();

            var topBar = CreatePanel(canvasObject.transform, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -190f), new Color(0.03f, 0.02f, 0.02f, 0.45f));
            var bottomBar = CreatePanel(canvasObject.transform, "BottomBar", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 220f), new Color(0.03f, 0.02f, 0.02f, 0.45f));

            var title = CreateText(topBar, "Title", "A STRANGER ARRIVES", 58f, FontStyles.Bold,
                new Color(1f, 0.94f, 0.82f), new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(1400f, 90f), font);

            var status = CreateText(topBar, "Status", "A stranger waits at high noon.", 30f, FontStyles.Normal,
                new Color(0.95f, 0.8f, 0.6f), new Vector2(0.5f, 1f), new Vector2(0f, -148f), new Vector2(1200f, 50f), font);

            var countdown = CreateText(canvasObject.transform, "Countdown", string.Empty, 52f, FontStyles.Normal,
                new Color(1f, 0.9f, 0.75f), new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(1400f, 120f), font);

            var draw = CreateText(canvasObject.transform, "DrawIndicator", "DRAW!", 180f, FontStyles.Bold,
                new Color(0.95f, 0.2f, 0.12f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1600f, 260f), font);
            draw.gameObject.SetActive(false);

            var result = CreateText(canvasObject.transform, "Result", string.Empty, 96f, FontStyles.Bold,
                Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1500f, 280f), font);
            result.gameObject.SetActive(false);

            var shoot = CreateButton(bottomBar, "ShootButton", "SHOOT", new Vector2(0.5f, 0f), new Vector2(0f, 45f),
                new Vector2(520f, 130f), new Color(0.58f, 0.13f, 0.08f, 0.96f), 52f, font);

            var restart = CreateButton(bottomBar, "RestartButton", "RESTART", new Vector2(1f, 0f), new Vector2(-60f, 45f),
                new Vector2(360f, 110f), new Color(0.38f, 0.27f, 0.16f, 0.96f), 40f, font);
            var restartRect = restart.GetComponent<RectTransform>();
            restartRect.pivot = new Vector2(1f, 0f);
            restartRect.anchoredPosition = new Vector2(-60f, 45f);
            restart.gameObject.SetActive(false);

            ui = canvasObject.AddComponent<DuelUI>();
            SetPrivateReference(ui, "titleLabel", title);
            SetPrivateReference(ui, "statusLabel", status);
            SetPrivateReference(ui, "countdownLabel", countdown);
            SetPrivateReference(ui, "drawLabel", draw);
            SetPrivateReference(ui, "resultLabel", result);
            SetPrivateReference(ui, "shootButton", shoot);
            SetPrivateReference(ui, "restartButton", restart);

            return canvas;
        }

        private static RectTransform CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 sizeDelta, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, anchorMin.y);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = sizeDelta;

            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static TMP_Text CreateText(Transform parent, string name, string text, float fontSize, FontStyles style,
            Color color, Vector2 anchor, Vector2 anchoredPosition, Vector2 size, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            var label = go.GetComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.raycastTarget = false;
            if (font != null) label.font = font;

            return label;
        }

        private static Button CreateButton(Transform parent, string name, string labelText, Vector2 anchor,
            Vector2 anchoredPosition, Vector2 size, Color color, float fontSize, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            var image = go.GetComponent<Image>();
            image.color = color;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            button.colors = colors;

            var label = CreateText(go.transform, "Label", labelText, fontSize, FontStyles.Bold, Color.white,
                new Vector2(0.5f, 0.5f), Vector2.zero, size, font);
            var labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.anchoredPosition = Vector2.zero;
            labelRect.sizeDelta = Vector2.zero;

            return button;
        }

        private static void CreateEventSystem()
        {
            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();
        }

        private static void CreatePrefabs(GameObject player, GameObject enemy)
        {
            PrefabUtility.SaveAsPrefabAsset(player, PrefabsFolder + "/Player.prefab");
            PrefabUtility.SaveAsPrefabAsset(enemy, PrefabsFolder + "/Enemy.prefab");
        }

        private static void AddSceneToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes;
            foreach (var scene in scenes)
            {
                if (scene.path == ScenePath) return;
            }

            var updated = new EditorBuildSettingsScene[scenes.Length + 1];
            updated[0] = new EditorBuildSettingsScene(ScenePath, true);
            for (int i = 0; i < scenes.Length; i++) updated[i + 1] = scenes[i];
            EditorBuildSettings.scenes = updated;
        }

        private static void SetPrivateReference(Object target, string fieldName, Object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogError("[LastDraw] Missing serialized field '" + fieldName + "' on " + target.name);
                return;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
