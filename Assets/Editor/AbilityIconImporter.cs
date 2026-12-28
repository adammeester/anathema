using UnityEditor;
using UnityEngine;

namespace Anathema.EditorTools
{
    // Import settings for the painted icons rendered by Tools/IconRender (Assets/Resources/AbilityIcons and SiegeItems):
    // uncompressed so the dark gradients don't band, with mipmaps so they stay smooth drawn smaller than 256px. The menus' art
    // (Resources/Menu) is treated the same, except that what is cut in nine there is drawn at its own size: a mipmap would only
    // blur it.
    public class AbilityIconImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            bool menu = path.Contains("/Resources/Menu/");
            if (!menu && !path.Contains("/Resources/AbilityIcons/") && !path.Contains("/Resources/SiegeItems/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            string file = System.IO.Path.GetFileName(path);
            importer.mipmapEnabled = !menu || file.StartsWith("logo") || file.StartsWith("word_") || file.StartsWith("mode_") || file.StartsWith("rule");
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = importer.mipmapEnabled ? FilterMode.Trilinear : FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
        }
    }
}
