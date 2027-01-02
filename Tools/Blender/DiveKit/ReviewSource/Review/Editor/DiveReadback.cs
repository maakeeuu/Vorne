#if !UNITY_SERVER
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Vorne.EditorTools.Diving
{
    // Review only. The player's copies keep Read/Write disabled.
    public static class DiveReadback
    {
        public static void Measure()
        {
            string folder = Environment.GetEnvironmentVariable("VORNE_DIVE_REPORTS");
            if (!Application.isBatchMode || string.IsNullOrEmpty(folder) || !Directory.Exists(folder) ||
                !SystemInfo.supportsAsyncGPUReadback || SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
                throw new BuildFailedException("Use Review.ps1 -SurfacesOnly on Windows with Direct3D 11");
            DiveKit.Verify();
            var surfaces = new List<string> { "surface,mip,roughness_p05,roughness_median,roughness_p95,srgb_r,srgb_g,srgb_b,metallic_mean,exposed_texels,exposed_below_180" };
            var icons = new List<string> { "icon,mip,width,overlap_iou_50,coverage_delta_pp,edge_alpha_max" };
            for (int mip = 0; mip < 4; ++mip)
            {
                var rgb = Decode("Dive_Base", mip);
                var mask = Decode("Dive_Mask", mip);
                CheckTrims(rgb, mask, mip, surfaces);
            }
            foreach (string key in new[] { "ICN_Mask", "ICN_Fins", "ICN_Tank", "ICN_Lamp" })
                CheckIcon(folder, key, icons);
            File.WriteAllLines(Path.Combine(folder, "Surfaces.csv"), surfaces);
            File.WriteAllLines(Path.Combine(folder, "Icons.csv"), icons);
            Debug.Log($"A01-D READBACK {surfaces.Count - 1} trims, {icons.Count - 1} sprite mips, {SystemInfo.graphicsDeviceType}");
        }

        // Direct readback of compressed textures is unsupported. Copy one BC level as-is,
        // then sample it 1:1 into a matching sRGB or linear render target.
        static Color32[] Decode(string name, int mip)
        {
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(DiveKit.Root + name + ".png");
            bool srgb = name != "Dive_Mask";
            var format = srgb ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm;
            if (!map || map.isReadable || map.format != TextureFormat.BC7 || map.activeMipmapLimit != 0 ||
                GraphicsFormatUtility.IsSRGBFormat(map.graphicsFormat) != srgb || mip >= map.mipmapCount)
                throw new BuildFailedException("Expected full-resolution BC7 for " + name);
            int size = map.width >> mip;
            var saved = RenderTexture.active;
            bool gamma = GL.sRGBWrite;
            Texture2D copy = null;
            RenderTexture target = null;
            try
            {
                copy = new Texture2D(size, size, map.format, false, !srgb) { filterMode = FilterMode.Point };
                target = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32,
                    srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
                if (copy.graphicsFormat != map.graphicsFormat || target.sRGB != srgb)
                    throw new BuildFailedException("Unexpected colour space for " + name);
                Graphics.CopyTexture(map, 0, mip, copy, 0, 0);
                GL.sRGBWrite = target.sRGB;
                Graphics.Blit(copy, target);
                var job = AsyncGPUReadback.Request(target, 0, format);
                job.WaitForCompletion();
                if (job.hasError || !job.done || job.GetData<Color32>().Length != size * size)
                    throw new BuildFailedException("Cannot read " + name + " mip " + mip);
                return job.GetData<Color32>().ToArray();
            }
            finally
            {
                GL.sRGBWrite = gamma;
                RenderTexture.active = saved;
                if (target) RenderTexture.ReleaseTemporary(target);
                if (copy) UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        // Independent expected A01-D.2 trim layout in 128 px cells, origin at bottom left.
        static void CheckTrims(Color32[] rgb, Color32[] packed, int mip, List<string> rows)
        {
            void Sample(string name, int u, int v, int width = 4, int height = 4)
            {
                int cell = 128 >> mip;
                int padding = (Math.Min(width, height) == 2 ? 8 : 12);
                int pad = (padding + (1 << mip) - 1) >> mip;
                int n = 0, exposed = 0, dark = 0;
                long r = 0, g = 0, b = 0, metal = 0;
                var bins = new int[256];
                for (int y = v * cell + pad; y < (v + height) * cell - pad; ++y)
                for (int x = u * cell + pad; x < (u + width) * cell - pad; ++x)
                {
                    int i = y * (2048 >> mip) + x;
                    r += rgb[i].r;
                    g += rgb[i].g;
                    b += rgb[i].b;
                    metal += packed[i].r;
                    // Ignore mixed pixels at the oxide boundary when measuring F0.
                    if (packed[i].r >= 230)
                    {
                        exposed++;
                        if (Math.Max(rgb[i].r, Math.Max(rgb[i].g, rgb[i].b)) < 180) dark++;
                    }
                    bins[255 - packed[i].a]++;
                    n++;
                }
                double Quantile(int percent)
                {
                    int cumulative = 0;
                    for (int i = 0; i < bins.Length; ++i)
                    {
                        cumulative += bins[i];
                        if (cumulative * 100 >= percent * n) return i / 255.0;
                    }
                    throw new BuildFailedException("Empty trim " + name);
                }
                double p05 = Quantile(5), median = Quantile(50), p95 = Quantile(95), m = metal / (255.0 * n);
                rows.Add(FormattableString.Invariant(
                    $"{name},{mip},{p05:F5},{median:F5},{p95:F5},{(double)r/n:F2},{(double)g/n:F2},{(double)b/n:F2},{m:F5},{exposed},{dark}"));
                // Coarser mips intentionally mix chips with the surrounding paint.
                bool alloy = name == "tank" || name == "gunmetal" || name == "steel" ||
                    name == "brass" || name == "silver";
                if (mip == 0 && alloy && (exposed == 0 || dark * 20 > exposed))
                    throw new BuildFailedException($"Check exposed metal on {name} ({dark}/{exposed} too dark)");
                bool rubber = name == "rubber" || name == "bladeL" || name == "bladeR";
                bool lens = name == "lensL" || name == "lensR";
                bool polymer = rubber || lens || name == "aged" || name == "graphite" ||
                    name == "webbing" || name == "oxide" || name == "olive";
                // Limit the spread of channel means, leaving local rust and bare metal intact.
                double spread = (Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b))) / (double)n;
                if ((polymer && spread > 90) || (name == "aged" && (r <= b || (double)r / n > 215)))
                    throw new BuildFailedException($"Unexpected colour on {name} mip {mip}");
                if ((rubber && median < .74) || (lens && (median > .23 || p95 - p05 < .12)) ||
                    (polymer && m > .005) || (name == "tank" && (m < .003 || m > .10)))
                    throw new BuildFailedException($"Unexpected finish on {name} mip {mip}");
            }
            Sample("tank", 0, 0, 8, 8);
            Sample("rubber", 8, 0);
            Sample("graphite", 12, 0);
            Sample("webbing", 8, 4);
            Sample("aged", 12, 4);
            Sample("bladeR", 0, 8, 3, 8);
            Sample("bladeL", 3, 8, 3, 8);
            Sample("olive", 6, 8, 3, 4);
            Sample("oxide", 9, 8, 3, 4);
            Sample("gunmetal", 12, 8);
            Sample("lensL", 6, 12, 3, 4);
            Sample("lensR", 9, 12, 3, 4);
            Sample("steel", 12, 12, 2, 2);
            Sample("brass", 14, 12, 2, 2);
            Sample("dial", 12, 14, 2, 2);
            Sample("silver", 14, 14, 2, 2);
            if (mip == 0) CheckBladeWear(rgb, packed);
        }

        // Test the two visible faces after BC7 import. A copied or mirrored trim
        // can pass mean colour and roughness tests even when all scratches repeat.
        static void CheckBladeWear(Color32[] rgb, Color32[] packed)
        {
            const int size = 2048, width = 384, inset = 12;
            for (int flip = 0; flip < 2; ++flip)
            {
                long colour = 0, gloss = 0;
                int count = 0;
                for (int y = 1024 + 1024 / 3; y < size - inset; ++y)
                for (int x = inset; x < width - inset; ++x)
                {
                    int i = y * size + x;
                    int j = y * size + width + (flip == 0 ? x : width - 1 - x);
                    colour += Math.Abs(rgb[i].g - rgb[j].g);
                    gloss += Math.Abs(packed[i].a - packed[j].a);
                    count++;
                }
                if (Math.Min(colour, gloss) < 3L * count)
                    throw new BuildFailedException("Copied or mirrored fin wear after BC7 import");
            }
        }

        static void CheckIcon(string folder, string name, List<string> rows)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Color32[] original;
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(DiveKit.Root + name + ".png")) ||
                    source.width != 512 || source.height != 512)
                    throw new BuildFailedException("Missing 512 px icon " + name);
                original = source.GetPixels32();
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }

            for (int mip = 0; mip <= 5; ++mip)
            {
                var pixels = Decode(name, mip);
                int stride = 1 << mip, size = 512 >> mip;
                int union = 0, intersection = 0, edge = 0;
                long delta = 0;
                for (int y = 0; y < size; ++y)
                for (int x = 0; x < size; ++x)
                {
                    int sum = 0;
                    for (int j = 0; j < stride; ++j)
                    for (int i = 0; i < stride; ++i)
                        sum += original[(y * stride + j) * 512 + x * stride + i].a;
                    int alpha = pixels[y * size + x].a;
                    bool reference = sum * 2 > 255 * stride * stride;
                    bool visible = alpha >= 128;
                    if (reference || visible) union++;
                    if (reference && visible) intersection++;
                    if (x == 0 || y == 0 || x == size - 1 || y == size - 1) edge = Math.Max(edge, alpha);
                    delta += alpha * stride * stride - sum;
                }
                double overlap = union == 0 ? 0 : (double)intersection / union;
                double change = delta * 100.0 / (255 * 512 * 512);
                rows.Add(FormattableString.Invariant($"{name},{mip},{size},{overlap:F5},{change:F5},{edge}"));
                if (size >= 32 && (overlap < .96 || Math.Abs(change) > .5 || edge >= 128))
                    throw new BuildFailedException("Inspect sprite silhouette " + name + " at " + size + " px");
                var png = ImageConversion.EncodeArrayToPNG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)size, (uint)size, 0);
                File.WriteAllBytes(Path.Combine(folder, name + "_" + size + ".png"), png);
            }
        }
    }
}
#endif
