using System.Collections.Generic;
using UnityEngine;

namespace SoloLeveling.Inventory
{
    public static class ItemIconGenerator
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> BlenderSpriteCache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Cache.Clear();
            BlenderSpriteCache.Clear();
        }

        public static Sprite GetIcon(ItemInstance item)
        {
            if (item == null) return null;
            var def = item.GetDefinition();
            if (def == null) return null;
            if (def.customIconOverride != null) return def.customIconOverride;

            Sprite blenderSprite = TryLoadBlenderIcon(def.visualArchetype);
            if (blenderSprite != null) return blenderSprite;

            string key = $"{(int)def.visualArchetype}_{(int)item.rarity}_{def.gridWidth}x{def.gridHeight}";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            int w = def.gridWidth * 56;
            int h = def.gridHeight * 56;
            Sprite created = RenderFallbackIcon(def.visualArchetype, item.rarity, w, h);
            Cache[key] = created;
            return created;
        }

        private static Sprite TryLoadBlenderIcon(ItemVisualArchetype arch)
        {
            string resName = arch.ToString();
            if (BlenderSpriteCache.TryGetValue(resName, out var cached) && cached != null)
                return cached;

            // Try direct Sprite load first, then Texture2D -> Sprite.Create (works regardless of TextureImporterType)
            Sprite sp = Resources.Load<Sprite>($"ItemIcons/{resName}");
            if (sp != null)
            {
                BlenderSpriteCache[resName] = sp;
                return sp;
            }

            Texture2D tex = Resources.Load<Texture2D>($"ItemIcons/{resName}");
            if (tex != null)
            {
                sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
                BlenderSpriteCache[resName] = sp;
                return sp;
            }

            return null;
        }

        private static Sprite RenderFallbackIcon(ItemVisualArchetype arch, ItemRarity rarity, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color accent = ItemRarityPalette.GetTextColor(rarity);
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / Mathf.Max(1, h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / Mathf.Max(1, w - 1);
                    float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));
                    pixels[y * w + x] = d < 0.34f ? accent : Color.clear;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
