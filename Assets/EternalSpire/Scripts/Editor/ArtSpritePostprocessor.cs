using UnityEditor;

namespace EternalSpire.Editor
{
    /// <summary>Imports every texture under Assets/EternalSpire/Art/ as a single, mip-less Sprite.</summary>
    public sealed class ArtSpritePostprocessor : AssetPostprocessor
    {
        public const string ArtRoot = "Assets/EternalSpire/Art/";

        public static bool IsArtPath(string path) =>
            path != null && path.StartsWith(ArtRoot) && (path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)
                                 || path.EndsWith(".jpg", System.StringComparison.OrdinalIgnoreCase)
                                 || path.EndsWith(".jpeg", System.StringComparison.OrdinalIgnoreCase));

        /// <summary>Applies the sprite settings; returns true when anything changed.</summary>
        public static bool Configure(TextureImporter importer)
        {
            bool changed = importer.textureType != TextureImporterType.Sprite
                           || importer.spriteImportMode != SpriteImportMode.Single
                           || importer.mipmapEnabled
                           || !importer.alphaIsTransparency;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            return changed;
        }

        private void OnPreprocessTexture()
        {
            if (IsArtPath(assetPath))
                Configure((TextureImporter)assetImporter);
        }
    }
}
