using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LastDraw.Editor
{
    /// <summary>Configures the imported Sheriff/Outlaw/Revolver/animation assets (Humanoid rigs, loops, textures).</summary>
    public static class CharacterImporter
    {
        public const string SheriffFbx = "Assets/Art/Characters/Sheriff/Sheriff.fbx";
        public const string OutlawFbx = "Assets/Art/Characters/Outlaw/Outlaw.fbx";
        public const string RevolverFbx = "Assets/Art/Weapons/Revolver/Revolver.fbx";
        public const string AnimationsFbx = "Assets/Art/Animations/Animations.fbx";
        public const string DeathFbx = "Assets/Art/Animations/Death.fbx";

        static readonly HashSet<string> LoopClips = new HashSet<string>
        {
            "Idle", "FaceOff", "DuelStance", "HandNearHolster", "Aim"
        };

        /// <summary>The MPFB-built cast (Tools/CharacterBuilder): real eyes and teeth, face blendshapes, cowboy outfit.</summary>
        static readonly string[] AllCast = { "Jack", "Outlaw", "Outlaw2", "Outlaw3", "Silas",
            // light crowd characters (about 11k triangles, 5-6 materials): townsfolk, then Kane's riders
            "Eli", "Martha", "Clara", "Amos", "Billy", "Hank", "Gus", "Bram", "Tobias", "Vance", "Rider1", "Rider2", "Rider3", "Rider4" };
        /// <summary>The cast members whose model is in the project.</summary>
        public static string[] Cast => System.Array.FindAll(AllCast, HasCast);
        public static bool HasCast(string name) => System.IO.File.Exists(CastFbx(name));
        public static string CastDir(string name) => "Assets/Art/Characters/Cast/" + name + "/";
        public static string CastFbx(string name) => CastDir(name) + name + ".fbx";

        /// <summary>Mixamo clips (Adobe, royalty-free): file under Assets/Art/Animations/Mixamo, clip name, looping.</summary>
        public const string MixamoDir = "Assets/Art/Animations/Mixamo/";
        public static readonly (string file, string clip, bool loop)[] Mixamo =
        {
            ("Idle", "M_Idle", true), ("Walking", "M_Walk", true), ("FastRun", "M_Run", true),
            ("WalkingBackwards", "M_WalkBack", true), ("LeftTurn", "M_TurnLeft", false), ("RightTurn", "M_TurnRight", false),
            ("FallingIdle", "M_Fall", true), ("CrouchingIdle", "M_CrouchIdle", true), ("CrouchedWalking", "M_CrouchWalk", true),
            ("PistolIdle", "M_Aim", true), ("Shooting", "M_Shoot", false), ("Dying", "M_Die", false),
            // imported for later use, not wired into a controller yet
            ("Reloading", "M_Reload", false), ("PistolWalk", "M_AimWalk", true), ("RunToStop", "M_RunStop", false),
            ("Jumping", "M_Jump", false), ("FallingToLanding", "M_Land", false), ("SittingIdle", "M_Sit", true),
        };
        public static AnimationClip MixamoClip(string clip)
        {
            foreach (var m in Mixamo)
                if (m.clip == clip)
                    foreach (var a in AssetDatabase.LoadAllAssetsAtPath(MixamoDir + m.file + ".fbx"))
                        if (a is AnimationClip c && c.name == clip) return c;
            return null;
        }

        [MenuItem("LastDraw/Configure Imported Assets")]
        public static void Run()
        {
            ConfigureTextures();
            ConfigureCharacter(SheriffFbx);
            ConfigureCharacter(OutlawFbx);
            foreach (var c in Cast) ConfigureCharacter(CastFbx(c), true);
            ConfigureProp(RevolverFbx);
            ConfigureHorse();
            var sheriffAvatar = LoadAvatar(SheriffFbx);
            ConfigureAnimations(AnimationsFbx, sheriffAvatar, false);
            ConfigureAnimations(DeathFbx, sheriffAvatar, true);
            foreach (var m in Mixamo) if (System.IO.File.Exists(MixamoDir + m.file + ".fbx")) ConfigureMixamo(MixamoDir + m.file + ".fbx", m.clip, m.loop);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var check = new List<string> { SheriffFbx, OutlawFbx, AnimationsFbx, DeathFbx };
            foreach (var c in Cast) check.Add(CastFbx(c));
            foreach (var path in check)
            {
                var avatar = LoadAvatar(path);
                Debug.Log("[LastDraw] Avatar " + path + " valid=" + (avatar != null && avatar.isValid) + " human=" + (avatar != null && avatar.isHuman));
            }
        }

        static Avatar LoadAvatar(string path)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is Avatar avatar) return avatar;
            return null;
        }

        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (imp == null) continue;
                bool normal = path.EndsWith("Revolver_Image_2.png") || path.EndsWith("Revolver_Image_5.png") || path.EndsWith("Revolver_Image_8.png");
                bool data = path.EndsWith("Revolver_Image_1.png") || path.EndsWith("Revolver_Image_4.png") || path.EndsWith("Revolver_Image_7.png");
                imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.alphaIsTransparency = path.EndsWith("_Brows.png") || path.EndsWith("_Lashes.png") || path.EndsWith("_Hair.png");
                imp.sRGBTexture = !(normal || data);
                imp.maxTextureSize = path.Contains("Weapons") ? 512 : 1024;
                imp.mipmapEnabled = true;
                imp.isReadable = false;
                imp.anisoLevel = 2;
                imp.textureCompression = TextureImporterCompression.Compressed;
                var android = imp.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = imp.maxTextureSize;
                android.format = normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);
                imp.SaveAndReimport();
            }
        }

        static void ConfigureCharacter(string path, bool face = false)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            imp.globalScale = 1f;
            imp.bakeAxisConversion = true;
            imp.importBlendShapes = face;
            if (face) imp.importBlendShapeNormals = ModelImporterNormals.None;
            imp.importCameras = false;
            imp.importLights = false;
            imp.isReadable = false;
            imp.meshCompression = face ? ModelImporterMeshCompression.Off : ModelImporterMeshCompression.Medium;
            imp.optimizeMeshPolygons = true;
            imp.optimizeMeshVertices = true;
            imp.weldVertices = true;
            imp.importNormals = ModelImporterNormals.Import;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.skinWeights = ModelImporterSkinWeights.Standard;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = false;
            imp.SaveAndReimport();
        }

        public const string HorseFbx = "Assets/Art/Animals/Horse/Horse.fbx";
        /// <summary>Quaternius horse (CC0): generic rig, every action a clip; the standing and moving ones loop.</summary>
        static void ConfigureHorse()
        {
            var imp = AssetImporter.GetAtPath(HorseFbx) as ModelImporter;
            if (imp == null) { Debug.LogWarning("[LastDraw] no horse model at " + HorseFbx); return; }
            imp.globalScale = 1f; imp.importBlendShapes = false; imp.importCameras = false; imp.importLights = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationType = ModelImporterAnimationType.Generic; imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true; imp.animationCompression = ModelImporterAnimationCompression.Optimal;
            imp.SaveAndReimport();
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                string n = c.name.Substring(c.name.LastIndexOf('|') + 1); int dot = n.IndexOf('.'); if (dot > 0) n = n.Substring(0, dot);   // "Walk.001"
                c.name = "H_" + n;
                bool loop = n == "Idle" || n == "Idle_2" || n == "Walk" || n == "Gallop" || n == "Eating" || n == "Idle_Headlow";
                c.loopTime = loop; c.loopPose = false;
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
            Debug.Log("[LastDraw] horse clips: " + string.Join(", ", System.Array.ConvertAll(clips, c => c.name)));
        }
        public static AnimationClip HorseClip(string name)
        {
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(HorseFbx)) if (a is AnimationClip c && c.name == name) return c;
            return null;
        }

        static void ConfigureProp(string path)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            imp.globalScale = 1f;
            imp.bakeAxisConversion = true;
            imp.importAnimation = false;
            imp.importBlendShapes = false;
            imp.isReadable = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationType = ModelImporterAnimationType.None;
            imp.SaveAndReimport();
        }

        /// <summary>One Mixamo FBX = one clip on its own skeleton. Height and facing are baked into the pose; the forward travel stays
        /// root motion, which the game does not apply (the CharacterController moves the body), so the clip plays in place.</summary>
        static void ConfigureMixamo(string path, string clipName, bool loop)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            imp.globalScale = 1f;
            imp.importBlendShapes = false; imp.importCameras = false; imp.importLights = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.animationCompression = ModelImporterAnimationCompression.Optimal;
            imp.resampleCurves = true;
            imp.SaveAndReimport();
            var src = imp.defaultClipAnimations;
            if (src.Length == 0) { Debug.LogError("[LastDraw] No clip in " + path); return; }
            var c = src[0];
            c.name = clipName; c.loopTime = loop; c.loopPose = loop;
            c.lockRootRotation = true; c.keepOriginalOrientation = true;
            c.rotationOffset = 180f;     // Mixamo faces +Z, the cast rig (like the duel clips) faces -Z and the model is turned round in the scene
            c.lockRootHeightY = true; c.keepOriginalPositionY = true;
            c.lockRootPositionXZ = false;
            imp.clipAnimations = new[] { c };
            imp.SaveAndReimport();
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
                if (a is AnimationClip clip && clip.name == clipName)
                    Debug.Log("[LastDraw] Mixamo " + clipName + " length=" + clip.length.ToString("F2") + " avgSpeed=" + clip.averageSpeed + " human=" + clip.isHumanMotion);
        }

        static void ConfigureAnimations(string path, Avatar source, bool isDeath)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            imp.globalScale = 1f;
            imp.bakeAxisConversion = true;
            imp.importBlendShapes = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.animationCompression = ModelImporterAnimationCompression.Optimal;
            imp.resampleCurves = true;
            imp.SaveAndReimport();

            var clips = imp.defaultClipAnimations;
            var list = new List<ModelImporterClipAnimation>();
            foreach (var clip in clips)
            {
                var c = clip;
                string n = c.name;
                if (n.Contains("|")) n = n.Substring(n.LastIndexOf('|') + 1);
                if (n.StartsWith("Armature|")) n = n.Substring(9);
                if (isDeath) n = "Death";
                c.name = n;
                string shortName = n.Contains("_") ? n.Substring(n.IndexOf('_') + 1) : n;
                c.loopTime = LoopClips.Contains(shortName);
                c.loopPose = c.loopTime;
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
                list.Add(c);
            }
            imp.clipAnimations = list.ToArray();
            imp.SaveAndReimport();
            var names = new List<string>();
            foreach (var c in imp.clipAnimations) names.Add(c.name);
            Debug.Log("[LastDraw] Clips in " + path + ": " + string.Join(", ", names));
        }
    }
}
