using UnityEditor;
using UnityEngine;

namespace Anathema.EditorTools
{
    // Import settings for the painted icons rendered by Tools/IconRender (Assets/Resources/AbilityIcons and SiegeItems):
    // uncompressed so the dark gradients don't band, with mipmaps so they stay smooth drawn smaller than 256px.
    public class AbilityIconImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("/Resources/AbilityIcons/") && !path.Contains("/Resources/SiegeItems/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
        }
    }
}
