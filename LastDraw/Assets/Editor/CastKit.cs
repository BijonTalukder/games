using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastDraw.Editor
{
    /// <summary>Instantiates one of the MPFB-built cast models and gives every submesh its material (skin, eyes, hair, suit, props...).</summary>
    public static class CastKit
    {
        [System.Serializable] class Manifest { public string[] materials; public string[] alpha; }

        /// <summary>Materials for a cast member, in submesh order. <paramref name="variant"/> lets two NPCs share a model with their own skin tint.</summary>
        public static Material[] Materials(string cast, string variant, Color skinTint)
        {
            string dir = CharacterImporter.CastDir(cast);
            var man = JsonUtility.FromJson<Manifest>(File.ReadAllText(dir + cast + ".json"));
            var mats = new Material[man.materials.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                string slot = man.materials[i]; bool skin = slot == "Skin"; bool alpha = System.Array.IndexOf(man.alpha, slot) >= 0;
                float smooth = slot == "Eyes" ? 0.75f : slot == "Teeth" || slot == "Tongue" ? 0.45f : skin ? 0.28f : slot == "Props" || slot == "Boots" ? 0.22f : 0.08f;
                var m = WesternAssets.Lit("Cast_" + (skin ? variant : cast) + "_" + slot, dir + "Textures/" + cast + "_" + slot + ".png", null, skin ? skinTint : Color.white, smooth, 0f);
                if (alpha)
                {
                    m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", slot == "Hair" ? 0.35f : 0.25f); m.EnableKeyword("_ALPHATEST_ON");
                    m.SetFloat("_Cull", 0f); m.renderQueue = (int)RenderQueue.AlphaTest; m.SetOverrideTag("RenderType", "TransparentCutout");
                }
                else if (slot == "Props") m.SetFloat("_Cull", 0f);     // hat brim, bandana and star are single sheets
                EditorUtility.SetDirty(m);
                mats[i] = m;
            }
            return mats;
        }

        public static GameObject Spawn(string cast, string variant, Color skinTint, Transform parent, string name, bool shadows = true)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharacterImporter.CastFbx(cast)));
            model.name = name; model.transform.SetParent(parent, false);
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // the rigged FBX faces -Z
            var mats = Materials(cast, variant, skinTint);
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.sharedMaterials = mats; r.updateWhenOffscreen = false;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return model;
        }
    }
}
