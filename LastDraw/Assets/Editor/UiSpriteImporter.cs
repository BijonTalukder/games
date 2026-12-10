using UnityEditor;

namespace LastDraw.Editor
{
    /// <summary>Forces every generated UI icon to import as an uncompressed alpha Sprite, whatever the first-import defaults were.</summary>
    public class UiSpriteImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/UI/")) return;
            var imp = (TextureImporter)assetImporter;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.filterMode = UnityEngine.FilterMode.Bilinear;
        }
    }
}
