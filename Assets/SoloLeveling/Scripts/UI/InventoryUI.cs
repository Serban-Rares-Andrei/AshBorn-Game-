using System;
using System.Collections.Generic;
using System.Text;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoloLeveling.Inventory
{
    public class InventoryUI : MonoBehaviour
    {
        public static InventoryUI Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private const float HiDpiScale = 0.3333333f;
        private const float PanelWidth = 776f;
        private const float PanelHeight = 918f;
        private const float GridCellSize = 58f;
        private const float GridOriginX = 40f;
        private const float GridOriginY = -572f;

        private Font _font;
        private Transform _canvasTransform;
        private RectTransform _panelRect;
        private CanvasGroup _panelGroup;

        private Text _headerTitleText;
        private Text _statsStripText;
        private Text _classBadgeText;

        // Paperdoll Equipment Slots
        private readonly Dictionary<EquipmentSlot, EquipSlotWidget> _equipWidgets = new Dictionary<EquipmentSlot, EquipSlotWidget>();

        // 12x5 Grid
        private RectTransform _gridRoot;
        private RectTransform _gridHighlightLayer;
        private RectTransform _gridItemsLayer;
        private readonly Image[,] _cellHighlights = new Image[InventoryManager.GridWidth, InventoryManager.GridHeight];
        private readonly List<GameObject> _spawnedGridItemGos = new List<GameObject>();

        // Held / Dragged Item Cursor Ghost
        private RectTransform _dragGhostRect;
        private Image _dragGhostTileBg;
        private Image _dragGhostIcon;
        private Text _dragGhostStackText;

        private ItemInstance _heldItem;
        private EquipmentSlot _heldSourceEquipSlot = EquipmentSlot.None;
        private int _heldOrigGridX = -1;
        private int _heldOrigGridY = -1;
        private bool _isDraggingByHold;
        private float _pickupTime;
        private Vector2 _pickupPointerPos;

        // Hover Tooltip
        private RectTransform _tooltipRect;
        private Image _tooltipBorderImg;
        private Image _tooltipHeaderBand;
        private Text _tooltipTitleText;
        private Text _tooltipSubText;
        private Text _tooltipBodyText;
        private Text _tooltipCompareText;
        private Text _tooltipFooterText;

        private ItemInstance _hoveredItem;
        private EquipmentSlot _hoveredEquipSlot = EquipmentSlot.None;
        private EquipmentSlot _hoveredEmptyEquipSlot = EquipmentSlot.None;

        private float _openBlend;
        private bool _isOpen;
        private bool _subscribed;

        public bool IsOpen => _isOpen;

        private class EquipSlotWidget
        {
            public EquipmentSlot slot;
            public RectTransform root;
            public Image frameImg;
            public Image glowImg;
            public Image watermarkImg;
            public Image itemTileImg;
            public Image itemIconImg;
            public Text labelText;
            public Text chargeBadgeText;
        }

        private void Awake()
        {
            Instance = this;
        }

        public void Initialize(Transform canvasTransform, Font font)
        {
            _canvasTransform = canvasTransform;
            _font = font;
            PoE2InventoryArt.EnsureInitialized();

            BuildRightSidePanel();
            BuildTooltip();
            BuildDragGhost();

            _panelRect.gameObject.SetActive(false);
            _isOpen = false;
            EnsureSubscribed();
        }

        private void Start()
        {
            EnsureSubscribed();
        }

        private void EnsureSubscribed()
        {
            if (_subscribed) return;
            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.OnInventoryChanged += RefreshView;
                _subscribed = true;
            }
            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.OnStatsChanged += RefreshStatsHeader;
            }
        }

        private void OnDestroy()
        {
            if (InventoryManager.Instance != null)
                InventoryManager.Instance.OnInventoryChanged -= RefreshView;
            if (HunterStats.Instance != null)
                HunterStats.Instance.OnStatsChanged -= RefreshStatsHeader;
        }

        public void SetOpen(bool open)
        {
            if (_panelRect == null) return;
            EnsureSubscribed();
            _isOpen = open;

            if (open)
            {
                _panelRect.gameObject.SetActive(true);
                _openBlend = 0f;
                RefreshView();
            }
            else
            {
                CancelHeldItemToOrigin();
                HideTooltip();
                _panelRect.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (!_isOpen) return;

            float dt = Time.unscaledDeltaTime;

            // Smooth right-edge slide-in
            if (_openBlend < 1f)
            {
                _openBlend = Mathf.MoveTowards(_openBlend, 1f, dt * 6.5f);
                float eased = Mathf.SmoothStep(0f, 1f, _openBlend);
                if (_panelGroup != null) _panelGroup.alpha = eased;
                if (_panelRect != null)
                {
                    _panelRect.anchoredPosition = new Vector2(Mathf.Lerp(90f, -16f, eased), 0f);
                }
            }

            UpdateHeldItemInteraction();
            UpdateTooltipPosition();
        }

        // ==================== UI CONSTRUCTION ====================

        private void BuildRightSidePanel()
        {
            var panelGo = new GameObject("PoE2InventoryPanel");
            panelGo.transform.SetParent(_canvasTransform, false);
            _panelRect = panelGo.AddComponent<RectTransform>();
            _panelRect.anchorMin = new Vector2(1f, 0.5f);
            _panelRect.anchorMax = new Vector2(1f, 0.5f);
            _panelRect.pivot = new Vector2(1f, 0.5f);
            _panelRect.anchoredPosition = new Vector2(-16f, 0f);
            _panelRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);

            _panelGroup = panelGo.AddComponent<CanvasGroup>();
            var bgImg = panelGo.AddComponent<Image>();
            bgImg.sprite = PoE2InventoryArt.MainPanelSprite;
            bgImg.type = Image.Type.Sliced;

            // 1. Header Bar
            var header = CreateRect(_panelRect, "HeaderPlate", new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -14), new Vector2(PanelWidth - 36f, 54f));
            var hImg = header.gameObject.AddComponent<Image>();
            hImg.sprite = PoE2InventoryArt.HeaderBannerSprite;
            hImg.type = Image.Type.Sliced;

            _headerTitleText = CreateCrispText(header, "Title", "HUNTER INVENTORY", 15, TextAnchor.MiddleLeft,
                new Vector2(16, -6), new Vector2(310, 24), new Color(0.94f, 0.80f, 0.46f), FontStyle.Bold);
            AddOutline(_headerTitleText);

            _classBadgeText = CreateCrispText(header, "ClassBadge", "KNIGHT  ·  LV. 1", 10, TextAnchor.MiddleLeft,
                new Vector2(16, -30), new Vector2(280, 16), new Color(0.76f, 0.74f, 0.70f), FontStyle.Bold);

            _statsStripText = CreateCrispText(header, "StatsStrip", "", 10, TextAnchor.MiddleRight,
                new Vector2(270, -8), new Vector2(PanelWidth - 364f, 38), new Color(0.90f, 0.86f, 0.76f));

            CreateGothicButton(header, "CloseBtn", "✕", new Vector2(PanelWidth - 78f, -11f), new Vector2(32, 32), () =>
            {
                SystemUI.Instance?.ToggleInventory();
            }, 13);

            // Divider 1
            CreateOrnamentDivider(_panelRect, "DivTop", -74f);

            // 2. Upper Paperdoll Section
            BuildEquipmentPaperdoll();

            // Divider 2
            CreateOrnamentDivider(_panelRect, "DivMid", -554f);

            // 3. Lower 12x5 Tetris Grid
            BuildInventoryGrid();

            // 4. Clean subtle controls hint line
            CreateCrispText(_panelRect, "ControlsHint", "[LMB] Move   ·   [RMB] Equip / Use   ·   [Shift+RMB] Salvage   ·   Drop outside to throw   ·   [I] Close",
                9, TextAnchor.MiddleCenter, new Vector2(36, -878), new Vector2(PanelWidth - 72f, 20), new Color(0.62f, 0.60f, 0.54f, 0.88f));
        }

        private void BuildEquipmentPaperdoll()
        {
            var dollRoot = CreateRect(_panelRect, "EquipmentPaperdoll", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -80), new Vector2(PanelWidth, 470));

            // Subtle sacred backdrop halo behind chest/paperdoll
            var haloRect = CreateRect(dollRoot, "DollHalo", new Vector2(0, 1), new Vector2(0, 1), new Vector2(PanelWidth * 0.5f - 170f, -45f), new Vector2(340, 340));
            var haloImg = haloRect.gameObject.AddComponent<Image>();
            haloImg.sprite = PoE2InventoryArt.SoftGlowSprite;
            haloImg.color = new Color(0.62f, 0.48f, 0.24f, 0.08f);
            haloImg.raycastTarget = false;

            // Stylized PoE2 Slot Coordinates (NO Belt, 1 Ring, 1 Amulet, + HP Flask & MP Flask slots)
            CreateEquipSlot(dollRoot, EquipmentSlot.Helm, "HELM", new Vector2(334, -10), new Vector2(108, 108));
            CreateEquipSlot(dollRoot, EquipmentSlot.Ring, "RING", new Vector2(256, -60), new Vector2(58, 58));
            CreateEquipSlot(dollRoot, EquipmentSlot.Amulet, "AMULET", new Vector2(462, -60), new Vector2(58, 58));

            CreateEquipSlot(dollRoot, EquipmentSlot.MainHand, "WEAPON", new Vector2(132, -110), new Vector2(116, 174));
            CreateEquipSlot(dollRoot, EquipmentSlot.BodyArmor, "ARMOR", new Vector2(330, -130), new Vector2(116, 174));
            CreateEquipSlot(dollRoot, EquipmentSlot.OffHand, "OFF-HAND", new Vector2(528, -110), new Vector2(116, 174));

            CreateEquipSlot(dollRoot, EquipmentSlot.Gloves, "GLOVES", new Vector2(140, -314), new Vector2(108, 108));
            CreateEquipSlot(dollRoot, EquipmentSlot.HealthFlask, "HP [1]", new Vector2(318, -318), new Vector2(64, 104));
            CreateEquipSlot(dollRoot, EquipmentSlot.ManaFlask, "MP [2]", new Vector2(394, -318), new Vector2(64, 104));
            CreateEquipSlot(dollRoot, EquipmentSlot.Boots, "BOOTS", new Vector2(528, -314), new Vector2(108, 108));

            // Subtle instructions under flasks
            CreateCrispText(dollRoot, "DollHint", "Drag & Drop Gear  ·  [1] HP Flask   [2] MP Flask   ·   Right-Click Quick Action", 10, TextAnchor.MiddleCenter,
                new Vector2(170, -442), new Vector2(436, 18), new Color(0.66f, 0.62f, 0.54f, 0.85f));
        }

        private void CreateEquipSlot(Transform parent, EquipmentSlot slot, string label, Vector2 pos, Vector2 size)
        {
            var root = CreateRect(parent, $"Slot_{slot}", new Vector2(0, 1), new Vector2(0, 1), pos, size);
            var frame = root.gameObject.AddComponent<Image>();
            frame.sprite = PoE2InventoryArt.EquipSlotSprite;
            frame.type = Image.Type.Sliced;

            var glowGo = new GameObject("RarityGlow");
            glowGo.transform.SetParent(root, false);
            var glowRect = glowGo.AddComponent<RectTransform>();
            glowRect.anchorMin = Vector2.zero;
            glowRect.anchorMax = Vector2.one;
            glowRect.offsetMin = new Vector2(3, 3);
            glowRect.offsetMax = new Vector2(-3, -3);
            var glowImg = glowGo.AddComponent<Image>();
            glowImg.sprite = PoE2InventoryArt.SoftGlowSprite;
            glowImg.color = Color.clear;
            glowImg.raycastTarget = false;

            var wmGo = new GameObject("Watermark");
            wmGo.transform.SetParent(root, false);
            var wmRect = wmGo.AddComponent<RectTransform>();
            wmRect.anchorMin = new Vector2(0.5f, 0.5f);
            wmRect.anchorMax = new Vector2(0.5f, 0.5f);
            wmRect.sizeDelta = new Vector2(size.x * 0.78f, size.y * 0.78f);
            var wmImg = wmGo.AddComponent<Image>();
            wmImg.sprite = PoE2InventoryArt.GetSlotWatermark(slot);
            wmImg.color = new Color(0.95f, 0.88f, 0.72f, 0.36f);
            wmImg.preserveAspect = true;
            wmImg.raycastTarget = false;

            var tileGo = new GameObject("ItemTile");
            tileGo.transform.SetParent(root, false);
            var tileRect = tileGo.AddComponent<RectTransform>();
            tileRect.anchorMin = Vector2.zero;
            tileRect.anchorMax = Vector2.one;
            tileRect.offsetMin = new Vector2(4, 4);
            tileRect.offsetMax = new Vector2(-4, -4);
            var tileImg = tileGo.AddComponent<Image>();
            tileImg.sprite = PoE2InventoryArt.ItemTileSprite;
            tileImg.type = Image.Type.Sliced;
            tileImg.color = Color.clear;
            tileImg.raycastTarget = false;

            var iconGo = new GameObject("ItemIcon");
            iconGo.transform.SetParent(root, false);
            var iconRect = iconGo.AddComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(6, 6);
            iconRect.offsetMax = new Vector2(-6, -6);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.enabled = false;
            iconImg.raycastTarget = false;

            var lbl = CreateCrispText(root, "SlotLabel", label, 8, TextAnchor.LowerCenter,
                new Vector2(2, -(size.y - 16f)), new Vector2(size.x - 4, 13), new Color(0.62f, 0.56f, 0.44f, 0.75f), FontStyle.Bold);
            lbl.raycastTarget = false;

            Text chargeBadge = null;
            if (slot == EquipmentSlot.HealthFlask || slot == EquipmentSlot.ManaFlask)
            {
                chargeBadge = CreateCrispText(root, "ChargeBadge", "", 9, TextAnchor.LowerRight,
                    new Vector2(2, -(size.y - 18f)), new Vector2(size.x - 6, 15), Color.white, FontStyle.Bold);
                chargeBadge.raycastTarget = false;
                AddOutline(chargeBadge);
            }

            var hook = root.gameObject.AddComponent<EquipSlotPointerHook>();
            hook.owner = this;
            hook.slot = slot;

            _equipWidgets[slot] = new EquipSlotWidget
            {
                slot = slot,
                root = root,
                frameImg = frame,
                glowImg = glowImg,
                watermarkImg = wmImg,
                itemTileImg = tileImg,
                itemIconImg = iconImg,
                labelText = lbl,
                chargeBadgeText = chargeBadge
            };
        }

        private void BuildInventoryGrid()
        {
            float totalW = InventoryManager.GridWidth * GridCellSize;
            float totalH = InventoryManager.GridHeight * GridCellSize;

            _gridRoot = CreateRect(_panelRect, "InventoryGrid", new Vector2(0, 1), new Vector2(0, 1), new Vector2(GridOriginX, GridOriginY), new Vector2(totalW, totalH));

            // Background tiles
            for (int y = 0; y < InventoryManager.GridHeight; y++)
            {
                for (int x = 0; x < InventoryManager.GridWidth; x++)
                {
                    var cell = CreateRect(_gridRoot, $"Cell_{x}_{y}", new Vector2(0, 1), new Vector2(0, 1),
                        new Vector2(x * GridCellSize, -y * GridCellSize), new Vector2(GridCellSize, GridCellSize));
                    var cImg = cell.gameObject.AddComponent<Image>();
                    cImg.sprite = PoE2InventoryArt.GridCellSprite;
                    cImg.type = Image.Type.Sliced;

                    var hook = cell.gameObject.AddComponent<GridCellPointerHook>();
                    hook.owner = this;
                    hook.gx = x;
                    hook.gy = y;
                }
            }

            // Placement highlight layer
            _gridHighlightLayer = CreateRect(_gridRoot, "HighlightLayer", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(totalW, totalH));
            for (int y = 0; y < InventoryManager.GridHeight; y++)
            {
                for (int x = 0; x < InventoryManager.GridWidth; x++)
                {
                    var hl = CreateRect(_gridHighlightLayer, $"HL_{x}_{y}", new Vector2(0, 1), new Vector2(0, 1),
                        new Vector2(x * GridCellSize + 2f, -y * GridCellSize - 2f), new Vector2(GridCellSize - 4f, GridCellSize - 4f));
                    var hImg = hl.gameObject.AddComponent<Image>();
                    hImg.color = Color.clear;
                    hImg.raycastTarget = false;
                    _cellHighlights[x, y] = hImg;
                }
            }

            // Items Layer
            _gridItemsLayer = CreateRect(_gridRoot, "ItemsLayer", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(totalW, totalH));
        }

        private void BuildTooltip()
        {
            var tipGo = new GameObject("PoE2ItemTooltip");
            tipGo.transform.SetParent(_canvasTransform, false);
            _tooltipRect = tipGo.AddComponent<RectTransform>();
            _tooltipRect.anchorMin = new Vector2(0f, 0f);
            _tooltipRect.anchorMax = new Vector2(0f, 0f);
            _tooltipRect.pivot = new Vector2(1f, 1f);
            _tooltipRect.sizeDelta = new Vector2(360f, 300f);

            _tooltipBorderImg = tipGo.AddComponent<Image>();
            _tooltipBorderImg.sprite = PoE2InventoryArt.TooltipFrameSprite;
            _tooltipBorderImg.type = Image.Type.Sliced;
            _tooltipBorderImg.raycastTarget = false;

            var bandRect = CreateRect(_tooltipRect, "HeaderBand", new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -4), new Vector2(-8, 52));
            bandRect.offsetMin = new Vector2(4, -56);
            bandRect.offsetMax = new Vector2(-4, -4);
            _tooltipHeaderBand = bandRect.gameObject.AddComponent<Image>();
            _tooltipHeaderBand.color = new Color(0.18f, 0.14f, 0.08f, 0.92f);
            _tooltipHeaderBand.raycastTarget = false;

            _tooltipTitleText = CreateCrispText(bandRect, "Title", "", 14, TextAnchor.MiddleCenter, new Vector2(8, -4), new Vector2(336, 24), Color.white, FontStyle.Bold);
            _tooltipTitleText.raycastTarget = false;
            AddOutline(_tooltipTitleText);

            _tooltipSubText = CreateCrispText(bandRect, "Sub", "", 10, TextAnchor.MiddleCenter, new Vector2(8, -28), new Vector2(336, 18), Color.white);
            _tooltipSubText.raycastTarget = false;

            _tooltipBodyText = CreateCrispText(_tooltipRect, "Body", "", 11, TextAnchor.UpperCenter, new Vector2(16, -64), new Vector2(328, 220), new Color(0.86f, 0.88f, 0.94f));
            _tooltipBodyText.raycastTarget = false;
            _tooltipBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            _tooltipBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;

            _tooltipCompareText = CreateCrispText(_tooltipRect, "Compare", "", 10, TextAnchor.UpperCenter, new Vector2(16, -240), new Vector2(328, 60), new Color(0.82f, 0.82f, 0.78f));
            _tooltipCompareText.raycastTarget = false;
            _tooltipCompareText.verticalOverflow = VerticalWrapMode.Overflow;
            _tooltipCompareText.horizontalOverflow = HorizontalWrapMode.Wrap;

            _tooltipFooterText = CreateCrispText(_tooltipRect, "Footer", "", 9, TextAnchor.LowerCenter, new Vector2(12, -280), new Vector2(336, 18), new Color(0.60f, 0.58f, 0.52f));
            _tooltipFooterText.raycastTarget = false;

            tipGo.SetActive(false);
        }

        private void BuildDragGhost()
        {
            var go = new GameObject("PoE2DragGhost");
            go.transform.SetParent(_canvasTransform, false);
            _dragGhostRect = go.AddComponent<RectTransform>();
            _dragGhostRect.anchorMin = new Vector2(0, 0);
            _dragGhostRect.anchorMax = new Vector2(0, 0);
            _dragGhostRect.pivot = new Vector2(0.5f, 0.5f);

            _dragGhostTileBg = go.AddComponent<Image>();
            _dragGhostTileBg.sprite = PoE2InventoryArt.ItemTileSprite;
            _dragGhostTileBg.type = Image.Type.Sliced;
            _dragGhostTileBg.raycastTarget = false;

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(_dragGhostRect, false);
            var iRect = iconGo.AddComponent<RectTransform>();
            iRect.anchorMin = Vector2.zero;
            iRect.anchorMax = Vector2.one;
            iRect.offsetMin = new Vector2(4, 4);
            iRect.offsetMax = new Vector2(-4, -4);
            _dragGhostIcon = iconGo.AddComponent<Image>();
            _dragGhostIcon.preserveAspect = true;
            _dragGhostIcon.raycastTarget = false;

            _dragGhostStackText = CreateCrispText(_dragGhostRect, "Stack", "", 11, TextAnchor.LowerRight, new Vector2(0, -10), new Vector2(48, 18), Color.white, FontStyle.Bold);
            _dragGhostStackText.raycastTarget = false;
            AddOutline(_dragGhostStackText);

            go.SetActive(false);
        }

        // ==================== VIEW REFRESH ====================

        public void RefreshView()
        {
            if (!_isOpen || _panelRect == null) return;
            RefreshStatsHeader();
            RefreshEquipmentSlots();
            RefreshGridItemsOnly();
        }

        private void RefreshStatsHeader()
        {
            var stats = HunterStats.Instance;
            if (stats == null) return;

            if (_classBadgeText != null)
            {
                _classBadgeText.text = $"{stats.selectedClass.ToString().ToUpperInvariant()}  ·  LV. {stats.level}  {stats.GetRank()}  ·  {stats.essenceStones:N0} ESSENCE";
            }

            float primaryDmg = stats.activeWeapon == WeaponType.Bow
                ? stats.GetBowDamage()
                : (stats.activeWeapon == WeaponType.Shuriken ? stats.GetShurikenDamage() : stats.GetMeleeDamage());

            if (_statsStripText != null)
            {
                float armorDrPct = stats.GetArmorDamageReduction(stats.level) * 100f;
                _statsStripText.text =
                    $"DMG {primaryDmg:F1}   ·   ATK SPD {stats.GetEffectiveAttackSpeedMultiplier() * 100f:F0}%   ·   CRIT {stats.GetCritChance() * 100f:F1}%\n" +
                    $"HP {Mathf.CeilToInt(stats.maxHP)}   ·   ARMOR {stats.GetDefense():F1} ({armorDrPct:F0}% DR)   ·   EVA {stats.GetEvasionChance() * 100f:F1}%";
            }
        }

        private void RefreshEquipmentSlots()
        {
            var inv = InventoryManager.Instance;
            if (inv == null) return;

            foreach (var kv in _equipWidgets)
            {
                EquipSlotWidget w = kv.Value;
                ItemInstance item = inv.GetEquipped(kv.Key);
                bool visible = item != null && item != _heldItem;

                if (visible)
                {
                    Color borderCol = ItemRarityPalette.GetBorderColor(item.rarity);
                    Color glowCol = ItemRarityPalette.GetGlowTint(item.rarity);
                    w.frameImg.color = Color.Lerp(Color.white, borderCol, 0.55f);
                    w.glowImg.color = glowCol;
                    w.itemTileImg.color = new Color(glowCol.r * 0.6f + 0.1f, glowCol.g * 0.6f + 0.1f, glowCol.b * 0.6f + 0.1f, 0.42f);
                    w.itemIconImg.sprite = ItemIconGenerator.GetIcon(item);
                    w.itemIconImg.enabled = true;
                    w.watermarkImg.enabled = false;
                    w.labelText.gameObject.SetActive(false);
                    if (w.chargeBadgeText != null)
                    {
                        var def = item.GetDefinition();
                        int maxC = def != null ? Mathf.Max(1, def.maxFlaskCharges) : 3;
                        w.chargeBadgeText.gameObject.SetActive(true);
                        w.chargeBadgeText.text = $"{item.flaskCharges}/{maxC}";
                        w.chargeBadgeText.color = item.flaskCharges > 0
                            ? (kv.Key == EquipmentSlot.HealthFlask ? new Color(1f, 0.52f, 0.52f) : new Color(0.55f, 0.84f, 1f))
                            : new Color(0.55f, 0.55f, 0.55f);
                    }
                }
                else
                {
                    w.frameImg.color = Color.white;
                    w.glowImg.color = Color.clear;
                    w.itemTileImg.color = Color.clear;
                    w.itemIconImg.enabled = false;
                    w.watermarkImg.enabled = true;
                    w.labelText.gameObject.SetActive(true);
                    if (w.chargeBadgeText != null) w.chargeBadgeText.gameObject.SetActive(false);
                }
            }
        }

        private void RefreshGridItemsOnly()
        {
            for (int i = 0; i < _spawnedGridItemGos.Count; i++)
            {
                if (_spawnedGridItemGos[i] != null) Destroy(_spawnedGridItemGos[i]);
            }
            _spawnedGridItemGos.Clear();

            var inv = InventoryManager.Instance;
            if (inv == null || _gridItemsLayer == null) return;

            var list = inv.GridItems;
            for (int i = 0; i < list.Count; i++)
            {
                ItemInstance item = list[i];
                if (item == null || item == _heldItem || item.gridX < 0 || item.gridY < 0) continue;

                float w = item.GridWidth * GridCellSize - 4f;
                float h = item.GridHeight * GridCellSize - 4f;
                Vector2 pos = new Vector2(item.gridX * GridCellSize + 2f, -item.gridY * GridCellSize - 2f);

                var card = CreateRect(_gridItemsLayer, $"GridItem_{item.definitionId}", new Vector2(0, 1), new Vector2(0, 1), pos, new Vector2(w, h));
                _spawnedGridItemGos.Add(card.gameObject);

                Color border = ItemRarityPalette.GetBorderColor(item.rarity);
                Color glow = ItemRarityPalette.GetGlowTint(item.rarity);

                var tile = card.gameObject.AddComponent<Image>();
                tile.sprite = PoE2InventoryArt.ItemTileSprite;
                tile.type = Image.Type.Sliced;
                tile.color = new Color(border.r * 0.65f + 0.12f, border.g * 0.65f + 0.12f, border.b * 0.65f + 0.12f, 0.88f);

                var glowGo = new GameObject("Glow");
                glowGo.transform.SetParent(card, false);
                var gRect = glowGo.AddComponent<RectTransform>();
                gRect.anchorMin = Vector2.zero;
                gRect.anchorMax = Vector2.one;
                gRect.offsetMin = new Vector2(2, 2);
                gRect.offsetMax = new Vector2(-2, -2);
                var gImg = glowGo.AddComponent<Image>();
                gImg.sprite = PoE2InventoryArt.SoftGlowSprite;
                gImg.color = glow;
                gImg.raycastTarget = false;

                var iconGo = new GameObject("Icon");
                iconGo.transform.SetParent(card, false);
                var iRect = iconGo.AddComponent<RectTransform>();
                iRect.anchorMin = Vector2.zero;
                iRect.anchorMax = Vector2.one;
                iRect.offsetMin = new Vector2(5, 5);
                iRect.offsetMax = new Vector2(-5, -5);
                var iImg = iconGo.AddComponent<Image>();
                iImg.sprite = ItemIconGenerator.GetIcon(item);
                iImg.preserveAspect = true;
                iImg.raycastTarget = false;

                if (item.stackCount > 1)
                {
                    var stackTxt = CreateCrispText(card, "Stack", item.stackCount.ToString(), 11, TextAnchor.LowerRight,
                        new Vector2(0, -(h - 20f)), new Vector2(w - 5f, 18f), Color.white, FontStyle.Bold);
                    stackTxt.raycastTarget = false;
                    AddOutline(stackTxt);
                }

                // Class mismatch subtle red corner dot if weapon can't be worn by current class
                if (item.IsEquippable && !item.CanEquipForHunter(HunterStats.Instance, out _))
                {
                    var warnRect = CreateRect(card, "ReqWarn", new Vector2(0, 1), new Vector2(0, 1), new Vector2(4, -4), new Vector2(8, 8));
                    var warnImg = warnRect.gameObject.AddComponent<Image>();
                    warnImg.color = new Color(0.95f, 0.22f, 0.20f, 0.90f);
                    warnImg.raycastTarget = false;
                }

                var hook = card.gameObject.AddComponent<GridItemPointerHook>();
                hook.owner = this;
                hook.item = item;
            }
        }

        // ==================== INTERACTION: DRAG / CLICK / EQUIP / SALVAGE ====================

        private void UpdateHeldItemInteraction()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            if (_heldItem == null)
            {
                ClearGridHighlights();
                if (_dragGhostRect != null && _dragGhostRect.gameObject.activeSelf)
                    _dragGhostRect.gameObject.SetActive(false);
                return;
            }

            Vector2 pointer = mouse.position.ReadValue();
            if (_dragGhostRect != null)
            {
                if (!_dragGhostRect.gameObject.activeSelf) _dragGhostRect.gameObject.SetActive(true);
                _dragGhostRect.position = pointer;
            }

            // Update green/red grid placement preview
            UpdateGridPlacementPreview(pointer);

            // Cancel held item on right-click or Escape
            if (mouse.rightButton.wasPressedThisFrame)
            {
                CancelHeldItemToOrigin();
                return;
            }

            // Support BOTH drag-release AND PoE2 click-to-place!
            if (_isDraggingByHold && mouse.leftButton.wasReleasedThisFrame)
            {
                float moved = Vector2.Distance(pointer, _pickupPointerPos);
                if (moved > 10f || (Time.unscaledTime - _pickupTime) > 0.22f)
                {
                    // Drag & Drop release!
                    _isDraggingByHold = false;
                    TryCommitHeldItemAtPointer(pointer);
                }
                else
                {
                    // Short click -> switch to PoE2 sticky cursor-held mode!
                    _isDraggingByHold = false;
                }
            }
            else if (!_isDraggingByHold && mouse.leftButton.wasPressedThisFrame && (Time.unscaledTime - _pickupTime) > 0.08f)
            {
                TryCommitHeldItemAtPointer(pointer);
            }
        }

        private void PickUpItemOntoCursor(ItemInstance item, EquipmentSlot fromEquipSlot, Vector2 pointerPos)
        {
            if (item == null || InventoryManager.Instance == null) return;

            _heldItem = item;
            _heldSourceEquipSlot = fromEquipSlot;
            _heldOrigGridX = item.gridX;
            _heldOrigGridY = item.gridY;
            _isDraggingByHold = true;
            _pickupTime = Time.unscaledTime;
            _pickupPointerPos = pointerPos;

            if (fromEquipSlot != EquipmentSlot.None)
            {
                InventoryManager.Instance.DetachFromEquipSlot(fromEquipSlot);
            }
            else
            {
                InventoryManager.Instance.RemoveFromGrid(item);
            }

            SetupDragGhostVisual(item);
            HideTooltip();
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("pickup", 0.05f);
            RefreshView();
        }

        private void SetupDragGhostVisual(ItemInstance item)
        {
            if (_dragGhostRect == null || item == null) return;
            float w = item.GridWidth * GridCellSize * 0.92f;
            float h = item.GridHeight * GridCellSize * 0.92f;
            _dragGhostRect.sizeDelta = new Vector2(w, h);
            Color border = ItemRarityPalette.GetBorderColor(item.rarity);
            _dragGhostTileBg.color = new Color(border.r, border.g, border.b, 0.55f);
            _dragGhostIcon.sprite = ItemIconGenerator.GetIcon(item);
            _dragGhostStackText.text = item.stackCount > 1 ? item.stackCount.ToString() : "";
            _dragGhostRect.gameObject.SetActive(true);
        }

        private void CancelHeldItemToOrigin()
        {
            if (_heldItem == null || InventoryManager.Instance == null)
            {
                _heldItem = null;
                return;
            }

            ItemInstance item = _heldItem;
            _heldItem = null;

            if (_heldSourceEquipSlot != EquipmentSlot.None)
            {
                if (!InventoryManager.Instance.TryEquipItem(item, _heldSourceEquipSlot, false, out _))
                    InventoryManager.Instance.TryAddItem(item);
            }
            else if (_heldOrigGridX >= 0 && _heldOrigGridY >= 0 &&
                     InventoryManager.Instance.TryPlaceOrSwapInGrid(item, _heldOrigGridX, _heldOrigGridY, out _))
            {
                // Restored cleanly
            }
            else
            {
                InventoryManager.Instance.TryAddItem(item);
            }

            ClearGridHighlights();
            if (_dragGhostRect != null) _dragGhostRect.gameObject.SetActive(false);
            RefreshView();
        }

        private void TryCommitHeldItemAtPointer(Vector2 pointer)
        {
            if (_heldItem == null || InventoryManager.Instance == null) return;

            // 1. Check if dropped on an Equipment Slot
            EquipmentSlot hitEquipSlot = FindEquipSlotUnderPointer(pointer);
            if (hitEquipSlot != EquipmentSlot.None)
            {
                var def = _heldItem.GetDefinition();
                if (def != null && ItemRarityPalette.CanFitSlot(def.slotKind, hitEquipSlot))
                {
                    if (InventoryManager.Instance.TryEquipItem(_heldItem, hitEquipSlot, false, out ItemInstance swappedOut))
                    {
                        _heldItem = swappedOut;
                        _heldSourceEquipSlot = EquipmentSlot.None;
                        _heldOrigGridX = -1;
                        _heldOrigGridY = -1;
                        if (_heldItem != null)
                        {
                            _pickupTime = Time.unscaledTime;
                            SetupDragGhostVisual(_heldItem);
                        }
                        else
                        {
                            if (_dragGhostRect != null) _dragGhostRect.gameObject.SetActive(false);
                        }
                        RefreshView();
                        return;
                    }
                }
                else
                {
                    HunterStats.Instance?.NotifySystem($"Cannot equip {_heldItem.GetDisplayName()} in {ItemRarityPalette.GetSlotDisplayName(hitEquipSlot)}.");
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                    return;
                }
            }

            // 3. Check if dropped on Grid
            if (TryGetGridTopLeftForItem(_heldItem, pointer, out int gx, out int gy))
            {
                if (InventoryManager.Instance.TryPlaceOrSwapInGrid(_heldItem, gx, gy, out ItemInstance swapped))
                {
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("pickup", 0.06f);
                    _heldItem = swapped;
                    _heldSourceEquipSlot = EquipmentSlot.None;
                    _heldOrigGridX = -1;
                    _heldOrigGridY = -1;
                    if (_heldItem != null)
                    {
                        _pickupTime = Time.unscaledTime;
                        SetupDragGhostVisual(_heldItem);
                    }
                    else
                    {
                        if (_dragGhostRect != null) _dragGhostRect.gameObject.SetActive(false);
                    }
                    ClearGridHighlights();
                    RefreshView();
                    return;
                }
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                return;
            }

            // 3. Dropped outside the right-side Inventory panel -> Throw item onto the world ground!
            if (!IsPointerOverRect(_panelRect, pointer))
            {
                ItemInstance dropped = _heldItem;
                _heldItem = null;
                ClearGridHighlights();
                if (_dragGhostRect != null) _dragGhostRect.gameObject.SetActive(false);
                InventoryManager.Instance.DropItemToWorld(dropped);
                HunterStats.Instance?.NotifySystem($"Dropped {dropped.GetDisplayName()} onto the ground.");
                RefreshView();
            }
        }

        private void UpdateGridPlacementPreview(Vector2 pointer)
        {
            ClearGridHighlights();
            if (_heldItem == null || InventoryManager.Instance == null) return;

            if (!TryGetGridTopLeftForItem(_heldItem, pointer, out int gx, out int gy))
                return;

            bool valid = InventoryManager.Instance.CanPlaceAt(_heldItem, gx, gy, out ItemInstance singleOverlap);
            Color hlCol = valid
                ? (singleOverlap != null ? new Color(0.95f, 0.75f, 0.22f, 0.36f) : new Color(0.22f, 0.88f, 0.42f, 0.38f))
                : new Color(0.94f, 0.20f, 0.20f, 0.42f);

            int w = _heldItem.GridWidth;
            int h = _heldItem.GridHeight;
            for (int dy = 0; dy < h; dy++)
            {
                for (int dx = 0; dx < w; dx++)
                {
                    int cx = gx + dx;
                    int cy = gy + dy;
                    if (cx >= 0 && cy >= 0 && cx < InventoryManager.GridWidth && cy < InventoryManager.GridHeight)
                    {
                        _cellHighlights[cx, cy].color = hlCol;
                    }
                }
            }
        }

        private void ClearGridHighlights()
        {
            for (int y = 0; y < InventoryManager.GridHeight; y++)
            {
                for (int x = 0; x < InventoryManager.GridWidth; x++)
                {
                    if (_cellHighlights[x, y] != null)
                        _cellHighlights[x, y].color = Color.clear;
                }
            }
        }

        private bool TryGetGridTopLeftForItem(ItemInstance item, Vector2 screenPos, out int gx, out int gy)
        {
            gx = -1;
            gy = -1;
            if (_gridRoot == null || item == null) return false;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_gridRoot, screenPos, null, out Vector2 local))
                return false;

            // _gridRoot pivot is (0, 1) -> local.x in [0, totalW], local.y in [-totalH, 0]
            float totalW = InventoryManager.GridWidth * GridCellSize;
            float totalH = InventoryManager.GridHeight * GridCellSize;
            if (local.x < -GridCellSize * 0.45f || local.x > totalW + GridCellSize * 0.45f ||
                local.y > GridCellSize * 0.45f || local.y < -totalH - GridCellSize * 0.45f)
            {
                return false;
            }

            // Center the item's footprint under the cursor
            float fx = (local.x / GridCellSize) - (item.GridWidth - 1) * 0.5f;
            float fy = (-local.y / GridCellSize) - (item.GridHeight - 1) * 0.5f;
            gx = Mathf.RoundToInt(fx);
            gy = Mathf.RoundToInt(fy);
            return gx >= -1 && gy >= -1 && gx < InventoryManager.GridWidth && gy < InventoryManager.GridHeight;
        }

        private EquipmentSlot FindEquipSlotUnderPointer(Vector2 screenPos)
        {
            foreach (var kv in _equipWidgets)
            {
                if (IsPointerOverRect(kv.Value.root, screenPos))
                    return kv.Key;
            }
            return EquipmentSlot.None;
        }

        private static bool IsPointerOverRect(RectTransform rect, Vector2 screenPos)
        {
            if (rect == null || !rect.gameObject.activeInHierarchy) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(rect, screenPos, null);
        }

        // ==================== POINTER HOOK CALLBACKS ====================

        private void OnGridItemClicked(ItemInstance item, PointerEventData eventData)
        {
            if (item == null || InventoryManager.Instance == null) return;

            if (_heldItem != null)
            {
                TryCommitHeldItemAtPointer(eventData.position);
                return;
            }

            bool shift = Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                if (shift)
                {
                    InventoryManager.Instance.TrySalvageItem(item);
                    HideTooltip();
                }
                else if (item.IsConsumable)
                {
                    InventoryManager.Instance.TryUseConsumable(item);
                    if (item.stackCount <= 0) HideTooltip();
                }
                else if (item.IsEquippable)
                {
                    InventoryManager.Instance.TryEquipItem(item, EquipmentSlot.None, true, out _);
                    HideTooltip();
                }
                RefreshView();
                return;
            }

            if (eventData.button == PointerEventData.InputButton.Left)
            {
                PickUpItemOntoCursor(item, EquipmentSlot.None, eventData.position);
            }
        }

        private void OnEquipSlotClicked(EquipmentSlot slot, PointerEventData eventData)
        {
            if (InventoryManager.Instance == null) return;

            if (_heldItem != null)
            {
                TryCommitHeldItemAtPointer(eventData.position);
                return;
            }

            var item = InventoryManager.Instance.GetEquipped(slot);
            if (item == null) return;

            bool shift = Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                if (shift)
                {
                    InventoryManager.Instance.TrySalvageItem(item, slot);
                    HideTooltip();
                }
                else if (slot == EquipmentSlot.HealthFlask || slot == EquipmentSlot.ManaFlask)
                {
                    InventoryManager.Instance.TryDrinkEquippedFlask(slot);
                    RenderTooltip(item, isEquippedItem: true);
                }
                else
                {
                    InventoryManager.Instance.TryUnequipToGrid(slot);
                    HideTooltip();
                }
                RefreshView();
                return;
            }

            if (eventData.button == PointerEventData.InputButton.Left)
            {
                PickUpItemOntoCursor(item, slot, eventData.position);
            }
        }

        private void OnGridCellClicked(int gx, int gy, PointerEventData eventData)
        {
            if (_heldItem != null && eventData.button == PointerEventData.InputButton.Left)
            {
                TryCommitHeldItemAtPointer(eventData.position);
            }
        }

        // ==================== RICH POE2 TOOLTIP ====================

        private void ShowTooltipForGridItem(ItemInstance item)
        {
            if (_heldItem != null || item == null) return;
            _hoveredItem = item;
            _hoveredEquipSlot = EquipmentSlot.None;
            _hoveredEmptyEquipSlot = EquipmentSlot.None;
            RenderTooltip(item, isEquippedItem: false);
        }

        private void ShowTooltipForEquipSlot(EquipmentSlot slot)
        {
            if (_heldItem != null || InventoryManager.Instance == null) return;
            var item = InventoryManager.Instance.GetEquipped(slot);
            if (item != null)
            {
                _hoveredItem = item;
                _hoveredEquipSlot = slot;
                _hoveredEmptyEquipSlot = EquipmentSlot.None;
                RenderTooltip(item, isEquippedItem: true);
            }
            else
            {
                _hoveredItem = null;
                _hoveredEquipSlot = EquipmentSlot.None;
                _hoveredEmptyEquipSlot = slot;
                HideTooltip();
            }
        }

        private void HideTooltipForItem(ItemInstance item)
        {
            if (_hoveredItem == item) HideTooltip();
        }

        private void HideTooltipForSlot(EquipmentSlot slot)
        {
            if (_hoveredEquipSlot == slot || _hoveredEmptyEquipSlot == slot) HideTooltip();
        }

        private void HideTooltip()
        {
            _hoveredItem = null;
            _hoveredEquipSlot = EquipmentSlot.None;
            _hoveredEmptyEquipSlot = EquipmentSlot.None;
            if (_tooltipRect != null) _tooltipRect.gameObject.SetActive(false);
        }

        private void RenderTooltip(ItemInstance item, bool isEquippedItem)
        {
            if (_tooltipRect == null || item == null) return;
            var def = item.GetDefinition();
            if (def == null) return;

            Color rCol = ItemRarityPalette.GetTextColor(item.rarity);
            Color bCol = ItemRarityPalette.GetBorderColor(item.rarity);

            _tooltipBorderImg.color = Color.Lerp(Color.white, bCol, 0.72f);
            _tooltipHeaderBand.color = new Color(bCol.r * 0.24f + 0.04f, bCol.g * 0.24f + 0.04f, bCol.b * 0.24f + 0.05f, 0.94f);
            _tooltipTitleText.text = item.GetDisplayName();
            _tooltipTitleText.color = rCol;

            string baseType = item.GetBaseTypeName();
            _tooltipSubText.text = $"{ItemRarityPalette.GetRarityLabel(item.rarity)}  ·  {baseType}  ·  iLvl {item.itemLevel}";
            _tooltipSubText.color = Color.Lerp(rCol, Color.white, 0.35f);

            var sb = new StringBuilder();

            // Class & Level Requirements
            if (def.requiredClass != ClassAffinity.Any || def.requiredLevel > 1)
            {
                bool ok = item.CanEquipForHunter(HunterStats.Instance, out _);
                string reqHex = ok ? "#B8E6A4" : "#F26660";
                string clsText = def.requiredClass == ClassAffinity.Any ? "All Classes" : $"{def.requiredClass} Only";
                sb.AppendLine($"<color={reqHex}>Requires {clsText}  ·  Level {def.requiredLevel}</color>");
            }

            // Base Stats
            bool hasBase = false;
            if (item.rolledBaseDamage > 0f)
            {
                sb.AppendLine($"<color=#F2EAD3>Base Attack Damage: +{item.rolledBaseDamage:F1}</color>");
                hasBase = true;
            }
            if (item.rolledBaseDefense > 0f)
            {
                sb.AppendLine($"<color=#F2EAD3>Armor Rating: +{item.rolledBaseDefense:F1}</color>");
                hasBase = true;
            }
            if (item.rolledBaseHp > 0f)
            {
                sb.AppendLine($"<color=#F2EAD3>Base Maximum Life: +{item.rolledBaseHp:F0}</color>");
                hasBase = true;
            }
            if (Mathf.Abs(item.rolledBaseAttackSpeedPct) > 0.1f)
            {
                string sign = item.rolledBaseAttackSpeedPct > 0 ? "+" : "";
                sb.AppendLine($"<color=#F2EAD3>Weapon Speed: {sign}{item.rolledBaseAttackSpeedPct:F0}%</color>");
                hasBase = true;
            }
            if (item.rolledBaseCritPct > 0f)
            {
                sb.AppendLine($"<color=#F2EAD3>Base Crit Chance: +{item.rolledBaseCritPct:F1}%</color>");
                hasBase = true;
            }
            if (item.rolledBaseMoveSpeedPct > 0f)
            {
                sb.AppendLine($"<color=#F2EAD3>Movement Speed: +{item.rolledBaseMoveSpeedPct:F0}%</color>");
                hasBase = true;
            }

            if (def.slotKind == EquipSlotKind.HealthFlask || def.slotKind == EquipSlotKind.ManaFlask)
            {
                var cfg = GameBalanceConfig.Instance;
                float sMult = cfg.globalPlayerSustainMultiplier;
                bool isHpFlask = def.slotKind == EquipSlotKind.HealthFlask;
                string hk = isHpFlask ? "[1]" : "[2]";
                float cdSec = isHpFlask ? cfg.healthFlaskCooldown : cfg.manaFlaskCooldown;
                sb.AppendLine($"<color=#F2EAD3>Flask Charges: {item.flaskCharges} / {Mathf.Max(1, def.maxFlaskCharges)}   (Hotkey {hk} · {cdSec:F1}s CD)</color>");
                if (def.healHpFlat > 0f || def.healHpPercent > 0f)
                    sb.AppendLine($"<color=#FF9999>Restores {def.healHpPercent * sMult * 100f:F0}% (+{def.healHpFlat * sMult:F0}) Life on use</color>");
                if (def.restoreMpFlat > 0f || def.restoreMpPercent > 0f)
                    sb.AppendLine($"<color=#88C8FF>Restores {def.restoreMpPercent * sMult * 100f:F0}% (+{def.restoreMpFlat * sMult:F0}) Mana on use</color>");
                sb.AppendLine($"<color=#B8B09C>Refills +1 charge per {cfg.killPointsPerFlaskCharge:F0} normal kills</color>");
                hasBase = true;
            }
            else if (item.IsConsumable)
            {
                var cfg = GameBalanceConfig.Instance;
                float sMult = cfg.globalPlayerSustainMultiplier;
                sb.AppendLine($"<color=#F2EAD3>Field Tonic   ({cfg.gridConsumableCooldown:F1}s Cooldown)</color>");
                if (def.healHpFlat > 0f || def.healHpPercent > 0f)
                    sb.AppendLine($"<color=#FF9999>Restores {def.healHpPercent * sMult * 100f:F0}% (+{def.healHpFlat * sMult:F0}) Life on use</color>");
                if (def.restoreMpFlat > 0f || def.restoreMpPercent > 0f)
                    sb.AppendLine($"<color=#88C8FF>Restores {def.restoreMpPercent * sMult * 100f:F0}% (+{def.restoreMpFlat * sMult:F0}) Mana on use</color>");
                hasBase = true;
            }

            if (item.implicits != null && item.implicits.Count > 0)
            {
                if (hasBase) sb.AppendLine("<color=#6E6352>──────────────</color>");
                for (int i = 0; i < item.implicits.Count; i++)
                {
                    sb.AppendLine($"<color=#D6C38E>{item.implicits[i].FormatDisplay()}</color>");
                }
            }

            if (item.affixes != null && item.affixes.Count > 0)
            {
                sb.AppendLine("<color=#6E6352>──────────────</color>");
                for (int i = 0; i < item.affixes.Count; i++)
                {
                    string modHex = item.rarity >= ItemRarity.Unique ? "#F5A664" : "#88B4FF";
                    sb.AppendLine($"<color={modHex}>{item.affixes[i].FormatDisplay()}</color>");
                }
            }

            if (!string.IsNullOrEmpty(def.loreText))
            {
                sb.AppendLine("<color=#6E6352>──────────────</color>");
                sb.AppendLine($"<color=#A39988><i>{def.loreText}</i></color>");
            }

            _tooltipBodyText.text = sb.ToString().TrimEnd();

            // Comparison block against currently equipped item
            string compareStr = string.Empty;
            if (!isEquippedItem && item.IsEquippable && InventoryManager.Instance != null)
            {
                EquipmentSlot targetSlot = InventoryManager.Instance.ResolveTargetEquipSlot(item);
                ItemInstance equipped = InventoryManager.Instance.GetEquipped(targetSlot);
                if (equipped != null)
                {
                    float deltaScore = item.ComputePowerScore() - equipped.ComputePowerScore();
                    string deltaHex = deltaScore >= 0.1f ? "#69E37F" : (deltaScore <= -0.1f ? "#F0645E" : "#C8C2B8");
                    string arrow = deltaScore >= 0.1f ? "▲" : (deltaScore <= -0.1f ? "▼" : "●");
                    float dmgDelta = item.rolledBaseDamage - equipped.rolledBaseDamage;
                    float defDelta = item.rolledBaseDefense - equipped.rolledBaseDefense;
                    string subDeltas = "";
                    if (Mathf.Abs(dmgDelta) >= 0.1f) subDeltas += $"   DMG {(dmgDelta > 0 ? "+" : "")}{dmgDelta:F1}";
                    if (Mathf.Abs(defDelta) >= 0.1f) subDeltas += $"   ARMOR {(defDelta > 0 ? "+" : "")}{defDelta:F1}";
                    compareStr = $"<color=#9E9584>EQUIPPED: {equipped.GetDisplayName()}</color>\n" +
                                 $"<color={deltaHex}>{arrow} {(deltaScore >= 0 ? "+" : "")}{deltaScore:F1} Gear Rating{subDeltas}</color>";
                }
                else
                {
                    compareStr = $"<color=#8AE099>● Empty {ItemRarityPalette.GetSlotDisplayName(targetSlot)} Slot</color>";
                }
            }
            _tooltipCompareText.text = compareStr;

            // Footer action hints
            long ess = item.GetSalvageEssenceValue();
            if (isEquippedItem && (_hoveredEquipSlot == EquipmentSlot.HealthFlask || _hoveredEquipSlot == EquipmentSlot.ManaFlask))
                _tooltipFooterText.text = $"[RMB] Drink Charge   ·   [Drag] Unequip   ·   [Shift+RMB] Salvage (+{ess})";
            else if (isEquippedItem)
                _tooltipFooterText.text = $"[RMB] Unequip   ·   [Shift+RMB] Salvage (+{ess} Essence)";
            else if (def.slotKind == EquipSlotKind.HealthFlask || def.slotKind == EquipSlotKind.ManaFlask)
                _tooltipFooterText.text = $"[RMB] Equip in Flask Slot   ·   [Shift+RMB] Salvage (+{ess} Essence)";
            else if (item.IsConsumable)
                _tooltipFooterText.text = $"[RMB] Drink Tonic   ·   [Shift+RMB] Salvage (+{ess} Essence)";
            else if (item.IsEquippable)
                _tooltipFooterText.text = $"[RMB] Equip   ·   [Shift+RMB] Salvage (+{ess} Essence)";
            else
                _tooltipFooterText.text = $"Size {item.GridWidth}×{item.GridHeight}   ·   [Shift+RMB] Salvage (+{ess} Essence)";

            // Auto-size height neatly based on line count
            int lineCount = Mathf.Max(4, _tooltipBodyText.text.Split('\n').Length);
            float bodyHeight = Mathf.Max(70f, lineCount * 17.5f + 16f);
            float compareHeight = string.IsNullOrEmpty(compareStr) ? 0f : 44f;
            float totalHeight = 68f + bodyHeight + compareHeight + 28f;

            _tooltipBodyText.rectTransform.sizeDelta = new Vector2(328f * 3f, bodyHeight * 3f);
            _tooltipCompareText.gameObject.SetActive(!string.IsNullOrEmpty(compareStr));
            if (!string.IsNullOrEmpty(compareStr))
            {
                _tooltipCompareText.rectTransform.anchoredPosition = new Vector2(16f, -(66f + bodyHeight));
            }
            _tooltipFooterText.rectTransform.anchoredPosition = new Vector2(12f, -(totalHeight - 24f));
            _tooltipRect.sizeDelta = new Vector2(360f, totalHeight);

            _tooltipRect.gameObject.SetActive(true);
            UpdateTooltipPosition();
        }

        private void UpdateTooltipPosition()
        {
            if (_tooltipRect == null || !_tooltipRect.gameObject.activeSelf || Mouse.current == null) return;

            Vector2 pointer = Mouse.current.position.ReadValue();
            float scaleX = Screen.width / 1920f;
            float scaleY = Screen.height / 1080f;
            float uiScale = Mathf.Min(scaleX, scaleY);
            if (uiScale <= 0.01f) uiScale = 1f;

            float w = _tooltipRect.sizeDelta.x * uiScale;
            float h = _tooltipRect.sizeDelta.y * uiScale;

            // Default: appear cleanly to the LEFT of the pointer (pivot = 1, 1)
            Vector2 pos = pointer + new Vector2(-18f * uiScale, 14f * uiScale);
            if (pos.x - w < 14f) pos.x = pointer.x + w + 22f * uiScale;
            if (pos.y - h < 14f) pos.y = h + 14f;
            if (pos.y > Screen.height - 14f) pos.y = Screen.height - 14f;

            _tooltipRect.position = pos;
        }

        // ==================== HELPERS ====================

        private void CreateOrnamentDivider(Transform parent, string name, float yPos)
        {
            var r = CreateRect(parent, name, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, yPos), new Vector2(PanelWidth - 72f, 10f));
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = PoE2InventoryArt.OrnamentDividerSprite;
            img.raycastTarget = false;
        }

        private void CreateGothicButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Action onClick, int fontSize = 11)
        {
            var rect = CreateRect(parent, name, new Vector2(0, 1), new Vector2(0, 1), pos, size);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = PoE2InventoryArt.ButtonSprite;
            img.type = Image.Type.Sliced;

            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var txt = CreateCrispText(rect, "Txt", label, fontSize, TextAnchor.MiddleCenter, new Vector2(0, -2),
                new Vector2(size.x, size.y - 4f), new Color(0.92f, 0.82f, 0.54f), FontStyle.Bold);
            AddOutline(txt);
        }

        private RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        private Text CreateCrispText(Transform parent, string name, string content, int ptSize, TextAnchor align, Vector2 pos, Vector2 boxSize, Color color, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = pos;
            rect.sizeDelta = boxSize * 3f;
            rect.localScale = Vector3.one * HiDpiScale;

            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = ptSize * 3;
            txt.alignment = align;
            txt.color = color;
            txt.fontStyle = style;
            txt.supportRichText = true;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;

            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
            sh.effectDistance = new Vector2(2.4f, -2.4f);
            return txt;
        }

        private static void AddOutline(Text txt)
        {
            if (txt == null) return;
            var outline = txt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.90f);
            outline.effectDistance = new Vector2(2.0f, -2.0f);
        }

        // ==================== POINTER HOOK COMPONENTS ====================

        private class GridItemPointerHook : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler
        {
            public InventoryUI owner;
            public ItemInstance item;

            public void OnPointerDown(PointerEventData eventData) => owner?.OnGridItemClicked(item, eventData);
            public void OnPointerEnter(PointerEventData eventData) => owner?.ShowTooltipForGridItem(item);
            public void OnPointerExit(PointerEventData eventData) => owner?.HideTooltipForItem(item);
        }

        private class GridCellPointerHook : MonoBehaviour, IPointerDownHandler
        {
            public InventoryUI owner;
            public int gx;
            public int gy;

            public void OnPointerDown(PointerEventData eventData) => owner?.OnGridCellClicked(gx, gy, eventData);
        }

        private class EquipSlotPointerHook : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler
        {
            public InventoryUI owner;
            public EquipmentSlot slot;

            public void OnPointerDown(PointerEventData eventData) => owner?.OnEquipSlotClicked(slot, eventData);
            public void OnPointerEnter(PointerEventData eventData) => owner?.ShowTooltipForEquipSlot(slot);
            public void OnPointerExit(PointerEventData eventData) => owner?.HideTooltipForSlot(slot);
        }
    }
}
