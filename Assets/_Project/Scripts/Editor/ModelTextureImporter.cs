using UnityEditor;
using UnityEngine;

namespace Deadfall.EditorTools
{
    /// <summary>
    /// Import settings for textured models' maps in <c>Resources/Textures/Models</c> (see ModelLibrary "T_" materials):
    /// "*_normal" files import as normal maps, "*_albedo" files as sRGB colour with mipmaps. Saves setting them by hand
    /// for every generated model.
    /// </summary>
    public class ModelTextureImporter : AssetPostprocessor
    {
        private const string Folder = "/Resources/Textures/Models/";

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            importer.mipmapEnabled = true;
            importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, 2048);
            if (name.EndsWith("_normal"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
            }
        }
    }
}
