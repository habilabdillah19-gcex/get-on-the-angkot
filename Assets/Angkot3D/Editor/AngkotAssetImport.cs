using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Angkot3D.Editor
{
    /// <summary>Import settings for the game's models and textures. The node hierarchy must stay: doors, wheels and seats are found by name.</summary>
    sealed class AngkotAssetImport : AssetPostprocessor
    {
        const string Textures = "Assets/Angkot3D/Art/Textures/", Interface = "Assets/Angkot3D/Resources/Angkot3D/UI/";
        /// <summary>Seen from less than two metres through the windscreen.</summary>
        static readonly string[] Fine = { "Asphalt", "Pavers", "Decals" };

        /// <summary>Raise after a change here, so that every asset is imported again.</summary>
        public override uint GetVersion() { return 2; }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Angkot3D/Art/Models/", StringComparison.Ordinal)) return;
            var importer = (ModelImporter)assetImporter;
            importer.preserveHierarchy = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.importBlendShapes = true;
            importer.importBlendShapeNormals = ModelImporterNormals.Calculate;
            importer.animationType = ModelImporterAnimationType.None;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Low;
        }

        void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (assetPath.StartsWith(Interface, StringComparison.Ordinal))
            {
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (!assetPath.StartsWith(Textures, StringComparison.Ordinal)) return;
            string file = assetPath.Substring(Textures.Length);
            importer.maxTextureSize = file.StartsWith("Signs", StringComparison.Ordinal) ? 4096 : Fine.Any(n => file.StartsWith(n, StringComparison.Ordinal)) ? 2048 : 1024;
            importer.anisoLevel = 8;
            if (file.EndsWith("_N.jpg", StringComparison.Ordinal)) importer.textureType = TextureImporterType.NormalMap;
            else if (file.EndsWith("_M.png", StringComparison.Ordinal)) importer.sRGBTexture = false;
            else if (file == "Leaves.png")
            {
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = 0.45f;
            }
            else if (file == "Glow.png" || file == "Scratch.png")
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
            }
            else if (file.EndsWith("Reflection.hdr", StringComparison.Ordinal))
            {
                importer.textureShape = TextureImporterShape.TextureCube;
                importer.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
                importer.maxTextureSize = 256;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.cubemapConvolution = TextureImporterCubemapConvolution.Specular;
                importer.SetTextureSettings(settings);
            }
            else if (file.EndsWith(".hdr", StringComparison.Ordinal))
            {
                importer.maxTextureSize = 2048;
                importer.mipmapEnabled = false;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
            }
        }
    }
}
