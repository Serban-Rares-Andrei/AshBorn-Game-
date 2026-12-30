using System.IO;
using UnityEditor;
using UnityEngine;

namespace SoloLeveling.Editor
{
    /// <summary>
    /// Generates persistent, seamless 512x512 procedural PNG textures (Albedo, NormalMap, Mask/Roughness)
    /// for the MountainRockURP shader:
    ///   1. Cracked Granite (Zone 2) & Storm Basalt (Zone 1) with horizontal/diagonal geological strata
    ///   2. Cold Moss & Scree Gravel for mountain bases and shelves
    ///   3. Packed Alpine Snow with subtle crystalline sparkle
    /// </summary>
    public static class MountainTextureGenerator
    {
        public const string TexFolder = "Assets/SoloLeveling/Textures/Mountains";

        public struct MountainTextureSet
        {
            public Texture2D rockAlbedo;
            public Texture2D rockNormal;
            public Texture2D rockMask;
        }

        public struct AllMountainTextures
        {
            public MountainTextureSet granite;
            public MountainTextureSet stormBasalt;
            public MountainTextureSet coldMossGravel;
            public MountainTextureSet alpineSnow;
        }

        public static AllMountainTextures EnsureAllMountainTextures()
        {
            Directory.CreateDirectory(TexFolder);
            var res = new AllMountainTextures();

            // 1. Cracked Cold Alpine Granite (Zone 2 & Vista cliffs)
            res.granite = BuildRockSet(
                prefix: "MountainGranite",
                size: 512,
                seedOffset: 13.7f,
                deepCrevice: new Color(0.24f, 0.28f, 0.34f, 1f),
                midStone: new Color(0.45f, 0.50f, 0.57f, 1f),
                lightLedge: new Color(0.64f, 0.69f, 0.75f, 1f),
                mineralVein: new Color(0.74f, 0.81f, 0.88f, 1f),
                normalStrength: 3.4f);

            // 2. Dark Cracked Storm Basalt (Zone 1 Storm Hills)
            res.stormBasalt = BuildRockSet(
                prefix: "MountainStormBasalt",
                size: 512,
                seedOffset: 47.2f,
                deepCrevice: new Color(0.19f, 0.21f, 0.26f, 1f),
                midStone: new Color(0.35f, 0.38f, 0.45f, 1f),
                lightLedge: new Color(0.50f, 0.54f, 0.61f, 1f),
                mineralVein: new Color(0.56f, 0.63f, 0.72f, 1f),
                normalStrength: 3.6f);

            // 3. Cold Moss & Scree Gravel (Mountain bases & damp ledges)
            res.coldMossGravel = BuildMossGravelSet(size: 512);

            // 4. Packed Alpine Snow (Summits & Zone 2 Frostlands)
            res.alpineSnow = BuildSnowSet(size: 512);

            AssetDatabase.SaveAssets();
            return res;
        }

        public struct MountainMaterialParams
        {
            public Color rockTint;
            public Color creviceTint;
            public Color mossTint;
            public Color snowTint;
            public Color shadowColor;
            public Color snowShadowColor;
            public float rockScale;
            public float macroScale;
            public float mossScale;
            public float snowScale;
            public float normalStrength;
            public float strataContrast;
            public float strataTilt;
            public float mossStrength;
            public float mossMaxWorldY;
            public float mossSlopeMin;
            public float snowStrength;
            public float snowHeightMin;
            public float snowHeightMax;
            public float snowSlopeMin;
            public float zone2FrostBoost;
            public float underbellyMode;
        }

        public static Material CreateOrUpdateMountainMaterial(
            string matPath,
            MountainTextureSet rockSet,
            MountainTextureSet mossSet,
            MountainTextureSet snowSet,
            MountainMaterialParams p)
        {
            Shader sh = Shader.Find("SoloLeveling/MountainRockURP")
                     ?? Shader.Find("Universal Render Pipeline/Lit");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }

            SetTex(mat, "_RockMap", rockSet.rockAlbedo);
            SetTex(mat, "_RockNormalMap", rockSet.rockNormal);
            SetTex(mat, "_RockMaskMap", rockSet.rockMask);

            SetTex(mat, "_MossMap", mossSet.rockAlbedo);
            SetTex(mat, "_MossNormalMap", mossSet.rockNormal);
            SetTex(mat, "_MossMaskMap", mossSet.rockMask);

            SetTex(mat, "_SnowMap", snowSet.rockAlbedo);
            SetTex(mat, "_SnowNormalMap", snowSet.rockNormal);
            SetTex(mat, "_SnowMaskMap", snowSet.rockMask);

            SetCol(mat, "_RockTint", p.rockTint);
            SetCol(mat, "_CreviceTint", p.creviceTint);
            SetCol(mat, "_MossTint", p.mossTint);
            SetCol(mat, "_SnowTint", p.snowTint);
            SetCol(mat, "_ShadowColor", p.shadowColor);
            SetCol(mat, "_SnowShadowColor", p.snowShadowColor);

            SetFlt(mat, "_RockScale", p.rockScale);
            SetFlt(mat, "_MacroScale", p.macroScale);
            SetFlt(mat, "_MossScale", p.mossScale);
            SetFlt(mat, "_SnowScale", p.snowScale);
            SetFlt(mat, "_TriplanarSharpness", 4.2f);
            SetFlt(mat, "_NormalStrength", p.normalStrength);
            SetFlt(mat, "_StrataContrast", p.strataContrast);
            SetFlt(mat, "_StrataTilt", p.strataTilt);

            SetFlt(mat, "_MossStrength", p.mossStrength);
            SetFlt(mat, "_MossMaxWorldY", p.mossMaxWorldY);
            SetFlt(mat, "_MossSlopeMin", p.mossSlopeMin);

            SetFlt(mat, "_SnowStrength", p.snowStrength);
            SetFlt(mat, "_SnowHeightMin", p.snowHeightMin);
            SetFlt(mat, "_SnowHeightMax", p.snowHeightMax);
            SetFlt(mat, "_SnowSlopeMin", p.snowSlopeMin);
            SetFlt(mat, "_Zone2FrostBoost", p.zone2FrostBoost);
            SetFlt(mat, "_UnderbellyMode", p.underbellyMode);

            // Fallback if Lit shader were ever used
            SetTex(mat, "_BaseMap", rockSet.rockAlbedo);
            SetTex(mat, "_BumpMap", rockSet.rockNormal);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SetTex(Material m, string prop, Texture2D t)
        {
            if (t != null && m.HasProperty(prop)) m.SetTexture(prop, t);
        }

        private static void SetCol(Material m, string prop, Color c)
        {
            if (m.HasProperty(prop)) m.SetColor(prop, c);
        }

        private static void SetFlt(Material m, string prop, float v)
        {
            if (m.HasProperty(prop)) m.SetFloat(prop, v);
        }

        private static MountainTextureSet BuildRockSet(
            string prefix,
            int size,
            float seedOffset,
            Color deepCrevice,
            Color midStone,
            Color lightLedge,
            Color mineralVein,
            float normalStrength)
        {
            var heights = new float[size * size];
            var albedo = new Color[size * size];
            var mask = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;

                    // Seamless domain warp for geological strata
                    float warpU = SeamlessFbm(u, v, 4, 3, seedOffset + 1.1f) * 0.12f;
                    float warpV = SeamlessFbm(u + 0.37f, v + 0.61f, 4, 3, seedOffset + 5.9f) * 0.14f;

                    // Horizontal / diagonal sedimentary & metamorphic strata bands (tileable in U and V)
                    float strataPhase = (v * 6.0f + u * 2.0f) + warpV * 7.5f;
                    float strataBand = Mathf.Sin(strataPhase * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float strataStep = Mathf.SmoothStep(0.18f, 0.82f, strataBand);
                    float fineStrata = Mathf.Sin((v * 18.0f + u * 3.0f + warpV * 12.0f) * Mathf.PI * 2f) * 0.5f + 0.5f;

                    // Multi-scale fracture lines (ridged noise -> sharp rock cracks)
                    float crackMajor = SeamlessRidged(u + warpU, v + warpV, 6, 3, seedOffset + 11.3f);
                    float crackMinor = SeamlessRidged(u * 2.0f - warpV * 0.5f, v * 2.0f + warpU * 0.5f, 8, 2, seedOffset + 23.8f);
                    float crackGroove = Mathf.Clamp01(Mathf.SmoothStep(0.68f, 0.94f, crackMajor) * 0.75f + Mathf.SmoothStep(0.76f, 0.96f, crackMinor) * 0.45f);

                    // Grainy rock mineral speckles
                    float grit = SeamlessFbm(u, v, 16, 3, seedOffset + 31.4f);

                    float h = strataStep * 0.46f + fineStrata * 0.14f + grit * 0.34f - crackGroove * 0.58f;
                    heights[y * size + x] = h;

                    Color baseRock = Color.Lerp(midStone, lightLedge, Mathf.Clamp01(strataStep * 0.55f + grit * 0.45f));
                    baseRock = Color.Lerp(baseRock, mineralVein, Mathf.SmoothStep(0.70f, 0.92f, grit * fineStrata) * 0.42f);
                    Color col = Color.Lerp(baseRock, deepCrevice, crackGroove * 0.88f);
                    col.a = 1f;
                    albedo[y * size + x] = col;

                    float ao = Mathf.Clamp01(1.0f - crackGroove * 0.68f - (1.0f - strataStep) * 0.14f);
                    float crevice = Mathf.Clamp01(1.0f - crackGroove);
                    float smooth = Mathf.Clamp01(Mathf.Lerp(0.14f, 0.36f, grit) * (1.0f - crackGroove * 0.7f));
                    mask[y * size + x] = new Color(ao, crevice, 0.5f, smooth);
                }
            }

            var set = new MountainTextureSet
            {
                rockAlbedo = SavePng($"{prefix}_Albedo.png", size, albedo, isSRGB: true, isNormal: false),
                rockMask = SavePng($"{prefix}_Mask.png", size, mask, isSRGB: false, isNormal: false),
                rockNormal = BuildNormalMapFromHeights($"{prefix}_Normal.png", size, heights, normalStrength)
            };
            return set;
        }

        private static MountainTextureSet BuildMossGravelSet(int size)
        {
            var heights = new float[size * size];
            var albedo = new Color[size * size];
            var mask = new Color[size * size];

            Color darkPeat = new Color(0.14f, 0.18f, 0.14f, 1f);
            Color coldMoss = new Color(0.20f, 0.31f, 0.21f, 1f);
            Color tundraLichen = new Color(0.32f, 0.39f, 0.32f, 1f);
            Color coldGravel = new Color(0.34f, 0.36f, 0.39f, 1f);

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float macro = SeamlessFbm(u, v, 5, 3, 71.2f);
                    float tuft = SeamlessFbm(u, v, 14, 3, 83.6f);
                    float pebble = SeamlessRidged(u, v, 18, 2, 91.4f);

                    float gravelPatch = Mathf.SmoothStep(0.56f, 0.78f, macro + (pebble - 0.5f) * 0.25f);
                    float h = tuft * 0.45f + pebble * 0.38f + macro * 0.17f;
                    heights[y * size + x] = h;

                    Color mossCol = Color.Lerp(darkPeat, coldMoss, tuft);
                    mossCol = Color.Lerp(mossCol, tundraLichen, Mathf.SmoothStep(0.62f, 0.88f, tuft * macro * 1.4f) * 0.6f);
                    Color gravelCol = Color.Lerp(coldGravel * 0.75f, coldGravel * 1.15f, pebble);
                    Color col = Color.Lerp(mossCol, gravelCol, gravelPatch);
                    col.a = 1f;
                    albedo[y * size + x] = col;

                    float ao = Mathf.Clamp01(0.62f + h * 0.38f);
                    float smooth = Mathf.Lerp(0.12f, 0.28f, gravelPatch * pebble);
                    mask[y * size + x] = new Color(ao, 1f, 0.5f, smooth);
                }
            }

            return new MountainTextureSet
            {
                rockAlbedo = SavePng("MountainMossGravel_Albedo.png", size, albedo, isSRGB: true, isNormal: false),
                rockMask = SavePng("MountainMossGravel_Mask.png", size, mask, isSRGB: false, isNormal: false),
                rockNormal = BuildNormalMapFromHeights("MountainMossGravel_Normal.png", size, heights, 2.7f)
            };
        }

        private static MountainTextureSet BuildSnowSet(int size)
        {
            var heights = new float[size * size];
            var albedo = new Color[size * size];
            var mask = new Color[size * size];

            Color windShadow = new Color(0.76f, 0.84f, 0.94f, 1f);
            Color packedSnow = new Color(0.92f, 0.96f, 1.00f, 1f);
            Color crestSnow = new Color(0.98f, 0.99f, 1.00f, 1f);

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float windWarp = SeamlessFbm(u, v, 3, 2, 107.1f) * 0.14f;
                    float ripple = Mathf.Sin(((u * 3.0f + v * 5.0f) + windWarp * 4.0f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float drift = SeamlessFbm(u, v, 6, 3, 119.5f);
                    float grain = SeamlessFbm(u, v, 24, 2, 131.7f);

                    float h = drift * 0.55f + ripple * 0.30f + grain * 0.15f;
                    heights[y * size + x] = h;

                    Color col = Color.Lerp(windShadow, packedSnow, Mathf.SmoothStep(0.22f, 0.78f, drift * 0.68f + ripple * 0.32f));
                    col = Color.Lerp(col, crestSnow, Mathf.SmoothStep(0.68f, 0.95f, h) * 0.55f);
                    col.a = 1f;
                    albedo[y * size + x] = col;

                    // R = subtle crystalline sparkle mask, A = packed snow smoothness
                    float sparkle = Mathf.SmoothStep(0.74f, 0.92f, grain);
                    float smooth = Mathf.Lerp(0.30f, 0.56f, ripple * 0.5f + sparkle * 0.5f);
                    mask[y * size + x] = new Color(sparkle, 1f, 0.5f, smooth);
                }
            }

            return new MountainTextureSet
            {
                rockAlbedo = SavePng("MountainSnow_Albedo.png", size, albedo, isSRGB: true, isNormal: false),
                rockMask = SavePng("MountainSnow_Mask.png", size, mask, isSRGB: false, isNormal: false),
                rockNormal = BuildNormalMapFromHeights("MountainSnow_Normal.png", size, heights, 1.8f)
            };
        }

        private static Texture2D BuildNormalMapFromHeights(string fileName, int size, float[] heights, float strength)
        {
            var normals = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int yD = (y - 1 + size) % size;
                int yU = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xL = (x - 1 + size) % size;
                    int xR = (x + 1) % size;

                    float hL = heights[y * size + xL];
                    float hR = heights[y * size + xR];
                    float hD = heights[yD * size + x];
                    float hU = heights[yU * size + x];

                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    normals[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            return SavePng(fileName, size, normals, isSRGB: false, isNormal: true);
        }

        private static Texture2D SavePng(string fileName, int size, Color[] pixels, bool isSRGB, bool isNormal)
        {
            string assetPath = $"{TexFolder}/{fileName}";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, !isSRGB);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (isNormal) importer.convertToNormalmap = false;
                else importer.sRGBTexture = isSRGB;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        // =========================================================================================
        // 100% SEAMLESS TOROIDAL NOISE HELPERS
        // =========================================================================================
        private static float SeamlessFbm(float u, float v, int basePeriod, int octaves, float seed)
        {
            float sum = 0f;
            float amp = 0.5f;
            float norm = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * PeriodicValueNoise(u, v, period, seed + o * 19.3f);
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float SeamlessRidged(float u, float v, int basePeriod, int octaves, float seed)
        {
            float sum = 0f;
            float amp = 0.55f;
            float norm = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                float n = PeriodicValueNoise(u, v, period, seed + o * 27.1f);
                float r = 1.0f - Mathf.Abs(n * 2.0f - 1.0f);
                sum += amp * (r * r);
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float PeriodicValueNoise(float u, float v, int period, float seed)
        {
            u = u - Mathf.Floor(u);
            v = v - Mathf.Floor(v);
            float fx = u * period;
            float fy = v * period;
            int ix0 = Mathf.FloorToInt(fx) % period;
            int iy0 = Mathf.FloorToInt(fy) % period;
            if (ix0 < 0) ix0 += period;
            if (iy0 < 0) iy0 += period;
            int ix1 = (ix0 + 1) % period;
            int iy1 = (iy0 + 1) % period;

            float tx = fx - Mathf.Floor(fx);
            float ty = fy - Mathf.Floor(fy);
            float sx = tx * tx * (3f - 2f * tx);
            float sy = ty * ty * (3f - 2f * ty);

            float h00 = Hash2D(ix0, iy0, seed);
            float h10 = Hash2D(ix1, iy0, seed);
            float h01 = Hash2D(ix0, iy1, seed);
            float h11 = Hash2D(ix1, iy1, seed);

            float x0 = Mathf.Lerp(h00, h10, sx);
            float x1 = Mathf.Lerp(h01, h11, sx);
            return Mathf.Lerp(x0, x1, sy);
        }

        private static float Hash2D(int x, int y, float seed)
        {
            float d = x * 127.1f + y * 311.7f + seed * 74.7f;
            float s = Mathf.Sin(d) * 43758.5453123f;
            return s - Mathf.Floor(s);
        }
    }
}
