using System.Collections;
using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SoloLeveling.Inventory
{
    public class WorldLootDrop : MonoBehaviour
    {
        public static readonly List<WorldLootDrop> ActiveDrops = new List<WorldLootDrop>();

        public ItemInstance item;
        public float spawnTime;
        public float despawnSeconds = 120f;

        private Transform _visualRoot;
        private Vector3 _landPos;
        private bool _hasLanded;
        private float _spinPhase;

        private static readonly Dictionary<ItemRarity, Material> BeamMaterials = new Dictionary<ItemRarity, Material>();
        private static readonly Dictionary<ItemRarity, Material> OrbMaterials = new Dictionary<ItemRarity, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveDrops.Clear();
            BeamMaterials.Clear();
            OrbMaterials.Clear();
        }

        public static void SpawnMonsterLoot(string monsterKind, int monsterLevel, bool isBoss, Vector3 origin)
        {
            SpawnMonsterLoot(monsterKind, monsterLevel, isBoss ? EnemyRankCategory.Boss : EnemyRankCategory.Normal, origin);
        }

        public static void SpawnMonsterLoot(string monsterKind, int monsterLevel, EnemyRankCategory rankCategory, Vector3 origin)
        {
            int worldTier = HunterStats.Instance != null ? HunterStats.Instance.worldTier : 1;
            List<ItemInstance> rolled = ItemDatabase.RollMonsterLoot(monsterKind, monsterLevel, rankCategory, worldTier);
            if (rolled == null || rolled.Count == 0) return;

            bool isBossLike = rankCategory >= EnemyRankCategory.MiniBoss;
            bool playedRare = false;
            for (int i = 0; i < rolled.Count; i++)
            {
                if (rolled[i] == null) continue;
                float angle = (i / (float)Mathf.Max(1, rolled.Count)) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f);
                float radius = Random.Range(0.75f, isBossLike ? 2.4f : 1.55f);
                Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                SpawnDrop(rolled[i], origin, origin + offset, playSound: false);
                if (rolled[i].rarity >= ItemRarity.Rare) playedRare = true;
            }

            if (ProceduralSFX.Instance != null)
            {
                ProceduralSFX.Instance.Play(playedRare ? "loot_rare" : "loot_drop", 0.06f);
            }
        }

        public static WorldLootDrop SpawnDrop(ItemInstance item, Vector3 origin, Vector3? targetPos = null, bool playSound = true, bool useExactTargetY = false)
        {
            if (item == null) return null;

            Vector3 land = targetPos ?? (origin + new Vector3(Random.Range(-0.9f, 0.9f), 0f, Random.Range(-0.9f, 0.9f)));
            land.y = (useExactTargetY && targetPos.HasValue)
                ? (targetPos.Value.y + 0.14f)
                : (SampleTerrainY(land.x, land.z, origin.y) + 0.14f);

            var go = new GameObject($"LootDrop_{item.GetDisplayName()}");
            go.transform.position = origin;

            var drop = go.AddComponent<WorldLootDrop>();
            drop.item = item;
            drop.spawnTime = Time.time;
            drop._landPos = land;
            drop._spinPhase = Random.Range(0f, 10f);
            drop.BuildVisuals();
            drop.StartCoroutine(drop.DropBounceRoutine(origin, land));

            if (playSound && ProceduralSFX.Instance != null)
            {
                ProceduralSFX.Instance.Play(item.rarity >= ItemRarity.Rare ? "loot_rare" : "loot_drop", 0.06f);
            }

            return drop;
        }

        private void OnEnable()
        {
            if (!ActiveDrops.Contains(this))
                ActiveDrops.Add(this);
        }

        private void OnDisable()
        {
            ActiveDrops.Remove(this);
        }

        private void Update()
        {
            if (Time.time - spawnTime > despawnSeconds)
            {
                Destroy(gameObject);
                return;
            }

            if (_visualRoot != null && _hasLanded)
            {
                float bob = Mathf.Sin((Time.time + _spinPhase) * 2.6f) * 0.07f;
                _visualRoot.localPosition = new Vector3(0f, 0.24f + bob, 0f);
                _visualRoot.Rotate(0f, 65f * Time.deltaTime, 0f, Space.Self);
            }
        }

        public bool TryPickUp()
        {
            if (item == null || InventoryManager.Instance == null) return false;
            if (!InventoryManager.Instance.TryAddItem(item)) return false;

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("pickup", 0.06f);

            Color col = ItemRarityPalette.GetTextColor(item.rarity);
            FloatingTextManager.SpawnText(transform.position + Vector3.up * 0.9f, $"+ {item.GetDisplayName()}", col, 22);
            Destroy(gameObject);
            return true;
        }

        private void BuildVisuals()
        {
            var root = new GameObject("Visual");
            root.transform.SetParent(transform, false);
            _visualRoot = root.transform;
            _visualRoot.localPosition = new Vector3(0f, 0.24f, 0f);

            GameObject fbxMesh = TryInstantiateBlenderLootMesh(item);
            if (fbxMesh != null)
            {
                fbxMesh.transform.SetParent(_visualRoot, false);
                fbxMesh.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                fbxMesh.transform.localRotation = Quaternion.Euler(22f, 0f, 18f);
                fbxMesh.transform.localScale = Vector3.one * 0.55f;
            }
            else
            {
                // Faceted Loot Crystal / Relic Mesh
                var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
                core.name = "LootCrystal";
                Destroy(core.GetComponent<Collider>());
                core.transform.SetParent(_visualRoot, false);
                core.transform.localRotation = Quaternion.Euler(35f, 45f, 20f);
                float sz = item.rarity >= ItemRarity.Unique ? 0.30f : (item.rarity >= ItemRarity.Rare ? 0.25f : 0.20f);
                core.transform.localScale = new Vector3(sz, sz * 1.35f, sz);
                var coreRend = core.GetComponent<Renderer>();
                if (coreRend != null) coreRend.sharedMaterial = GetOrbMaterial(item.rarity);
            }

            // Ground Ring Glow
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "GroundHalo";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            ring.transform.localScale = new Vector3(0.68f, 0.01f, 0.68f);
            var ringRend = ring.GetComponent<Renderer>();
            if (ringRend != null) ringRend.sharedMaterial = GetBeamMaterial(item.rarity);

            // Vertical PoE2 Loot Light Beam (subtle for Magic, radiant for Rare/Unique/Mythic)
            if (item.rarity >= ItemRarity.Magic)
            {
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beam.name = "LootBeam";
                Destroy(beam.GetComponent<Collider>());
                beam.transform.SetParent(transform, false);
                float beamHeight = item.rarity >= ItemRarity.Unique ? 2.6f : (item.rarity == ItemRarity.Rare ? 1.85f : 1.05f);
                float beamWidth = item.rarity >= ItemRarity.Unique ? 0.14f : 0.09f;
                beam.transform.localPosition = new Vector3(0f, beamHeight * 0.5f, 0f);
                beam.transform.localScale = new Vector3(beamWidth, beamHeight * 0.5f, beamWidth);
                var beamRend = beam.GetComponent<Renderer>();
                if (beamRend != null)
                {
                    beamRend.sharedMaterial = GetBeamMaterial(item.rarity);
                    beamRend.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private static GameObject TryInstantiateBlenderLootMesh(ItemInstance it)
        {
            var def = it?.GetDefinition();
            if (def == null) return null;

            string resPath = null;
            switch (def.visualArchetype)
            {
                case ItemVisualArchetype.WarAxe: resPath = "LootMeshes/Weapon_WarAxe_Drop"; break;
                case ItemVisualArchetype.Greataxe: resPath = "LootMeshes/Weapon_Greataxe_Drop"; break;
                case ItemVisualArchetype.Broadsword: resPath = "LootMeshes/Weapon_Broadsword_Drop"; break;
                case ItemVisualArchetype.RecurveBow: resPath = "LootMeshes/Weapon_RecurveBow_Drop"; break;
                case ItemVisualArchetype.Longbow: resPath = "LootMeshes/Weapon_Longbow_Drop"; break;
                case ItemVisualArchetype.Shuriken:
                case ItemVisualArchetype.TwinBlades: resPath = "LootMeshes/Weapon_Shuriken_Drop"; break;
                case ItemVisualArchetype.TowerShield: resPath = "LootMeshes/Armor_TowerShield_Drop"; break;
                case ItemVisualArchetype.PlateArmor:
                case ItemVisualArchetype.LeatherJerkin:
                case ItemVisualArchetype.ShadowShroud: resPath = "LootMeshes/Armor_Plate_Drop"; break;
                case ItemVisualArchetype.PlateHelm:
                case ItemVisualArchetype.MonarchCrown: resPath = "LootMeshes/Armor_PlateHelm_Drop"; break;
            }
            if (string.IsNullOrEmpty(resPath)) return null;
            GameObject prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) return null;
            return Instantiate(prefab);
        }

        private IEnumerator DropBounceRoutine(Vector3 start, Vector3 end)
        {
            float dur = 0.36f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                Vector3 pos = Vector3.Lerp(start, end, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * 0.95f;
                transform.position = pos;
                yield return null;
            }
            transform.position = end;
            _hasLanded = true;
        }

        private static float SampleTerrainY(float x, float z, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(x, fallbackY + 12f, z), Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.CompareTag("Player"))
                    return hit.point.y;
            }
            return WorldHeightField.GetHeight(x, z);
        }

        private static Material GetOrbMaterial(ItemRarity rarity)
        {
            if (OrbMaterials.TryGetValue(rarity, out var m) && m != null) return m;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(sh);
            Color c = ItemRarityPalette.GetTextColor(rarity);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * (rarity >= ItemRarity.Unique ? 3.2f : 1.9f));
            }
            OrbMaterials[rarity] = m;
            return m;
        }

        private static Material GetBeamMaterial(ItemRarity rarity)
        {
            if (BeamMaterials.TryGetValue(rarity, out var m) && m != null) return m;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(sh);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)RenderQueue.Transparent;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            Color c = ItemRarityPalette.GetTextColor(rarity);
            c.a = rarity >= ItemRarity.Unique ? 0.42f : (rarity == ItemRarity.Rare ? 0.32f : 0.20f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", ItemRarityPalette.GetTextColor(rarity) * 1.6f);
            }
            BeamMaterials[rarity] = m;
            return m;
        }
    }

    public class WorldLootOverlay : MonoBehaviour
    {
        private const float HiDpiScale = 0.3333333f;
        private const float PickupRange = 4.2f;
        private const float LabelVisibleRange = 36f;

        private Transform _canvasTransform;
        private Font _font;
        private Sprite _labelBgSprite;
        private RectTransform _overlayRoot;
        private readonly List<LabelWidget> _pool = new List<LabelWidget>();

        private class LabelWidget
        {
            public RectTransform root;
            public Image bgImg;
            public Image stripeImg;
            public Text labelText;
            public Button button;
            public WorldLootDrop boundDrop;
        }

        public void Initialize(Transform canvasTransform, Font font)
        {
            _canvasTransform = canvasTransform;
            _font = font;
            PoE2InventoryArt.EnsureInitialized();
            _labelBgSprite = PoE2InventoryArt.TooltipFrameSprite;

            var go = new GameObject("WorldLootLabelOverlay");
            go.transform.SetParent(_canvasTransform, false);
            go.transform.SetAsFirstSibling(); // Behind modal panels
            _overlayRoot = go.AddComponent<RectTransform>();
            _overlayRoot.anchorMin = Vector2.zero;
            _overlayRoot.anchorMax = Vector2.one;
            _overlayRoot.offsetMin = Vector2.zero;
            _overlayRoot.offsetMax = Vector2.zero;
        }

        private void Update()
        {
            if (_overlayRoot == null) return;

            var drops = WorldLootDrop.ActiveDrops;
            Camera cam = Camera.main;
            Transform player = HunterController.Instance != null ? HunterController.Instance.transform : null;

            bool hideOverlay = SystemUI.Instance != null && (SystemUI.Instance.IsCharacterSelectOpen || SystemUI.Instance.IsSkillTreeOpen);
            if (hideOverlay || cam == null || drops.Count == 0)
            {
                HideUnusedFrom(0);
                return;
            }

            // Find closest loot drop within pickup range for [E] prompt
            WorldLootDrop nearestDrop = null;
            float nearestDist = float.MaxValue;
            var visibleDrops = new List<(WorldLootDrop drop, Vector2 screenPos, float dist)>();

            for (int i = 0; i < drops.Count; i++)
            {
                WorldLootDrop d = drops[i];
                if (d == null || d.item == null) continue;

                float dist = player != null ? Vector3.Distance(player.position, d.transform.position) : 0f;
                if (dist > LabelVisibleRange) continue;

                if (dist <= PickupRange && dist < nearestDist)
                {
                    nearestDist = dist;
                    nearestDrop = d;
                }

                Vector3 sp = cam.WorldToScreenPoint(d.transform.position + Vector3.up * 0.78f);
                if (sp.z > 0.3f)
                {
                    visibleDrops.Add((d, new Vector2(sp.x, sp.y), dist));
                }
            }

            // Sort bottom-to-top so vertical de-overlap stacks cleanly upward
            visibleDrops.Sort((a, b) => a.screenPos.y.CompareTo(b.screenPos.y));
            var placedRects = new List<Rect>(visibleDrops.Count);

            float scaleY = Screen.height / 1080f;
            if (scaleY <= 0.01f) scaleY = 1f;
            float labelH = 26f * scaleY;

            for (int i = 0; i < visibleDrops.Count; i++)
            {
                var entry = visibleDrops[i];
                LabelWidget w = GetOrCreateWidget(i);
                w.boundDrop = entry.drop;
                w.root.gameObject.SetActive(true);

                ItemInstance it = entry.drop.item;
                bool isNearest = entry.drop == nearestDrop;
                string stackStr = it.stackCount > 1 ? $" x{it.stackCount}" : "";
                string prefix = isNearest ? "[E] " : "";
                string textStr = $"{prefix}{it.GetDisplayName()}{stackStr}";
                w.labelText.text = textStr;
                w.labelText.color = ItemRarityPalette.GetTextColor(it.rarity);

                float estWidth = Mathf.Clamp(textStr.Length * 7.6f + 26f, 118f, 320f);
                w.root.sizeDelta = new Vector2(estWidth, 24f);

                Color border = isNearest ? new Color(1f, 0.88f, 0.44f, 1f) : ItemRarityPalette.GetBorderColor(it.rarity);
                Color bg = ItemRarityPalette.GetGroundLabelBg(it.rarity);
                w.bgImg.color = Color.Lerp(bg, border, 0.25f);
                w.stripeImg.color = border;

                // De-overlap screen position
                Vector2 pos = entry.screenPos;
                float worldW = estWidth * scaleY;
                for (int tries = 0; tries < 8; tries++)
                {
                    Rect r = new Rect(pos.x - worldW * 0.5f, pos.y - labelH * 0.5f, worldW, labelH + 3f * scaleY);
                    bool collides = false;
                    for (int p = 0; p < placedRects.Count; p++)
                    {
                        if (r.Overlaps(placedRects[p]))
                        {
                            pos.y = placedRects[p].yMax + labelH * 0.5f + 3f * scaleY;
                            collides = true;
                            break;
                        }
                    }
                    if (!collides) break;
                }

                placedRects.Add(new Rect(pos.x - worldW * 0.5f, pos.y - labelH * 0.5f, worldW, labelH + 3f * scaleY));
                w.root.position = pos;
            }

            HideUnusedFrom(visibleDrops.Count);

            // Handle [E] pickup when near ground loot (even while walking around in 3rd person!)
            if (nearestDrop != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                if (SystemUI.Instance == null || !SystemUI.Instance.IsBlockingCameraRotation)
                {
                    nearestDrop.TryPickUp();
                }
            }
        }

        private LabelWidget GetOrCreateWidget(int idx)
        {
            while (_pool.Count <= idx)
            {
                var go = new GameObject($"LootLabel_{_pool.Count}");
                go.transform.SetParent(_overlayRoot, false);
                var rect = go.AddComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(180f, 24f);

                var bg = go.AddComponent<Image>();
                bg.sprite = _labelBgSprite;
                bg.type = Image.Type.Sliced;

                var stripeGo = new GameObject("RarityStripe");
                stripeGo.transform.SetParent(rect, false);
                var sRect = stripeGo.AddComponent<RectTransform>();
                sRect.anchorMin = new Vector2(0f, 0f);
                sRect.anchorMax = new Vector2(0f, 1f);
                sRect.pivot = new Vector2(0f, 0.5f);
                sRect.anchoredPosition = new Vector2(2f, 0f);
                sRect.sizeDelta = new Vector2(3f, -4f);
                var stripe = stripeGo.AddComponent<Image>();
                stripe.raycastTarget = false;

                var txtGo = new GameObject("Text");
                txtGo.transform.SetParent(rect, false);
                var tRect = txtGo.AddComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero;
                tRect.anchorMax = Vector2.one;
                tRect.offsetMin = Vector2.zero;
                tRect.offsetMax = Vector2.zero;
                tRect.localScale = Vector3.one * HiDpiScale;
                // Expand sizeDelta so 3x scale fits cleanly
                tRect.anchorMin = new Vector2(0.5f, 0.5f);
                tRect.anchorMax = new Vector2(0.5f, 0.5f);
                tRect.sizeDelta = new Vector2(320f * 3f, 24f * 3f);

                var txt = txtGo.AddComponent<Text>();
                txt.font = _font;
                txt.fontSize = 11 * 3;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.fontStyle = FontStyle.Bold;
                txt.raycastTarget = false;
                var ol = txtGo.AddComponent<Outline>();
                ol.effectColor = new Color(0f, 0f, 0f, 0.92f);
                ol.effectDistance = new Vector2(2f, -2f);

                var btn = go.AddComponent<Button>();
                btn.targetGraphic = bg;
                var widget = new LabelWidget
                {
                    root = rect,
                    bgImg = bg,
                    stripeImg = stripe,
                    labelText = txt,
                    button = btn
                };
                btn.onClick.AddListener(() =>
                {
                    if (widget.boundDrop == null) return;
                    Transform p = HunterController.Instance != null ? HunterController.Instance.transform : null;
                    if (p == null || Vector3.Distance(p.position, widget.boundDrop.transform.position) <= 8.5f)
                    {
                        widget.boundDrop.TryPickUp();
                    }
                    else
                    {
                        HunterStats.Instance?.NotifySystem("Move closer to pick up this item!");
                    }
                });

                _pool.Add(widget);
            }
            return _pool[idx];
        }

        private void HideUnusedFrom(int startIdx)
        {
            for (int i = startIdx; i < _pool.Count; i++)
            {
                if (_pool[i].root != null && _pool[i].root.gameObject.activeSelf)
                {
                    _pool[i].boundDrop = null;
                    _pool[i].root.gameObject.SetActive(false);
                }
            }
        }
    }
}
