using System.IO;
using UnityEditor;
using UnityEngine;

namespace SoloLeveling.Editor
{
    public static class ProceduralTextureGenerator
    {
        public const string TexFolder = "Assets/SoloLeveling/Textures";

        public struct PBRTextureSet
        {
            public Texture2D albedo;
            public Texture2D normal;
            public Texture2D metallicSmooth; // R = Metallic, A = Smoothness (URP Lit standard)
        }

        public struct GeneratedTextures
        {
            public PBRTextureSet arenaSandCompass; // 1024x1024 seamless circular arena floor + stone compass inlay
            public PBRTextureSet battleSteel;      // Brushed & battle-scratched forged steel
            public PBRTextureSet weatheredStone;   // Chiseled Colosseum limestone blocks
            public PBRTextureSet agedDarkWood;     // Palisade & weapon shaft dark oak
            public PBRTextureSet wornLeather;      // Armor straps, gambeson & grip wraps
            public PBRTextureSet tealHeraldicCape; // Fringed emerald/teal cape + metallic gold star
            public PBRTextureSet crimsonBanner;    // Crimson/gold heraldic wall banner & shield crest

            public Texture2D stripedAwningAlbedo;  // Red & cream grandstand canopy cloth
            public Texture2D burlapDummyTex;
            public Texture2D bullseyeTex;
            public Texture2D softParticleTex;      // Soft radial glow/dust/fire particle sprite texture
        }

        public static GeneratedTextures EnsureAllTextures()
        {
            Directory.CreateDirectory(TexFolder);
            var g = new GeneratedTextures();

            // ---------------------------------------------------------------------------------
            // 1. ARENA FLOOR (1024x1024): Packed Sand, Scuffs, Cracks & Chiseled Compass Star Inlay
            // ---------------------------------------------------------------------------------
            g.arenaSandCompass = BuildArenaFloorSet(512);

            // ---------------------------------------------------------------------------------
            // 2. BRUSHED & BATTLE-WORN STEEL ARMOR (Albedo + Normal + Metallic/Smoothness)
            // ---------------------------------------------------------------------------------
            System.Func<float, float, float> steelHeight = (u, v) =>
            {
                float brush = TilePerlin(u * 6f, v * 0.6f, 28f) * 0.35f;
                float hammer = TilePerlin(u, v, 9f) * 0.30f;
                // Sharp diagonal battle scratches
                float s1 = Mathf.SmoothStep(0.965f, 1.0f, Mathf.Sin((u * 3f + v * 2f + TilePerlin(u, v, 4f) * 0.4f) * 18f * Mathf.PI));
                float s2 = Mathf.SmoothStep(0.972f, 1.0f, Mathf.Sin((u * 2f - v * 3.5f + TilePerlin(u + 0.3f, v, 5f) * 0.3f) * 21f * Mathf.PI));
                float scratchDepth = (s1 + s2) * 0.55f;
                return brush + hammer - scratchDepth;
            };

            g.battleSteel.albedo = BuildRGBA("Steel_Albedo.png", 256, TextureWrapMode.Repeat, true, (u, v) =>
            {
                float h = steelHeight(u, v);
                float grime = TilePerlin(u + 0.2f, v + 0.4f, 6f);
                float val = Mathf.Clamp(0.68f + h * 0.26f - grime * 0.12f, 0.32f, 0.96f);
                return new Color(val * 0.96f, val * 0.98f, val, 1f);
            });
            g.battleSteel.normal = BuildNormalMap("Steel_Normal.png", 256, 1.55f, steelHeight);
            g.battleSteel.metallicSmooth = BuildRGBA("Steel_Mask.png", 256, TextureWrapMode.Repeat, false, (u, v) =>
            {
                float h = steelHeight(u, v);
                float wear = TilePerlin(u, v, 12f);
                // Scratches & dark crevices have lower metallic & lower smoothness
                bool inScratch = h < 0.05f;
                float metallic = inScratch ? 0.52f : 0.89f;
                float smooth = inScratch ? 0.28f : Mathf.Lerp(0.56f, 0.78f, wear);
                return new Color(metallic, 1f, 0f, smooth);
            });

            // ---------------------------------------------------------------------------------
            // 3. WEATHERED CHISELED COLOSSEUM LIMESTONE
            // ---------------------------------------------------------------------------------
            System.Func<float, float, float> stoneHeight = (u, v) =>
            {
                int row = Mathf.FloorToInt(v * 5f);
                float bx = ((u + (row % 2) * 0.25f) * 2.5f) % 1f;
                float by = (v * 5f) % 1f;
                float edge = Mathf.Min(Mathf.Min(bx, 1f - bx), Mathf.Min(by, 1f - by));
                float mortar = Mathf.SmoothStep(0.01f, 0.065f, edge);
                float pores = TilePerlin(u, v, 24f) * 0.35f + TilePerlin(u, v, 8f) * 0.45f;
                return mortar * 0.7f + pores * 0.4f;
            };

            g.weatheredStone.albedo = BuildRGBA("Limestone_Albedo.png", 256, TextureWrapMode.Repeat, true, (u, v) =>
            {
                int row = Mathf.FloorToInt(v * 5f);
                float bx = ((u + (row % 2) * 0.25f) * 2.5f) % 1f;
                float by = (v * 5f) % 1f;
                float mortar = Mathf.SmoothStep(0.012f, 0.06f, Mathf.Min(Mathf.Min(bx, 1f - bx), Mathf.Min(by, 1f - by)));
                float varN = TilePerlin(u, v, 9f) * 0.6f + TilePerlin(u, v, 26f) * 0.4f;
                Color warmStone = Color.Lerp(new Color(0.62f, 0.54f, 0.44f), new Color(0.82f, 0.74f, 0.62f), varN);
                return Color.Lerp(new Color(0.32f, 0.27f, 0.22f), warmStone, mortar);
            });
            g.weatheredStone.normal = BuildNormalMap("Limestone_Normal.png", 256, 3.1f, stoneHeight);
            g.weatheredStone.metallicSmooth = BuildRGBA("Limestone_Mask.png", 256, TextureWrapMode.Repeat, false, (u, v) =>
            {
                float smooth = Mathf.Lerp(0.10f, 0.26f, TilePerlin(u, v, 14f));
                return new Color(0f, 1f, 0f, smooth);
            });

            // ---------------------------------------------------------------------------------
            // 4. AGED DARK OAK WOOD (Palisade Fence, Shield Frames & Weapon Hafts)
            // ---------------------------------------------------------------------------------
            System.Func<float, float, float> woodHeight = (u, v) =>
            {
                float warp = TilePerlin(u, v, 5f) * 0.16f;
                float grain = Mathf.Sin((u * 26f + warp * 18f) * Mathf.PI) * 0.5f + 0.5f;
                float fibers = TilePerlin(u * 4f, v * 0.5f, 30f);
                return grain * 0.6f + fibers * 0.4f;
            };

            g.agedDarkWood.albedo = BuildRGBA("DarkWood_Albedo.png", 256, TextureWrapMode.Repeat, true, (u, v) =>
            {
                float h = woodHeight(u, v);
                float age = TilePerlin(u, v, 7f);
                Color deepOak = new Color(0.20f, 0.13f, 0.08f);
                Color warmOak = new Color(0.44f, 0.29f, 0.17f);
                return Color.Lerp(deepOak, warmOak, h * 0.72f + age * 0.28f);
            });
            g.agedDarkWood.normal = BuildNormalMap("DarkWood_Normal.png", 256, 2.5f, woodHeight);
            g.agedDarkWood.metallicSmooth = BuildRGBA("DarkWood_Mask.png", 256, TextureWrapMode.Repeat, false, (u, v) =>
            {
                float smooth = Mathf.Lerp(0.16f, 0.32f, woodHeight(u, v));
                return new Color(0f, 1f, 0f, smooth);
            });

            // ---------------------------------------------------------------------------------
            // 5. WORN DARK LEATHER & GAMBESON
            // ---------------------------------------------------------------------------------
            System.Func<float, float, float> leatherH = (u, v) =>
                TilePerlin(u, v, 24f) * 0.6f + Mathf.Abs(Mathf.Sin(u * 28f * Mathf.PI) * Mathf.Cos(v * 28f * Mathf.PI)) * 0.4f;

            g.wornLeather.albedo = BuildRGBA("Leather_Albedo.png", 256, TextureWrapMode.Repeat, true, (u, v) =>
            {
                float h = leatherH(u, v);
                return Color.Lerp(new Color(0.16f, 0.12f, 0.09f), new Color(0.30f, 0.22f, 0.16f), h);
            });
            g.wornLeather.normal = BuildNormalMap("Leather_Normal.png", 256, 2.0f, leatherH);
            g.wornLeather.metallicSmooth = BuildRGBA("Leather_Mask.png", 256, TextureWrapMode.Repeat, false, (u, v) =>
                new Color(0.02f, 1f, 0f, Mathf.Lerp(0.18f, 0.36f, leatherH(u, v))));

            // ---------------------------------------------------------------------------------
            // 6. WOVEN HERALDIC CAPES & BANNERS (With Fringed Bottom & Metallic Gold Thread!)
            // ---------------------------------------------------------------------------------
            Texture2D fabricNormal = BuildNormalMap("FabricWeave_Normal.png", 256, 1.9f, (u, v) =>
                (Mathf.Sin(u * 120f * Mathf.PI) * 0.5f + 0.5f) * 0.5f + (Mathf.Sin(v * 120f * Mathf.PI) * 0.5f + 0.5f) * 0.5f);

            g.tealHeraldicCape.normal = fabricNormal;
            g.tealHeraldicCape.albedo = BuildRGBA("TealCape_Albedo.png", 256, TextureWrapMode.Clamp, true, (u, v) =>
            {
                EvalTealCapePixel(u, v, out Color col, out _);
                return col;
            });
            g.tealHeraldicCape.metallicSmooth = BuildRGBA("TealCape_Mask.png", 256, TextureWrapMode.Clamp, false, (u, v) =>
            {
                EvalTealCapePixel(u, v, out _, out bool isGoldThread);
                return isGoldThread ? new Color(0.88f, 1f, 0f, 0.74f) : new Color(0.0f, 1f, 0f, 0.15f);
            });

            g.crimsonBanner.normal = fabricNormal;
            g.crimsonBanner.albedo = BuildRGBA("CrimsonBanner_Albedo.png", 256, TextureWrapMode.Clamp, true, (u, v) =>
            {
                EvalCrimsonBannerPixel(u, v, out Color col, out _);
                return col;
            });
            g.crimsonBanner.metallicSmooth = BuildRGBA("CrimsonBanner_Mask.png", 256, TextureWrapMode.Clamp, false, (u, v) =>
            {
                EvalCrimsonBannerPixel(u, v, out _, out bool isGold);
                return isGold ? new Color(0.86f, 1f, 0f, 0.70f) : new Color(0.0f, 1f, 0f, 0.15f);
            });

            // ---------------------------------------------------------------------------------
            // 7. STRIPED GRANDSTAND AWNING, BURLAP DUMMY, BULLSEYE & SOFT PARTICLE SPRITE
            // ---------------------------------------------------------------------------------
            g.stripedAwningAlbedo = BuildRGBA("StripedAwning_Albedo.png", 256, TextureWrapMode.Repeat, true, (u, v) =>
            {
                float weave = TilePerlin(u, v, 22f) * 0.12f;
                bool redStripe = Mathf.FloorToInt(u * 8f) % 2 == 0;
                Color red = new Color(0.60f - weave, 0.16f, 0.15f, 1f);
                Color cream = new Color(0.84f - weave, 0.78f - weave, 0.66f - weave, 1f);
                return redStripe ? red : cream;
            });

            g.burlapDummyTex = BuildRGBA("BurlapDummyTex.png", 256, TextureWrapMode.Repeat, true, (u, v) =>
            {
                float weave = ((Mathf.Sin(u * 140f * Mathf.PI) + Mathf.Sin(v * 140f * Mathf.PI)) * 0.25f) + 0.5f;
                float blotch = TilePerlin(u, v, 9f);
                Color col = Color.Lerp(new Color(0.50f, 0.39f, 0.24f), new Color(0.75f, 0.61f, 0.40f), weave * 0.55f + blotch * 0.45f);
                if (Mathf.Abs(u - 0.14f) < 0.012f && Mathf.FloorToInt(v * 36f) % 2 == 0)
                    col = new Color(0.22f, 0.15f, 0.09f);
                return col;
            });

            g.bullseyeTex = BuildRGBA("BullseyeTex.png", 256, TextureWrapMode.Clamp, true, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f;
                float dy = (v - 0.5f) * 2f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float wear = TilePerlin(u, v, 16f) * 0.14f;
                if (r < 0.18f) return new Color(0.88f - wear, 0.70f - wear, 0.22f, 1f);
                if (r < 0.38f) return new Color(0.70f - wear, 0.17f, 0.15f, 1f);
                if (r < 0.58f) return new Color(0.20f, 0.34f, 0.48f - wear, 1f);
                if (r < 0.78f) return new Color(0.19f, 0.18f, 0.17f, 1f);
                return new Color(0.84f - wear, 0.79f - wear, 0.70f - wear, 1f);
            });

            g.softParticleTex = BuildRGBA("SoftParticleGlow.png", 64, TextureWrapMode.Clamp, true, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f;
                float dy = (v - 0.5f) * 2f;
                float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                float a = d * d * (3f - 2f * d);
                return new Color(1f, 1f, 1f, a);
            });

            AssetDatabase.Refresh();
            return g;
        }

        private static PBRTextureSet BuildArenaFloorSet(int size)
        {
            var set = new PBRTextureSet();
            float[] heightGrid = new float[size * size];
            Color[] albedoCols = new Color[size * size];
            Color[] maskCols = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;

                    // Normalized radius across the 41m arena disc (compass inlay spans r = 0 .. 0.36)
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    float sandMacro = TilePerlin(u, v, 7f);
                    float sandMicro = TilePerlin(u, v, 34f);
                    float pebbles = TilePerlin(u, v, 68f);

                    // Scuffed combat footprints & dirt patches around combat ring (r ~ 0.12..0.55)
                    float scuffNoise = TilePerlin(u * 2.2f + 0.1f, v * 2.2f + 0.3f, 18f);
                    float scuffMask = Mathf.SmoothStep(0.62f, 0.85f, scuffNoise) * Mathf.SmoothStep(0.75f, 0.25f, r);

                    // Base packed arena sand
                    Color sandLight = new Color(0.76f, 0.66f, 0.52f);
                    Color sandDark  = new Color(0.57f, 0.48f, 0.37f);
                    Color sandScuff = new Color(0.45f, 0.37f, 0.29f);
                    Color col = Color.Lerp(sandDark, sandLight, sandMacro * 0.6f + sandMicro * 0.4f);
                    col = Color.Lerp(col, sandScuff, scuffMask * 0.65f);
                    if (pebbles > 0.78f) col = Color.Lerp(col, new Color(0.82f, 0.77f, 0.68f), 0.4f);

                    float h = sandMicro * 0.30f + pebbles * 0.15f - scuffMask * 0.22f;
                    float smooth = 0.11f;

                    // Chiseled Stone Compass Star Inlay + Concentric Stone Ring Borders (r < 0.375)
                    const float compassR = 0.355f;
                    if (r < compassR + 0.025f)
                    {
                        float normR = r / compassR; // 0..1 inside the 14.5m central emblem!
                        float stoneGrain = TilePerlin(u, v, 16f);
                        float crack = Mathf.Abs(TilePerlin(u * 1.4f, v * 1.4f, 22f) - 0.5f) * 2f;
                        float crackGroove = Mathf.SmoothStep(0.0f, 0.08f, crack); // 0 inside crack, 1 outside

                        Color lightStone = Color.Lerp(new Color(0.78f, 0.71f, 0.59f), new Color(0.86f, 0.80f, 0.69f), stoneGrain);
                        Color darkStone  = Color.Lerp(new Color(0.46f, 0.39f, 0.32f), new Color(0.55f, 0.48f, 0.39f), stoneGrain);

                        bool onStoneElement = false;
                        Color stoneCol = lightStone;
                        float stoneH = 0.55f;

                        // Outer concentric double stone border ring (normR: 0.88 .. 0.99)
                        if (normR >= 0.88f && normR <= 0.99f)
                        {
                            onStoneElement = true;
                            bool groove = Mathf.Abs(normR - 0.935f) < 0.008f || Mathf.Abs(Mathf.Sin(ang * 16f)) < 0.025f;
                            stoneCol = groove ? darkStone * 0.75f : Color.Lerp(darkStone, lightStone, 0.45f);
                            stoneH = groove ? 0.22f : 0.62f;
                        }
                        // Inner circular stone keystone ring & center disc (normR <= 0.25)
                        else if (normR <= 0.255f)
                        {
                            onStoneElement = true;
                            bool borderRing = normR > 0.215f;
                            stoneCol = borderRing ? darkStone : lightStone;
                            stoneH = borderRing ? 0.42f : 0.64f;
                        }
                        else if (normR < 0.88f)
                        {
                            // 8-Pointed Chiseled Compass Star Rays
                            for (int i = 0; i < 8; i++)
                            {
                                float rayA = i * Mathf.PI * 0.25f;
                                float cosA = Mathf.Cos(rayA);
                                float sinA = Mathf.Sin(rayA);
                                float along = (dx / compassR) * cosA + (dy / compassR) * sinA;
                                float perp  = (dx / compassR) * (-sinA) + (dy / compassR) * cosA;

                                float tipLen = (i % 2 == 0) ? 0.875f : 0.65f;
                                float halfBase = (i % 2 == 0) ? 0.155f : 0.112f;

                                if (along > 0.22f && along < tipLen)
                                {
                                    float t = (along - 0.22f) / (tipLen - 0.22f);
                                    float allowW = halfBase * (1f - t);
                                    if (Mathf.Abs(perp) <= allowW)
                                    {
                                        onStoneElement = true;
                                        bool centerCrease = Mathf.Abs(perp) < 0.008f || (allowW - Mathf.Abs(perp)) < 0.010f;
                                        stoneCol = centerCrease ? darkStone * 0.8f : (perp >= 0f ? lightStone : darkStone);
                                        stoneH = centerCrease ? 0.30f : 0.60f;
                                        break;
                                    }
                                }
                            }
                        }

                        if (onStoneElement)
                        {
                            // Subtle drifted sand over weathered stone edges!
                            float sandDrift = Mathf.SmoothStep(0.60f, 0.90f, TilePerlin(u + 0.4f, v + 0.2f, 11f)) * 0.42f;
                            stoneCol *= Mathf.Lerp(0.68f, 1.0f, crackGroove);
                            col = Color.Lerp(stoneCol, col, sandDrift);
                            h = Mathf.Lerp(stoneH * crackGroove, h, sandDrift);
                            smooth = Mathf.Lerp(0.30f, 0.11f, sandDrift);
                        }
                    }

                    // Outer secondary stone ring near arena edge (r ~ 0.82)
                    if (Mathf.Abs(r - 0.82f) < 0.018f)
                    {
                        float blockJoint = Mathf.Abs(Mathf.Sin(ang * 24f)) < 0.04f ? 0.3f : 1f;
                        col = Color.Lerp(col, new Color(0.56f, 0.49f, 0.40f) * Mathf.Lerp(0.75f, 1f, blockJoint), 0.7f);
                        h = 0.52f * blockJoint;
                        smooth = 0.24f;
                    }

                    heightGrid[y * size + x] = h;
                    albedoCols[y * size + x] = new Color(col.r, col.g, col.b, 1f);
                    maskCols[y * size + x] = new Color(0f, 1f, 0f, smooth);
                }
            }

            set.albedo = SaveColorArray("ArenaFloor_Albedo.png", size, albedoCols, TextureWrapMode.Clamp, isSRGB: true, isNormal: false);
            set.metallicSmooth = SaveColorArray("ArenaFloor_Mask.png", size, maskCols, TextureWrapMode.Clamp, isSRGB: false, isNormal: false);

            // Derive tangent-space Normal Map directly from heightGrid!
            Color[] normCols = new Color[size * size];
            const float strength = 3.4f;
            for (int y = 0; y < size; y++)
            {
                int yD = Mathf.Max(0, y - 1);
                int yU = Mathf.Min(size - 1, y + 1);
                for (int x = 0; x < size; x++)
                {
                    int xL = Mathf.Max(0, x - 1);
                    int xR = Mathf.Min(size - 1, x + 1);
                    float hL = heightGrid[y * size + xL];
                    float hR = heightGrid[y * size + xR];
                    float hD = heightGrid[yD * size + x];
                    float hU = heightGrid[yU * size + x];
                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    normCols[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            set.normal = SaveColorArray("ArenaFloor_Normal.png", size, normCols, TextureWrapMode.Clamp, isSRGB: false, isNormal: true);
            return set;
        }

        private static void EvalTealCapePixel(float u, float v, out Color col, out bool isGold)
        {
            isGold = false;
            float weave = (Mathf.Sin(u * 150f * Mathf.PI) + Mathf.Sin(v * 150f * Mathf.PI)) * 0.022f;
            float foldDirt = TilePerlin(u, v, 7f) * 0.08f;
            Color teal = new Color(0.06f + weave, 0.28f + weave - foldDirt * 0.3f, 0.30f + weave, 1f);
            Color gold = new Color(0.90f, 0.73f, 0.32f, 1f);

            // Bottom Fringed Tassel Cutouts (v < 0.075)
            if (v < 0.075f)
            {
                float tasselSlot = (u * 26f) % 1f;
                bool keepStrand = tasselSlot > 0.22f && tasselSlot < 0.82f;
                if (!keepStrand)
                {
                    col = new Color(0.1f, 0.25f, 0.25f, 0f);
                    return;
                }
                isGold = true;
                col = gold;
                return;
            }

            // Double Gold Embroidery Border along Left, Right & Bottom Hem
            float sideDist = Mathf.Min(u, 1f - u);
            float hemDist = v - 0.075f;
            float borderDist = Mathf.Min(sideDist, hemDist);
            if ((borderDist > 0.032f && borderDist < 0.056f) || borderDist < 0.016f)
            {
                isGold = true;
                col = gold;
                return;
            }

            // 8-Pointed Gold Star Emblem in Center of Cape
            float dx = (u - 0.5f) * 3.3f;
            float dy = (v - 0.54f) * 3.3f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r < 0.56f)
            {
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 0.25f;
                    float along = dx * Mathf.Cos(a) + dy * Mathf.Sin(a);
                    float perp = Mathf.Abs(-dx * Mathf.Sin(a) + dy * Mathf.Cos(a));
                    float len = (i % 2 == 0) ? 0.54f : 0.33f;
                    if (along > 0f && along < len && perp < 0.09f * (1f - along / len))
                    {
                        isGold = true;
                        col = gold;
                        return;
                    }
                }
                if (r < 0.11f)
                {
                    isGold = true;
                    col = gold;
                    return;
                }
            }

            col = teal;
        }

        private static void EvalCrimsonBannerPixel(float u, float v, out Color col, out bool isGold)
        {
            isGold = false;
            float weave = TilePerlin(u, v, 18f) * 0.08f;
            Color crimson = new Color(0.54f + weave, 0.10f, 0.11f, 1f);
            Color gold = new Color(0.88f, 0.70f, 0.28f, 1f);
            Color ivory = new Color(0.92f, 0.88f, 0.78f, 1f);

            // Pointed Medieval Pennant Bottom Taper (v < 0.22 tapers to center point at u = 0.5!)
            if (v < 0.22f)
            {
                float maxHalfU = Mathf.Lerp(0.03f, 0.5f, v / 0.22f);
                float du = Mathf.Abs(u - 0.5f);
                if (du > maxHalfU)
                {
                    col = new Color(0.5f, 0.1f, 0.1f, 0f);
                    return;
                }
                if (maxHalfU - du < 0.045f)
                {
                    isGold = true;
                    col = gold;
                    return;
                }
            }

            float sideDist = Mathf.Min(u, 1f - u);
            if (sideDist > 0.035f && sideDist < 0.072f)
            {
                isGold = true;
                col = gold;
                return;
            }

            // Central 4-Pointed Heraldic Star Crest
            float dx = (u - 0.5f) * 3.1f;
            float dy = (v - 0.56f) * 3.1f;
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                float along = Mathf.Abs(dx * Mathf.Cos(a) + dy * Mathf.Sin(a));
                float perp = Mathf.Abs(-dx * Mathf.Sin(a) + dy * Mathf.Cos(a));
                if (along < 0.46f && perp < 0.11f * (1f - along / 0.46f))
                {
                    col = ivory;
                    return;
                }
            }

            col = crimson;
        }

        private static float TilePerlin(float u, float v, float freq)
        {
            u = u - Mathf.Floor(u);
            v = v - Mathf.Floor(v);
            float x = u * freq;
            float y = v * freq;
            float n00 = Mathf.PerlinNoise(x + 11.3f, y + 7.1f);
            float n10 = Mathf.PerlinNoise(x - freq + 11.3f, y + 7.1f);
            float n01 = Mathf.PerlinNoise(x + 11.3f, y - freq + 7.1f);
            float n11 = Mathf.PerlinNoise(x - freq + 11.3f, y - freq + 7.1f);
            return Mathf.Lerp(Mathf.Lerp(n00, n10, u), Mathf.Lerp(n01, n11, u), v);
        }

        private static Texture2D BuildRGBA(string fileName, int size, TextureWrapMode wrap, bool isSRGB, System.Func<float, float, Color> pixelFunc)
        {
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = pixelFunc((float)x / size, v);
                }
            }
            return SaveColorArray(fileName, size, pixels, wrap, isSRGB, isNormal: false);
        }

        private static Texture2D BuildNormalMap(string fileName, int size, float strength, System.Func<float, float, float> heightFunc)
        {
            Color[] pixels = new Color[size * size];
            float step = 1f / size;
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float hL = heightFunc(u - step, v);
                    float hR = heightFunc(u + step, v);
                    float hD = heightFunc(u, v - step);
                    float hU = heightFunc(u, v + step);
                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            return SaveColorArray(fileName, size, pixels, TextureWrapMode.Repeat, isSRGB: false, isNormal: true);
        }

        private static Texture2D SaveColorArray(string fileName, int size, Color[] pixels, TextureWrapMode wrap, bool isSRGB, bool isNormal)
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
                importer.alphaIsTransparency = isSRGB && !isNormal;
                importer.wrapMode = wrap;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }
    }
}
