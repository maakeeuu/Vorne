using System;
using UnityEditor;
using UnityEngine;

namespace Vorne.EditorTools
{
    // Game material inputs are metres, OpenGL tangent-space normals and linear ARM.
    public sealed class SurfaceImport:AssetPostprocessor
    {
        public override uint GetVersion()=>3;
        void OnPreprocessTexture()
        {
            if(!assetPath.StartsWith("Assets/Vorne/Art/",StringComparison.Ordinal))return;
            var t=(TextureImporter)assetImporter;
            if(assetPath.EndsWith(".hdr"))
            {
                t.textureShape=TextureImporterShape.TextureCube;
                t.generateCubemap=TextureImporterGenerateCubemap.Cylindrical;
                t.maxTextureSize=1024;
                t.sRGBTexture=false;
                t.mipmapEnabled=true;
                return;
            }
            if(!assetPath.Contains("/Surfaces/")&&!assetPath.Contains("/Botany/")&&!assetPath.Contains("/Masks/")&&!assetPath.Contains("/Coatings/"))return;
            bool plant=assetPath.Contains("/Botany/");
            bool normal=assetPath.Contains("_nor_gl_")||assetPath.EndsWith("_N.png");
            bool arm=assetPath.Contains("_arm_"), mask=assetPath.Contains("/Masks/")||assetPath.EndsWith("_M.png");
            t.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            t.sRGBTexture=!normal&&!arm&&!mask;
            t.mipmapEnabled=true;
            t.streamingMipmaps=false;
            t.maxTextureSize=2048;
            t.textureCompression=arm?TextureImporterCompression.Uncompressed:TextureImporterCompression.CompressedHQ;
            t.wrapMode=plant?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
            t.filterMode=FilterMode.Trilinear;t.anisoLevel=plant?4:8;
            t.alphaSource=mask||plant&&!normal?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;
            t.alphaIsTransparency=plant&&!normal;
            t.mipMapsPreserveCoverage=plant&&!normal;
            if(t.mipMapsPreserveCoverage)t.alphaTestReferenceValue=.42f;
            t.isReadable=arm;
        }
    }
}
