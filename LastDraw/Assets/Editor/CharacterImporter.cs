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

        [MenuItem("LastDraw/Configure Imported Assets")]
        public static void Run()
        {
            ConfigureTextures();
            ConfigureCharacter(SheriffFbx);
            ConfigureCharacter(OutlawFbx);
            ConfigureProp(RevolverFbx);
            var sheriffAvatar = LoadAvatar(SheriffFbx);
            ConfigureAnimations(AnimationsFbx, sheriffAvatar, false);
            ConfigureAnimations(DeathFbx, sheriffAvatar, true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            foreach (var path in new[] { SheriffFbx, OutlawFbx, AnimationsFbx, DeathFbx })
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

        static void ConfigureCharacter(string path)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            imp.globalScale = 1f;
            imp.bakeAxisConversion = true;
            imp.importBlendShapes = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Medium;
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
