using System.Collections.Generic;
using UnityEngine;

namespace SoloLeveling.World
{
    /// <summary>
    /// Builds wide, snag-free, flush colliders along Hero_Dragon_Skeleton_Bridge
    /// matching the exact Blender-exported dorsal vertebrae surface so boots never float
    /// and vertebra seams never act as invisible walls, while keeping the dragon's tail,
    /// arched ribs, skull, and flanking stone clusters solid.
    /// </summary>
    public static class DragonBridgeColliderHelper
    {
        public const string MarkerName = "SmoothDragonSpineColliders_v11";
        public const string StaircaseMarkerName = "SmoothStaircaseColliders_v3";
        public const string RiverBarrierMarkerName = "RiverGorgeWadingBarriers_v2";

        // Exact heights measured from rebuilt Hero_Dragon_Skeleton_Bridge.fbx & StarterVillage_Terrain.fbx
        // Ends (-21..-16.5 village side, +14..+21 boar/skull side) blend flush onto terrain with grounded stone abutments.
        private static readonly Vector2[] ProfileLyZ =
        {
            new Vector2(-21.0f, 1.44f),
            new Vector2(-18.0f, 1.38f),
            new Vector2(-16.5f, 1.36f),
            new Vector2(-15.0f, 1.67f),
            new Vector2(-12.0f, 2.50f),
            new Vector2( -9.0f, 3.14f),
            new Vector2( -6.0f, 3.60f),
            new Vector2( -4.0f, 3.80f),
            new Vector2( -2.0f, 3.92f),
            new Vector2(  0.0f, 3.95f),
            new Vector2(  2.0f, 3.90f),
            new Vector2(  4.0f, 3.77f),
            new Vector2(  6.0f, 3.56f),
            new Vector2(  9.0f, 3.09f),
            new Vector2( 12.0f, 2.42f),
            new Vector2( 14.0f, 1.88f),
            new Vector2( 15.0f, 1.58f),
            new Vector2( 16.5f, 1.28f),
            new Vector2( 18.0f, 1.22f),
            new Vector2( 21.0f, 1.40f),
        };

        public static Transform ResolveUprightRoot(Transform t)
        {
            if (t == null) return null;
            while (t.parent != null && t.parent.name == t.name)
                t = t.parent;
            return t;
        }

        public static Transform FindUprightObject(string objectName)
        {
            foreach (Transform t in Object.FindObjectsByType<Transform>())
            {
                if (t.name == objectName && (t.parent == null || t.parent.name != objectName))
                    return t;
            }
            GameObject go = GameObject.Find(objectName);
            return ResolveUprightRoot(go != null ? go.transform : null);
        }

        private static void CleanupStrayColliderMarkers(Transform root, string prefix, string keepExactDirectChildName)
        {
            if (root == null) return;
            foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr == null || tr == root) continue;
                if (!tr.name.StartsWith(prefix)) continue;
                if (tr.parent == root && tr.name == keepExactDirectChildName) continue;

                if (Application.isPlaying) Object.Destroy(tr.gameObject);
                else Object.DestroyImmediate(tr.gameObject);
            }
        }

        public static void EnsureFlushColliders(Transform bridgeRoot)
        {
            bridgeRoot = ResolveUprightRoot(bridgeRoot);
            if (bridgeRoot == null) return;

            CleanupStrayColliderMarkers(bridgeRoot, "SmoothDragonSpineColliders", MarkerName);
            if (bridgeRoot.Find(MarkerName) != null) return;

            RebuildFlushColliders(bridgeRoot);
        }

        public static void EnsureSmoothStaircaseColliders(Transform stairRoot)
        {
            stairRoot = ResolveUprightRoot(stairRoot);
            if (stairRoot == null) return;

            CleanupStrayColliderMarkers(stairRoot, "SmoothStaircaseColliders", StaircaseMarkerName);
            if (stairRoot.Find(StaircaseMarkerName) != null) return;

            RebuildSmoothStaircaseColliders(stairRoot);
        }

        public static void RebuildSmoothStaircaseColliders(Transform stairRoot)
        {
            stairRoot = ResolveUprightRoot(stairRoot);
            if (stairRoot == null) return;

            CleanupStrayColliderMarkers(stairRoot, "SmoothStaircaseColliders", "__NONE__");

            foreach (MeshCollider mc in stairRoot.GetComponentsInChildren<MeshCollider>(true))
            {
                if (Application.isPlaying) mc.enabled = false;
                else Object.DestroyImmediate(mc);
            }

            var colRoot = new GameObject(StaircaseMarkerName).transform;
            colRoot.SetParent(stairRoot, false);

            // 1. Flush top landing slab blending seamlessly onto the Z=5.60m Mage Hill plateau
            var topPad = new GameObject("StairTopLandingCollider");
            topPad.transform.SetParent(colRoot, false);
            topPad.transform.localPosition = new Vector3(0f, 5.60f - 0.35f, 0.35f);
            var topBox = topPad.AddComponent<BoxCollider>();
            topBox.size = new Vector3(4.40f, 0.70f, 0.80f);

            // 2. Continuous silk-smooth inclined ramp collider (tucks 6cm below bottom road at localZ = -17.08f)
            Vector3 pTop = new Vector3(0f, 5.60f, 0.0f);
            Vector3 pBot = new Vector3(0f, 0.24f, -17.08f);
            AddSmoothRampSegment(colRoot, "StairSmoothRampCollider", pTop, pBot, width: 4.40f, thickness: 0.70f);

            // 3. Tight lateral balustrade colliders matching ONLY the physical stone railing (no overhang or tall air wall)
            Vector3 span = pBot - pTop;
            float rampLen = span.magnitude;
            Quaternion rampRot = Quaternion.LookRotation(span.normalized, Vector3.up);
            Vector3 upNormal = rampRot * Vector3.up;
            Vector3 mid = (pTop + pBot) * 0.5f;
            const float wallThick = 0.34f;
            const float wallHeight = 1.05f;

            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "Left" : "Right";
                var wallGo = new GameObject($"StairSmoothSideWall_{tag}");
                wallGo.transform.SetParent(colRoot, false);
                wallGo.transform.localRotation = rampRot;
                wallGo.transform.localPosition = mid + upNormal * 0.45f + new Vector3(side * 2.38f, 0f, 0f);
                var wb = wallGo.AddComponent<BoxCollider>();
                wb.size = new Vector3(wallThick, wallHeight, Mathf.Max(1f, rampLen - 0.50f));
            }
        }

        public static void RebuildFlushColliders(Transform bridgeRoot)
        {
            bridgeRoot = ResolveUprightRoot(bridgeRoot);
            if (bridgeRoot == null) return;

            CleanupStrayColliderMarkers(bridgeRoot, "SmoothDragonSpineColliders", "__NONE__");

            // Disable/remove any raw MeshCollider on the raw mesh so central vertebra ridges never snag CharacterController
            foreach (MeshCollider mc in bridgeRoot.GetComponentsInChildren<MeshCollider>(true))
            {
                if (Application.isPlaying) mc.enabled = false;
                else Object.DestroyImmediate(mc);
            }

            var colRoot = new GameObject(MarkerName).transform;
            colRoot.SetParent(bridgeRoot, false);

            // 1. Single continuous manifold MeshCollider ribbon deck down the center walkway (zero snags/steps)
            var deckGo = new GameObject("DragonSpineSmoothDeck");
            deckGo.transform.SetParent(colRoot, false);

            Mesh deckMesh = BuildContinuousDeckMesh(halfWidth: 2.15f, thickness: 1.60f);
            var deckCollider = deckGo.AddComponent<MeshCollider>();
            deckCollider.sharedMesh = deckMesh;
            deckCollider.convex = false;

            // 2. Solid MeshCollider for the Dragon Tail, flanking MossyForestStone rocks, ribs & skull
            // (excludes ONLY the walkable center spine floor triangles so boots remain silk-smooth)
            Mesh outerMesh = BuildOuterTailAndRocksMesh(bridgeRoot, colRoot);
            if (outerMesh != null)
            {
                var outerGo = new GameObject("DragonBridgeTailAndRocksCollider");
                outerGo.transform.SetParent(colRoot, false);
                var outerMc = outerGo.AddComponent<MeshCollider>();
                outerMc.sharedMesh = outerMesh;
                outerMc.convex = false;
            }
        }

        private static float SampleDeckYAtLocalZ(float zLocal)
        {
            float targetX = -zLocal;
            if (targetX <= ProfileLyZ[0].x) return ProfileLyZ[0].y;
            int last = ProfileLyZ.Length - 1;
            if (targetX >= ProfileLyZ[last].x) return ProfileLyZ[last].y;

            for (int i = 0; i < last; i++)
            {
                float x0 = ProfileLyZ[i].x;
                float x1 = ProfileLyZ[i + 1].x;
                if (targetX >= x0 && targetX <= x1)
                {
                    float t = Mathf.InverseLerp(x0, x1, targetX);
                    return Mathf.Lerp(ProfileLyZ[i].y, ProfileLyZ[i + 1].y, t);
                }
            }
            return ProfileLyZ[0].y;
        }

        private static Mesh BuildOuterTailAndRocksMesh(Transform bridgeRoot, Transform colRoot)
        {
            var filters = bridgeRoot.GetComponentsInChildren<MeshFilter>(true);
            var outVerts = new List<Vector3>(16384);
            var outTris = new List<int>(32768);
            Matrix4x4 rootInv = bridgeRoot.worldToLocalMatrix;

            for (int f = 0; f < filters.Length; f++)
            {
                MeshFilter mf = filters[f];
                if (mf == null || mf.sharedMesh == null) continue;
                if (mf.transform.IsChildOf(colRoot)) continue;

                Mesh src = mf.sharedMesh;
                if (!src.isReadable) continue;

                Vector3[] srcVerts = src.vertices;
                Matrix4x4 toBridgeLocal = rootInv * mf.transform.localToWorldMatrix;
                int baseOffset = outVerts.Count;
                for (int v = 0; v < srcVerts.Length; v++)
                {
                    outVerts.Add(toBridgeLocal.MultiplyPoint3x4(srcVerts[v]));
                }

                for (int sm = 0; sm < src.subMeshCount; sm++)
                {
                    int[] smTris = src.GetTriangles(sm);
                    for (int t = 0; t < smTris.Length; t += 3)
                    {
                        int i0 = baseOffset + smTris[t];
                        int i1 = baseOffset + smTris[t + 1];
                        int i2 = baseOffset + smTris[t + 2];

                        Vector3 c = (outVerts[i0] + outVerts[i1] + outVerts[i2]) * (1f / 3f);
                        bool inCenterStrip = Mathf.Abs(c.x) < 2.05f && c.z > -18.5f && c.z < 18.5f;
                        if (inCenterStrip)
                        {
                            float deckY = SampleDeckYAtLocalZ(c.z);
                            if (c.y <= deckY + 0.45f)
                            {
                                continue; // Handled smoothly by DragonSpineSmoothDeck
                            }
                        }

                        outTris.Add(i0);
                        outTris.Add(i1);
                        outTris.Add(i2);
                    }
                }
            }

            if (outTris.Count < 3) return null;

            var mesh = new Mesh
            {
                name = "DragonBridgeTailAndRocksMesh",
                indexFormat = outVerts.Count > 65000
                    ? UnityEngine.Rendering.IndexFormat.UInt32
                    : UnityEngine.Rendering.IndexFormat.UInt16
            };
            mesh.SetVertices(outVerts);
            mesh.SetTriangles(outTris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildContinuousDeckMesh(float halfWidth, float thickness)
        {
            int n = ProfileLyZ.Length;
            var verts = new Vector3[n * 4];
            var tris = new List<int>(n * 24);

            for (int i = 0; i < n; i++)
            {
                float zLocal = -ProfileLyZ[i].x;
                float yTop = ProfileLyZ[i].y;
                float yBot = yTop - thickness;
                int b = i * 4;
                verts[b + 0] = new Vector3(-halfWidth, yTop, zLocal); // top-left
                verts[b + 1] = new Vector3( halfWidth, yTop, zLocal); // top-right
                verts[b + 2] = new Vector3( halfWidth, yBot, zLocal); // bot-right
                verts[b + 3] = new Vector3(-halfWidth, yBot, zLocal); // bot-left
            }

            // Connect consecutive rings (zLocal decreases along +i: i -> i+1 goes toward -Z)
            for (int i = 0; i < n - 1; i++)
            {
                int a = i * 4;
                int b = (i + 1) * 4;
                // Top face (+Y normal)
                tris.Add(a + 0); tris.Add(a + 1); tris.Add(b + 1);
                tris.Add(a + 0); tris.Add(b + 1); tris.Add(b + 0);
                // Bottom face (-Y normal)
                tris.Add(a + 3); tris.Add(b + 2); tris.Add(a + 2);
                tris.Add(a + 3); tris.Add(b + 3); tris.Add(b + 2);
                // Left wall (-X normal)
                tris.Add(a + 3); tris.Add(a + 0); tris.Add(b + 0);
                tris.Add(a + 3); tris.Add(b + 0); tris.Add(b + 3);
                // Right wall (+X normal)
                tris.Add(a + 1); tris.Add(a + 2); tris.Add(b + 2);
                tris.Add(a + 1); tris.Add(b + 2); tris.Add(b + 1);
            }

            // Start cap (+Z normal at i=0) & End cap (-Z normal at i=n-1)
            tris.Add(0); tris.Add(3); tris.Add(2);
            tris.Add(0); tris.Add(2); tris.Add(1);
            int last = (n - 1) * 4;
            tris.Add(last + 0); tris.Add(last + 1); tris.Add(last + 2);
            tris.Add(last + 0); tris.Add(last + 2); tris.Add(last + 3);

            var mesh = new Mesh { name = "DragonSpineSmoothDeckMesh" };
            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddSmoothRampSegment(Transform parent, string name, Vector3 topStartLocal, Vector3 topEndLocal, float width, float thickness)
        {
            Vector3 span = topEndLocal - topStartLocal;
            float len = span.magnitude;
            if (len < 0.01f) return;

            Quaternion rot = Quaternion.LookRotation(span.normalized, Vector3.up);
            Vector3 upNormal = rot * Vector3.up;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = rot;
            go.transform.localPosition = (topStartLocal + topEndLocal) * 0.5f - upNormal * (thickness * 0.5f);

            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(width, thickness, len + 0.08f);
        }

        /// <summary>
        /// Ensures Gateway Arch pillars and all rocks/boulders/pillars/spires have solid colliders.
        /// </summary>
        public static void EnsureZoneRocksAndArchColliders()
        {
            GameObject arch = GameObject.Find("Zone1_StormPass_GatewayArch");
            if (arch != null && arch.transform.Find("GatewayArch_LeftPillarCollider") == null)
            {
                AddArchSidePillarColliders(arch.transform);
            }

            GameObject bossPortalArch = GameObject.Find("ApexBarrow_AncientThunderArch");
            if (bossPortalArch != null && bossPortalArch.transform.Find("GatewayArch_LeftPillarCollider") == null)
            {
                foreach (MeshCollider amc in bossPortalArch.GetComponentsInChildren<MeshCollider>(true))
                    Object.Destroy(amc);
                AddArchSidePillarColliders(bossPortalArch.transform);
            }

            foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                string n = mf.name;
                string p = mf.transform.parent != null ? mf.transform.parent.name : string.Empty;
                string combined = n.Length >= p.Length ? n : p;

                bool isRockOrPillar =
                    n.IndexOf("Rock", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Boulder", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("PathBorderStone", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Spire", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Monolith", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Pillar", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    p.IndexOf("Rock", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    p.IndexOf("Boulder", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    p.IndexOf("PathBorderStone", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    p.IndexOf("Pillar", System.StringComparison.OrdinalIgnoreCase) >= 0;

                if (!isRockOrPillar) continue;
                if (combined.IndexOf("Flagstone", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    combined.IndexOf("Embedded_RoadStones", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    combined.IndexOf("Hero_Dragon_Skeleton_Bridge", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                if (mf.gameObject.GetComponent<Collider>() == null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }
        }

        public static void AddArchSidePillarColliders(Transform archRoot)
        {
            if (archRoot == null) return;
            for (int side = -1; side <= 1; side += 2)
            {
                string pName = side < 0 ? "GatewayArch_LeftPillarCollider" : "GatewayArch_RightPillarCollider";
                if (archRoot.Find(pName) != null) continue;
                var pillar = new GameObject(pName);
                pillar.transform.SetParent(archRoot, false);
                pillar.transform.localPosition = new Vector3(side * 1.78f, 2.45f, 0f);
                var box = pillar.AddComponent<BoxCollider>();
                box.size = new Vector3(1.10f, 4.90f, 1.35f);
            }
        }

        /// <summary>
        /// Ensures StarterVillage's invisible river wading barriers stay below the water shoreline
        /// (top at y = -0.45m) and leave clear gaps under both bridges so the player never hits an invisible wall.
        /// </summary>
        public static void EnsureRiverBarriersClearBridges()
        {
            GameObject barriersRoot = GameObject.Find("SealedDeepWaterBarriers");
            if (barriersRoot == null) return;
            if (barriersRoot.transform.Find(RiverBarrierMarkerName) != null) return;

            RebuildRiverWadingBarriers(barriersRoot.transform);
        }

        public static void RebuildRiverWadingBarriers(Transform barrierRoot)
        {
            if (barrierRoot == null) return;

            for (int i = barrierRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = barrierRoot.GetChild(i);
                if (child.name.StartsWith("RiverGorgeWadingBarrier_") || child.name == RiverBarrierMarkerName)
                {
                    if (Application.isPlaying) Object.Destroy(child.gameObject);
                    else Object.DestroyImmediate(child.gameObject);
                }
            }

            var marker = new GameObject(RiverBarrierMarkerName);
            marker.transform.SetParent(barrierRoot, false);

            // Top at y = -0.45m (1.0m above water at -1.45m, well below dry banks & bridges),
            // with clean openings under Dragon Bridge (42, -58) and NE BridgeGate (-29.5, -35.5).
            AddWaterBarrierSegment(barrierRoot, "RiverGorgeWadingBarrier_0", new Vector3(72f, -2.65f, -46.5f), new Vector3(48.5f, -2.65f, -55.5f), 4.4f);
            AddWaterBarrierSegment(barrierRoot, "RiverGorgeWadingBarrier_1", new Vector3(35.5f, -2.65f, -59.3f), new Vector3(15f, -2.65f, -63.5f), 4.4f);
            AddWaterBarrierSegment(barrierRoot, "RiverGorgeWadingBarrier_2", new Vector3(15f, -2.65f, -63.5f), new Vector3(-10f, -2.65f, -55.0f), 4.4f);
            AddWaterBarrierSegment(barrierRoot, "RiverGorgeWadingBarrier_3", new Vector3(-10f, -2.65f, -55.0f), new Vector3(-23.5f, -2.65f, -41.5f), 4.4f);
            AddWaterBarrierSegment(barrierRoot, "RiverGorgeWadingBarrier_4", new Vector3(-35.5f, -2.65f, -32.4f), new Vector3(-56f, -2.65f, -22.0f), 4.4f);
        }

        private static void AddWaterBarrierSegment(Transform parent, string name, Vector3 a, Vector3 b, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector3 mid = (a + b) * 0.5f;
            Vector3 dir = b - a;
            float len = Mathf.Max(0.5f, dir.magnitude);
            go.transform.position = mid;
            if (dir.sqrMagnitude > 0.001f)
                go.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.8f, height, len + 0.4f);
        }
    }
}
