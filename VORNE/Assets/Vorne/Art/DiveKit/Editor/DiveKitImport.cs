using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Vorne.EditorTools.Diving
{
    // Do not touch the Coast palette, other art assets or any project-wide import defaults.
    internal sealed class DiveKitImport : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] oldPaths)
        {
            // Optional when absent. Never load the kit on unrelated imports or in an import worker.
            if (AssetDatabase.IsAssetImportWorkerProcess() || !Directory.Exists(DiveKit.Root)) return;
            foreach (var paths in new[] {imported, deleted, moved, oldPaths})
            {
                if (!Array.Exists(paths, p => p.StartsWith(DiveKit.Root, StringComparison.Ordinal))) continue;
                DiveKit.CheckAssets();
                return;
            }
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(DiveKit.Root + "DIVE_", StringComparison.Ordinal)) return;
            var model = (ModelImporter)assetImporter;
            model.globalScale = 1;
            model.useFileScale = true;
            model.bakeAxisConversion = false;
            model.preserveHierarchy = true;
            model.importAnimation = false;
            model.animationType = ModelImporterAnimationType.None;
            model.importBlendShapes = false;
            model.importCameras = false;
            model.importLights = false;
            model.importVisibility = false;
            model.addCollider = false;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.importNormals = ModelImporterNormals.Import;
            model.importTangents = ModelImporterTangents.CalculateMikk;
            model.meshCompression = ModelImporterMeshCompression.Off;
            model.generateSecondaryUV = false;
            model.weldVertices = true;
            model.isReadable = false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(DiveKit.Root, StringComparison.Ordinal)) return;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            bool icon = name.StartsWith("ICN_", StringComparison.Ordinal);
            bool mask = name == "Dive_Mask", normal = name == "Dive_Normal";
            if (!icon && !mask && !normal && name != "Dive_Base") return;
            var texture = (TextureImporter)assetImporter;
            texture.textureType = icon ? TextureImporterType.Sprite :
                normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = !mask && !normal;
            texture.alphaSource = mask || icon ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            texture.alphaIsTransparency = icon;
            texture.isReadable = false;
            texture.convertToNormalmap = false;
            texture.flipGreenChannel = false;
            texture.mipmapEnabled = true;
            texture.streamingMipmaps = false;
            texture.mipMapsPreserveCoverage = false;
            texture.maxTextureSize = icon ? 512 : 2048;
            texture.anisoLevel = icon ? 1 : 8;
            texture.filterMode = FilterMode.Trilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.textureCompression = TextureImporterCompression.CompressedHQ;
            if (icon)
            {
                texture.spriteImportMode = SpriteImportMode.Single;
                var settings = new TextureImporterSettings();
                texture.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                texture.SetTextureSettings(settings);
            }
            var format = texture.GetPlatformTextureSettings("Standalone");
            format.name = "Standalone";
            format.overridden = true;
            format.maxTextureSize = texture.maxTextureSize;
            format.format = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7;
            format.compressionQuality = 85;
            texture.SetPlatformTextureSettings(format);
        }
    }
}
