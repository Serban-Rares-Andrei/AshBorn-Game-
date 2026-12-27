using System;
using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoloLeveling.UI
{
    public class SkillTreeUI : MonoBehaviour
    {
        private const float HiDpiScale = 0.3333333f;
        private const float MinZoom = 0.54f;
        private const float MaxZoom = 1.65f;
        private const float DefaultZoom = 0.78f;
        private static readonly Vector2 DefaultPan = new Vector2(0f, -6f);

        private static readonly string[] UpperStageNames =
        {
            "Awakened Seed",
            "Young Sapling",
            "Growing Tree",
            "Mature Tree",
            "Ancient Great-Tree",
            "Monarch World-Tree"
        };

        private static readonly string[] RootStageNames =
        {
            "Seed Rootlet",
            "Sprouting Rootlets",
            "Young Anchor Roots",
            "Deepening Shadow Roots",
            "Ancient Abyssal Roots",
            "Sovereign Void-Roots"
        };

        private Font _font;
        private Sprite _filigreeSprite;
        private Sprite _softPillSprite;
        private Sprite _nodeDiscSprite;
        private Sprite _nodeRingSprite;
        private Sprite _rootSocketSprite;

        private GameObject _rootOverlay;
        private CanvasGroup _modalCanvasGroup;
        private RectTransform _modalRect;
        private RectTransform _viewportRect;
        private RectTransform _treeContentRect;
        private TreeOrganicCanvasGraphic _treeGraphic;
        private SkillTree3DPreview _preview3D;
        private RawImage _preview3DImage;

        private Text _headerTitleText;
        private Text _headerSubText;
        private Text _skillPointsBadgeText;
        private Text _leftBranchHeaderText;
        private Text _centerBranchHeaderText;
        private Text _rightBranchHeaderText;
        private Text _darkRootsLabelText;
        private Text _zoomLabelText;

        // Right-side Growth + Selected Skill Inspector + Apply Button
        private Text _growthTreeStageText;
        private Text _growthRootStageText;
        private Image _growthTreeProgressFill;
        private Image _growthRootProgressFill;
        private Text _growthCountText;
        private Text _selectedTitleText;
        private Text _selectedStateText;
        private Text _selectedMetaText;
        private Text _selectedDescText;
        private Text _selectedReqText;
        private Button _applyButton;
        private Image _applyButtonImg;
        private Text _applyButtonText;

        // Hover Tooltip
        private RectTransform _tooltipRect;
        private Image _tooltipBg;
        private Text _tooltipTitleText;
        private Text _tooltipStateText;
        private Text _tooltipMetaText;
        private Text _tooltipBodyText;
        private Text _tooltipFooterText;

        private readonly Dictionary<string, NodeWidget> _nodeWidgets = new Dictionary<string, NodeWidget>();
        private readonly List<GameObject> _spawnedNodeObjects = new List<GameObject>();
        private readonly List<UnlockBurstAnim> _activeBursts = new List<UnlockBurstAnim>();

        private Action _onOpenStatusRequested;
        private Action _onCloseRequested;

        private HeroClassType _builtForClass = (HeroClassType)(-1);
        private string _selectedNodeId;
        private string _lastClickedNodeId;
        private float _lastClickTime = -10f;
        private SkillNodeDef _hoveredNode;
        private float _currentZoom = DefaultZoom;
        private Vector2 _currentPan = DefaultPan;
        private float _openAnimTimer;
        private bool _subscribed;

        private class UnlockBurstAnim
        {
            public Image img;
            public float elapsed;
            public float duration;
            public float startSize;
            public float endSize;
            public Color baseColor;
        }

        private class NodeWidget
        {
            public SkillNodeDef def;
            public SkillNodeState lastState;
            public RectTransform root;
            public Image bgImg;
            public Image ringImg;
            public Image selectRingImg;
            public SkillNodeSymbolGraphic symbol;
            public Text nameText;
            public Text costText;
            public Text levelText;
            public Button button;
        }

        public bool IsOpen => _rootOverlay != null && _rootOverlay.activeSelf;

        public void Initialize(
            Transform canvasTransform,
            Font font,
            Sprite filigreeSprite,
            Sprite softPillSprite,
            Action onOpenStatusRequested,
            Action onCloseRequested)
        {
            _font = font;
            _filigreeSprite = filigreeSprite;
            _softPillSprite = softPillSprite;
            _onOpenStatusRequested = onOpenStatusRequested;
            _onCloseRequested = onCloseRequested;

            GenerateNodeSprites();
            Initialize3DPreview();
            BuildSkillTreePanel(canvasTransform);
            EnsureSubscribed();
        }

        private void Start()
        {
            EnsureSubscribed();
        }

        private void EnsureSubscribed()
        {
            if (_subscribed || HunterStats.Instance == null) return;
            _subscribed = true;
            HunterStats.Instance.OnStatsChanged += HandleStatsOrClassChanged;
            HunterStats.Instance.OnHeroClassSelected += HandleHeroClassSelected;
        }

        private void OnDestroy()
        {
            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.OnStatsChanged -= HandleStatsOrClassChanged;
                HunterStats.Instance.OnHeroClassSelected -= HandleHeroClassSelected;
            }
        }

        private void Update()
        {
            if (!IsOpen) return;

            float dt = Time.unscaledDeltaTime;
            float tNow = Time.unscaledTime;

            // Smooth modal entrance
            if (_openAnimTimer > 0f)
            {
                _openAnimTimer = Mathf.Max(0f, _openAnimTimer - dt);
                float u = 1f - (_openAnimTimer / 0.20f);
                float eased = Mathf.SmoothStep(0f, 1f, u);
                if (_modalCanvasGroup != null) _modalCanvasGroup.alpha = eased;
                if (_modalRect != null) _modalRect.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.0f, eased);
            }

            // Animate flowing mana beads & sacred halo on tree graphic
            if (_treeGraphic != null)
            {
                _treeGraphic.SetPulseTime(tNow);
            }

            // Smooth hover, selection & available node animations
            foreach (var kv in _nodeWidgets)
            {
                NodeWidget w = kv.Value;
                if (w == null || w.root == null) continue;

                bool isSelected = w.def.id == _selectedNodeId;
                bool isHovered = _hoveredNode == w.def;
                bool isAvailable = w.lastState == SkillNodeState.Available;

                float targetScale = 1.0f;
                if (isHovered) targetScale = 1.15f;
                else if (isSelected) targetScale = 1.10f;
                else if (isAvailable) targetScale = 1.035f + 0.030f * Mathf.Sin(tNow * 3.6f);

                float curScale = w.root.localScale.x;
                float nextScale = Mathf.Lerp(curScale, targetScale, 1f - Mathf.Exp(-14f * dt));
                w.root.localScale = Vector3.one * nextScale;

                if (isSelected && w.selectRingImg != null && w.selectRingImg.enabled)
                {
                    w.selectRingImg.rectTransform.Rotate(0f, 0f, -38f * dt);
                }
            }

            // Update expanding unlock shockwave bursts
            for (int i = _activeBursts.Count - 1; i >= 0; i--)
            {
                var b = _activeBursts[i];
                if (b.img == null) { _activeBursts.RemoveAt(i); continue; }
                b.elapsed += dt;
                float u = Mathf.Clamp01(b.elapsed / b.duration);
                float eased = 1f - Mathf.Pow(1f - u, 3f);
                float sz = Mathf.Lerp(b.startSize, b.endSize, eased);
                b.img.rectTransform.sizeDelta = new Vector2(sz, sz);
                b.img.color = new Color(b.baseColor.r, b.baseColor.g, b.baseColor.b, Mathf.Lerp(0.95f, 0f, u));
                if (u >= 1f)
                {
                    Destroy(b.img.gameObject);
                    _activeBursts.RemoveAt(i);
                }
            }

            if (_hoveredNode != null && _tooltipRect != null && _tooltipRect.gameObject.activeSelf)
            {
                PositionTooltipNearPointer();
            }
        }

        public void SetOpen(bool open)
        {
            if (_rootOverlay == null) return;
            EnsureSubscribed();
            _rootOverlay.SetActive(open);
            if (_preview3D != null) _preview3D.SetActive(open);

            if (open)
            {
                _openAnimTimer = 0.20f;
                if (_modalCanvasGroup != null) _modalCanvasGroup.alpha = 0f;
                if (_modalRect != null) _modalRect.localScale = Vector3.one * 0.95f;
                EnsureTreeBuiltForCurrentClass();
                EnsureDefaultSelection();
                RefreshNodesAndTree(animateGrowthPop: false);
            }
            else
            {
                HideTooltip();
            }
        }

        public void ResetView()
        {
            _currentZoom = DefaultZoom;
            _currentPan = DefaultPan;
            ApplyPanAndZoom();
        }

        private void HandleHeroClassSelected(HeroClassType cls)
        {
            _selectedNodeId = null;
            EnsureTreeBuiltForCurrentClass();
            EnsureDefaultSelection();
            RefreshNodesAndTree(animateGrowthPop: false);
        }

        private void HandleStatsOrClassChanged()
        {
            if (IsOpen)
            {
                EnsureTreeBuiltForCurrentClass();
                RefreshNodesAndTree(animateGrowthPop: false);
            }
        }

        private void Initialize3DPreview()
        {
            var rigHost = new GameObject("SkillTree3DPreviewHost");
            rigHost.transform.SetParent(transform, false);
            _preview3D = rigHost.AddComponent<SkillTree3DPreview>();
            _preview3D.Initialize();
        }

        private void GenerateNodeSprites()
        {
            _nodeDiscSprite = MakeProceduralSprite(96, 96, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                if (d > 1f) return Color.clear;
                float edge = Mathf.SmoothStep(1f, 0.90f, d);
                float shade = Mathf.Lerp(0.95f, 0.58f, d * d);
                return new Color(shade, shade, shade, edge);
            });

            _nodeRingSprite = MakeProceduralSprite(112, 112, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                if (d > 1f || d < 0.72f) return Color.clear;
                float ring = Mathf.Exp(-Mathf.Pow((d - 0.86f) / 0.08f, 2f));
                return new Color(1f, 1f, 1f, ring);
            });

            _rootSocketSprite = MakeProceduralSprite(96, 96, (u, v) =>
            {
                float dx = Mathf.Abs(u - 0.5f) * 2f;
                float dy = Mathf.Abs(v - 0.5f) * 2f;
                float oct = Mathf.Max(Mathf.Max(dx, dy), (dx + dy) * 0.72f);
                if (oct > 0.96f) return Color.clear;
                float alpha = Mathf.SmoothStep(0.96f, 0.88f, oct);
                bool rim = oct > 0.78f;
                return rim
                    ? new Color(0.42f, 0.28f, 0.54f, alpha * 0.78f)
                    : new Color(0.08f, 0.07f, 0.12f, alpha * 0.96f);
            });
        }

        private Sprite MakeProceduralSprite(int w, int h, Func<float, float, Color> fn)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] cols = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    cols[y * w + x] = fn((float)x / (w - 1), v);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private void BuildSkillTreePanel(Transform canvasTransform)
        {
            Color gold = new Color(0.86f, 0.74f, 0.48f, 0.95f);
            Color ivory = new Color(0.92f, 0.89f, 0.82f, 0.95f);
            Color silver = new Color(0.72f, 0.71f, 0.68f, 0.82f);

            var dimRect = CreateAnchoredRect(canvasTransform, "SkillTreeOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dimRect.offsetMin = Vector2.zero;
            dimRect.offsetMax = Vector2.zero;
            _rootOverlay = dimRect.gameObject;
            var dimImg = _rootOverlay.AddComponent<Image>();
            dimImg.color = new Color(0.015f, 0.018f, 0.030f, 0.78f);

            _modalRect = CreateCenteredRect(dimRect, "SkillTreeModal", new Vector2(1540f, 900f), Vector2.zero);
            _modalCanvasGroup = _modalRect.gameObject.AddComponent<CanvasGroup>();
            var modalImg = _modalRect.gameObject.AddComponent<Image>();
            modalImg.sprite = _filigreeSprite;
            modalImg.type = Image.Type.Sliced;

            // Top Header Area
            var headerBar = CreateTopLeftRect(_modalRect, "HeaderBar", new Vector2(24f, -14f), new Vector2(1492f, 68f));

            _headerTitleText = CreateCrispText(headerBar, "Title", "AWAKENED SKILL TREE", 17, TextAnchor.MiddleLeft, new Vector2(10f, -4f), new Vector2(540f, 26f), gold, FontStyle.Bold);
            _headerSubText = CreateCrispText(headerBar, "Sub", "Select a node, inspect its blessing, then click Apply Skill to grow your tree", 11, TextAnchor.MiddleLeft, new Vector2(10f, -34f), new Vector2(560f, 20f), silver);

            CreateTabButton(headerBar, "TabSkills", "Skill Tree  [Tab]", new Vector2(610f, -16f), new Vector2(146f, 34f), true, null);
            CreateTabButton(headerBar, "TabStatus", "Hunter Status  [C]", new Vector2(766f, -16f), new Vector2(154f, 34f), false, () => _onOpenStatusRequested?.Invoke());

            var ptsPill = CreateTopLeftRect(headerBar, "SkillPtsPill", new Vector2(968f, -16f), new Vector2(186f, 34f));
            var ptsImg = ptsPill.gameObject.AddComponent<Image>();
            ptsImg.sprite = _softPillSprite;
            ptsImg.color = new Color(0.18f, 0.16f, 0.10f, 0.92f);
            _skillPointsBadgeText = CreateCrispText(ptsPill, "PtsTxt", "Skill Points: 1", 13, TextAnchor.MiddleCenter, new Vector2(0f, -5f), new Vector2(186f, 24f), gold, FontStyle.Bold);

            CreateActionButton(headerBar, "ResetTreeBtn", "Reset Tree", new Vector2(1166f, -16f), new Vector2(106f, 34f), () =>
            {
                if (HunterStats.Instance != null)
                {
                    HunterStats.Instance.ResetSkillsForCurrentClass();
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.04f);
                    RefreshNodesAndTree(animateGrowthPop: true);
                }
            });

            CreateActionButton(headerBar, "ResetViewBtn", "Center", new Vector2(1280f, -16f), new Vector2(88f, 34f), ResetView);
            CreateActionButton(headerBar, "CloseBtn", "Close [Tab]", new Vector2(1376f, -16f), new Vector2(106f, 34f), () => _onCloseRequested?.Invoke());

            var div = CreateTopLeftRect(_modalRect, "HeaderDivider", new Vector2(24f, -86f), new Vector2(1492f, 1.5f));
            div.gameObject.AddComponent<Image>().color = new Color(0.76f, 0.65f, 0.45f, 0.32f);

            // Left Interactive Tree Viewport (1136 x 760)
            _viewportRect = CreateTopLeftRect(_modalRect, "TreeViewport", new Vector2(24f, -92f), new Vector2(1136f, 760f));
            var vpBg = _viewportRect.gameObject.AddComponent<Image>();
            vpBg.color = new Color(0.024f, 0.027f, 0.040f, 0.92f);
            _viewportRect.gameObject.AddComponent<RectMask2D>();

            var panZoom = _viewportRect.gameObject.AddComponent<TreeViewportInput>();
            panZoom.Init(HandleViewportDrag, HandleViewportScroll);

            // Tree Content Container (pan & zoom target)
            _treeContentRect = CreateCenteredRect(_viewportRect, "TreeContent", new Vector2(1280f, 920f), _currentPan);
            _treeContentRect.localScale = Vector3.one * _currentZoom;

            // Layer 0: Atmospheric Backdrop, Horizon & Connection Filaments
            var treeGo = new GameObject("OrganicTreeCanvas");
            treeGo.transform.SetParent(_treeContentRect, false);
            var treeRt = treeGo.AddComponent<RectTransform>();
            treeRt.anchorMin = Vector2.zero;
            treeRt.anchorMax = Vector2.one;
            treeRt.offsetMin = Vector2.zero;
            treeRt.offsetMax = Vector2.zero;
            treeGo.AddComponent<CanvasRenderer>();
            _treeGraphic = treeGo.AddComponent<TreeOrganicCanvasGraphic>();
            _treeGraphic.raycastTarget = false;

            // Layer 1: Live 3D Blender Multi-Stage Tree & Roots RenderTexture
            var rtGo = new GameObject("Blender3DTreeRender");
            rtGo.transform.SetParent(_treeContentRect, false);
            var rtRect = rtGo.AddComponent<RectTransform>();
            rtRect.anchorMin = Vector2.zero;
            rtRect.anchorMax = Vector2.one;
            rtRect.offsetMin = Vector2.zero;
            rtRect.offsetMax = Vector2.zero;
            _preview3DImage = rtGo.AddComponent<RawImage>();
            _preview3DImage.raycastTarget = false;
            _preview3DImage.color = Color.white;
            if (_preview3D != null && _preview3D.Texture != null)
            {
                _preview3DImage.texture = _preview3D.Texture;
            }

            // Layer 2: World Branch Labels inside tree space
            _leftBranchHeaderText = CreateCenteredCrispText(_treeContentRect, "LeftBranchLbl", "LEFT BRANCH", 13, new Vector2(-365f, 428f), new Vector2(260f, 24f), gold);
            _centerBranchHeaderText = CreateCenteredCrispText(_treeContentRect, "CenterBranchLbl", "CENTER CROWN", 12, new Vector2(0f, 434f), new Vector2(240f, 22f), gold);
            _rightBranchHeaderText = CreateCenteredCrispText(_treeContentRect, "RightBranchLbl", "RIGHT BRANCH", 13, new Vector2(365f, 428f), new Vector2(260f, 24f), gold);
            _darkRootsLabelText = CreateCenteredCrispText(_treeContentRect, "DarkRootsLbl", "SHADOW ROOTS  ·  MONARCH'S PACT", 11, new Vector2(0f, -138f), new Vector2(340f, 20f), new Color(0.72f, 0.52f, 0.90f, 0.88f));

            // Right-Side Growth + Selected Skill Inspector + Apply Panel (344 x 760)
            BuildRightInspectorPanel(_modalRect, gold, ivory, silver);

            // Bottom Hint & Zoom Bar
            var footerBar = CreateTopLeftRect(_modalRect, "FooterBar", new Vector2(24f, -856f), new Vector2(1492f, 32f));
            CreateCrispText(footerBar, "Hint", "Click Node: Select   ·   Click Apply Skill: Awaken & Grow Tree   ·   Drag: Pan   ·   Scroll: Zoom   ·   [Tab] Close   ·   [C] Status", 11, TextAnchor.MiddleLeft, new Vector2(10f, -4f), new Vector2(1260f, 22f), silver);
            _zoomLabelText = CreateCrispText(footerBar, "ZoomLbl", "Zoom: 85%", 11, TextAnchor.MiddleRight, new Vector2(1290f, -4f), new Vector2(190f, 22f), gold);

            BuildTooltip(_modalRect, gold, ivory, silver);

            _rootOverlay.SetActive(false);
            ApplyPanAndZoom();
        }

        private void BuildRightInspectorPanel(Transform parent, Color gold, Color ivory, Color silver)
        {
            var panel = CreateTopLeftRect(parent, "InspectorPanel", new Vector2(1172f, -92f), new Vector2(344f, 760f));
            var panelImg = panel.gameObject.AddComponent<Image>();
            panelImg.sprite = _filigreeSprite;
            panelImg.type = Image.Type.Sliced;
            panelImg.color = new Color(0.95f, 0.95f, 1.0f, 0.96f);

            // Section 1: Blender 3D Tree & Root Growth Status + Progress Bars
            CreateCrispText(panel, "GrowthHeader", "WORLD-TREE GROWTH", 13, TextAnchor.MiddleLeft, new Vector2(20f, -16f), new Vector2(304f, 22f), gold, FontStyle.Bold);
            _growthTreeStageText = CreateCrispText(panel, "TreeStageTxt", "Canopy: Stage 0/5 — Awakened Seed", 12, TextAnchor.MiddleLeft, new Vector2(20f, -42f), new Vector2(304f, 20f), ivory);
            _growthTreeProgressFill = CreateGrowthProgressBar(panel, "TreeProgressBar", new Vector2(20f, -66f), new Vector2(304f, 6f), new Color(0.95f, 0.78f, 0.36f, 0.96f));
            _growthRootStageText = CreateCrispText(panel, "RootStageTxt", "Roots:  Stage 0/5 — Seed Rootlet", 12, TextAnchor.MiddleLeft, new Vector2(20f, -78f), new Vector2(304f, 20f), new Color(0.76f, 0.60f, 0.92f, 0.95f));
            _growthRootProgressFill = CreateGrowthProgressBar(panel, "RootProgressBar", new Vector2(20f, -102f), new Vector2(304f, 6f), new Color(0.68f, 0.38f, 0.96f, 0.96f));
            _growthCountText = CreateCrispText(panel, "AwakenedCountTxt", "Skills Awakened: 0 / 13", 11, TextAnchor.MiddleLeft, new Vector2(20f, -112f), new Vector2(304f, 18f), silver);

            var div1 = CreateTopLeftRect(panel, "Div1", new Vector2(20f, -138f), new Vector2(304f, 1f));
            div1.gameObject.AddComponent<Image>().color = new Color(0.76f, 0.65f, 0.45f, 0.28f);

            // Section 2: Selected Skill Details
            CreateCrispText(panel, "SelHeader", "SELECTED SKILL", 12, TextAnchor.MiddleLeft, new Vector2(20f, -150f), new Vector2(180f, 20f), silver, FontStyle.Bold);
            _selectedStateText = CreateCrispText(panel, "SelState", "AVAILABLE", 11, TextAnchor.MiddleRight, new Vector2(190f, -150f), new Vector2(134f, 20f), gold, FontStyle.Bold);

            _selectedTitleText = CreateCrispText(panel, "SelTitle", "Select a Skill Node", 17, TextAnchor.UpperLeft, new Vector2(20f, -178f), new Vector2(304f, 44f), gold, FontStyle.Bold);
            _selectedTitleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _selectedTitleText.verticalOverflow = VerticalWrapMode.Overflow;

            _selectedMetaText = CreateCrispText(panel, "SelMeta", "", 11, TextAnchor.UpperLeft, new Vector2(20f, -218f), new Vector2(304f, 40f), silver);
            _selectedMetaText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _selectedMetaText.verticalOverflow = VerticalWrapMode.Overflow;

            var div2 = CreateTopLeftRect(panel, "Div2", new Vector2(20f, -262f), new Vector2(304f, 1f));
            div2.gameObject.AddComponent<Image>().color = new Color(0.76f, 0.65f, 0.45f, 0.22f);

            _selectedDescText = CreateCrispText(panel, "SelDesc", "Click any node on the tree to inspect its bonuses, then press Apply Skill below.", 13, TextAnchor.UpperLeft, new Vector2(20f, -274f), new Vector2(304f, 266f), ivory);
            _selectedDescText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _selectedDescText.verticalOverflow = VerticalWrapMode.Overflow;

            _selectedReqText = CreateCrispText(panel, "SelReq", "", 12, TextAnchor.UpperLeft, new Vector2(20f, -550f), new Vector2(304f, 118f), gold, FontStyle.Italic);
            _selectedReqText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _selectedReqText.verticalOverflow = VerticalWrapMode.Overflow;

            // Section 3: Explicit APPLY SKILL Button
            var applyRect = CreateTopLeftRect(panel, "ApplySkillBtn", new Vector2(22f, -688f), new Vector2(300f, 48f));
            _applyButtonImg = applyRect.gameObject.AddComponent<Image>();
            _applyButtonImg.sprite = _filigreeSprite;
            _applyButtonImg.type = Image.Type.Sliced;

            _applyButton = applyRect.gameObject.AddComponent<Button>();
            _applyButton.targetGraphic = _applyButtonImg;
            _applyButton.onClick.AddListener(OnApplySelectedSkill);

            _applyButtonText = CreateCrispText(applyRect, "ApplyTxt", "APPLY SKILL", 14, TextAnchor.MiddleCenter, new Vector2(0f, -7f), new Vector2(300f, 34f), gold, FontStyle.Bold);
        }

        private void BuildTooltip(Transform parent, Color gold, Color ivory, Color silver)
        {
            _tooltipRect = CreateTopLeftRect(parent, "NodeTooltip", Vector2.zero, new Vector2(344f, 232f));
            _tooltipRect.pivot = new Vector2(0f, 1f);
            _tooltipBg = _tooltipRect.gameObject.AddComponent<Image>();
            _tooltipBg.sprite = _filigreeSprite;
            _tooltipBg.type = Image.Type.Sliced;
            _tooltipBg.raycastTarget = false;

            _tooltipTitleText = CreateCrispText(_tooltipRect, "TipTitle", "", 14, TextAnchor.MiddleLeft, new Vector2(16f, -12f), new Vector2(218f, 24f), gold, FontStyle.Bold);
            _tooltipTitleText.raycastTarget = false;

            _tooltipStateText = CreateCrispText(_tooltipRect, "TipState", "", 11, TextAnchor.MiddleRight, new Vector2(234f, -12f), new Vector2(94f, 24f), ivory, FontStyle.Bold);
            _tooltipStateText.raycastTarget = false;

            _tooltipMetaText = CreateCrispText(_tooltipRect, "TipMeta", "", 11, TextAnchor.UpperLeft, new Vector2(16f, -38f), new Vector2(312f, 34f), silver);
            _tooltipMetaText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tooltipMetaText.verticalOverflow = VerticalWrapMode.Overflow;
            _tooltipMetaText.raycastTarget = false;

            var div = CreateTopLeftRect(_tooltipRect, "TipDiv", new Vector2(16f, -74f), new Vector2(312f, 1f));
            var divImg = div.gameObject.AddComponent<Image>();
            divImg.color = new Color(0.74f, 0.64f, 0.46f, 0.30f);
            divImg.raycastTarget = false;

            _tooltipBodyText = CreateCrispText(_tooltipRect, "TipBody", "", 12, TextAnchor.UpperLeft, new Vector2(16f, -82f), new Vector2(312f, 88f), ivory);
            _tooltipBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tooltipBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            _tooltipBodyText.raycastTarget = false;

            _tooltipFooterText = CreateCrispText(_tooltipRect, "TipFooter", "", 11, TextAnchor.UpperLeft, new Vector2(16f, -174f), new Vector2(312f, 44f), gold, FontStyle.Italic);
            _tooltipFooterText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tooltipFooterText.verticalOverflow = VerticalWrapMode.Overflow;
            _tooltipFooterText.raycastTarget = false;

            _tooltipRect.gameObject.SetActive(false);
        }

        private void EnsureTreeBuiltForCurrentClass()
        {
            HeroClassType cls = HunterStats.Instance != null ? HunterStats.Instance.selectedClass : HeroClassType.Knight;
            if (_builtForClass == cls && _nodeWidgets.Count > 0) return;

            _builtForClass = cls;

            for (int i = 0; i < _spawnedNodeObjects.Count; i++)
            {
                if (_spawnedNodeObjects[i] != null) Destroy(_spawnedNodeObjects[i]);
            }
            _spawnedNodeObjects.Clear();
            _nodeWidgets.Clear();

            UpdateClassHeaders(cls);

            var nodes = SkillTreeCatalog.GetTreeForClass(cls);
            for (int i = 0; i < nodes.Count; i++)
            {
                CreateNodeWidget(nodes[i]);
            }
        }

        private void EnsureDefaultSelection()
        {
            HeroClassType cls = HunterStats.Instance != null ? HunterStats.Instance.selectedClass : HeroClassType.Knight;
            if (!string.IsNullOrEmpty(_selectedNodeId) && SkillTreeCatalog.FindNode(cls, _selectedNodeId) != null)
                return;

            var nodes = SkillTreeCatalog.GetTreeForClass(cls);
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].side == SkillBranchSide.Origin)
                {
                    _selectedNodeId = nodes[i].id;
                    return;
                }
            }
        }

        private void UpdateClassHeaders(HeroClassType cls)
        {
            switch (cls)
            {
                case HeroClassType.Knight:
                    _headerTitleText.text = "VANGUARD KNIGHT  ·  AWAKENED SKILL TREE";
                    _leftBranchHeaderText.text = "WAR AXE  ·  CLEAVE";
                    if (_centerBranchHeaderText != null) _centerBranchHeaderText.text = "WARLORD  ·  COLOSSUS";
                    _rightBranchHeaderText.text = "HEAVY GUARD  ·  AEGIS";
                    break;
                case HeroClassType.Archer:
                    _headerTitleText.text = "FOREST ARCHER  ·  AWAKENED SKILL TREE";
                    _leftBranchHeaderText.text = "PRECISION  ·  RAPID DRAW";
                    if (_centerBranchHeaderText != null) _centerBranchHeaderText.text = "HORIZON  ·  SNIPER";
                    _rightBranchHeaderText.text = "WINDSTRIDE  ·  MOBILITY";
                    break;
                case HeroClassType.Ninja:
                    _headerTitleText.text = "SHADOW NINJA  ·  AWAKENED SKILL TREE";
                    _leftBranchHeaderText.text = "CRIMSON SHURIKEN  ·  VENOM";
                    if (_centerBranchHeaderText != null) _centerBranchHeaderText.text = "SHINOBI  ·  ASURA";
                    _rightBranchHeaderText.text = "SHADOW DASH  ·  PHANTOM";
                    break;
            }
        }

        private void CreateNodeWidget(SkillNodeDef def)
        {
            float size = def.isDarkRoot
                ? (def.isCapstone ? 52f : 44f)
                : (def.side == SkillBranchSide.Origin || def.isCapstone ? 56f : 46f);

            var nodeRt = CreateCenteredRect(_treeContentRect, $"Node_{def.id}", new Vector2(size, size), def.treePosition);
            _spawnedNodeObjects.Add(nodeRt.gameObject);

            // Selection Highlight Ring (shown only when this node is selected)
            var selGo = new GameObject("SelectRing");
            selGo.transform.SetParent(nodeRt, false);
            var selRt = selGo.AddComponent<RectTransform>();
            selRt.anchorMin = Vector2.zero;
            selRt.anchorMax = Vector2.one;
            selRt.offsetMin = new Vector2(-15f, -15f);
            selRt.offsetMax = new Vector2(15f, 15f);
            var selectRingImg = selGo.AddComponent<Image>();
            selectRingImg.sprite = _nodeRingSprite;
            selectRingImg.color = new Color(0.42f, 0.94f, 1.0f, 0.98f);
            selectRingImg.raycastTarget = false;
            selectRingImg.enabled = false;

            // Outer State Ring
            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(nodeRt, false);
            var ringRt = ringGo.AddComponent<RectTransform>();
            ringRt.anchorMin = Vector2.zero;
            ringRt.anchorMax = Vector2.one;
            ringRt.offsetMin = new Vector2(-9f, -9f);
            ringRt.offsetMax = new Vector2(9f, 9f);
            var ringImg = ringGo.AddComponent<Image>();
            ringImg.sprite = _nodeRingSprite;
            ringImg.raycastTarget = false;

            // Main Disc / Dark Root Socket
            var bgImg = nodeRt.gameObject.AddComponent<Image>();
            bgImg.sprite = (def.isDarkRoot || def.isDormantRoot) ? _rootSocketSprite : _nodeDiscSprite;

            // Procedural Vector Symbol inside node (explicit CanvasRenderer!)
            var symGo = new GameObject("Symbol");
            symGo.transform.SetParent(nodeRt, false);
            var symRt = symGo.AddComponent<RectTransform>();
            symRt.anchorMin = Vector2.zero;
            symRt.anchorMax = Vector2.one;
            symRt.offsetMin = new Vector2(8f, 8f);
            symRt.offsetMax = new Vector2(-8f, -8f);
            symGo.AddComponent<CanvasRenderer>();
            var symbol = symGo.AddComponent<SkillNodeSymbolGraphic>();
            symbol.raycastTarget = false;
            symbol.SetIcon(def.iconType, Color.white);

            // Compact Label below node
            string shortLabel = def.isDormantRoot ? "SEALED" : def.displayName;
            var nameTxt = CreateCenteredCrispText(
                nodeRt,
                "Label",
                shortLabel,
                def.isDormantRoot ? 9 : 10,
                new Vector2(0f, -size * 0.5f - 13f),
                new Vector2(150f, 18f),
                new Color(0.88f, 0.86f, 0.80f, 0.90f));
            nameTxt.raycastTarget = false;

            Text costTxt = null;
            Text levelTxt = null;
            if (!def.isDormantRoot)
            {
                costTxt = CreateCenteredCrispText(
                    nodeRt,
                    "Cost",
                    $"{def.cost}",
                    10,
                    new Vector2(size * 0.36f, -size * 0.36f),
                    new Vector2(24f, 18f),
                    def.isDarkRoot ? new Color(0.80f, 0.58f, 1.0f, 0.95f) : new Color(0.95f, 0.82f, 0.45f, 0.95f),
                    FontStyle.Bold);
                costTxt.raycastTarget = false;

                if (def.requiredLevel > 1)
                {
                    levelTxt = CreateCenteredCrispText(
                        nodeRt,
                        "ReqLv",
                        $"Lv.{def.requiredLevel}",
                        9,
                        new Vector2(-size * 0.40f, size * 0.40f),
                        new Vector2(38f, 16f),
                        new Color(0.82f, 0.78f, 0.68f, 0.86f),
                        FontStyle.Bold);
                    levelTxt.raycastTarget = false;
                }
            }

            var btn = nodeRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bgImg;
            btn.transition = Selectable.Transition.None;
            string capturedId = def.id;
            btn.onClick.AddListener(() => OnNodeSelected(capturedId));

            var hover = nodeRt.gameObject.AddComponent<SkillNodeHoverProxy>();
            hover.Init(def, ShowTooltip, HideTooltipForNode);

            _nodeWidgets[def.id] = new NodeWidget
            {
                def = def,
                root = nodeRt,
                bgImg = bgImg,
                ringImg = ringImg,
                selectRingImg = selectRingImg,
                symbol = symbol,
                nameText = nameTxt,
                costText = costTxt,
                levelText = levelTxt,
                button = btn
            };
        }

        private void RefreshNodesAndTree(bool animateGrowthPop)
        {
            var stats = HunterStats.Instance;
            if (stats == null) return;

            _skillPointsBadgeText.text = $"Skill Points: {stats.AvailableSkillPoints}";
            _skillPointsBadgeText.color = stats.AvailableSkillPoints > 0
                ? new Color(0.95f, 0.82f, 0.46f, 1f)
                : new Color(0.70f, 0.70f, 0.68f, 0.85f);

            var nodes = SkillTreeCatalog.GetTreeForClass(stats.selectedClass);
            var states = new Dictionary<string, SkillNodeState>(nodes.Count);
            Color classAccent = GetClassAccent(stats.selectedClass);

            int upperPurchased = 0;
            int upperTotal = 0;
            int darkPurchased = 0;
            int darkTotal = 0;

            for (int i = 0; i < nodes.Count; i++)
            {
                var def = nodes[i];
                SkillNodeState st = stats.GetSkillNodeState(def);
                states[def.id] = st;

                if (def.isDarkRoot || def.isDormantRoot)
                {
                    darkTotal++;
                    if (st == SkillNodeState.Purchased) darkPurchased++;
                }
                else
                {
                    upperTotal++;
                    if (st == SkillNodeState.Purchased) upperPurchased++;
                }

                if (_nodeWidgets.TryGetValue(def.id, out var w))
                {
                    w.lastState = st;
                    ApplyNodeVisualState(w, st, classAccent, def.id == _selectedNodeId);
                }
            }

            if (_treeGraphic != null)
            {
                _treeGraphic.SetTreeState(stats.selectedClass, nodes, states);
            }

            int upperStage = ComputeUpperStage(upperPurchased);
            int rootStage = ComputeRootStage(upperPurchased, darkPurchased);

            if (_preview3D != null)
            {
                _preview3D.UpdateStages(upperStage, rootStage, stats.selectedClass, animateGrowthPop);
            }

            _growthTreeStageText.text = $"Canopy: Stage {upperStage}/5 — {UpperStageNames[upperStage]}";
            _growthRootStageText.text = $"Roots:  Stage {rootStage}/5 — {RootStageNames[rootStage]}";
            if (_growthTreeProgressFill != null)
            {
                _growthTreeProgressFill.fillAmount = upperTotal > 0 ? Mathf.Clamp01((float)upperPurchased / upperTotal) : 0f;
                _growthTreeProgressFill.color = classAccent;
            }
            if (_growthRootProgressFill != null)
            {
                _growthRootProgressFill.fillAmount = darkTotal > 0 ? Mathf.Clamp01((float)darkPurchased / darkTotal) : 0f;
            }
            _growthCountText.text = $"Light: {upperPurchased}/{upperTotal}   ·   Dark Roots: {darkPurchased}/{darkTotal}";

            RefreshInspectorPanel();

            if (_hoveredNode != null)
            {
                ShowTooltip(_hoveredNode);
            }
        }

        private static int ComputeUpperStage(int upperPurchased)
        {
            if (upperPurchased <= 0) return 0;  // Seed
            if (upperPurchased <= 3) return 1;  // Sapling
            if (upperPurchased <= 7) return 2;  // Growing Tree
            if (upperPurchased <= 12) return 3; // Mature Tree
            if (upperPurchased <= 16) return 4; // Ancient Great-Tree
            return 5;                           // Monarch World-Tree (17..21)
        }

        private static int ComputeRootStage(int upperPurchased, int darkPurchased)
        {
            if (darkPurchased > 0)
            {
                if (darkPurchased <= 2) return 1;
                if (darkPurchased <= 4) return 2;
                if (darkPurchased <= 6) return 3;
                if (darkPurchased <= 8) return 4;
                return 5;
            }
            return upperPurchased > 0 ? 1 : 0;
        }

        private void ApplyNodeVisualState(NodeWidget w, SkillNodeState st, Color classAccent, bool isSelected)
        {
            if (w.selectRingImg != null)
            {
                w.selectRingImg.enabled = isSelected;
            }

            if (w.levelText != null)
            {
                if (st == SkillNodeState.Purchased || w.def.isDormantRoot || w.def.requiredLevel <= 1)
                {
                    w.levelText.text = string.Empty;
                }
                else
                {
                    var stats = HunterStats.Instance;
                    bool levelMet = stats != null && stats.level >= w.def.requiredLevel;
                    bool statsMet = stats != null && stats.AreStatRequirementsMet(w.def);
                    w.levelText.text = $"Lv.{w.def.requiredLevel}";
                    if (!levelMet)
                        w.levelText.color = new Color(0.92f, 0.48f, 0.42f, 0.86f);
                    else if (!statsMet)
                        w.levelText.color = new Color(0.92f, 0.72f, 0.36f, 0.88f);
                    else
                        w.levelText.color = new Color(0.76f, 0.92f, 0.68f, 0.90f);
                }
            }

            if (w.def.isDarkRoot)
            {
                switch (st)
                {
                    case SkillNodeState.Purchased:
                        w.bgImg.color = new Color(0.55f, 0.30f, 0.85f, 0.98f);
                        w.ringImg.color = new Color(0.78f, 0.42f, 1.0f, 0.96f);
                        w.symbol.SetIcon(w.def.iconType, new Color(0.96f, 0.88f, 1.0f, 1f));
                        w.nameText.color = new Color(0.90f, 0.78f, 1.0f, 0.98f);
                        if (w.costText != null)
                        {
                            w.costText.text = "OK";
                            w.costText.color = new Color(0.78f, 0.56f, 1.0f, 1f);
                        }
                        break;
                    case SkillNodeState.Available:
                        w.bgImg.color = new Color(0.35f, 0.24f, 0.52f, 0.96f);
                        w.ringImg.color = new Color(0.74f, 0.48f, 0.98f, 0.88f);
                        w.symbol.SetIcon(w.def.iconType, new Color(0.88f, 0.74f, 1.0f, 0.96f));
                        w.nameText.color = new Color(0.86f, 0.76f, 0.96f, 0.94f);
                        if (w.costText != null)
                        {
                            w.costText.text = $"{w.def.cost}";
                            w.costText.color = new Color(0.84f, 0.62f, 1.0f, 1f);
                        }
                        break;
                    default:
                        w.bgImg.color = new Color(0.68f, 0.64f, 0.78f, 0.90f);
                        w.ringImg.color = new Color(0.34f, 0.20f, 0.48f, 0.36f);
                        w.symbol.SetIcon(w.def.iconType, new Color(0.50f, 0.38f, 0.64f, 0.58f));
                        w.nameText.color = new Color(0.56f, 0.46f, 0.66f, 0.64f);
                        if (w.costText != null)
                        {
                            w.costText.text = $"{w.def.cost}";
                            w.costText.color = new Color(0.58f, 0.46f, 0.70f, 0.64f);
                        }
                        break;
                }
                return;
            }

            switch (st)
            {
                case SkillNodeState.Purchased:
                    w.bgImg.color = Color.Lerp(new Color(0.22f, 0.20f, 0.14f, 0.98f), classAccent, 0.42f);
                    w.ringImg.color = new Color(classAccent.r, classAccent.g, classAccent.b, 0.95f);
                    w.symbol.SetIcon(w.def.iconType, new Color(1f, 0.97f, 0.88f, 1f));
                    w.nameText.color = new Color(0.98f, 0.94f, 0.82f, 0.98f);
                    if (w.costText != null)
                    {
                        w.costText.text = "OK";
                        w.costText.color = new Color(0.55f, 0.96f, 0.62f, 1f);
                    }
                    break;

                case SkillNodeState.Available:
                    w.bgImg.color = new Color(0.16f, 0.18f, 0.22f, 0.96f);
                    w.ringImg.color = new Color(0.94f, 0.84f, 0.52f, 0.90f);
                    w.symbol.SetIcon(w.def.iconType, new Color(0.96f, 0.90f, 0.72f, 0.98f));
                    w.nameText.color = new Color(0.94f, 0.90f, 0.78f, 0.95f);
                    if (w.costText != null)
                    {
                        w.costText.text = $"{w.def.cost}";
                        w.costText.color = new Color(0.96f, 0.82f, 0.44f, 1f);
                    }
                    break;

                case SkillNodeState.Locked:
                    w.bgImg.color = new Color(0.09f, 0.10f, 0.13f, 0.92f);
                    w.ringImg.color = new Color(0.45f, 0.43f, 0.39f, 0.36f);
                    w.symbol.SetIcon(w.def.iconType, new Color(0.52f, 0.52f, 0.50f, 0.58f));
                    w.nameText.color = new Color(0.62f, 0.60f, 0.56f, 0.65f);
                    if (w.costText != null)
                    {
                        w.costText.text = $"{w.def.cost}";
                        w.costText.color = new Color(0.58f, 0.54f, 0.48f, 0.60f);
                    }
                    break;

                case SkillNodeState.DormantRoot:
                    w.bgImg.color = new Color(0.85f, 0.80f, 0.95f, 0.92f);
                    w.ringImg.color = new Color(0.32f, 0.18f, 0.44f, 0.34f);
                    w.symbol.SetIcon(w.def.iconType, new Color(0.44f, 0.32f, 0.56f, 0.54f));
                    w.nameText.color = new Color(0.48f, 0.38f, 0.58f, 0.60f);
                    break;
            }
        }

        private static Color GetClassAccent(HeroClassType cls)
        {
            switch (cls)
            {
                case HeroClassType.Knight: return new Color(0.95f, 0.72f, 0.34f, 1f);
                case HeroClassType.Archer: return new Color(0.46f, 0.90f, 0.58f, 1f);
                case HeroClassType.Ninja: return new Color(0.94f, 0.38f, 0.42f, 1f);
                default: return new Color(0.86f, 0.74f, 0.48f, 1f);
            }
        }

        private void OnNodeSelected(string nodeId)
        {
            float now = Time.unscaledTime;
            bool isDoubleClick = (_lastClickedNodeId == nodeId) && (now - _lastClickTime <= 0.34f);
            _lastClickedNodeId = nodeId;
            _lastClickTime = now;

            _selectedNodeId = nodeId;
            if (isDoubleClick && HunterStats.Instance != null)
            {
                var def = SkillTreeCatalog.FindNode(HunterStats.Instance.selectedClass, nodeId);
                if (def != null && HunterStats.Instance.GetSkillNodeState(def) == SkillNodeState.Available)
                {
                    OnApplySelectedSkill();
                    return;
                }
            }

            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.03f);
            RefreshNodesAndTree(animateGrowthPop: false);
        }

        private void OnApplySelectedSkill()
        {
            var stats = HunterStats.Instance;
            if (stats == null || string.IsNullOrEmpty(_selectedNodeId)) return;

            if (stats.TryPurchaseSkill(_selectedNodeId))
            {
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("levelup", 0.05f);
                if (_nodeWidgets.TryGetValue(_selectedNodeId, out var w))
                {
                    Color col = w.def.isDarkRoot ? new Color(0.76f, 0.42f, 1.0f, 1f) : GetClassAccent(stats.selectedClass);
                    SpawnNodeUnlockBurst(w.def.treePosition, col);
                }
                RefreshNodesAndTree(animateGrowthPop: true);
            }
            else
            {
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.02f);
            }
        }

        private void SpawnNodeUnlockBurst(Vector2 treePos, Color col)
        {
            if (_treeContentRect == null || _nodeRingSprite == null) return;
            var burstRt = CreateCenteredRect(_treeContentRect, "NodeUnlockBurst", new Vector2(48f, 48f), treePos);
            var img = burstRt.gameObject.AddComponent<Image>();
            img.sprite = _nodeRingSprite;
            img.color = col;
            img.raycastTarget = false;
            _activeBursts.Add(new UnlockBurstAnim
            {
                img = img,
                elapsed = 0f,
                duration = 0.55f,
                startSize = 54f,
                endSize = 185f,
                baseColor = col
            });
        }

        private Image CreateGrowthProgressBar(Transform parent, string name, Vector2 pos, Vector2 size, Color fillCol)
        {
            var track = CreateTopLeftRect(parent, name, pos, size);
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.sprite = _softPillSprite;
            trackImg.color = new Color(0.06f, 0.07f, 0.10f, 0.92f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(track, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = _softPillSprite;
            fillImg.color = fillCol;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 0f;
            return fillImg;
        }

        private static string FormatNodeMeta(SkillNodeDef def, bool includeRequirements, bool includeCost)
        {
            var parts = new List<string>(4) { def.branchLabel };
            if (includeRequirements)
            {
                parts.Add($"Req Lv.{def.requiredLevel}");
                if (def.statRequirements != null && def.statRequirements.Length > 0)
                {
                    var statParts = new string[def.statRequirements.Length];
                    for (int i = 0; i < def.statRequirements.Length; i++)
                    {
                        var r = def.statRequirements[i];
                        statParts[i] = $"{HunterStats.GetStatShortCode(r.stat)} {r.minValue}";
                    }
                    parts.Add(string.Join(", ", statParts));
                }
            }
            if (includeCost)
            {
                parts.Add($"Cost: {def.cost} pt");
            }
            return string.Join("  ·  ", parts);
        }

        private void RefreshInspectorPanel()
        {
            var stats = HunterStats.Instance;
            if (stats == null || string.IsNullOrEmpty(_selectedNodeId))
            {
                _selectedTitleText.text = "Select a Skill Node";
                _selectedStateText.text = "";
                _selectedMetaText.text = "";
                _selectedDescText.text = "Click any node on the tree to inspect its details, then click APPLY SKILL below to awaken it.";
                _selectedReqText.text = "";
                SetApplyButtonState(false, "SELECT A NODE");
                return;
            }

            var def = SkillTreeCatalog.FindNode(stats.selectedClass, _selectedNodeId);
            if (def == null) return;

            SkillNodeState state = stats.GetSkillNodeState(def);
            _selectedTitleText.text = def.displayName;
            _selectedDescText.text = def.description;

            switch (state)
            {
                case SkillNodeState.Available:
                    _selectedStateText.text = "AVAILABLE";
                    _selectedStateText.color = new Color(0.96f, 0.82f, 0.44f, 1f);
                    _selectedMetaText.text = FormatNodeMeta(def, includeRequirements: true, includeCost: true);
                    _selectedReqText.text = "Ready to awaken. Press APPLY SKILL below to unlock this blessing and grow your tree.";
                    _selectedReqText.color = new Color(0.95f, 0.86f, 0.52f, 0.98f);
                    SetApplyButtonState(true, $"APPLY SKILL  (-{def.cost} PT)");
                    break;

                case SkillNodeState.Purchased:
                    _selectedStateText.text = "UNLOCKED";
                    _selectedStateText.color = new Color(0.50f, 0.95f, 0.58f, 1f);
                    _selectedMetaText.text = FormatNodeMeta(def, includeRequirements: false, includeCost: true);
                    _selectedReqText.text = "This blessing is active on your hunter.";
                    _selectedReqText.color = new Color(0.62f, 0.88f, 0.68f, 0.95f);
                    SetApplyButtonState(false, "ALREADY AWAKENED");
                    break;

                case SkillNodeState.DormantRoot:
                    _selectedStateText.text = "SEALED";
                    _selectedStateText.color = new Color(0.70f, 0.52f, 0.88f, 0.98f);
                    _selectedMetaText.text = def.branchLabel;
                    _selectedReqText.text = "Sealed Shadow Root — reserved for future dark skills.";
                    _selectedReqText.color = new Color(0.68f, 0.52f, 0.82f, 0.94f);
                    SetApplyButtonState(false, "SEALED ROOT");
                    break;

                default:
                    _selectedStateText.text = "LOCKED";
                    _selectedStateText.color = new Color(0.88f, 0.44f, 0.38f, 0.98f);
                    _selectedMetaText.text = FormatNodeMeta(def, includeRequirements: true, includeCost: true);
                    stats.CanPurchaseSkill(def, out string reason);
                    _selectedReqText.text = string.IsNullOrEmpty(reason) ? "Requirements not met." : reason;
                    _selectedReqText.color = new Color(0.90f, 0.55f, 0.48f, 0.96f);
                    SetApplyButtonState(false, "REQUIREMENTS NOT MET");
                    break;
            }
        }

        private void SetApplyButtonState(bool interactable, string label)
        {
            if (_applyButton != null) _applyButton.interactable = interactable;
            if (_applyButtonText != null)
            {
                _applyButtonText.text = label;
                _applyButtonText.color = interactable
                    ? new Color(1.0f, 0.90f, 0.54f, 1f)
                    : new Color(0.62f, 0.60f, 0.58f, 0.72f);
            }
            if (_applyButtonImg != null)
            {
                _applyButtonImg.color = interactable
                    ? new Color(1.28f, 1.16f, 0.88f, 1f)
                    : new Color(0.55f, 0.55f, 0.58f, 0.65f);
            }
        }

        private void ShowTooltip(SkillNodeDef def)
        {
            if (def == null || _tooltipRect == null) return;
            _hoveredNode = def;

            var stats = HunterStats.Instance;
            SkillNodeState state = stats != null ? stats.GetSkillNodeState(def) : SkillNodeState.Locked;

            _tooltipTitleText.text = def.displayName;
            _tooltipBodyText.text = def.description;

            switch (state)
            {
                case SkillNodeState.Purchased:
                    _tooltipStateText.text = "UNLOCKED";
                    _tooltipStateText.color = new Color(0.50f, 0.95f, 0.58f, 1f);
                    _tooltipMetaText.text = FormatNodeMeta(def, includeRequirements: false, includeCost: true);
                    _tooltipFooterText.text = "Click to inspect in panel.";
                    _tooltipFooterText.color = new Color(0.62f, 0.88f, 0.68f, 0.95f);
                    break;

                case SkillNodeState.Available:
                    _tooltipStateText.text = "AVAILABLE";
                    _tooltipStateText.color = new Color(0.96f, 0.82f, 0.44f, 1f);
                    _tooltipMetaText.text = FormatNodeMeta(def, includeRequirements: true, includeCost: true);
                    _tooltipFooterText.text = "Click to select, then press APPLY SKILL.";
                    _tooltipFooterText.color = new Color(0.96f, 0.84f, 0.48f, 0.98f);
                    break;

                case SkillNodeState.DormantRoot:
                    _tooltipStateText.text = "SEALED";
                    _tooltipStateText.color = new Color(0.68f, 0.50f, 0.86f, 0.95f);
                    _tooltipMetaText.text = def.branchLabel;
                    _tooltipFooterText.text = "Dormant shadow root — sealed for future update.";
                    _tooltipFooterText.color = new Color(0.62f, 0.48f, 0.78f, 0.92f);
                    break;

                default:
                    _tooltipStateText.text = "LOCKED";
                    _tooltipStateText.color = new Color(0.86f, 0.42f, 0.38f, 0.95f);
                    _tooltipMetaText.text = FormatNodeMeta(def, includeRequirements: true, includeCost: true);
                    if (stats != null)
                    {
                        stats.CanPurchaseSkill(def, out string reason);
                        _tooltipFooterText.text = string.IsNullOrEmpty(reason) ? "Requirements not met." : reason;
                    }
                    else
                    {
                        _tooltipFooterText.text = "Requirements not met.";
                    }
                    _tooltipFooterText.color = new Color(0.90f, 0.55f, 0.48f, 0.95f);
                    break;
            }

            _tooltipRect.gameObject.SetActive(true);
            PositionTooltipNearPointer();
        }

        private void HideTooltipForNode(SkillNodeDef def)
        {
            if (_hoveredNode == def)
            {
                HideTooltip();
            }
        }

        private void HideTooltip()
        {
            _hoveredNode = null;
            if (_tooltipRect != null) _tooltipRect.gameObject.SetActive(false);
        }

        private void PositionTooltipNearPointer()
        {
            if (_tooltipRect == null || _modalRect == null || Mouse.current == null) return;
            Vector2 screenPos = Mouse.current.position.ReadValue();

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_modalRect, screenPos, null, out Vector2 localPt))
                return;

            float halfW = _modalRect.rect.width * 0.5f;
            float halfH = _modalRect.rect.height * 0.5f;
            float tipW = _tooltipRect.sizeDelta.x;
            float tipH = _tooltipRect.sizeDelta.y;

            float x = localPt.x + 20f;
            float y = localPt.y - 16f;

            if (x + tipW > halfW - 16f) x = localPt.x - tipW - 18f;
            if (y - tipH < -halfH + 16f) y = localPt.y + tipH + 14f;

            _tooltipRect.anchoredPosition = new Vector2(x + halfW, y - halfH);
        }

        private void HandleViewportDrag(Vector2 delta)
        {
            if (_viewportRect == null) return;
            Canvas c = GetComponentInParent<Canvas>();
            float scale = c != null && c.scaleFactor > 0.01f ? c.scaleFactor : 1f;
            _currentPan += delta / scale;
            _currentPan.x = Mathf.Clamp(_currentPan.x, -460f, 460f);
            _currentPan.y = Mathf.Clamp(_currentPan.y, -340f, 340f);
            ApplyPanAndZoom();
        }

        private void HandleViewportScroll(float scrollDeltaY)
        {
            if (Mathf.Abs(scrollDeltaY) < 0.01f) return;
            float step = Mathf.Sign(scrollDeltaY) * 0.09f;
            _currentZoom = Mathf.Clamp(_currentZoom + step, MinZoom, MaxZoom);
            ApplyPanAndZoom();
        }

        private void ApplyPanAndZoom()
        {
            if (_treeContentRect != null)
            {
                _treeContentRect.anchoredPosition = _currentPan;
                _treeContentRect.localScale = Vector3.one * _currentZoom;
            }
            if (_zoomLabelText != null)
            {
                _zoomLabelText.text = $"Zoom: {Mathf.RoundToInt(_currentZoom * 100f)}%";
            }
        }

        private RectTransform CreateAnchoredRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        private RectTransform CreateTopLeftRect(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            return CreateAnchoredRect(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
        }

        private RectTransform CreateCenteredRect(Transform parent, string name, Vector2 size, Vector2 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        private Text CreateCrispText(Transform parent, string name, string content, int ptSize, TextAnchor align, Vector2 pos, Vector2 boxSize, Color color, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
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
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;

            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
            sh.effectDistance = new Vector2(2.4f, -2.4f);
            return txt;
        }

        private Text CreateCenteredCrispText(Transform parent, string name, string content, int ptSize, Vector2 pos, Vector2 boxSize, Color color, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = boxSize * 3f;
            rect.localScale = Vector3.one * HiDpiScale;

            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = ptSize * 3;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.fontStyle = style;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;

            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(2.5f, -2.5f);
            return txt;
        }

        private void CreateActionButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Action onClick)
        {
            var rect = CreateTopLeftRect(parent, name, pos, size);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = _filigreeSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(1.08f, 1.04f, 0.96f, 0.96f);

            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateCrispText(rect, "Txt", label, 11, TextAnchor.MiddleCenter, new Vector2(0f, -4f), new Vector2(size.x, size.y - 6f), new Color(0.92f, 0.84f, 0.64f));
        }

        private void CreateTabButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, bool active, Action onClick)
        {
            var rect = CreateTopLeftRect(parent, name, pos, size);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = _filigreeSprite;
            img.type = Image.Type.Sliced;
            img.color = active ? new Color(1.25f, 1.15f, 0.92f, 1f) : new Color(0.75f, 0.75f, 0.78f, 0.80f);

            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            Color txtCol = active ? new Color(0.96f, 0.85f, 0.50f, 1f) : new Color(0.75f, 0.74f, 0.72f, 0.85f);
            CreateCrispText(rect, "Txt", label, 12, TextAnchor.MiddleCenter, new Vector2(0f, -4f), new Vector2(size.x, size.y - 6f), txtCol, active ? FontStyle.Bold : FontStyle.Normal);
        }
    }

    public class SkillNodeHoverProxy : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private SkillNodeDef _def;
        private Action<SkillNodeDef> _onEnter;
        private Action<SkillNodeDef> _onExit;

        public void Init(SkillNodeDef def, Action<SkillNodeDef> onEnter, Action<SkillNodeDef> onExit)
        {
            _def = def;
            _onEnter = onEnter;
            _onExit = onExit;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _onEnter?.Invoke(_def);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _onExit?.Invoke(_def);
        }
    }

    public class TreeViewportInput : MonoBehaviour, IDragHandler, IScrollHandler
    {
        private Action<Vector2> _onDrag;
        private Action<float> _onScroll;

        public void Init(Action<Vector2> onDrag, Action<float> onScroll)
        {
            _onDrag = onDrag;
            _onScroll = onScroll;
        }

        public void OnDrag(PointerEventData eventData)
        {
            _onDrag?.Invoke(eventData.delta);
        }

        public void OnScroll(PointerEventData eventData)
        {
            _onScroll?.Invoke(eventData.scrollDelta.y);
        }
    }
}
