using UnityEditor;

namespace Tinboots.Editor
{
    /// <summary>
    /// Imports interface art as plain textures: no mipmaps, no resizing to powers of two, no
    /// compression artefacts. The 2D template would otherwise import it as sprites.
    /// </summary>
    public sealed class UiTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Tinboots/UI/Art/"))
                return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;
        }
    }
}
