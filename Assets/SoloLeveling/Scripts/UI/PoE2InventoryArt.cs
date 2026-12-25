using System.Collections.Generic;
using UnityEngine;

namespace SoloLeveling.Inventory
{
    public static class PoE2InventoryArt
    {
        private static bool _initialized;

        public static Sprite MainPanelSprite { get; private set; }
        public static Sprite HeaderBannerSprite { get; private set; }
        public static Sprite EquipSlotSprite { get; private set; }
        public static Sprite GridCellSprite { get; private set; }
        public static Sprite ItemTileSprite { get; private set; }
        public static Sprite OrnamentDividerSprite { get; private set; }
        public static Sprite TooltipFrameSprite { get; private set; }
        public static Sprite ButtonSprite { get; private set; }
        public static Sprite EssenceGemSprite { get; private set; }
        public static Sprite AnvilSalvageSprite { get; private set; }
        public static Sprite SoftGlowSprite { get; private set; }

        private static readonly Dictionary<EquipmentSlot, Sprite> SlotWatermarks = new Dictionary<EquipmentSlot, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _initialized = false;
            MainPanelSprite = null;
            HeaderBannerSprite = null;
            EquipSlotSprite = null;
            GridCellSprite = null;
            ItemTileSprite = null;
            OrnamentDividerSprite = null;
            TooltipFrameSprite = null;
            ButtonSprite = null;
            EssenceGemSprite = null;
            AnvilSalvageSprite = null;
            SoftGlowSprite = null;
            SlotWatermarks.Clear();
        }

        public static void EnsureInitialized()
        {
            if (_initialized && MainPanelSprite != null && EquipSlotSprite != null && GridCellSprite != null && ButtonSprite != null)
                return;
            _initialized = true;
            SlotWatermarks.Clear();

            // 1. Main PoE2 Right-Side Gothic Panel (beveled iron + tarnished bronze-gold filigree + corner diamonds)
            MainPanelSprite = MakeSprite(160, 160, (u, v, px, py, w, h) =>
            {
                int ex = Mathf.Min(px, w - 1 - px);
                int ey = Mathf.Min(py, h - 1 - py);
                int edge = Mathf.Min(ex, ey);

                if (edge == 0) return new Color(0.01f, 0.01f, 0.015f, 0.98f);
                if (edge == 1 || edge == 2) return new Color(0.58f, 0.46f, 0.25f, 0.96f); // Antique bronze outer rim
                if (edge == 3) return new Color(0.10f, 0.08f, 0.07f, 0.96f);
                if (edge == 5) return new Color(0.76f, 0.62f, 0.34f, 0.52f); // Inner gold hairline
                if (edge == 6) return new Color(0.02f, 0.02f, 0.03f, 0.95f);

                // Ornate corner brackets (18px L-filigree + diamond stud)
                if (ex < 18 && ey < 18)
                {
                    if ((ex == 9 && ey <= 12) || (ey == 9 && ex <= 12))
                        return new Color(0.84f, 0.70f, 0.38f, 0.72f);
                    float dCorner = Mathf.Abs(ex - 9) + Mathf.Abs(ey - 9);
                    if (dCorner <= 3.2f)
                        return new Color(0.92f, 0.78f, 0.44f, 0.90f);
                }

                // Subtle stone/leather textured obsidian interior
                float radial = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.52f));
                float grain = Mathf.Sin(px * 0.47f + py * 0.31f) * 0.004f + Mathf.Cos(px * 0.19f - py * 0.53f) * 0.003f;
                float baseLum = Mathf.Lerp(0.068f, 0.032f, Mathf.Clamp01(radial * 1.15f)) + grain;
                return new Color(baseLum + 0.005f, baseLum, baseLum + 0.010f, 0.95f);
            }, border9Slice: 22);

            // 2. Gothic Header Plate
            HeaderBannerSprite = MakeSprite(192, 48, (u, v, px, py, w, h) =>
            {
                int ey = Mathf.Min(py, h - 1 - py);
                int ex = Mathf.Min(px, w - 1 - px);
                if (ey == 0) return new Color(0.02f, 0.02f, 0.02f, 0.95f);
                if (ey == 1) return new Color(0.76f, 0.62f, 0.34f, 0.85f);
                if (ex < 2) return new Color(0.56f, 0.45f, 0.25f, 0.70f);
                float sheen = Mathf.Lerp(0.05f, 0.12f, Mathf.Sin(v * Mathf.PI));
                float centerGlow = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.4f) * 0.035f;
                return new Color(sheen + centerGlow, sheen + centerGlow * 0.8f, sheen + 0.01f, 0.94f);
            }, border9Slice: 10);

            // 3. Recessed Equipment Paperdoll Socket Frame (ornate bronze brackets + deep obsidian radial cavity)
            EquipSlotSprite = MakeSprite(96, 96, (u, v, px, py, w, h) =>
            {
                int ex = Mathf.Min(px, w - 1 - px);
                int ey = Mathf.Min(py, h - 1 - py);
                int edge = Mathf.Min(ex, ey);

                if (edge == 0) return new Color(0.01f, 0.01f, 0.015f, 0.98f);
                if (edge == 1) return new Color(0.68f, 0.54f, 0.30f, 0.92f);
                if (edge == 2) return new Color(0.24f, 0.19f, 0.12f, 0.94f);
                if (edge == 4) return new Color(0.55f, 0.44f, 0.24f, 0.22f);

                // Ornate corner L-clasps + corner stud
                if (ex < 13 && ey < 13)
                {
                    if ((ex == 4 && ey <= 10) || (ey == 4 && ex <= 10))
                        return new Color(0.88f, 0.74f, 0.42f, 0.75f);
                    if (ex + ey <= 6)
                        return new Color(0.84f, 0.70f, 0.38f, 0.55f);
                }

                // Deep recessed obsidian-stone cavity with subtle warm center vignette
                float distCenter = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));
                float centerLift = Mathf.Lerp(0.075f, 0.025f, Mathf.Clamp01(distCenter * 1.45f));
                float topShadow = Mathf.Lerp(0.85f, 1.05f, v);
                float c = centerLift * topShadow;
                return new Color(c + 0.006f, c + 0.002f, c + 0.008f, 0.95f);
            }, border9Slice: 14);

            // 4. Grid Cell Tile (12x5 inventory)
            GridCellSprite = MakeSprite(64, 64, (u, v, px, py, w, h) =>
            {
                int ex = Mathf.Min(px, w - 1 - px);
                int ey = Mathf.Min(py, h - 1 - py);
                int edge = Mathf.Min(ex, ey);
                if (edge == 0) return new Color(0.18f, 0.15f, 0.11f, 0.85f);
                if (edge == 1) return new Color(0.02f, 0.02f, 0.025f, 0.96f);
                float cavity = Mathf.Lerp(0.052f, 0.030f, v);
                return new Color(cavity, cavity, cavity + 0.006f, 0.92f);
            }, border9Slice: 4);

            // 5. Item Card Tile Backdrop (tinted by rarity)
            ItemTileSprite = MakeSprite(64, 64, (u, v, px, py, w, h) =>
            {
                int ex = Mathf.Min(px, w - 1 - px);
                int ey = Mathf.Min(py, h - 1 - py);
                int edge = Mathf.Min(ex, ey);
                if (edge == 0) return new Color(0.04f, 0.04f, 0.05f, 0.95f);
                if (edge == 1) return new Color(0.95f, 0.95f, 0.95f, 0.88f); // Tinted by Image.color
                float grad = Mathf.Lerp(0.24f, 0.58f, v);
                float radial = 1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.55f)) * 0.45f;
                float lum = Mathf.Clamp01(grad * radial);
                return new Color(lum, lum, lum, 0.88f);
            }, border9Slice: 6);

            // 6. Tapered Filigree Divider with Center Jewel
            OrnamentDividerSprite = MakeSprite(256, 16, (u, v, px, py, w, h) =>
            {
                float dx = Mathf.Abs(u - 0.5f);
                float dy = Mathf.Abs(v - 0.5f);
                // Center diamond jewel
                if (dx * 16f + dy * 1.4f < 0.65f)
                    return new Color(0.95f, 0.82f, 0.48f, 0.95f);

                float lineAlpha = Mathf.SmoothStep(0.5f, 0.08f, dx) * Mathf.SmoothStep(0.16f, 0.02f, dy);
                return new Color(0.76f, 0.63f, 0.36f, lineAlpha * 0.82f);
            });

            // 7. Tooltip Frame
            TooltipFrameSprite = MakeSprite(128, 128, (u, v, px, py, w, h) =>
            {
                int ex = Mathf.Min(px, w - 1 - px);
                int ey = Mathf.Min(py, h - 1 - py);
                int edge = Mathf.Min(ex, ey);
                if (edge == 0) return new Color(0.01f, 0.01f, 0.015f, 0.98f);
                if (edge == 1) return new Color(0.88f, 0.86f, 0.82f, 0.95f); // Tinted by rarity or gold
                if (edge == 3) return new Color(0.55f, 0.48f, 0.36f, 0.30f);
                float bg = Mathf.Lerp(0.032f, 0.062f, v);
                return new Color(bg, bg, bg + 0.010f, 0.97f);
            }, border9Slice: 12);

            // 8. Gothic Bronze Button
            ButtonSprite = MakeSprite(96, 40, (u, v, px, py, w, h) =>
            {
                int ex = Mathf.Min(px, w - 1 - px);
                int ey = Mathf.Min(py, h - 1 - py);
                int edge = Mathf.Min(ex, ey);
                if (edge == 0) return new Color(0.01f, 0.01f, 0.015f, 0.98f);
                if (edge == 1) return new Color(0.72f, 0.59f, 0.34f, 0.88f);
                float body = Mathf.Lerp(0.08f, 0.17f, v);
                return new Color(body + 0.015f, body + 0.008f, body, 0.95f);
            }, border9Slice: 8);

            // 9. Soft Radial Glow
            SoftGlowSprite = MakeSprite(64, 64, (u, v, px, py, w, h) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.8f);
                return new Color(1f, 1f, 1f, a);
            });

            // 10. Essence Stone Gem Icon
            EssenceGemSprite = MakeSprite(48, 48, (u, v, px, py, w, h) =>
            {
                float cx = u - 0.5f;
                float cy = v - 0.5f;
                float oct = Mathf.Abs(cx) * 1.15f + Mathf.Abs(cy) * 0.85f;
                if (oct > 0.42f) return Color.clear;
                if (oct > 0.36f) return new Color(0.12f, 0.32f, 0.48f, 0.95f);
                float facet = (cx < 0f ? 0.15f : -0.10f) + (cy > 0f ? 0.18f : -0.08f);
                Color col = Color.Lerp(new Color(0.18f, 0.72f, 0.96f), new Color(0.72f, 0.96f, 1.0f), Mathf.Clamp01(0.45f + facet));
                if (Mathf.Abs(cx + 0.06f) < 0.08f && Mathf.Abs(cy - 0.08f) < 0.08f)
                    col = Color.Lerp(col, Color.white, 0.65f);
                col.a = 1f;
                return col;
            });

            // 11. Salvage Anvil Icon
            AnvilSalvageSprite = MakeSprite(48, 48, (u, v, px, py, w, h) =>
            {
                // Simple crisp anvil silhouette
                bool baseFoot = v >= 0.16f && v <= 0.28f && u >= 0.22f && u <= 0.78f;
                bool waist = v > 0.28f && v <= 0.48f && u >= 0.36f && u <= 0.64f;
                bool topBody = v > 0.48f && v <= 0.68f && u >= 0.20f && u <= 0.76f;
                bool horn = v > 0.56f && v <= 0.68f && u >= 0.10f && u < 0.22f && (v - 0.56f) <= (u - 0.10f) * 1.1f;
                if (!(baseFoot || waist || topBody || horn)) return Color.clear;
                float shade = Mathf.Lerp(0.45f, 0.92f, v);
                return new Color(0.88f * shade, 0.72f * shade, 0.42f * shade, 1f);
            });

            BuildSlotWatermarks();
        }

        public static Sprite GetSlotWatermark(EquipmentSlot slot)
        {
            EnsureInitialized();
            if (SlotWatermarks.TryGetValue(slot, out var s) && s != null) return s;

            Texture2D tex = Resources.Load<Texture2D>($"SlotIcons/Slot_{slot}");
            if (tex != null)
            {
                var relief = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                relief.hideFlags = HideFlags.DontUnloadUnusedAsset;
                SlotWatermarks[slot] = relief;
                return relief;
            }
            return null;
        }

        private static void BuildSlotWatermarks()
        {
            // Load high-detail 3D Blender engraved bronze relief watermarks first
            EquipmentSlot[] allSlots =
            {
                EquipmentSlot.Helm, EquipmentSlot.Amulet, EquipmentSlot.BodyArmor,
                EquipmentSlot.MainHand, EquipmentSlot.OffHand, EquipmentSlot.Gloves,
                EquipmentSlot.Boots, EquipmentSlot.Ring, EquipmentSlot.HealthFlask, EquipmentSlot.ManaFlask
            };
            bool loadedAll = true;
            for (int i = 0; i < allSlots.Length; i++)
            {
                Texture2D tex = Resources.Load<Texture2D>($"SlotIcons/Slot_{allSlots[i]}");
                if (tex != null)
                {
                    var relief = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    relief.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    SlotWatermarks[allSlots[i]] = relief;
                }
                else
                {
                    loadedAll = false;
                }
            }
            if (loadedAll) return;

            Color wm = new Color(0.66f, 0.58f, 0.44f, 0.22f);

            SlotWatermarks[EquipmentSlot.Helm] = MakeSprite(64, 64, (u, v, _, __, ___, ____) =>
            {
                float dx = Mathf.Abs(u - 0.5f);
                bool dome = (dx * dx * 2.2f + (v - 0.55f) * (v - 0.55f) * 1.6f) < 0.14f && v >= 0.24f;
                bool cheek = dx < 0.24f && dx > 0.08f && v >= 0.18f && v <= 0.50f;
                return (dome || cheek) ? wm : Color.clear;
            });

            SlotWatermarks[EquipmentSlot.BodyArmor] = MakeSprite(64, 64, (u, v, _, __, ___, ____) =>
            {
                float dx = Mathf.Abs(u - 0.5f);
                bool shoulders = v >= 0.62f && v <= 0.84f && dx <= 0.34f && !(v > 0.74f && dx < 0.12f);
                bool torso = v >= 0.20f && v < 0.62f && dx <= Mathf.Lerp(0.24f, 0.28f, (v - 0.20f) / 0.42f);
                return (shoulders || torso) ? wm : Color.clear;
            });

            SlotWatermarks[EquipmentSlot.MainHand] = MakeSprite(64, 64, (u, v, _, __, ___, ____) =>
            {
                float diag = Mathf.Abs((u - 0.2f) - (v - 0.2f));
                bool blade = diag < 0.055f && u >= 0.24f && u <= 0.80f && v >= 0.24f && v <= 0.80f;
                bool guard = Mathf.Abs((u - 0.33f) + (v - 0.33f)) < 0.05f && u >= 0.20f && u <= 0.46f;
                return (blade || guard) ? wm : Color.clear;
            });

            SlotWatermarks[EquipmentSlot.OffHand] = MakeSprite(64, 64, (u, v, _, __, ___, ____) =>
            {
                float dx = Mathf.Abs(u - 0.5f);
                bool shield = v >= 0.22f && v <= 0.80f && dx <= Mathf.Lerp(0.04f, 0.28f, Mathf.Clamp01((v - 0.18f) / 0.35f));
                return shield ? wm : Color.clear;
            });

            SlotWatermarks[EquipmentSlot.Gloves] = MakeSprite(64, 64, (u, v, _, __, ___, ____) =>
            {
                float dx = Mathf.Abs(u - 0.5f);
                bool palm = v >= 0.22f && v <= 0.58f && dx <= 0.20f;
                bool fingers = v > 0.58f && v <= 0.78f && dx <= 0.18f && (Mathf.Abs(u - 0.38f) < 0.04f || Mathf.Abs(u - 0.50f) < 0.04f || Mathf.Abs(u - 0.62f) < 0.04f);
                return (palm || fingers) ? wm : Color.clear;
            });

            SlotWatermarks[EquipmentSlot.Boots] = MakeSprite(64, 64, (u, v, _, __, ___, ____) =>
            {
                bool shaft = u >= 0.30f && u <= 0.54f && v >= 0.24f && v <= 0.78f;
                bool foot = u >= 0.30f && u <= 0.74f && v >= 0.22f && v <= 0.40f;
                return (shaft || foot) ? wm : Color.clear;
            });

            var ringWm = MakeSprite(64, 64, (u, v, _, __, ___, ____) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.48f));
                bool band = d >= 0.18f && d <= 0.30f;
                bool gem = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.74f)) <= 0.09f;
                return (band || gem) ? wm : Color.clear;
            });
            SlotWatermarks[EquipmentSlot.Ring] = ringWm;

            var flaskWm = MakeSprite(64, 64, (u, v, _, __, ___, ____) =>
            {
                float dx = Mathf.Abs(u - 0.5f);
                bool neck = dx <= 0.10f && v >= 0.60f && v <= 0.84f;
                bool bulb = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.38f)) <= 0.24f;
                return (neck || bulb) ? wm : Color.clear;
            });
            SlotWatermarks[EquipmentSlot.HealthFlask] = flaskWm;
            SlotWatermarks[EquipmentSlot.ManaFlask] = flaskWm;

            SlotWatermarks[EquipmentSlot.Amulet] = MakeSprite(64, 64, (u, v, _, __, ___, ____) =>
            {
                float dChain = Mathf.Abs(Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.64f)) - 0.24f);
                bool chain = dChain < 0.03f && v >= 0.44f;
                bool pend = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.32f)) <= 0.12f;
                return (chain || pend) ? wm : Color.clear;
            });
        }

        private delegate Color PixelEval(float u, float v, int px, int py, int w, int h);

        private static Sprite MakeSprite(int w, int h, PixelEval fn, int border9Slice = 0)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] cols = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    cols[y * w + x] = fn((float)x / (w - 1), v, x, y, w, h);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            Vector4 border = border9Slice > 0
                ? new Vector4(border9Slice, border9Slice, border9Slice, border9Slice)
                : Vector4.zero;
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }
    }
}
