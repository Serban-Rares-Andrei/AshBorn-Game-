using System.Collections.Generic;
using SoloLeveling.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SoloLeveling.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public class TreeOrganicCanvasGraphic : MaskableGraphic
    {
        public struct BranchEdgeRenderData
        {
            public Vector2 start;
            public Vector2 end;
            public Vector2 ctrl1;
            public Vector2 ctrl2;
            public float startWidth;
            public float endWidth;
            public SkillNodeState childState;
            public SkillBranchSide side;
        }

        private readonly List<BranchEdgeRenderData> _upperEdges = new List<BranchEdgeRenderData>();
        private readonly List<BranchEdgeRenderData> _rootEdges = new List<BranchEdgeRenderData>();
        private readonly Dictionary<string, SkillNodeState> _nodeStates = new Dictionary<string, SkillNodeState>();
        private Color _classAccent = new Color(0.92f, 0.78f, 0.42f, 1f);
        private bool _originPurchased;
        private float _pulseTime;

        public void SetPulseTime(float unscaledTime)
        {
            _pulseTime = unscaledTime;
            SetVerticesDirty();
        }

        public void SetTreeState(HeroClassType heroClass, IReadOnlyList<SkillNodeDef> nodes, Dictionary<string, SkillNodeState> states)
        {
            _upperEdges.Clear();
            _rootEdges.Clear();
            _nodeStates.Clear();
            if (states != null)
            {
                foreach (var kv in states) _nodeStates[kv.Key] = kv.Value;
            }

            switch (heroClass)
            {
                case HeroClassType.Knight:
                    _classAccent = new Color(0.95f, 0.72f, 0.34f, 1f); // Warm Forge Gold
                    break;
                case HeroClassType.Archer:
                    _classAccent = new Color(0.46f, 0.90f, 0.58f, 1f); // Luminous Emerald Leaf
                    break;
                case HeroClassType.Ninja:
                    _classAccent = new Color(0.94f, 0.38f, 0.42f, 1f); // Crimson Blossom
                    break;
            }

            _originPurchased = false;
            var nodeMap = new Dictionary<string, SkillNodeDef>();
            if (nodes != null)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    nodeMap[nodes[i].id] = nodes[i];
                    if (nodes[i].side == SkillBranchSide.Origin &&
                        _nodeStates.TryGetValue(nodes[i].id, out var st) &&
                        st == SkillNodeState.Purchased)
                    {
                        _originPurchased = true;
                    }
                }

                for (int i = 0; i < nodes.Count; i++)
                {
                    var n = nodes[i];
                    if (n.isDormantRoot || string.IsNullOrEmpty(n.parentId)) continue;
                    if (!nodeMap.TryGetValue(n.parentId, out var parent)) continue;

                    SkillNodeState childState = _nodeStates.TryGetValue(n.id, out var st) ? st : SkillNodeState.Locked;

                    if (n.isDarkRoot)
                    {
                        Vector2 rStart = parent.side == SkillBranchSide.Origin ? new Vector2(0f, -112f) : parent.treePosition;
                        Vector2 rEnd = n.treePosition;
                        Vector2 delta = rEnd - rStart;
                        Vector2 c1 = rStart + new Vector2(delta.x * 0.35f, delta.y * 0.25f);
                        Vector2 c2 = rStart + new Vector2(delta.x * 0.70f, delta.y * 0.75f);
                        _rootEdges.Add(new BranchEdgeRenderData
                        {
                            start = rStart,
                            end = rEnd,
                            ctrl1 = c1,
                            ctrl2 = c2,
                            startWidth = parent.side == SkillBranchSide.Origin ? 3.2f : 2.4f,
                            endWidth = 1.8f,
                            childState = childState,
                            side = n.side
                        });
                        continue;
                    }

                    bool isCenter = n.side == SkillBranchSide.CenterLight;
                    bool isLeft = n.side == SkillBranchSide.LeftLight;
                    Vector2 p0 = parent.treePosition;
                    Vector2 p3 = n.treePosition;
                    ComputeOrganicBranchControls(p0, p3, parent.side == SkillBranchSide.Origin, isLeft, isCenter, out Vector2 uc1, out Vector2 uc2);

                    float sw = parent.side == SkillBranchSide.Origin ? 18f : (n.isCapstone ? 9f : 12.5f);
                    float ew = n.isCapstone ? 6.5f : 8.5f;

                    _upperEdges.Add(new BranchEdgeRenderData
                    {
                        start = p0,
                        end = p3,
                        ctrl1 = uc1,
                        ctrl2 = uc2,
                        startWidth = sw,
                        endWidth = ew,
                        childState = childState,
                        side = n.side
                    });
                }
            }

            SetVerticesDirty();
        }

        private static void ComputeOrganicBranchControls(Vector2 p0, Vector2 p3, bool fromOrigin, bool isLeft, bool isCenter, out Vector2 c1, out Vector2 c2)
        {
            Vector2 delta = p3 - p0;
            if (isCenter)
            {
                // Graceful vertical S-curve climbing the center heart of the World-Tree
                float sideSwing = delta.x != 0f ? Mathf.Sign(delta.x) * 26f : 18f;
                c1 = p0 + new Vector2(-sideSwing * 0.45f, delta.y * 0.36f);
                c2 = p0 + new Vector2(delta.x * 0.85f + sideSwing * 0.35f, delta.y * 0.72f);
            }
            else if (fromOrigin)
            {
                // Trunk rises from Origin to fork ~(0, 12), then sweeps gracefully left or right
                c1 = new Vector2(p0.x + (isLeft ? -12f : 12f), p0.y + 108f);
                c2 = new Vector2(p3.x * 0.45f, p3.y - 32f);
            }
            else
            {
                float arch = Mathf.Clamp(delta.magnitude * 0.16f, 14f, 40f);
                c1 = p0 + delta * 0.34f + new Vector2(isLeft ? -arch * 0.45f : arch * 0.45f, arch * 0.72f);
                c2 = p0 + delta * 0.72f + new Vector2(0f, -arch * 0.25f);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            // 1. Subtle Atmospheric Backdrop: Light Canopy Glow (top) vs Shadowy Earth Veil (bottom)
            DrawBackdropAtmosphere(vh);

            // 2. Sacred Runic Halo Rings framing the World-Tree Canopy
            DrawSacredArcaneHalo(vh);

            // 3. Ground Horizon Divider (y = -112) separating Light World above and Dark Roots below
            DrawGroundHorizon(vh, -112f);

            // 4. Delicate parent -> child luminous energy threads + flowing mana pulses behind the 3D Blender tree & roots
            DrawConnectionGuideThreads(vh);
        }

        private void DrawSacredArcaneHalo(VertexHelper vh)
        {
            Vector2 crownCenter = new Vector2(0f, 195f);
            float breath = 1.0f + 0.015f * Mathf.Sin(_pulseTime * 1.4f);

            Color outerRingCol = new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.09f);
            Color innerRingCol = new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.14f);

            DrawThinRing(vh, crownCenter, 392f * breath, 1.8f, 48, outerRingCol);
            DrawThinRing(vh, crownCenter, 282f / breath, 1.4f, 40, innerRingCol);

            // Rotating compass rune ticks around the outer sacred circle
            float baseAngle = _pulseTime * 0.12f;
            for (int i = 0; i < 12; i++)
            {
                float ang = baseAngle + (i / 12f) * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float rIn = (i % 3 == 0) ? 377f : 385f;
                float rOut = (i % 3 == 0) ? 407f : 399f;
                Vector2 a = crownCenter + dir * (rIn * breath);
                Vector2 b = crownCenter + dir * (rOut * breath);
                float w = (i % 3 == 0) ? 1.8f : 1.0f;
                AddFlatQuad(vh, a - perp * w, a + perp * w, b + perp * w, b - perp * w, innerRingCol);
            }
        }

        private static void DrawThinRing(VertexHelper vh, Vector2 center, float radius, float thickness, int steps, Color col)
        {
            float half = thickness * 0.5f;
            for (int i = 0; i < steps; i++)
            {
                float a0 = (i / (float)steps) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)steps) * Mathf.PI * 2f;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                AddFlatQuad(
                    vh,
                    center + d0 * (radius - half),
                    center + d0 * (radius + half),
                    center + d1 * (radius + half),
                    center + d1 * (radius - half),
                    col);
            }
        }

        private void DrawConnectionGuideThreads(VertexHelper vh)
        {
            // Dark Root parent -> child connection filaments (light up violet when unlocked/available)
            Color violetGlow = new Color(0.66f, 0.30f, 0.96f, 1f);
            for (int i = 0; i < _rootEdges.Count; i++)
            {
                var edge = _rootEdges[i];
                bool purchased = edge.childState == SkillNodeState.Purchased;
                bool available = edge.childState == SkillNodeState.Available;

                Color threadCol = purchased
                    ? new Color(violetGlow.r, violetGlow.g, violetGlow.b, 0.90f)
                    : available
                        ? new Color(0.62f, 0.36f, 0.90f, 0.48f)
                        : new Color(0.36f, 0.22f, 0.48f, 0.20f);

                Color edgeGlow = purchased
                    ? new Color(violetGlow.r, violetGlow.g, violetGlow.b, 0.18f)
                    : Color.clear;

                float w0 = purchased ? 4.8f : (available ? 2.8f : 1.5f);
                float w1 = purchased ? 3.4f : (available ? 2.1f : 1.2f);
                AddTaperedBezier(vh, edge.start, edge.ctrl1, edge.ctrl2, edge.end, w0, w1, 10, edgeGlow, threadCol, Color.clear, 0f);

                if (purchased || available)
                {
                    float flowT = Mathf.Repeat(_pulseTime * (purchased ? 0.55f : 0.35f) + i * 0.23f, 1f);
                    Vector2 pulsePt = EvalBezier(edge.start, edge.ctrl1, edge.ctrl2, edge.end, flowT);
                    Color beadCol = purchased ? new Color(0.90f, 0.68f, 1.0f, 0.85f) : new Color(0.75f, 0.48f, 0.96f, 0.45f);
                    AddSoftRadialDisc(vh, pulsePt, purchased ? 9.5f : 6.0f, 10, beadCol, new Color(beadCol.r, beadCol.g, beadCol.b, 0f));
                }
            }

            // Upper parent -> child skill connection filaments
            for (int i = 0; i < _upperEdges.Count; i++)
            {
                var edge = _upperEdges[i];
                bool purchased = edge.childState == SkillNodeState.Purchased;
                bool available = edge.childState == SkillNodeState.Available;

                Color threadCol = purchased
                    ? new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.90f)
                    : available
                        ? new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.48f)
                        : new Color(0.55f, 0.52f, 0.46f, 0.16f);

                Color edgeGlow = purchased
                    ? new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.18f)
                    : Color.clear;

                float w0 = purchased ? 4.8f : (available ? 2.8f : 1.5f);
                float w1 = purchased ? 3.4f : (available ? 2.1f : 1.2f);
                AddTaperedBezier(vh, edge.start, edge.ctrl1, edge.ctrl2, edge.end, w0, w1, 12, edgeGlow, threadCol, Color.clear, 0f);

                if (purchased || available)
                {
                    float flowT = Mathf.Repeat(_pulseTime * (purchased ? 0.62f : 0.36f) + i * 0.19f, 1f);
                    Vector2 pulsePt = EvalBezier(edge.start, edge.ctrl1, edge.ctrl2, edge.end, flowT);
                    Color beadCol = purchased
                        ? new Color(1f, 0.98f, 0.85f, 0.88f)
                        : new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.50f);
                    AddSoftRadialDisc(vh, pulsePt, purchased ? 10.5f : 6.5f, 10, beadCol, new Color(beadCol.r, beadCol.g, beadCol.b, 0f));
                }
            }
        }

        private void DrawBackdropAtmosphere(VertexHelper vh)
        {
            // Upper soft luminous sky/canopy aura
            AddVerticalGradientQuad(
                vh,
                new Vector2(-620f, -112f),
                new Vector2(620f, 440f),
                new Color(0.08f, 0.10f, 0.12f, 0.18f),
                new Color(_classAccent.r * 0.16f, _classAccent.g * 0.18f, _classAccent.b * 0.16f, 0.08f));

            // Soft radial canopy aura behind upper crown
            AddSoftRadialDisc(vh, new Vector2(0f, 185f), 430f, 24,
                new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.065f),
                new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0f));

            // Lower shadowy abyss beneath the ground horizon
            AddVerticalGradientQuad(
                vh,
                new Vector2(-620f, -385f),
                new Vector2(620f, -112f),
                new Color(0.015f, 0.012f, 0.025f, 0.72f),
                new Color(0.04f, 0.03f, 0.06f, 0.42f));

            AddSoftRadialDisc(vh, new Vector2(0f, -245f), 320f, 20,
                new Color(0.22f, 0.10f, 0.34f, 0.07f),
                new Color(0.05f, 0.03f, 0.08f, 0f));
        }

        private void DrawGroundHorizon(VertexHelper vh, float y)
        {
            // Tapered soft horizon line with subtle champagne/earth center
            int segs = 28;
            float halfW = 540f;
            for (int i = 0; i < segs; i++)
            {
                float t0 = (float)i / segs;
                float t1 = (float)(i + 1) / segs;
                float x0 = Mathf.Lerp(-halfW, halfW, t0);
                float x1 = Mathf.Lerp(-halfW, halfW, t1);
                float fade0 = Mathf.Pow(Mathf.Sin(t0 * Mathf.PI), 1.4f);
                float fade1 = Mathf.Pow(Mathf.Sin(t1 * Mathf.PI), 1.4f);

                Color c0 = new Color(0.68f, 0.58f, 0.42f, 0.32f * fade0);
                Color c1 = new Color(0.68f, 0.58f, 0.42f, 0.32f * fade1);
                AddTaperedHorizSeg(vh, x0, x1, y, 1.4f * fade0 + 0.4f, 1.4f * fade1 + 0.4f, c0, c1);
            }
        }

        private void DrawDarkRoots(VertexHelper vh)
        {
            Color rootEdge = new Color(0.07f, 0.05f, 0.10f, 0.96f);
            Color rootCore = new Color(0.15f, 0.11f, 0.20f, 0.94f);
            Color rootVein = new Color(0.36f, 0.20f, 0.50f, 0.30f);

            // Central Taproot: (0, -104) -> C1 -> C2
            AddTaperedBezier(vh,
                new Vector2(0f, -104f), new Vector2(-4f, -146f), new Vector2(4f, -172f), SkillTreeCatalog.PosRootC1,
                22f, 14f, 12, rootEdge, rootCore, rootVein, 2.2f);
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosRootC1, new Vector2(10f, -242f), new Vector2(-22f, -274f), SkillTreeCatalog.PosRootC2,
                14f, 7.5f, 12, rootEdge, rootCore, rootVein, 1.4f);
            // Taproot tip tendrils
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosRootC2, new Vector2(-26f, -330f), new Vector2(-4f, -352f), new Vector2(8f, -372f),
                6.5f, 1.0f, 10, rootEdge, rootCore, rootVein, 0.8f);
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosRootC2, new Vector2(-34f, -326f), new Vector2(-58f, -346f), new Vector2(-72f, -365f),
                4.8f, 0.8f, 9, rootEdge, rootCore, Color.clear, 0f);

            // West Primary Root: (0, -110) -> L1 -> L2
            AddTaperedBezier(vh,
                new Vector2(-6f, -110f), new Vector2(-58f, -126f), new Vector2(-106f, -160f), SkillTreeCatalog.PosRootL1,
                17f, 11f, 14, rootEdge, rootCore, rootVein, 1.8f);
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosRootL1, new Vector2(-194f, -218f), new Vector2(-232f, -252f), SkillTreeCatalog.PosRootL2,
                11f, 6.2f, 12, rootEdge, rootCore, rootVein, 1.2f);
            // West fine rootlets
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosRootL1, new Vector2(-132f, -238f), new Vector2(-114f, -280f), new Vector2(-94f, -335f),
                6.5f, 1.0f, 10, rootEdge, rootCore, Color.clear, 0f);
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosRootL2, new Vector2(-325f, -296f), new Vector2(-372f, -322f), new Vector2(-416f, -344f),
                5.5f, 0.8f, 10, rootEdge, rootCore, Color.clear, 0f);
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosRootL2, new Vector2(-264f, -315f), new Vector2(-246f, -340f), new Vector2(-230f, -362f),
                4.2f, 0.8f, 8, rootEdge, rootCore, Color.clear, 0f);

            // East Primary Root: (0, -110) -> R1 -> R2
            AddTaperedBezier(vh,
                new Vector2(6f, -110f), new Vector2(60f, -128f), new Vector2(108f, -162f), SkillTreeCatalog.PosRootR1,
                17f, 11f, 14, rootEdge, rootCore, rootVein, 1.8f);
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosRootR1, new Vector2(196f, -220f), new Vector2(236f, -254f), SkillTreeCatalog.PosRootR2,
                11f, 6.2f, 12, rootEdge, rootCore, rootVein, 1.2f);
            // East fine rootlets
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosRootR1, new Vector2(134f, -240f), new Vector2(118f, -284f), new Vector2(96f, -338f),
                6.5f, 1.0f, 10, rootEdge, rootCore, Color.clear, 0f);
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosRootR2, new Vector2(328f, -298f), new Vector2(376f, -324f), new Vector2(420f, -346f),
                5.5f, 0.8f, 10, rootEdge, rootCore, Color.clear, 0f);
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosRootR2, new Vector2(268f, -318f), new Vector2(250f, -342f), new Vector2(234f, -364f),
                4.2f, 0.8f, 8, rootEdge, rootCore, Color.clear, 0f);
        }

        private void DrawMainTrunk(VertexHelper vh)
        {
            Color barkEdge = new Color(0.16f, 0.12f, 0.09f, 0.98f);
            Color barkCore = _originPurchased
                ? Color.Lerp(new Color(0.32f, 0.25f, 0.18f, 0.98f), _classAccent, 0.18f)
                : new Color(0.28f, 0.22f, 0.16f, 0.96f);
            Color vein = _originPurchased
                ? new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.85f)
                : new Color(0.55f, 0.48f, 0.35f, 0.28f);

            // Root flare at ground line up to Origin node
            AddTaperedBezier(vh,
                new Vector2(0f, -114f), new Vector2(0f, -104f), new Vector2(0f, -96f), SkillTreeCatalog.PosOrigin,
                34f, 24f, 6, barkEdge, barkCore, vein, _originPurchased ? 4.2f : 1.6f);

            // Trunk rising from Origin to main fork at (0, 14)
            AddTaperedBezier(vh,
                SkillTreeCatalog.PosOrigin, new Vector2(-4f, -52f), new Vector2(4f, -18f), new Vector2(0f, 14f),
                24f, 18.5f, 10, barkEdge, barkCore, vein, _originPurchased ? 3.8f : 1.4f);
        }

        private void DrawUpperBranchesAndCanopy(VertexHelper vh)
        {
            Color barkEdge = new Color(0.15f, 0.12f, 0.09f, 0.96f);
            Color barkCoreLocked = new Color(0.27f, 0.22f, 0.17f, 0.94f);
            Color barkCoreActive = Color.Lerp(barkCoreLocked, _classAccent, 0.24f);

            // 1. Primary & Secondary Node-Connecting Branches
            for (int i = 0; i < _upperEdges.Count; i++)
            {
                var edge = _upperEdges[i];
                bool purchased = edge.childState == SkillNodeState.Purchased;
                bool available = edge.childState == SkillNodeState.Available;

                Color coreCol = purchased ? barkCoreActive : barkCoreLocked;
                Color veinCol = purchased
                    ? new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.92f)
                    : available
                        ? new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.42f)
                        : new Color(0.55f, 0.50f, 0.40f, 0.16f);

                float veinW = purchased ? 3.6f : (available ? 2.2f : 1.1f);

                if (purchased)
                {
                    // Soft luminous outer aura along unlocked boughs
                    AddTaperedBezier(vh,
                        edge.start, edge.ctrl1, edge.ctrl2, edge.end,
                        edge.startWidth + 10f, edge.endWidth + 8f, 14,
                        new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.04f),
                        new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.18f),
                        Color.clear, 0f);
                }

                AddTaperedBezier(vh,
                    edge.start, edge.ctrl1, edge.ctrl2, edge.end,
                    edge.startWidth, edge.endWidth, 14,
                    barkEdge, coreCol, veinCol, veinW);
            }

            // 2. Decorative Crown Twigs & Organic Leaves (giving the tree a rich living canopy silhouette!)
            DrawCanopyTwigsAndLeaves(vh, barkEdge, barkCoreLocked, barkCoreActive);
        }

        private void DrawCanopyTwigsAndLeaves(VertexHelper vh, Color barkEdge, Color barkLocked, Color barkActive)
        {
            // Small organic offshoot twigs extending beyond leaf/capstone nodes
            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosL1, new Vector2(-218f, 70f), new Vector2(-258f, 82f), 5.2f, HasAnyPurchasedPrefix("_l1"), barkEdge, barkLocked, barkActive);
            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosL3b, new Vector2(-505f, 194f), new Vector2(-548f, 224f), 4.6f, HasAnyPurchasedPrefix("_l3b"), barkEdge, barkLocked, barkActive);
            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosL3a, new Vector2(-148f, 324f), new Vector2(-110f, 356f), 4.6f, HasAnyPurchasedPrefix("_l3a"), barkEdge, barkLocked, barkActive);
            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosL4a, new Vector2(-444f, 340f), new Vector2(-484f, 378f), 4.8f, HasAnyPurchasedPrefix("_l4a"), barkEdge, barkLocked, barkActive);
            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosL5a, new Vector2(-226f, 386f), new Vector2(-178f, 412f), 4.6f, HasAnyPurchasedPrefix("_l5a"), barkEdge, barkLocked, barkActive);
            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosL5b, new Vector2(-315f, 392f), new Vector2(-345f, 426f), 4.2f, HasAnyPurchasedPrefix("_l5b"), barkEdge, barkLocked, barkActive);

            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosR1, new Vector2(220f, 72f), new Vector2(262f, 86f), 5.2f, HasAnyPurchasedPrefix("_r1"), barkEdge, barkLocked, barkActive);
            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosR3b, new Vector2(506f, 196f), new Vector2(550f, 226f), 4.6f, HasAnyPurchasedPrefix("_r3b"), barkEdge, barkLocked, barkActive);
            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosR3a, new Vector2(150f, 326f), new Vector2(112f, 358f), 4.6f, HasAnyPurchasedPrefix("_r3a"), barkEdge, barkLocked, barkActive);
            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosR4a, new Vector2(442f, 338f), new Vector2(482f, 376f), 4.8f, HasAnyPurchasedPrefix("_r4a"), barkEdge, barkLocked, barkActive);
            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosR5a, new Vector2(228f, 386f), new Vector2(180f, 412f), 4.6f, HasAnyPurchasedPrefix("_r5a"), barkEdge, barkLocked, barkActive);
            DrawTwigWithLeaves(vh, SkillTreeCatalog.PosR5b, new Vector2(316f, 392f), new Vector2(346f, 426f), 4.2f, HasAnyPurchasedPrefix("_r5b"), barkEdge, barkLocked, barkActive);

            // Central Crown Bridge Twigs (delicate upper arch framing the canopy)
            DrawTwigWithLeaves(vh, new Vector2(-8f, 10f), new Vector2(-58f, 128f), new Vector2(-88f, 198f), 4.4f, _originPurchased, barkEdge, barkLocked, barkActive);
            DrawTwigWithLeaves(vh, new Vector2(8f, 10f), new Vector2(58f, 130f), new Vector2(88f, 200f), 4.4f, _originPurchased, barkEdge, barkLocked, barkActive);
        }

        private bool HasAnyPurchasedPrefix(string suffix)
        {
            foreach (var kv in _nodeStates)
            {
                if (kv.Key.EndsWith(suffix) && kv.Value == SkillNodeState.Purchased) return true;
            }
            return false;
        }

        private void DrawTwigWithLeaves(
            VertexHelper vh,
            Vector2 start,
            Vector2 mid,
            Vector2 tip,
            float startWidth,
            bool lit,
            Color barkEdge,
            Color barkLocked,
            Color barkActive)
        {
            Color core = lit ? barkActive : barkLocked;
            Color vein = lit ? new Color(_classAccent.r, _classAccent.g, _classAccent.b, 0.72f) : Color.clear;
            AddTaperedBezier(vh, start, mid, Vector2.Lerp(mid, tip, 0.55f), tip, startWidth, 1.2f, 8, barkEdge, core, vein, lit ? 1.4f : 0f);

            Color leafBase = lit
                ? Color.Lerp(new Color(0.28f, 0.65f, 0.42f, 0.90f), _classAccent, 0.55f)
                : new Color(0.22f, 0.30f, 0.28f, 0.58f);
            Color leafHighlight = lit
                ? new Color(Mathf.Min(1f, _classAccent.r + 0.15f), Mathf.Min(1f, _classAccent.g + 0.15f), Mathf.Min(1f, _classAccent.b + 0.15f), 0.95f)
                : new Color(0.35f, 0.44f, 0.40f, 0.62f);

            Vector2 dir1 = (tip - mid).normalized;
            if (dir1.sqrMagnitude < 0.01f) dir1 = Vector2.up;
            Vector2 perp = new Vector2(-dir1.y, dir1.x);

            // 5 stylized leaves clustered along the twig
            AddLeafBlade(vh, tip, dir1, 18f, 7.5f, leafHighlight);
            AddLeafBlade(vh, Vector2.Lerp(mid, tip, 0.72f) + perp * 6f, (dir1 + perp * 0.65f).normalized, 15f, 6.2f, leafBase);
            AddLeafBlade(vh, Vector2.Lerp(mid, tip, 0.62f) - perp * 6f, (dir1 - perp * 0.65f).normalized, 14f, 6.0f, leafBase);
            AddLeafBlade(vh, Vector2.Lerp(mid, tip, 0.28f) + perp * 7f, (dir1 + perp * 0.8f).normalized, 12f, 5.2f, leafBase);
            AddLeafBlade(vh, Vector2.Lerp(mid, tip, 0.22f) - perp * 7f, (dir1 - perp * 0.8f).normalized, 12f, 5.2f, leafBase);
        }

        private static void AddLeafBlade(VertexHelper vh, Vector2 basePos, Vector2 dir, float length, float width, Color col)
        {
            Vector2 n = new Vector2(-dir.y, dir.x);
            Vector2 p0 = basePos;
            Vector2 p1 = basePos + dir * (length * 0.42f) + n * (width * 0.5f);
            Vector2 p2 = basePos + dir * length;
            Vector2 p3 = basePos + dir * (length * 0.42f) - n * (width * 0.5f);

            Color tipCol = new Color(col.r, col.g, col.b, col.a * 0.72f);
            int idx = vh.currentVertCount;
            vh.AddVert(p0, col, Vector2.zero);
            vh.AddVert(p1, col, Vector2.zero);
            vh.AddVert(p2, tipCol, Vector2.zero);
            vh.AddVert(p3, col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        private static void AddTaperedBezier(
            VertexHelper vh,
            Vector2 p0,
            Vector2 p1,
            Vector2 p2,
            Vector2 p3,
            float startWidth,
            float endWidth,
            int segments,
            Color edgeCol,
            Color coreCol,
            Color veinCol,
            float veinWidth)
        {
            if (segments < 2) segments = 2;

            Vector2 prevPos = p0;
            Vector2 prevNorm = GetBezierNormal(p0, p1, p2, p3, 0f);
            float prevHalf = startWidth * 0.5f;

            for (int i = 1; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector2 curPos = EvalBezier(p0, p1, p2, p3, t);
                Vector2 curNorm = GetBezierNormal(p0, p1, p2, p3, t);
                float curHalf = Mathf.Lerp(startWidth, endWidth, t) * 0.5f;

                // Bark ribbon (3-strip cross section: edge -> core -> edge for organic rounded cylinder shading)
                AddShadedQuadStrip(vh, prevPos, curPos, prevNorm, curNorm, prevHalf, curHalf, edgeCol, coreCol);

                // Optional glowing central vein
                if (veinWidth > 0.05f && veinCol.a > 0.01f)
                {
                    float vwPrev = Mathf.Min(prevHalf * 0.6f, veinWidth * 0.5f);
                    float vwCur = Mathf.Min(curHalf * 0.6f, Mathf.Lerp(veinWidth, veinWidth * 0.7f, t) * 0.5f);
                    AddFlatQuad(vh,
                        prevPos - prevNorm * vwPrev,
                        prevPos + prevNorm * vwPrev,
                        curPos + curNorm * vwCur,
                        curPos - curNorm * vwCur,
                        veinCol);
                }

                prevPos = curPos;
                prevNorm = curNorm;
                prevHalf = curHalf;
            }
        }

        private static void AddShadedQuadStrip(
            VertexHelper vh,
            Vector2 pA,
            Vector2 pB,
            Vector2 nA,
            Vector2 nB,
            float halfA,
            float halfB,
            Color edgeCol,
            Color coreCol)
        {
            int idx = vh.currentVertCount;
            // Left outer edge (0), Center core (1), Right outer edge (2) at A and B
            vh.AddVert(pA - nA * halfA, edgeCol, Vector2.zero);
            vh.AddVert(pA, coreCol, Vector2.zero);
            vh.AddVert(pA + nA * halfA, edgeCol, Vector2.zero);

            vh.AddVert(pB - nB * halfB, edgeCol, Vector2.zero);
            vh.AddVert(pB, coreCol, Vector2.zero);
            vh.AddVert(pB + nB * halfB, edgeCol, Vector2.zero);

            // Left half triangles
            vh.AddTriangle(idx + 0, idx + 1, idx + 4);
            vh.AddTriangle(idx + 0, idx + 4, idx + 3);
            // Right half triangles
            vh.AddTriangle(idx + 1, idx + 2, idx + 5);
            vh.AddTriangle(idx + 1, idx + 5, idx + 4);
        }

        private static void AddFlatQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(a, col, Vector2.zero);
            vh.AddVert(b, col, Vector2.zero);
            vh.AddVert(c, col, Vector2.zero);
            vh.AddVert(d, col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        private static void AddVerticalGradientQuad(VertexHelper vh, Vector2 min, Vector2 max, Color bottomCol, Color topCol)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(new Vector2(min.x, min.y), bottomCol, Vector2.zero);
            vh.AddVert(new Vector2(min.x, max.y), topCol, Vector2.zero);
            vh.AddVert(new Vector2(max.x, max.y), topCol, Vector2.zero);
            vh.AddVert(new Vector2(max.x, min.y), bottomCol, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        private static void AddTaperedHorizSeg(VertexHelper vh, float x0, float x1, float y, float h0, float h1, Color c0, Color c1)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(new Vector2(x0, y - h0), c0, Vector2.zero);
            vh.AddVert(new Vector2(x0, y + h0), c0, Vector2.zero);
            vh.AddVert(new Vector2(x1, y + h1), c1, Vector2.zero);
            vh.AddVert(new Vector2(x1, y - h1), c1, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        private static void AddSoftRadialDisc(VertexHelper vh, Vector2 center, float radius, int steps, Color centerCol, Color outerCol)
        {
            int centerIdx = vh.currentVertCount;
            vh.AddVert(center, centerCol, Vector2.zero);
            for (int i = 0; i <= steps; i++)
            {
                float ang = (float)i / steps * Mathf.PI * 2f;
                Vector2 p = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius;
                vh.AddVert(p, outerCol, Vector2.zero);
            }
            for (int i = 0; i < steps; i++)
            {
                vh.AddTriangle(centerIdx, centerIdx + 1 + i, centerIdx + 2 + i);
            }
        }

        private static Vector2 EvalBezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0
                   + 3f * u * u * t * p1
                   + 3f * u * t * t * p2
                   + t * t * t * p3;
        }

        private static Vector2 GetBezierNormal(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            Vector2 d = 3f * u * u * (p1 - p0)
                        + 6f * u * t * (p2 - p1)
                        + 3f * t * t * (p3 - p2);
            if (d.sqrMagnitude < 0.0001f)
            {
                d = (p3 - p0);
                if (d.sqrMagnitude < 0.0001f) d = Vector2.up;
            }
            d.Normalize();
            return new Vector2(-d.y, d.x);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public class SkillNodeSymbolGraphic : MaskableGraphic
    {
        public SkillIconType iconType = SkillIconType.Awaken;

        public void SetIcon(SkillIconType type, Color iconColor)
        {
            iconType = type;
            color = iconColor;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float s = Mathf.Min(r.width, r.height) * 0.42f;
            Vector2 c = r.center;
            Color col = color;

            switch (iconType)
            {
                case SkillIconType.Awaken:
                    DrawDiamondStar(vh, c, s, s * 0.34f, col);
                    break;
                case SkillIconType.Axe:
                    // Haft + heavy curved axe blade
                    DrawLine(vh, c + new Vector2(-s * 0.55f, -s * 0.65f), c + new Vector2(s * 0.55f, s * 0.65f), s * 0.16f, col);
                    DrawQuad(vh,
                        c + new Vector2(s * 0.05f, s * 0.55f),
                        c + new Vector2(s * 0.72f, s * 0.38f),
                        c + new Vector2(s * 0.62f, -s * 0.18f),
                        c + new Vector2(s * 0.02f, s * 0.15f),
                        col);
                    break;
                case SkillIconType.Cleave:
                    DrawArc(vh, c + new Vector2(-s * 0.15f, -s * 0.10f), s * 0.78f, -35f, 130f, s * 0.20f, 10, col);
                    DrawLine(vh, c + new Vector2(-s * 0.55f, -s * 0.55f), c + new Vector2(s * 0.35f, s * 0.35f), s * 0.13f, col);
                    break;
                case SkillIconType.Shield:
                    // Heraldic shield silhouette
                    DrawQuad(vh,
                        c + new Vector2(-s * 0.58f, s * 0.62f),
                        c + new Vector2(s * 0.58f, s * 0.62f),
                        c + new Vector2(s * 0.48f, -s * 0.18f),
                        c + new Vector2(-s * 0.48f, -s * 0.18f),
                        col);
                    DrawTri(vh,
                        c + new Vector2(-s * 0.48f, -s * 0.18f),
                        c + new Vector2(s * 0.48f, -s * 0.18f),
                        c + new Vector2(0f, -s * 0.78f),
                        col);
                    break;
                case SkillIconType.Parry:
                    DrawLine(vh, c + new Vector2(-s * 0.62f, -s * 0.55f), c + new Vector2(s * 0.62f, s * 0.55f), s * 0.15f, col);
                    DrawLine(vh, c + new Vector2(-s * 0.62f, s * 0.55f), c + new Vector2(s * 0.62f, -s * 0.55f), s * 0.15f, col);
                    DrawDiamondStar(vh, c, s * 0.45f, s * 0.16f, col);
                    break;
                case SkillIconType.Shockwave:
                    DrawArc(vh, c, s * 0.72f, 0f, 360f, s * 0.14f, 18, col);
                    DrawArc(vh, c, s * 0.40f, 0f, 360f, s * 0.12f, 14, col);
                    DrawDiamondStar(vh, c, s * 0.25f, s * 0.12f, col);
                    break;
                case SkillIconType.Bow:
                    DrawArc(vh, c + new Vector2(-s * 0.28f, 0f), s * 0.80f, -72f, 72f, s * 0.15f, 12, col);
                    DrawLine(vh, c + new Vector2(-s * 0.04f, -s * 0.74f), c + new Vector2(-s * 0.04f, s * 0.74f), s * 0.07f, col);
                    DrawLine(vh, c + new Vector2(-s * 0.30f, 0f), c + new Vector2(s * 0.74f, 0f), s * 0.11f, col);
                    DrawTri(vh, c + new Vector2(s * 0.86f, 0f), c + new Vector2(s * 0.52f, s * 0.22f), c + new Vector2(s * 0.52f, -s * 0.22f), col);
                    break;
                case SkillIconType.Arrow:
                    DrawLine(vh, c + new Vector2(-s * 0.62f, -s * 0.62f), c + new Vector2(s * 0.52f, s * 0.52f), s * 0.13f, col);
                    DrawTri(vh, c + new Vector2(s * 0.72f, s * 0.72f), c + new Vector2(s * 0.22f, s * 0.60f), c + new Vector2(s * 0.60f, s * 0.22f), col);
                    break;
                case SkillIconType.MultiShot:
                    for (int k = -1; k <= 1; k++)
                    {
                        float off = k * s * 0.32f;
                        DrawLine(vh, c + new Vector2(-s * 0.55f, -s * 0.35f + off * 0.4f), c + new Vector2(s * 0.48f, s * 0.32f + off), s * 0.10f, col);
                        DrawTri(vh,
                            c + new Vector2(s * 0.66f, s * 0.42f + off),
                            c + new Vector2(s * 0.30f, s * 0.46f + off),
                            c + new Vector2(s * 0.46f, s * 0.14f + off),
                            col);
                    }
                    break;
                case SkillIconType.Feather:
                case SkillIconType.Wind:
                    DrawArc(vh, c + new Vector2(-s * 0.15f, s * 0.15f), s * 0.58f, -15f, 155f, s * 0.14f, 10, col);
                    DrawArc(vh, c + new Vector2(s * 0.12f, -s * 0.22f), s * 0.54f, 165f, 335f, s * 0.12f, 10, col);
                    break;
                case SkillIconType.Shuriken:
                    DrawDiamondStar(vh, c, s * 0.84f, s * 0.24f, col);
                    break;
                case SkillIconType.Reload:
                    DrawArc(vh, c, s * 0.64f, 25f, 165f, s * 0.15f, 10, col);
                    DrawArc(vh, c, s * 0.64f, 205f, 345f, s * 0.15f, 10, col);
                    DrawTri(vh, c + new Vector2(-s * 0.64f, s * 0.22f), c + new Vector2(-s * 0.84f, -s * 0.10f), c + new Vector2(-s * 0.42f, -s * 0.04f), col);
                    DrawTri(vh, c + new Vector2(s * 0.64f, -s * 0.22f), c + new Vector2(s * 0.84f, s * 0.10f), c + new Vector2(s * 0.42f, s * 0.04f), col);
                    break;
                case SkillIconType.ShadowDash:
                case SkillIconType.Agility:
                    DrawLine(vh, c + new Vector2(-s * 0.52f, s * 0.45f), c + new Vector2(s * 0.22f, 0f), s * 0.16f, col);
                    DrawLine(vh, c + new Vector2(-s * 0.52f, -s * 0.45f), c + new Vector2(s * 0.22f, 0f), s * 0.16f, col);
                    DrawLine(vh, c + new Vector2(-s * 0.02f, s * 0.45f), c + new Vector2(s * 0.68f, 0f), s * 0.16f, col);
                    DrawLine(vh, c + new Vector2(-s * 0.02f, -s * 0.45f), c + new Vector2(s * 0.68f, 0f), s * 0.16f, col);
                    break;
                case SkillIconType.Crown:
                    DrawQuad(vh,
                        c + new Vector2(-s * 0.62f, -s * 0.46f),
                        c + new Vector2(-s * 0.50f, s * 0.10f),
                        c + new Vector2(s * 0.50f, s * 0.10f),
                        c + new Vector2(s * 0.62f, -s * 0.46f),
                        col);
                    DrawTri(vh, c + new Vector2(-s * 0.60f, -s * 0.10f), c + new Vector2(-s * 0.68f, s * 0.56f), c + new Vector2(-s * 0.16f, s * 0.04f), col);
                    DrawTri(vh, c + new Vector2(-s * 0.28f, s * 0.04f), c + new Vector2(0f, s * 0.74f), c + new Vector2(s * 0.28f, s * 0.04f), col);
                    DrawTri(vh, c + new Vector2(s * 0.16f, s * 0.04f), c + new Vector2(s * 0.68f, s * 0.56f), c + new Vector2(s * 0.60f, -s * 0.10f), col);
                    break;
                case SkillIconType.LockedRoot:
                    // Sealed abyssal sigil (hollow ring + subtle X lock)
                    DrawArc(vh, c, s * 0.56f, 0f, 360f, s * 0.11f, 14, col);
                    DrawLine(vh, c + new Vector2(-s * 0.28f, -s * 0.28f), c + new Vector2(s * 0.28f, s * 0.28f), s * 0.09f, col);
                    DrawLine(vh, c + new Vector2(-s * 0.28f, s * 0.28f), c + new Vector2(s * 0.28f, -s * 0.28f), s * 0.09f, col);
                    break;
                case SkillIconType.Blood:
                    DrawTri(vh, c + new Vector2(0f, s * 0.72f), c + new Vector2(-s * 0.44f, -s * 0.10f), c + new Vector2(s * 0.44f, -s * 0.10f), col);
                    DrawQuad(vh, c + new Vector2(-s * 0.44f, -s * 0.10f), c + new Vector2(s * 0.44f, -s * 0.10f), c + new Vector2(s * 0.24f, -s * 0.58f), c + new Vector2(-s * 0.24f, -s * 0.58f), col);
                    break;
                case SkillIconType.Soul:
                    DrawDiamondStar(vh, c + new Vector2(0f, s * 0.06f), s * 0.66f, s * 0.28f, col);
                    DrawArc(vh, c, s * 0.72f, 200f, 340f, s * 0.12f, 10, col);
                    break;
                case SkillIconType.Abyss:
                    DrawArc(vh, c, s * 0.70f, 25f, 310f, s * 0.15f, 16, col);
                    DrawDiamondStar(vh, c, s * 0.36f, s * 0.16f, col);
                    break;
            }
        }

        private static void DrawDiamondStar(VertexHelper vh, Vector2 c, float outerR, float innerR, Color col)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(c, col, Vector2.zero);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI * 0.25f;
                float r = (i % 2 == 0) ? outerR : innerR;
                vh.AddVert(c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r, col, Vector2.zero);
            }
            for (int i = 0; i < 8; i++)
            {
                int next = (i + 1) % 8;
                vh.AddTriangle(idx, idx + 1 + i, idx + 1 + next);
            }
        }

        private static void DrawLine(VertexHelper vh, Vector2 a, Vector2 b, float width, Color col)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 0.0001f) return;
            Vector2 n = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
            DrawQuad(vh, a - n, a + n, b + n, b - n, col);
        }

        private static void DrawArc(VertexHelper vh, Vector2 center, float radius, float startDeg, float endDeg, float width, int steps, Color col)
        {
            float half = width * 0.5f;
            for (int i = 0; i < steps; i++)
            {
                float a0 = Mathf.Lerp(startDeg, endDeg, (float)i / steps) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(startDeg, endDeg, (float)(i + 1) / steps) * Mathf.Deg2Rad;
                Vector2 dir0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 dir1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                DrawQuad(vh,
                    center + dir0 * (radius - half),
                    center + dir0 * (radius + half),
                    center + dir1 * (radius + half),
                    center + dir1 * (radius - half),
                    col);
            }
        }

        private static void DrawQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(a, col, Vector2.zero);
            vh.AddVert(b, col, Vector2.zero);
            vh.AddVert(c, col, Vector2.zero);
            vh.AddVert(d, col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        private static void DrawTri(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(a, col, Vector2.zero);
            vh.AddVert(b, col, Vector2.zero);
            vh.AddVert(c, col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
        }
    }
}
