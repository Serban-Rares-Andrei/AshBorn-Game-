using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoloLeveling.World
{
    public static class WorldHeightField
    {
        public static readonly Vector2 VillageCenter = Vector2.zero;
        public const float VillagePalisadeRadius = 27.5f;
        public const float SoloLevelingWorldSafeRadius = 30.5f;

        private struct BridgeBarrierDef
        {
            public Vector2 centerUnity;
            public float rotYDeg;
            public float halfWidth;
            public float wildlandsEntryLocalZ;
            public float villageEndLocalZ;
        }

        // Exact bridge positions & spans from world_layout_starter.json & DragonBridgeColliderHelper.cs
        // Wildlands approach enters from localZ < 0; Village side is localZ > 0.
        private static readonly BridgeBarrierDef[] StarterBridges =
        {
            // Hero_Dragon_Skeleton_Bridge: pos=(42, -58), rotY=-20.136, spine localZ in [-21, +21]
            new BridgeBarrierDef
            {
                centerUnity = new Vector2(42.0f, -58.0f),
                rotYDeg = -20.136f,
                halfWidth = 6.5f,
                wildlandsEntryLocalZ = -21.5f,
                villageEndLocalZ = 24.0f,
            },
            // Hero_NE_Arched_BridgeGate: pos=(-29.5, -35.5), rotY=38.0, mesh localZ in [-12.5, +12.5]
            new BridgeBarrierDef
            {
                centerUnity = new Vector2(-29.5f, -35.5f),
                rotYDeg = 38.0f,
                halfWidth = 6.5f,
                wildlandsEntryLocalZ = -13.0f,
                villageEndLocalZ = 15.0f,
            },
        };

        public static bool IsStarterVillageScene()
        {
            return SceneManager.GetActiveScene().name == "StarterVillage";
        }

        public static float GetWorldClampHalfExtent()
        {
            return IsStarterVillageScene() ? 125.0f : 75.0f;
        }

        public static void GetCameraClampBounds(out Vector2 minXZ, out Vector2 maxXZ)
        {
            if (IsStarterVillageScene())
            {
                minXZ = new Vector2(-554.0f, -574.0f);
                maxXZ = new Vector2(234.0f, 136.0f);
            }
            else
            {
                minXZ = new Vector2(-78.0f, -78.0f);
                maxXZ = new Vector2(78.0f, 78.0f);
            }
        }

        /// <summary>
        /// Returns true if the given Unity world position is inside the spawn safe zone,
        /// on/beyond a bridge entrance toward the village, or inside the river gorge barrier.
        /// </summary>
        public static bool IsInSpawnSafeZoneOrBridge(Vector3 unityPos)
        {
            if (!IsStarterVillageScene())
            {
                float dx = unityPos.x - VillageCenter.x;
                float dz = unityPos.z - VillageCenter.y;
                return (dx * dx + dz * dz) <= SoloLevelingWorldSafeRadius * SoloLevelingWorldSafeRadius;
            }

            Vector2 uPos = new Vector2(unityPos.x, unityPos.z);
            for (int i = 0; i < StarterBridges.Length; i++)
            {
                WorldToBridgeLocal(StarterBridges[i], uPos, out float lx, out float lz);
                if (Mathf.Abs(lx) <= StarterBridges[i].halfWidth + 0.5f && lz >= StarterBridges[i].wildlandsEntryLocalZ)
                {
                    return true;
                }
            }

            float bx = -unityPos.x;
            float by = -unityPos.z;
            float riverCenterBy = GetStarterRiverCenterlineBy(bx);
            if (by <= riverCenterBy)
            {
                return true;
            }

            EvalStarterRiverMetrics(bx, by, out float dRiv, out _, out _, out float safeBankDist);
            return dRiv < safeBankDist;
        }

        /// <summary>
        /// Clamps an enemy position so wildlands monsters stay within the playable map,
        /// cannot enter the river gorge or bridges, and cannot approach the spawn safe zone.
        /// </summary>
        public static Vector3 ClampEnemyPosition(Vector3 desiredPos, Vector3 spawnPos, out bool hitBarrier)
        {
            if (IsStarterVillageScene() && StormHillsHeightField.IsInStormHillsCombatZone(spawnPos))
            {
                return StormHillsHeightField.ClampBoarInZone1(desiredPos, spawnPos, out hitBarrier);
            }
            if (IsStarterVillageScene() && (Zone2FrostlandsHeightField.IsInFrostlandsCombatZone(spawnPos) || Zone2FrostlandsHeightField.IsInFrostlandsCombatZone(desiredPos)))
            {
                return Zone2FrostlandsHeightField.ClampEntityInZone2(desiredPos, spawnPos, out hitBarrier);
            }

            hitBarrier = false;
            float extent = GetWorldClampHalfExtent();
            Vector3 p = desiredPos;
            p.x = Mathf.Clamp(p.x, -extent, extent);
            p.z = Mathf.Clamp(p.z, -extent, extent);

            bool spawnInSafeZone = IsInSpawnSafeZoneOrBridge(spawnPos);
            if (!spawnInSafeZone)
            {
                if (IsStarterVillageScene())
                {
                    Vector2 uPos = new Vector2(p.x, p.z);

                    // 1. Pre-bridge entrance limits (stop cleanly before stepping onto either bridge)
                    for (int i = 0; i < StarterBridges.Length; i++)
                    {
                        if (ClampOutsideBridge(StarterBridges[i], ref uPos))
                        {
                            hitBarrier = true;
                        }
                    }

                    // 2. River gorge & village-side safe-zone barrier across the entire river
                    float bx = -uPos.x;
                    float by = -uPos.y;
                    float riverCenterBy = GetStarterRiverCenterlineBy(bx);
                    EvalStarterRiverMetrics(bx, by, out float dRiv, out Vector2 closestPt, out Vector2 segDir, out float safeBankDist);

                    if (by <= riverCenterBy || dRiv < safeBankDist)
                    {
                        hitBarrier = true;
                        // segDir has +bx orientation, so (-segDir.y, segDir.x) always points toward North Wildlands (+by / Unity -Z)
                        Vector2 wildlandsNormal = new Vector2(-segDir.y, segDir.x);
                        if (wildlandsNormal.sqrMagnitude < 1e-6f) wildlandsNormal = Vector2.up;
                        wildlandsNormal.Normalize();

                        Vector2 pushDir;
                        if (by > riverCenterBy && dRiv > 0.01f)
                        {
                            pushDir = new Vector2(bx - closestPt.x, by - closestPt.y) / dRiv;
                            if (Vector2.Dot(pushDir, wildlandsNormal) < 0.1f)
                                pushDir = wildlandsNormal;
                        }
                        else
                        {
                            pushDir = wildlandsNormal;
                        }

                        Vector2 clampedBlender = closestPt + pushDir * (safeBankDist + 0.15f);
                        uPos = new Vector2(-clampedBlender.x, -clampedBlender.y);

                        // Re-apply bridge entrance limits in case the projected river bank lands on a bridge approach
                        for (int i = 0; i < StarterBridges.Length; i++)
                        {
                            ClampOutsideBridge(StarterBridges[i], ref uPos);
                        }
                    }

                    p.x = Mathf.Clamp(uPos.x, -extent, extent);
                    p.z = Mathf.Clamp(uPos.y, -extent, extent);
                }
                else
                {
                    Vector2 offset = new Vector2(p.x - VillageCenter.x, p.z - VillageCenter.y);
                    float dist = offset.magnitude;
                    if (dist < SoloLevelingWorldSafeRadius)
                    {
                        hitBarrier = true;
                        Vector2 dir = dist > 0.001f
                            ? offset / dist
                            : new Vector2(spawnPos.x - VillageCenter.x, spawnPos.z - VillageCenter.y).normalized;
                        if (dir.sqrMagnitude < 0.001f) dir = Vector2.up;
                        p.x = VillageCenter.x + dir.x * SoloLevelingWorldSafeRadius;
                        p.z = VillageCenter.y + dir.y * SoloLevelingWorldSafeRadius;
                    }
                }
            }

            p.y = GetHeight(p.x, p.z);
            return p;
        }

        private static void WorldToBridgeLocal(BridgeBarrierDef bridge, Vector2 unityPos, out float localX, out float localZ)
        {
            float rad = bridge.rotYDeg * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad);
            float cos = Mathf.Cos(rad);
            float dx = unityPos.x - bridge.centerUnity.x;
            float dz = unityPos.y - bridge.centerUnity.y;
            localX = dx * cos - dz * sin;
            localZ = dx * sin + dz * cos;
        }

        private static Vector2 BridgeLocalToWorld(BridgeBarrierDef bridge, float localX, float localZ)
        {
            float rad = bridge.rotYDeg * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad);
            float cos = Mathf.Cos(rad);
            return new Vector2(
                bridge.centerUnity.x + localX * cos + localZ * sin,
                bridge.centerUnity.y - localX * sin + localZ * cos);
        }

        private static bool ClampOutsideBridge(BridgeBarrierDef bridge, ref Vector2 unityPos)
        {
            WorldToBridgeLocal(bridge, unityPos, out float lx, out float lz);
            if (Mathf.Abs(lx) <= bridge.halfWidth && lz > bridge.wildlandsEntryLocalZ && lz <= bridge.villageEndLocalZ)
            {
                unityPos = BridgeLocalToWorld(bridge, lx, bridge.wildlandsEntryLocalZ);
                return true;
            }
            return false;
        }

        private static float GetStarterRiverCenterlineBy(float bx)
        {
            if (bx <= StarterRiverPolyline[0].x) return StarterRiverPolyline[0].y;
            int last = StarterRiverPolyline.Length - 1;
            if (bx >= StarterRiverPolyline[last].x) return StarterRiverPolyline[last].y;

            for (int i = 0; i < last; i++)
            {
                Vector2 a = StarterRiverPolyline[i];
                Vector2 b = StarterRiverPolyline[i + 1];
                if (bx >= a.x && bx <= b.x)
                {
                    float t = Mathf.Clamp01((bx - a.x) / Mathf.Max(1e-5f, b.x - a.x));
                    return Mathf.Lerp(a.y, b.y, t);
                }
            }
            return StarterRiverPolyline[last].y;
        }

        private static void EvalStarterRiverMetrics(
            float bx,
            float by,
            out float dRiv,
            out Vector2 closestPt,
            out Vector2 segDir,
            out float safeBankDist)
        {
            EvalSinglePolylineDetailed(bx, by, StarterRiverPolyline, out dRiv, out float arcT, out closestPt, out segDir);
            float bankWob = 1.15f * Mathf.Sin(bx * 0.095f + 0.6f) * Mathf.Cos(by * 0.085f - 0.3f) + 0.65f * Mathf.Sin(bx * 0.21f - by * 0.17f);
            float narrow = Smoothstep(0.47f, 0.65f, arcT);
            float halfW = (11.2f * (1.0f - narrow) + 4.6f * narrow) + bankWob;
            float bankSlopeW = 5.6f * (1.0f - 0.32f * narrow);
            safeBankDist = halfW + bankSlopeW + 1.8f;
        }

        private struct ClearingDef
        {
            public float bx;
            public float by;
            public float radius;
        }

        private static readonly ClearingDef[] Clearings =
        {
            new ClearingDef { bx = -35.0f, by = -46.0f, radius = 9.2f },
            new ClearingDef { bx = 39.0f, by = -39.0f, radius = 9.5f },
            new ClearingDef { bx = 42.0f, by = 41.0f, radius = 10.0f },
        };

        private static readonly Vector2[][] TrailPolylines =
        {
            new[] { new Vector2(0f, -11f), new Vector2(0f, -27.5f), new Vector2(0f, -36.5f) },
            new[] { new Vector2(0f, -36.5f), new Vector2(-12.5f, -41f), new Vector2(-24f, -44.5f), new Vector2(-35f, -46f) },
            new[] { new Vector2(0f, -36.5f), new Vector2(13f, -39.5f), new Vector2(26.5f, -40.5f), new Vector2(39f, -39f) },
            new[] { new Vector2(10f, 4.5f), new Vector2(25.12f, 11.19f), new Vector2(33.5f, 16.5f), new Vector2(39f, 27.5f), new Vector2(42f, 41f) },
            new[] { new Vector2(39f, -39f), new Vector2(48f, -19f), new Vector2(50.5f, 3f), new Vector2(47.5f, 22.5f), new Vector2(42f, 41f) },
        };

        private static readonly Vector2[] StarterRiverPolyline =
        {
            new Vector2(-142.0f, 36.0f),
            new Vector2(-102.0f, 40.5f),
            new Vector2(-72.0f, 46.5f),
            new Vector2(-42.0f, 58.0f),
            new Vector2(-15.0f, 63.5f),
            new Vector2(10.0f, 55.0f),
            new Vector2(29.5f, 35.5f),
            new Vector2(56.0f, 22.0f),
            new Vector2(96.0f, 10.0f),
            new Vector2(142.0f, -2.0f),
        };

        private static readonly Vector2[] SealedWestRidgePolyline =
        {
            new Vector2(-68.5f, 29.0f),
            new Vector2(-64.0f, 39.0f),
            new Vector2(-56.5f, 47.0f),
        };

        private static readonly Vector2[] SealedEastRidgePolyline =
        {
            new Vector2(38.5f, 24.0f),
            new Vector2(49.5f, 19.5f),
            new Vector2(59.5f, 14.5f),
            new Vector2(63.5f, -2.0f),
            new Vector2(60.0f, -18.5f),
        };

        private static readonly Vector2[][] StarterRoadPolylines =
        {
            new[] { new Vector2(-6.5f, 3.5f), new Vector2(2.0f, 3.0f), new Vector2(11.0f, 2.2f) },
            new[] { new Vector2(1.5f, 11.5f), new Vector2(2.0f, 3.0f), new Vector2(1.8f, -7.5f) },
            new[] { new Vector2(-6.5f, 3.5f), new Vector2(-2.5f, 9.5f), new Vector2(1.5f, 11.5f), new Vector2(8.2f, 8.5f), new Vector2(11.0f, 2.2f), new Vector2(7.5f, -4.8f), new Vector2(1.8f, -7.5f), new Vector2(-4.8f, -3.5f), new Vector2(-6.5f, 3.5f) },
            new[] { new Vector2(-2.5f, 9.5f), new Vector2(-13.5f, 22.0f), new Vector2(-25.5f, 33.0f), new Vector2(-36.5f, 43.0f) },
            new[] { new Vector2(-47.5f, 73.0f), new Vector2(-54.0f, 90.0f), new Vector2(-62.0f, 112.0f), new Vector2(-68.0f, 130.0f) },
            new[] { new Vector2(1.5f, 11.5f), new Vector2(-0.5f, 23.0f), new Vector2(-3.0f, 31.5f) },
            new[] { new Vector2(-0.5f, 23.0f), new Vector2(12.0f, 25.8f), new Vector2(22.2f, 26.0f) },
            new[] { new Vector2(-6.5f, 3.5f), new Vector2(-19.0f, 2.0f), new Vector2(-31.5f, 0.8f), new Vector2(-39.5f, -5.5f), new Vector2(-45.5f, -10.5f) },
            new[] { new Vector2(-45.5f, 10.2f), new Vector2(-52.5f, 15.5f), new Vector2(-57.0f, 19.2f) },
            new[] { new Vector2(11.0f, 2.2f), new Vector2(23.0f, 1.2f), new Vector2(34.5f, -1.0f), new Vector2(40.5f, -1.8f) },
            new[] { new Vector2(34.5f, -1.0f), new Vector2(36.5f, 9.5f) },
            new[] { new Vector2(1.8f, -7.5f), new Vector2(-1.5f, -19.5f), new Vector2(-8.0f, -31.0f), new Vector2(-13.5f, -35.5f) },
            new[] { new Vector2(-13.5f, -35.5f), new Vector2(-22.5f, -38.0f), new Vector2(-30.5f, -40.5f) },
            new[] { new Vector2(-1.5f, -19.5f), new Vector2(10.5f, -28.5f), new Vector2(23.5f, -37.5f) },
        };

        public static float GetHeight(float unityX, float unityZ)
        {
            float bx = -unityX;
            float by = -unityZ;

            if (SceneManager.GetActiveScene().name == "StarterVillage")
            {
                if (StormHillsHeightField.IsInExtensionDomain(unityX, unityZ))
                {
                    return StormHillsHeightField.GetHeight(unityX, unityZ, GetStarterVillageHeight);
                }
                if (Zone2FrostlandsHeightField.IsInExtensionDomain(unityX, unityZ))
                {
                    return Zone2FrostlandsHeightField.GetHeight(unityX, unityZ, GetStarterVillageHeight);
                }
                return GetStarterVillageHeight(bx, by);
            }

            float rCenter = Mathf.Sqrt(bx * bx + by * by);

            float hills =
                1.55f * Mathf.Sin(bx * 0.055f + 0.4f) * Mathf.Cos(by * 0.052f - 0.3f)
                + 0.95f * Mathf.Cos((bx * 0.038f - by * 0.042f) + 1.1f)
                + 0.45f * Mathf.Sin(bx * 0.115f) * Mathf.Sin(by * 0.108f)
                + 1.65f;

            float edgeDist = Mathf.Max(Mathf.Abs(bx), Mathf.Abs(by));
            float outerRim = Mathf.Pow(Mathf.Clamp01((edgeDist - 60.0f) / 20.0f), 1.75f) * 5.8f;
            float rawH = Mathf.Max(hills, 0.15f) + outerRim;

            float villageBlend = Mathf.Clamp01((rCenter - 29.5f) / 11.5f);
            float villageSmooth = villageBlend * villageBlend * (3.0f - 2.0f * villageBlend);
            float h = rawH * villageSmooth;

            for (int i = 0; i < Clearings.Length; i++)
            {
                var cl = Clearings[i];
                float cHills =
                    1.55f * Mathf.Sin(cl.bx * 0.055f + 0.4f) * Mathf.Cos(cl.by * 0.052f - 0.3f)
                    + 0.95f * Mathf.Cos((cl.bx * 0.038f - cl.by * 0.042f) + 1.1f)
                    + 0.45f * Mathf.Sin(cl.bx * 0.115f) * Mathf.Sin(cl.by * 0.108f)
                    + 1.65f;
                float clH = Mathf.Max(cHills, 0.8f);
                float dCl = Mathf.Sqrt((bx - cl.bx) * (bx - cl.bx) + (by - cl.by) * (by - cl.by));
                float clBlend = Mathf.Clamp01((dCl - cl.radius) / 6.5f);
                float clSmooth = clBlend * clBlend * (3.0f - 2.0f * clBlend);
                h = clH * (1.0f - clSmooth) + h * clSmooth;
            }

            float dTrail = GetPolylineDistance(bx, by, TrailPolylines);
            float trailW = 1.0f - Mathf.Clamp01((dTrail - 1.8f) / 2.6f);
            h -= 0.10f * (trailW * villageSmooth);
            return h;
        }

        private static float Smoothstep(float e0, float e1, float x)
        {
            float d = e1 - e0;
            float t = Mathf.Clamp01((x - e0) / (Mathf.Abs(d) < 1e-6f ? 1e-6f : d));
            return t * t * (3.0f - 2.0f * t);
        }

        private static float EvalOrganicLakeMask(float bx, float by)
        {
            float cx = -56.0f, cy = -88.0f;
            float dx = (bx - cx) / 68.0f;
            float dy = (by - cy) / 48.0f;
            float ang = Mathf.Atan2(by - cy, bx - cx);

            float wobble = 0.13f * Mathf.Sin(ang * 3.0f + 0.4f)
                         + 0.09f * Mathf.Cos(ang * 5.0f - 0.8f)
                         + 0.06f * Mathf.Sin(ang * 8.0f + 1.5f)
                         + 0.04f * Mathf.Cos(bx * 0.09f + by * 0.08f);
            float dockCove = 0.11f * Mathf.Exp(-((bx + 30.5f) / 9.5f) * ((bx + 30.5f) / 9.5f) - ((by + 44.0f) / 9.0f) * ((by + 44.0f) / 9.0f));
            float millCove = 0.14f * Mathf.Exp(-((bx + 11.0f) / 8.5f) * ((bx + 11.0f) / 8.5f) - ((by + 43.0f) / 8.5f) * ((by + 43.0f) / 8.5f));
            float headland = -0.10f * Mathf.Exp(-((bx + 45.0f) / 7.5f) * ((bx + 45.0f) / 7.5f) - ((by + 39.0f) / 7.5f) * ((by + 39.0f) / 7.5f));

            float rNorm = Mathf.Sqrt(dx * dx + dy * dy) - wobble - dockCove - millCove - headland;
            return 1.0f - Smoothstep(0.84f, 1.05f, rNorm);
        }

        private static float GetStarterVillageHeight(float bx, float by)
        {
            float micro = 0.18f * Mathf.Sin(bx * 0.052f + 0.3f) * Mathf.Cos(by * 0.049f - 0.4f)
                        + 0.09f * Mathf.Cos(bx * 0.11f - by * 0.10f);
            float h = 0.34f + micro;

            float hillsRaw = 2.45f * Mathf.Sin(bx * 0.036f + 0.7f) * Mathf.Cos(by * 0.034f - 0.2f)
                           + 1.55f * Mathf.Cos(bx * 0.025f + by * 0.028f + 1.3f)
                           + 0.70f * Mathf.Sin(bx * 0.075f) * Mathf.Sin(by * 0.070f)
                           + 3.10f;

            float eastW = Smoothstep(56.0f, 78.0f, bx);
            float northW = Smoothstep(68.0f, 92.0f, by);
            float westW = Smoothstep(-68.0f, -92.0f, bx) * (1.0f - Smoothstep(-28.0f, -48.0f, by));
            float seDist = Mathf.Sqrt(Mathf.Max(bx - 6.0f, 0.0f) * Mathf.Max(bx - 6.0f, 0.0f)
                                    + Mathf.Max(-by - 28.0f, 0.0f) * Mathf.Max(-by - 28.0f, 0.0f));
            float seW = Smoothstep(42.0f, 66.0f, seDist) * Smoothstep(-8.0f, 18.0f, bx);
            float outerW = Mathf.Clamp01(Mathf.Max(Mathf.Max(eastW, northW), Mathf.Max(westW, seW * 0.72f)));
            h = h * (1.0f - outerW) + (0.55f + Mathf.Max(hillsRaw, 0.4f)) * outerW;

            float lMask = EvalOrganicLakeMask(bx, by);
            float edgeD = Mathf.Max(Mathf.Abs(bx), Mathf.Abs(by));
            float rimH = Mathf.Pow(Smoothstep(106.0f, 140.0f, edgeD), 1.5f) * 9.5f;

            // Carve a natural ~22m wide valley pass through the NW rim along WindingApproachPath
            // (Unity (55.5, -108) -> (80.0, -140), i.e. Blender (-55.5, 108) -> (-80.0, 140))
            // so the road climbs smoothly instead of hitting a steep 11.9m dome ridge at Z = -140.
            float passDx = -80.0f - (-55.5f);
            float passDy = 140.0f - 108.0f;
            float passLenSq = passDx * passDx + passDy * passDy;
            float tPass = Mathf.Clamp01(((bx - (-55.5f)) * passDx + (by - 108.0f) * passDy) / passLenSq);
            float pClosestX = -55.5f + tPass * passDx;
            float pClosestY = 108.0f + tPass * passDy;
            float dPass = Mathf.Sqrt((bx - pClosestX) * (bx - pClosestX) + (by - pClosestY) * (by - pClosestY));
            float passCorridor = 1.0f - Smoothstep(6.0f, 23.0f, dPass);
            rimH *= (1.0f - passCorridor * 0.72f);

            h += rimH * (1.0f - Mathf.Clamp01(lMask * 1.8f));

            // Smooth monotonic ramp along the Zone 1 approach pass (4.94m -> 8.20m at Z = -140)
            if (passCorridor > 0.001f)
            {
                float targetPassH = Mathf.Lerp(4.94f, 8.20f, Smoothstep(0.0f, 1.0f, tPass));
                float passBlend = passCorridor * Smoothstep(0.0f, 0.28f, tPass) * 0.90f;
                h = Mathf.Lerp(h, targetPassH, passBlend);
            }

            // Central crossroads clearing
            float dPlaza = Mathf.Sqrt(((bx - 2.0f) / 14.0f) * ((bx - 2.0f) / 14.0f) + ((by - 3.0f) / 13.0f) * ((by - 3.0f) / 13.0f));
            float wPlaza = 1.0f - Smoothstep(0.65f, 1.30f, dPlaza);
            h = h * (1.0f - wPlaza) + 0.32f * wPlaza;

            // Expanded Training Polygon terrace
            float tzDx = Mathf.Max(Mathf.Abs(bx - (-49.0f)) - 15.0f, 0.0f);
            float tzDy = Mathf.Max(Mathf.Abs(by - (-12.2f)) - 10.5f, 0.0f);
            float wTrain = 1.0f - Smoothstep(0.0f, 4.5f, Mathf.Sqrt(tzDx * tzDx + tzDy * tzDy));
            h = h * (1.0f - wTrain) + 0.28f * wTrain;

            // Expanded East Farm terrace
            float fmDx = Mathf.Max(Mathf.Abs(bx - 45.5f) - 12.2f, 0.0f);
            float fmDy = Mathf.Max(Mathf.Abs(by - (-1.5f)) - 14.8f, 0.0f);
            float wFarm = 1.0f - Smoothstep(0.0f, 5.0f, Mathf.Sqrt(fmDx * fmDx + fmDy * fmDy));
            h = h * (1.0f - wFarm) + 0.42f * wFarm;

            // North Blacksmith terrace
            float bfD = Mathf.Sqrt(((bx + 3.0f) / 9.5f) * ((bx + 3.0f) / 9.5f) + ((by - 36.0f) / 7.5f) * ((by - 36.0f) / 7.5f));
            float wBf = 1.0f - Smoothstep(0.75f, 1.35f, bfD);
            h = h * (1.0f - wBf) + 0.55f * wBf;

            // Mage Hill plateau
            float angMh = Mathf.Atan2(by - 21.0f, bx - (-60.0f));
            float radMod = 14.8f + 0.95f * Mathf.Sin(angMh * 3.0f + 0.6f) + 0.55f * Mathf.Cos(angMh * 5.0f);
            float dMh = Mathf.Sqrt(((bx + 60.0f) * 0.95f) * ((bx + 60.0f) * 0.95f) + ((by - 21.0f) * 0.90f) * ((by - 21.0f) * 0.90f));
            float wMhill = 1.0f - Smoothstep(radMod - 1.0f, radMod + 6.8f, dMh);
            float hillProf = Mathf.Clamp01(wMhill + ((wMhill > 0.05f && wMhill < 0.95f) ? 0.06f * Mathf.Sin(wMhill * Mathf.PI * 2.0f) : 0.0f));
            h = h * (1.0f - hillProf) + 5.60f * hillProf;

            // Sealed West & East Perimeter Escarpments
            EvalSinglePolyline(bx, by, SealedWestRidgePolyline, out float dWridge, out _);
            float cragN = 0.65f * Mathf.Sin(bx * 0.25f + by * 0.19f) + 0.35f * Mathf.Cos(bx * 0.41f - by * 0.37f);
            float wWridge = 1.0f - Smoothstep(2.6f, 8.2f, dWridge);
            h = Mathf.Max(h, (6.4f + cragN) * wWridge * (1.0f - Mathf.Clamp01(lMask * 1.6f)));

            EvalSinglePolyline(bx, by, SealedEastRidgePolyline, out float dEridge, out _);
            float wEridge = 1.0f - Smoothstep(2.2f, 7.5f, dEridge);
            h = Mathf.Max(h, (5.5f + cragN * 0.8f) * wEridge);

            // Grand Staircase ramp (-45.5, 10.2) -> (-31.5, 0.8)
            float svx = -31.5f - (-45.5f);
            float svy = 0.8f - 10.2f;
            float slen2 = svx * svx + svy * svy;
            float stT = Mathf.Clamp01(((bx - (-45.5f)) * svx + (by - 10.2f) * svy) / slen2);
            float stDist = Mathf.Sqrt((bx - (-45.5f + stT * svx)) * (bx - (-45.5f + stT * svx)) + (by - (10.2f + stT * svy)) * (by - (10.2f + stT * svy)));
            float wStair = 1.0f - Smoothstep(2.4f, 4.8f, stDist);
            float stairZ = 5.60f * (1.0f - stT) + 0.30f * stT - 0.12f * Mathf.Sin(stT * Mathf.PI);
            h = h * (1.0f - wStair) + stairZ * wStair;

            // Dragon Bridge abutments
            float dAb1 = Mathf.Sqrt((bx + 36.5f) * (bx + 36.5f) + (by - 43.0f) * (by - 43.0f));
            float wAb1 = 1.0f - Smoothstep(4.8f, 12.5f, dAb1);
            h = h * (1.0f - wAb1) + 1.55f * wAb1;
            float dAb2 = Mathf.Sqrt((bx + 47.5f) * (bx + 47.5f) + (by - 73.0f) * (by - 73.0f));
            float wAb2 = 1.0f - Smoothstep(5.0f, 13.0f, dAb2);
            h = h * (1.0f - wAb2) + 1.75f * wAb2;

            // NW River Gorge & NE Brook
            EvalSinglePolyline(bx, by, StarterRiverPolyline, out float dRiv, out float arcT);
            float bankWob = 1.15f * Mathf.Sin(bx * 0.095f + 0.6f) * Mathf.Cos(by * 0.085f - 0.3f) + 0.65f * Mathf.Sin(bx * 0.21f - by * 0.17f);
            float narrow = Smoothstep(0.47f, 0.65f, arcT);
            float halfW = (11.2f * (1.0f - narrow) + 4.6f * narrow) + bankWob;
            float bankSlopeW = 5.6f * (1.0f - 0.32f * narrow);
            float rMask = 1.0f - Smoothstep(halfW - 1.5f, halfW + bankSlopeW, dRiv);
            float riverBedZ = -4.25f + 0.28f * Mathf.Sin(bx * 0.18f) * Mathf.Cos(by * 0.18f);
            h = h * (1.0f - rMask) + riverBedZ * rMask;

            // Organic SW Lake
            float lakeBedZ = -4.45f + 0.28f * Mathf.Sin(bx * 0.11f + by * 0.09f);
            h = h * (1.0f - lMask) + lakeBedZ * lMask;

            float dryMask = Mathf.Clamp01(1.0f - Mathf.Max(rMask, lMask) * 2.2f) * (1.0f - wStair);
            float dRoad = GetPolylineDistance(bx, by, StarterRoadPolylines);
            float wRoad = (1.0f - Smoothstep(2.1f, 4.4f, dRoad)) * dryMask;
            h -= 0.07f * wRoad;

            return h;
        }

        private static void EvalSinglePolyline(float bx, float by, Vector2[] poly, out float minD, out float bestT)
        {
            EvalSinglePolylineDetailed(bx, by, poly, out minD, out bestT, out _, out _);
        }

        private static void EvalSinglePolylineDetailed(
            float bx,
            float by,
            Vector2[] poly,
            out float minD,
            out float bestT,
            out Vector2 closestPt,
            out Vector2 bestSegDir)
        {
            minD = 999f;
            bestT = 0f;
            closestPt = poly.Length > 0 ? poly[0] : Vector2.zero;
            bestSegDir = Vector2.right;
            float totalLen = 0f;
            for (int i = 0; i < poly.Length - 1; i++)
                totalLen += Vector2.Distance(poly[i], poly[i + 1]);
            totalLen = Mathf.Max(totalLen, 1e-6f);

            float cum = 0f;
            for (int i = 0; i < poly.Length - 1; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[i + 1];
                Vector2 v = b - a;
                float segLen = v.magnitude;
                float len2 = Mathf.Max(v.sqrMagnitude, 1e-6f);
                float t = Mathf.Clamp01(((bx - a.x) * v.x + (by - a.y) * v.y) / len2);
                Vector2 proj = a + t * v;
                float d = Mathf.Sqrt((bx - proj.x) * (bx - proj.x) + (by - proj.y) * (by - proj.y));
                if (d < minD)
                {
                    minD = d;
                    bestT = (cum + t * segLen) / totalLen;
                    closestPt = proj;
                    bestSegDir = segLen > 1e-5f ? v / segLen : Vector2.right;
                }
                cum += segLen;
            }
        }

        private static float GetPolylineDistance(float bx, float by, Vector2[][] polylines)
        {
            float minD = 999f;
            for (int p = 0; p < polylines.Length; p++)
            {
                EvalSinglePolyline(bx, by, polylines[p], out float d, out _);
                if (d < minD) minD = d;
            }
            return minD;
        }
    }
}
