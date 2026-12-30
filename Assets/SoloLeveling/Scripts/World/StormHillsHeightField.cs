using UnityEngine;

namespace SoloLeveling.World
{
    /// <summary>
    /// Shared analytical heightfield, trail splines, splat weights, and boundary clamps for
    /// Map_Zone1_StormHills ("Câmpie cu dealuri și fulgere").
    /// Guarantees 0.000m seam alignment with StarterVillage_Terrain along Z = -140 and X = +140,
    /// and keeps MeshCollider, HunterController, ThirdPersonCamera, and DreadfangBoarEnemy 100% synchronized.
    /// </summary>
    public static class StormHillsHeightField
    {
        public const float MinX = 10.0f;
        public const float MaxX = 240.0f;
        public const float MinZ = -340.0f;
        public const float MaxZ = -15.0f;

        // StarterVillage_Terrain covers X in [-140..140], Z in [-140..140]
        public const float VillageNorthEdgeZ = -140.0f;
        public const float VillageWestEdgeX = 140.0f;
        public const float WaterLevelY = -1.45f;

        // Winding S-curve path from north end of Hero_Dragon_Skeleton_Bridge (47.5, -73) into Zone 1
        public static readonly Vector2[] WindingApproachPath =
        {
            new Vector2(47.5f, -73.0f),
            new Vector2(51.5f, -83.0f),
            new Vector2(59.0f, -94.5f),
            new Vector2(55.5f, -108.0f),
            new Vector2(65.5f, -122.5f),
            new Vector2(74.5f, -134.5f),
            new Vector2(80.0f, -140.0f),
            new Vector2(89.0f, -152.0f),
            new Vector2(102.0f, -166.0f),
        };

        // Internal footpaths inside Zone 1 connecting the entrance meadow to the 3 accessible hills
        public static readonly Vector2[] Zone1MainSpineTrail =
        {
            new Vector2(102.0f, -166.0f),
            new Vector2(112.0f, -184.0f),
            new Vector2(120.0f, -204.0f),
            new Vector2(118.0f, -224.0f),
            new Vector2(127.0f, -239.0f),
            new Vector2(136.0f, -252.0f),
            new Vector2(136.0f, -267.0f),
            new Vector2(136.0f, -281.0f),
        };

        public static readonly Vector2[] EastKnollBranchTrail =
        {
            new Vector2(96.0f, -168.0f),
            new Vector2(80.0f, -178.0f),
            new Vector2(64.0f, -190.0f),
        };

        public static readonly Vector2[] WestRidgeBranchTrail =
        {
            new Vector2(116.0f, -194.0f),
            new Vector2(142.0f, -197.0f),
            new Vector2(166.0f, -198.0f),
        };

        public static readonly Vector2[][] AllZone1Trails =
        {
            WindingApproachPath,
            Zone1MainSpineTrail,
            EastKnollBranchTrail,
            WestRidgeBranchTrail,
        };

        // Continuation of StarterVillage's river westward beyond X = 140, Z = -36.0
        public static readonly Vector2[] WestRiverExtensionPolyline =
        {
            new Vector2(134.0f, -35.7f),
            new Vector2(142.0f, -36.0f),
            new Vector2(168.0f, -39.5f),
            new Vector2(202.0f, -45.5f),
            new Vector2(242.0f, -53.0f),
        };

        public struct AccessibleHillDef
        {
            public Vector2 center;
            public Vector2 backCenter; // When different from center, elongates the hill into a capsule plateau!
            public float peakBonusHeight;
            public float flatTopRadius;
            public float outerRadius;

            public float DistanceToAxis(float x, float z)
            {
                Vector2 p = new Vector2(x, z);
                Vector2 b = (backCenter.sqrMagnitude > 0.01f) ? backCenter : center;
                Vector2 ab = b - center;
                float lenSq = ab.sqrMagnitude;
                if (lenSq < 1e-4f) return Vector2.Distance(p, center);
                float t = Mathf.Clamp01(Vector2.Dot(p - center, ab) / lenSq);
                return Vector2.Distance(p, center + ab * t);
            }
        }

        // Boss Portal & Arena reference coordinates atop the elongated Apex Storm Barrow plateau
        public static readonly Vector2 BossPortalArchXZ = new Vector2(136.0f, -286.5f);
        public static readonly Vector2 BossPortalPedestalXZ = new Vector2(136.0f, -282.3f);
        public static readonly Vector2 BossArenaCenterXZ = new Vector2(136.0f, -267.5f);

        // 3 climbable stylized hills inside Zone 1 (gentle walkable slopes <= 26 deg + flat combat crowns)
        public static readonly AccessibleHillDef[] AccessibleHills =
        {
            // 1. East Lookout Knoll (Lv. 2-3 area)
            new AccessibleHillDef
            {
                center = new Vector2(60.0f, -192.0f),
                backCenter = new Vector2(60.0f, -192.0f),
                peakBonusHeight = 4.35f,
                flatTopRadius = 7.5f,
                outerRadius = 25.0f
            },
            // 2. West Thunder Ridge (Lv. 3-4 area)
            new AccessibleHillDef
            {
                center = new Vector2(168.0f, -198.0f),
                backCenter = new Vector2(168.0f, -198.0f),
                peakBonusHeight = 6.10f,
                flatTopRadius = 9.0f,
                outerRadius = 29.0f
            },
            // 3. Apex Storm Barrow — Elongated Highest Hill & Boss Portal Arena in deep Zone 1
            new AccessibleHillDef
            {
                center = new Vector2(136.0f, -252.0f),
                backCenter = new Vector2(136.0f, -286.0f),
                peakBonusHeight = 9.45f,
                flatTopRadius = 15.5f,
                outerRadius = 41.0f
            },
        };

        /// <summary>
        /// True when (unityX, unityZ) lies outside StarterVillage_Terrain's [-140..140] box
        /// and inside the Map_Zone1_StormHills extension domain.
        /// </summary>
        public static bool IsInExtensionDomain(float unityX, float unityZ)
        {
            if (unityX < MinX || unityX > MaxX || unityZ < MinZ || unityZ > MaxZ)
                return false;
            return unityZ < VillageNorthEdgeZ || unityX > VillageWestEdgeX;
        }

        /// <summary>
        /// Signed distance outside StarterVillage_Terrain's NW corner (Z < -140 or X > 140).
        /// Equals 0 right on the seam (Z = -140 for X <= 140, or X = 140 for Z >= -140).
        /// </summary>
        public static float GetOutsideVillageSeamDistance(float unityX, float unityZ)
        {
            float dNorth = Mathf.Max(0f, VillageNorthEdgeZ - unityZ); // >0 when Z < -140
            float dWest = Mathf.Max(0f, unityX - VillageWestEdgeX);   // >0 when X > 140
            if (dNorth > 0f && dWest > 0f)
                return Mathf.Sqrt(dNorth * dNorth + dWest * dWest);
            return Mathf.Max(dNorth, dWest);
        }

        /// <summary>
        /// Evaluates the exact terrain elevation in Zone 1 / West River extension, blending
        /// seamlessly (0.000m step!) from StarterVillage_Terrain at seam distance = 0.
        /// </summary>
        public static float GetHeight(float unityX, float unityZ, System.Func<float, float, float> villageBaseHeightFunc)
        {
            float seamDist = GetOutsideVillageSeamDistance(unityX, unityZ);

            // Clamp reference point onto StarterVillage_Terrain border so boundary height is 100% continuous
            float clampedVx = Mathf.Min(unityX, VillageWestEdgeX);
            float clampedVz = Mathf.Max(unityZ, VillageNorthEdgeZ);
            float villageBorderH = villageBaseHeightFunc(-clampedVx, -clampedVz);

            if (seamDist <= 0.0001f)
            {
                return villageBaseHeightFunc(-unityX, -unityZ);
            }

            float rawZoneH = EvalPureStormHillsHeight(unityX, unityZ);

            // Smooth 22m hermite blend from StarterVillage border into Storm Hills (26m gentle uphill ramp at pass)
            float dPass = Vector2.Distance(new Vector2(unityX, unityZ), new Vector2(80.0f, -140.0f));
            float blendSpan = Mathf.Lerp(26.5f, 22.0f, Smoothstep(10.0f, 36.0f, dPass));
            float wZone = Smoothstep(0.0f, blendSpan, seamDist);

            return Mathf.Lerp(villageBorderH, rawZoneH, wZone);
        }

        private static float EvalPureStormHillsHeight(float x, float z)
        {
            // 1. Base highland plain (~10.5m) with organic rolling meadow undulations (great for combat & dodging)
            float meadowWave =
                0.78f * Mathf.Sin(x * 0.034f + 0.5f) * Mathf.Cos(z * 0.031f - 0.3f)
                + 0.46f * Mathf.Cos(x * 0.062f - z * 0.055f + 1.1f)
                + 0.20f * Mathf.Sin(x * 0.12f + z * 0.11f);
            float h = 10.65f + meadowWave;

            // Flatten entrance landing meadow around (100, -166) so entering from pass is silky smooth
            float dEntry = Vector2.Distance(new Vector2(x, z), new Vector2(98.0f, -164.0f));
            float wEntry = 1.0f - Smoothstep(10.0f, 26.0f, dEntry);
            h = Mathf.Lerp(h, 10.75f, wEntry * 0.75f);

            // 2. Add the 3 accessible climbable stylized hills (with capsule plateau support for elongated Boss Arena!)
            for (int i = 0; i < AccessibleHills.Length; i++)
            {
                AccessibleHillDef hill = AccessibleHills[i];
                float d = hill.DistanceToAxis(x, z);
                if (d < hill.outerRadius)
                {
                    float hillT = 1.0f - Smoothstep(hill.flatTopRadius, hill.outerRadius, d);
                    float crownMicro = 0.14f * Mathf.Sin(x * 0.18f + i) * Mathf.Cos(z * 0.17f);
                    if (i == 2)
                    {
                        // Flatten base meadow undulations across the Boss Arena summit so dodging & cutscene footing are crisp
                        float flatArenaMask = 1.0f - Smoothstep(hill.flatTopRadius - 2.5f, hill.flatTopRadius + 3.5f, d);
                        h = Mathf.Lerp(h, 10.65f, flatArenaMask * 0.86f);
                        crownMicro *= (1.0f - flatArenaMask * 0.72f);
                    }
                    h += hill.peakBonusHeight * hillT + crownMicro * hillT;
                }
            }

            // Gentle ramp corridor onto Apex Storm Barrow along (118, -224) -> (136, -281)
            EvalPolylineDistance(x, z, Zone1MainSpineTrail, out float dMainTrail, out _);
            float trailSmoothW = 1.0f - Smoothstep(2.4f, 6.5f, dMainTrail);

            // 3. Natural high perimeter cliff barriers surrounding Zone 1
            // East cliff wall (X approaching 12..28 for Z < -144)
            float eastRim = (1.0f - Smoothstep(16.0f, 36.0f, x)) * Smoothstep(-142.0f, -162.0f, z);
            // North cliff wall pushed deeper back (Z approaching -308..-334) behind the elongated Boss Portal plateau
            float northRim = Smoothstep(-306.0f, -332.0f, z);
            // West cliff wall (X approaching 208..236 for Z < -58)
            float westRim = Smoothstep(204.0f, 232.0f, x) * Smoothstep(-52.0f, -76.0f, z);
            // South-West bluff between entrance pass (X=80, Z=-140) and western river gorge (X>142, Z>-125)
            float swRidge = 0f;
            if (x > 138.0f && z > -136.0f && z < -62.0f)
            {
                float dEdge = Smoothstep(140.0f, 156.0f, x) * (1.0f - Smoothstep(-82.0f, -60.0f, z));
                swRidge = dEdge * 0.55f;
            }

            // Keep entrance pass around (80, -140) wide open (zero perimeter barrier in the pass!)
            float dEntrancePass = Vector2.Distance(new Vector2(x, z), new Vector2(82.0f, -144.0f));
            float passClearMask = Smoothstep(16.0f, 30.0f, dEntrancePass);

            float cragNoise = 1.65f * Mathf.Sin(x * 0.14f + z * 0.11f) + 0.95f * Mathf.Cos(x * 0.27f - z * 0.23f);
            float rimWeight = Mathf.Clamp01(Mathf.Max(Mathf.Max(eastRim, northRim), Mathf.Max(westRim, swRidge))) * passClearMask;
            h += (15.5f + cragNoise) * rimWeight * (1.0f - trailSmoothW * 0.35f);

            // 4. Carve subtle depressed footpaths inside Zone 1
            float minTrailD = GetMinTrailDistance(x, z);
            float wPath = (1.0f - Smoothstep(2.0f, 4.4f, minTrailD)) * (1.0f - rimWeight);
            h -= 0.10f * wPath;

            // 5. Western River Gorge continuation (X > 136, Z > -80) matching StarterVillage river at (-142, 36) -> (142, -36)
            if (x > 132.0f && z > -92.0f)
            {
                EvalPolylineDistance(x, z, WestRiverExtensionPolyline, out float dRiv, out _);
                float bankWob = 1.05f * Mathf.Sin(x * 0.095f + 0.6f) * Mathf.Cos(z * 0.085f + 0.3f);
                float halfW = 11.0f + bankWob;
                float bankSlopeW = 12.5f;

                // Lower terrain north/south of western river from highland down toward valley bank before carving river channel
                float valleyDrop = Smoothstep(-92.0f, -58.0f, z);
                float bankBaseH = 1.45f + 0.35f * Mathf.Sin(x * 0.06f) + Smoothstep(-26.0f, -16.0f, z) * 7.5f;
                h = Mathf.Lerp(h, bankBaseH, valleyDrop);

                float rMask = 1.0f - Smoothstep(halfW - 1.5f, halfW + bankSlopeW, dRiv);
                float riverBedY = -4.25f + 0.25f * Mathf.Sin(x * 0.18f) * Mathf.Cos(z * 0.18f);
                h = Mathf.Lerp(h, riverBedY, rMask);
            }

            return h;
        }

        /// <summary>
        /// Computes vertex color splat weights for SoloLeveling/AnimeTerrainURP:
        /// R = Storm Grass, G = Dirt/Stone Trail, B = Basalt Cliff Rock.
        /// </summary>
        public static Color EvalSplatWeights(float x, float z, Vector3 worldNormal)
        {
            float slope = 1.0f - Mathf.Clamp01(worldNormal.y);
            float rockW = Smoothstep(0.16f, 0.40f, slope);

            // Extra rocky patches on hill crests and outer crags (plus ritual basalt arena floor around Boss Portal)
            for (int i = 0; i < AccessibleHills.Length; i++)
            {
                float d = AccessibleHills[i].DistanceToAxis(x, z);
                if (d < AccessibleHills[i].flatTopRadius + 4.0f)
                {
                    float rimPatch = Smoothstep(AccessibleHills[i].flatTopRadius - 3.5f, AccessibleHills[i].flatTopRadius + 1.5f, d)
                                   * (1.0f - Smoothstep(AccessibleHills[i].flatTopRadius + 1.5f, AccessibleHills[i].flatTopRadius + 5.5f, d));
                    rockW = Mathf.Max(rockW, rimPatch * 0.55f);
                }
            }

            // Ritual stone plaza tint around the Boss Portal Sanctuary at the back of Apex Storm Barrow
            float dPortalPlaza = Vector2.Distance(new Vector2(x, z), new Vector2(136.0f, -283.5f));
            if (dPortalPlaza < 16.5f)
            {
                float plazaRock = (1.0f - Smoothstep(7.5f, 15.5f, dPortalPlaza)) * 0.62f;
                rockW = Mathf.Max(rockW, plazaRock);
            }

            // Riverbed rock/mud tint
            if (x > 136.0f && z > -65.0f)
            {
                EvalPolylineDistance(x, z, WestRiverExtensionPolyline, out float dRiv, out _);
                float rivRock = 1.0f - Smoothstep(9.5f, 16.5f, dRiv);
                rockW = Mathf.Max(rockW, rivRock * 0.72f);
            }

            float dTrail = GetMinTrailDistance(x, z);
            float pathNoise = 0.35f * Mathf.Sin(x * 0.35f + z * 0.29f);
            float pathW = (1.0f - Smoothstep(1.9f + pathNoise, 4.2f + pathNoise, dTrail)) * (1.0f - rockW * 0.65f);

            float grassW = Mathf.Max(0.02f, 1.0f - Mathf.Clamp01(pathW + rockW));
            float sum = grassW + pathW + rockW;

            // Organic Storm Hills biome blend in vertex alpha (0 = exact StarterVillage border look, 1 = full Storm Hills)
            float seamDist = GetOutsideVillageSeamDistance(x, z);
            float edgeNoise = (3.8f * Mathf.Sin(x * 0.095f + z * 0.085f) + 2.2f * Mathf.Cos(x * 0.21f - z * 0.17f))
                            * Smoothstep(0.25f, 4.5f, seamDist);
            float stormBiomeT = Smoothstep(0.20f, 28.0f, seamDist + Mathf.Max(0f, edgeNoise));
            return new Color(grassW / sum, pathW / sum, rockW / sum, stormBiomeT);
        }

        public static bool IsInStormHillsCombatZone(Vector3 pos)
        {
            return pos.z < -135.0f && pos.x > 20.0f && pos.x < 232.0f;
        }

        /// <summary>
        /// Keeps Zone 1 boars inside the playable plains & accessible hills so they never
        /// climb outer perimeter barriers or chase the player back across the narrow bridge pass.
        /// </summary>
        public static Vector3 ClampBoarInZone1(Vector3 desiredPos, Vector3 spawnPos, out bool hitBarrier)
        {
            hitBarrier = false;
            Vector3 p = desiredPos;

            const float minPlayX = 34.0f;
            const float maxPlayX = 204.0f;
            const float minPlayZ = -304.0f;
            const float maxPlayZ = -144.0f;

            if (p.x < minPlayX) { p.x = minPlayX; hitBarrier = true; }
            else if (p.x > maxPlayX) { p.x = maxPlayX; hitBarrier = true; }

            if (p.z < minPlayZ) { p.z = minPlayZ; hitBarrier = true; }
            else if (p.z > maxPlayZ) { p.z = maxPlayZ; hitBarrier = true; }

            p.y = WorldHeightField.GetHeight(p.x, p.z);
            return p;
        }

        public static float GetMinTrailDistance(float x, float z)
        {
            float best = 999f;
            for (int i = 0; i < AllZone1Trails.Length; i++)
            {
                EvalPolylineDistance(x, z, AllZone1Trails[i], out float d, out _);
                if (d < best) best = d;
            }
            return best;
        }

        public static void EvalPolylineDistance(float x, float z, Vector2[] poly, out float minD, out float arcT)
        {
            minD = 999f;
            arcT = 0f;
            if (poly == null || poly.Length < 2) return;

            float totalLen = 0f;
            for (int i = 0; i < poly.Length - 1; i++)
                totalLen += Vector2.Distance(poly[i], poly[i + 1]);
            totalLen = Mathf.Max(totalLen, 1e-5f);

            float cum = 0f;
            Vector2 pt = new Vector2(x, z);
            for (int i = 0; i < poly.Length - 1; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[i + 1];
                Vector2 ab = b - a;
                float segLen = ab.magnitude;
                float t = Mathf.Clamp01(Vector2.Dot(pt - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                Vector2 proj = a + ab * t;
                float d = Vector2.Distance(pt, proj);
                if (d < minD)
                {
                    minD = d;
                    arcT = (cum + t * segLen) / totalLen;
                }
                cum += segLen;
            }
        }

        public static float Smoothstep(float e0, float e1, float x)
        {
            float d = e1 - e0;
            float t = Mathf.Clamp01((x - e0) / (Mathf.Abs(d) < 1e-6f ? 1e-6f : d));
            return t * t * (3.0f - 2.0f * t);
        }
    }
}
