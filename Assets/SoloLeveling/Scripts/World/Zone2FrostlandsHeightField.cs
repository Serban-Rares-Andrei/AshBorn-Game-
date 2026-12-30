using UnityEngine;

namespace SoloLeveling.World
{
    /// <summary>
    /// Shared analytical heightfield, road splines, giant lake & jumpable lilypad archipelago definitions,
    /// modular circular arena geometry, progressive snow/frost weights, and boundary clamps for
    /// Map_Zone2_Frostlands ("Ținutul Înghețat al Nordului", Lv. 5–15).
    ///
    /// Coordinates & Seamless Boundaries:
    ///   - Continues from NE exit of Hero_NE_Arched_BridgeGate (-29.5, -35.5, rotY = 38 deg) -> (-37.2, -45.4).
    ///   - Extension domain: X in [-560 .. +10], Z in [-580 .. -15], excluding StarterVillage_Terrain [-140..140]^2.
    ///   - Guarantees 0.000m seam alignment along X = -140 (Z in [-140..-15]), Z = -140 (X in [-140..+10]),
    ///     and along the shared Zone 1 mountain border X = +10 (Z in [-340..-140]).
    /// </summary>
    public static class Zone2FrostlandsHeightField
    {
        public const float MinX = -560.0f;
        public const float MaxX = 10.0f;
        public const float MinZ = -580.0f;
        public const float MaxZ = -15.0f;

        public const float VillageEastEdgeX = -140.0f;
        public const float VillageNorthEdgeZ = -140.0f;

        // Great Frost-Emerald Lake ("LAC") — ~124m x 112m wide & ~16m abyssal depth
        public static readonly Vector2 LakeCenterXZ = new Vector2(-216.0f, -176.0f);
        public const float LakeRadiusX = 62.0f;
        public const float LakeRadiusZ = 56.0f;
        public const float LakeWaterLevelY = 7.40f;
        public const float LakeAbyssBedY = -8.50f;

        // Modular Final Circular Arena ("Zone2_CircularArenaIsland") — ready for future sky levitation
        public static readonly Vector2 CircularArenaCenterXZ = new Vector2(-290.0f, -465.0f);
        public const float CircularArenaFloorY = 25.00f;
        public const float CircularArenaInnerRadius = 40.0f;
        public const float CircularArenaCrestRadius = 51.0f;
        public const float CircularArenaOuterRadius = 62.0f;

        // Obstruction-free conforming approach path across StarterVillage_Terrain from Bridge #2 exit to X = -140
        public static readonly Vector2[] BridgeApproachPath =
        {
            new Vector2(-37.2f, -45.4f),
            new Vector2(-49.0f, -56.0f),
            new Vector2(-56.5f, -78.5f),
            new Vector2(-69.5f, -78.0f),
            new Vector2(-77.5f, -67.0f),
            new Vector2(-98.0f, -63.5f),
            new Vector2(-118.0f, -60.5f),
            new Vector2(-140.0f, -62.0f),
        };

        // Grand winding S-curve Viking road (~760m long) from X = -140 through Foothills -> East Bend -> Mid-Valley -> Snowfields -> Circular Arena
        public static readonly Vector2[] MainVikingRoad =
        {
            new Vector2(-140.0f,  -62.0f),
            new Vector2(-168.0f,  -68.0f),
            new Vector2(-208.0f,  -63.0f),
            new Vector2(-262.0f,  -58.0f),
            new Vector2(-324.0f,  -66.0f),
            new Vector2(-382.0f,  -96.0f),
            new Vector2(-416.0f, -144.0f),
            new Vector2(-398.0f, -194.0f),
            new Vector2(-348.0f, -222.0f),
            new Vector2(-290.0f, -244.0f),
            new Vector2(-236.0f, -268.0f),
            new Vector2(-208.0f, -304.0f),
            new Vector2(-224.0f, -344.0f),
            new Vector2(-262.0f, -378.0f),
            new Vector2(-286.0f, -400.0f),
            new Vector2(-290.0f, -412.0f),
        };

        // Branch road from MainVikingRoad down to the Southern Lakeside Viking Dock & Beached Drakkar
        public static readonly Vector2[] SouthLakeDockTrail =
        {
            new Vector2(-208.0f,  -63.0f),
            new Vector2(-210.0f,  -90.0f),
            new Vector2(-212.0f, -118.0f),
        };

        // Branch road climbing from the Northern Lakeside Landing Pier back onto the Mid-Valley road
        public static readonly Vector2[] NorthLakeReturnTrail =
        {
            new Vector2(-241.0f, -227.0f),
            new Vector2(-264.0f, -238.0f),
            new Vector2(-290.0f, -244.0f),
        };

        public static readonly Vector2[][] AllZone2Trails =
        {
            BridgeApproachPath,
            MainVikingRoad,
            SouthLakeDockTrail,
            NorthLakeReturnTrail,
        };

        // Colossal dividing mountain chain separating Zone 1 (X >= 10) from Zone 2 (distinct from Circular Arena mountains!)
        public static readonly Vector2[] Zone1BorderMountainSpine =
        {
            new Vector2(-22.0f, -156.0f),
            new Vector2(-30.0f, -205.0f),
            new Vector2(-42.0f, -262.0f),
            new Vector2(-48.0f, -325.0f),
            new Vector2(-38.0f, -395.0f),
            new Vector2(-26.0f, -470.0f),
            new Vector2(-20.0f, -545.0f),
        };

        // Inner scenic alpine ridge flanking the West-Central S-bend & framing the Lake/Arena valley (matches "MUNȚI" on sketch!)
        public static readonly Vector2[] InnerWestAlpineRidgeSpine =
        {
            new Vector2(-112.0f, -172.0f),
            new Vector2(-128.0f, -235.0f),
            new Vector2(-138.0f, -305.0f),
            new Vector2(-158.0f, -378.0f),
            new Vector2(-188.0f, -455.0f),
            new Vector2(-215.0f, -525.0f),
        };

        public struct LilypadPlatformDef
        {
            public string id;
            public Vector2 centerXZ;
            public float radius;
            public float yawDeg;
            public bool hasIceLotusFlower;
        }

        private static LilypadPlatformDef[] _cachedLilypads;

        /// <summary>
        /// Returns 22 giant jumpable Frost-Emerald Lilypads ("NUFĂR") across the Great Lake,
        /// calibrated with 1.96m - 2.95m edge-to-edge jump gaps for HunterController (jumpHeight = 1.55m).
        /// </summary>
        public static LilypadPlatformDef[] GetLakeLilypads()
        {
            if (_cachedLilypads != null) return _cachedLilypads;

            var list = new System.Collections.Generic.List<LilypadPlatformDef>(24)
            {
                // 1. South Dock Stepping Pads (South Jetty tip is at (-213.0, -133.5))
                new LilypadPlatformDef { id = "Pad_00_SouthStepA", centerXZ = new Vector2(-214.0f, -140.0f), radius = 3.8f, yawDeg = 28f,  hasIceLotusFlower = false },
                new LilypadPlatformDef { id = "Pad_01_SouthStepB", centerXZ = new Vector2(-215.0f, -150.8f), radius = 4.1f, yawDeg = 195f, hasIceLotusFlower = true  },

                // 2. Central Mini-Boss Sanctuary Pad (13.6m diameter!)
                new LilypadPlatformDef { id = "Pad_02_CenterSanctuary", centerXZ = LakeCenterXZ, radius = 6.8f, yawDeg = 112f, hasIceLotusFlower = true },
            };

            // 3. 8-Pad Inner Combat Orbit Ring (orbit R = 13.8m, pad R = 4.3m -> 1.96m ring gaps, 2.70m gap to center!)
            const float innerOrbitR = 13.8f;
            for (int i = 0; i < 8; i++)
            {
                float angDeg = i * 45.0f;
                float rad = angDeg * Mathf.Deg2Rad;
                Vector2 pos = LakeCenterXZ + new Vector2(Mathf.Cos(rad) * innerOrbitR, Mathf.Sin(rad) * innerOrbitR);
                list.Add(new LilypadPlatformDef
                {
                    id = $"Pad_InnerRing_{i:D2}",
                    centerXZ = pos,
                    radius = 4.3f,
                    yawDeg = (angDeg + 137f) % 360f,
                    hasIceLotusFlower = (i % 2 == 1)
                });
            }

            // 4. 8-Pad Outer Tactical Orbit Ring (orbit R = 22.2m, offset 22.5 deg, pad R = 4.1m -> 2.43m diagonal jump gaps!)
            const float outerOrbitR = 22.2f;
            for (int i = 0; i < 8; i++)
            {
                float angDeg = i * 45.0f + 22.5f;
                float rad = angDeg * Mathf.Deg2Rad;
                Vector2 pos = LakeCenterXZ + new Vector2(Mathf.Cos(rad) * outerOrbitR, Mathf.Sin(rad) * outerOrbitR);
                list.Add(new LilypadPlatformDef
                {
                    id = $"Pad_OuterRing_{i:D2}",
                    centerXZ = pos,
                    radius = 4.1f,
                    yawDeg = (angDeg + 64f) % 360f,
                    hasIceLotusFlower = (i % 3 == 0)
                });
            }

            // 5. North-West Spur connecting Outer Ring (247.5 deg at (-224.5, -196.5)) to North Landing Jetty (-233.8, -213.6)
            list.Add(new LilypadPlatformDef
            {
                id = "Pad_19_NorthExitStep",
                centerXZ = new Vector2(-229.6f, -205.8f),
                radius = 3.85f,
                yawDeg = 310f,
                hasIceLotusFlower = false
            });

            // 6. East & West Wide Flank Battle Pads (2.85m jump gap from Outer Ring flanks!)
            list.Add(new LilypadPlatformDef
            {
                id = "Pad_20_EastFlank",
                centerXZ = new Vector2(-244.2f, -176.0f),
                radius = 4.0f,
                yawDeg = 42f,
                hasIceLotusFlower = true
            });
            list.Add(new LilypadPlatformDef
            {
                id = "Pad_21_WestFlank",
                centerXZ = new Vector2(-187.8f, -176.0f),
                radius = 4.0f,
                yawDeg = 224f,
                hasIceLotusFlower = true
            });

            _cachedLilypads = list.ToArray();
            return _cachedLilypads;
        }

        /// <summary>
        /// True when (unityX, unityZ) lies outside StarterVillage_Terrain [-140..140]^2
        /// and inside the Map_Zone2_Frostlands extension domain.
        /// </summary>
        public static bool IsInExtensionDomain(float unityX, float unityZ)
        {
            if (unityX < MinX || unityX > MaxX || unityZ < MinZ || unityZ > MaxZ)
                return false;
            return unityX < VillageEastEdgeX || unityZ < VillageNorthEdgeZ;
        }

        /// <summary>
        /// Signed distance outside StarterVillage_Terrain's NE corner (X < -140 or Z < -140).
        /// Equals 0 right along X = -140 (for Z >= -140) and Z = -140 (for X >= -140).
        /// </summary>
        public static float GetOutsideVillageSeamDistance(float unityX, float unityZ)
        {
            float dEast = Mathf.Max(0f, VillageEastEdgeX - unityX);
            float dNorth = Mathf.Max(0f, VillageNorthEdgeZ - unityZ);
            if (dEast > 0f && dNorth > 0f)
                return Mathf.Sqrt(dEast * dEast + dNorth * dNorth);
            return Mathf.Max(dEast, dNorth);
        }

        /// <summary>
        /// Evaluates the exact terrain height in Zone 2 (including the grounded Modular Circular Arena
        /// unless it has been lifted to float), matching StarterVillage_Terrain and Zone 1 to 0.0000m at all seams.
        /// </summary>
        public static float GetHeight(float unityX, float unityZ, System.Func<float, float, float> villageBaseHeightFunc)
        {
            float baseH = GetBaseTerrainHeight(unityX, unityZ, villageBaseHeightFunc);

            // When Zone2_CircularArenaIsland is resting in its grounded socket (lift <= 0.05m),
            // include its surface elevation in WorldHeightField so camera & floor safety match 100%.
            if (Zone2CircularArenaIsland.ActiveLiftOffsetY <= 0.05f)
            {
                float dx = unityX - CircularArenaCenterXZ.x;
                float dz = unityZ - CircularArenaCenterXZ.y;
                float rSq = dx * dx + dz * dz;
                if (rSq < CircularArenaOuterRadius * CircularArenaOuterRadius)
                {
                    float arenaWorldY = CircularArenaFloorY + EvalModularArenaLocalHeight(dx, dz, out float blendMask);
                    baseH = Mathf.Lerp(baseH, Mathf.Max(baseH, arenaWorldY), blendMask);
                }
            }

            return baseH;
        }

        /// <summary>
        /// Underlying continuous Zone 2 base terrain height (NEVER cut or punctured under the Circular Arena,
        /// so lifting Zone2_CircularArenaIsland into the sky leaves a clean snowy caldera socket below!).
        /// </summary>
        public static float GetBaseTerrainHeight(float unityX, float unityZ, System.Func<float, float, float> villageBaseHeightFunc)
        {
            float seamDist = GetOutsideVillageSeamDistance(unityX, unityZ);

            float clampedVx = Mathf.Max(unityX, VillageEastEdgeX);
            float clampedVz = Mathf.Max(unityZ, VillageNorthEdgeZ);
            float villageBorderH = villageBaseHeightFunc(-clampedVx, -clampedVz);

            if (seamDist <= 0.0001f)
            {
                return villageBorderH;
            }

            float rawZone2H = EvalPureFrostlandsBaseHeight(unityX, unityZ);

            // Smooth 14m..24m hermite blend from StarterVillage_Terrain border into Zone 2
            float dRoadEntry = Vector2.Distance(new Vector2(unityX, unityZ), new Vector2(-140.0f, -62.0f));
            float blendSpan = Mathf.Lerp(14.0f, 24.0f, Smoothstep(10.0f, 34.0f, dRoadEntry));
            float wZone = Smoothstep(0.0f, blendSpan, seamDist);
            float h = Mathf.Lerp(villageBorderH, rawZone2H, wZone);

            // Exact 0.0000m seam match along the shared border with Zone 1 (X = +10.0, Z in [-340 .. -140])
            if (unityX > -16.0f && unityZ < -140.0f)
            {
                float dZone1Seam = Mathf.Max(0f, MaxX - unityX);
                float inZone1Z = 1.0f - Smoothstep(-340.0f, -366.0f, unityZ);
                float wZone1 = (1.0f - Smoothstep(0.0f, 22.0f, dZone1Seam)) * inZone1Z;
                if (wZone1 > 0.0001f)
                {
                    float zClamped = Mathf.Max(unityZ, StormHillsHeightField.MinZ);
                    float zone1BorderH = StormHillsHeightField.GetHeight(MaxX, zClamped, villageBaseHeightFunc);
                    h = Mathf.Lerp(h, zone1BorderH, wZone1);
                }
            }

            return h;
        }

        private static float EvalPureFrostlandsBaseHeight(float x, float z)
        {
            // 1. Gradual northward & deep-valley elevation ramp: ~9.4m near entrance (-140, -62) -> ~25.0m near arena (-290, -412)
            float northRamp = Smoothstep(-65.0f, -430.0f, z) * 14.2f;
            float eastRamp = Smoothstep(-150.0f, -420.0f, x) * (1.0f - Smoothstep(-240.0f, -380.0f, z)) * 3.4f;

            float valleyWaves =
                1.35f * Mathf.Sin(x * 0.022f + 0.4f) * Mathf.Cos(z * 0.020f - 0.5f)
                + 0.82f * Mathf.Cos(x * 0.041f - z * 0.036f + 1.2f)
                + 0.32f * Mathf.Sin(x * 0.095f + z * 0.088f);

            float h = 9.45f + northRamp + eastRamp + valleyWaves;

            // 2. Smooth road corridor grading along MainVikingRoad so all S-bends have gentle < 8 deg slopes
            EvalPolylineDistance(x, z, MainVikingRoad, out float dMainRoad, out float roadArcT);
            float roadTargetY = Mathf.Lerp(9.55f, CircularArenaFloorY, Smoothstep(0.0f, 0.98f, roadArcT));
            float roadCorridorW = 1.0f - Smoothstep(5.5f, 24.0f, dMainRoad);
            h = Mathf.Lerp(h, roadTargetY, roadCorridorW * 0.88f);

            // 3. Gentle terraced approach down to the Great Lake shores (LakeWaterLevelY = 7.40m)
            float lakeNorm = EvalOrganicGreatLakeRadiusNorm(x, z);
            float lakeBasinInfluence = 1.0f - Smoothstep(0.96f, 1.52f, lakeNorm);
            if (lakeBasinInfluence > 0.001f)
            {
                float shoreShelfY = LakeWaterLevelY + 0.65f + 0.35f * Mathf.Sin(x * 0.07f + z * 0.06f);
                h = Mathf.Lerp(h, shoreShelfY, lakeBasinInfluence * (1.0f - roadCorridorW * 0.55f));
            }

            // Smooth branch trails down to South & North Lake docks (Y = 7.68m at shore)
            EvalPolylineDistance(x, z, SouthLakeDockTrail, out float dSouthDockTrail, out float southDockT);
            if (dSouthDockTrail < 16.0f)
            {
                float wSd = 1.0f - Smoothstep(3.8f, 15.0f, dSouthDockTrail);
                float sdY = Mathf.Lerp(9.75f, LakeWaterLevelY + 0.32f, Smoothstep(0.0f, 1.0f, southDockT));
                h = Mathf.Lerp(h, sdY, wSd * 0.90f);
            }

            EvalPolylineDistance(x, z, NorthLakeReturnTrail, out float dNorthDockTrail, out float northDockT);
            if (dNorthDockTrail < 16.0f)
            {
                float wNd = 1.0f - Smoothstep(3.8f, 15.0f, dNorthDockTrail);
                float ndY = Mathf.Lerp(LakeWaterLevelY + 0.32f, 17.85f, Smoothstep(0.0f, 1.0f, northDockT));
                h = Mathf.Lerp(h, ndY, wNd * 0.88f);
            }

            // 4. Carve the Deep Abyssal Great Lake Basin (~16m deep water so bottom is completely inaccessible!)
            float lakeWaterMask = 1.0f - Smoothstep(0.76f, 1.01f, lakeNorm);
            if (lakeWaterMask > 0.0001f)
            {
                float abyssRipples = 0.45f * Mathf.Sin(x * 0.11f) * Mathf.Cos(z * 0.10f);
                float deepBedY = LakeAbyssBedY + abyssRipples;
                // Steep plunge right inside the shoreline so only the lilypads & docks are standable!
                float plungeMask = Mathf.Pow(lakeWaterMask, 0.62f);
                h = Mathf.Lerp(h, deepBedY, plungeMask);
            }

            // 5. Colossal Dividing Mountain Range separating Zone 1 and Zone 2 (left/west border)
            float clearOfRoadsAndLake = Smoothstep(11.0f, 26.0f, dMainRoad)
                                      * Smoothstep(1.06f, 1.38f, lakeNorm);

            EvalPolylineDistance(x, z, Zone1BorderMountainSpine, out float dBorderMtn, out _);
            if (dBorderMtn < 68.0f)
            {
                float tMtn = 1.0f - Smoothstep(6.0f, 66.0f, dBorderMtn);
                float alpineRidges = 4.2f * Mathf.Sin(x * 0.09f + z * 0.07f) + 2.4f * Mathf.Cos(x * 0.19f - z * 0.16f);
                h += (36.0f + alpineRidges) * Mathf.Pow(tMtn, 1.25f);
            }

            // Inner scenic alpine mountain wall flanking the S-bend & Lake/Arena division (matches "MUNȚI" on sketch!)
            EvalPolylineDistance(x, z, InnerWestAlpineRidgeSpine, out float dInnerMtn, out _);
            if (dInnerMtn < 52.0f)
            {
                float dArenaCenter = Vector2.Distance(new Vector2(x, z), CircularArenaCenterXZ);
                float clearOfArena = Smoothstep(CircularArenaOuterRadius + 2.0f, CircularArenaOuterRadius + 22.0f, dArenaCenter);
                float tInner = (1.0f - Smoothstep(5.0f, 50.0f, dInnerMtn)) * clearOfRoadsAndLake * clearOfArena;
                float crag = 3.2f * Mathf.Sin(x * 0.11f - z * 0.08f) + 1.8f * Mathf.Cos(x * 0.22f + z * 0.19f);
                h += (27.5f + crag) * Mathf.Pow(tInner, 1.32f);
            }

            // 6. Outer Perimeter Alpine Mountain Amphitheater (East X -> -560, Far North Z -> -580, South Z -> -15 for X < -160)
            float eastEdgeMtn = Smoothstep(-478.0f, -550.0f, x);
            float northEdgeMtn = Smoothstep(-508.0f, -570.0f, z);
            float southEdgeMtn = Smoothstep(-44.0f, -18.0f, z) * Smoothstep(-152.0f, -196.0f, x);
            float outerRimW = Mathf.Clamp01(Mathf.Max(eastEdgeMtn, Mathf.Max(northEdgeMtn, southEdgeMtn * 0.80f)));
            if (outerRimW > 0.001f)
            {
                float rimCrag = 3.6f * Mathf.Sin(x * 0.085f + z * 0.075f) + 2.0f * Mathf.Cos(x * 0.17f - z * 0.15f);
                h += (32.0f + rimCrag) * Mathf.Pow(outerRimW, 1.28f);
            }

            // 7. Continuous Recessed Caldera Socket beneath Zone2_CircularArenaIsland (-290, -465)
            // Keeps Zone2_MainTerrain 100% closed & hole-free if the Circular Arena is lifted to float,
            // while meeting the Southern Arena Pass flush at (-290, -412, Y = 25.00m)!
            float dxArena = x - CircularArenaCenterXZ.x;
            float dzArena = z - CircularArenaCenterXZ.y;
            float rArena = Mathf.Sqrt(dxArena * dxArena + dzArena * dzArena);
            if (rArena < CircularArenaOuterRadius + 16.0f)
            {
                float socketMask = 1.0f - Smoothstep(CircularArenaOuterRadius - 4.0f, CircularArenaOuterRadius + 14.0f, rArena);
                float southThresholdMask = Smoothstep(28.0f, 44.0f, dzArena) * (1.0f - Smoothstep(9.0f, 22.0f, Mathf.Abs(dxArena)));
                float craterNoise = 0.35f * Mathf.Sin(x * 0.16f) * Mathf.Cos(z * 0.15f);
                float socketFloorY = Mathf.Lerp(CircularArenaFloorY - 1.65f + craterNoise, CircularArenaFloorY, southThresholdMask);
                h = Mathf.Lerp(h, socketFloorY, Mathf.Lerp(socketMask * 0.94f, 1.0f, southThresholdMask * socketMask));
            }

            // 8. Subtle roadbed depression along dry footpaths
            float minTrailD = GetMinZone2TrailDistance(x, z);
            float dryMask = (1.0f - lakeWaterMask) * (1.0f - outerRimW);
            float wRoadCut = (1.0f - Smoothstep(3.6f, 6.2f, minTrailD)) * dryMask;
            h -= 0.08f * wRoadCut;

            return h;
        }

        /// <summary>
        /// Evaluates the standalone local elevation (relative to CircularArenaFloorY = 25.00m) of the
        /// modular Zone2_CircularArenaIsland:
        ///   - r <= 40m: Perfectly circular flat combat floor (localY ~ 0.00m).
        ///   - 40m < r <= 62m: Complete 360-degree ring of surrounding mountains (+19m..+27m high),
        ///     with a clean Southern Mountain Gateway opening along +Z (localZ > 0, |localX| < 7.5m).
        /// </summary>
        public static float EvalModularArenaLocalHeight(float localX, float localZ, out float islandPresenceMask)
        {
            float r = Mathf.Sqrt(localX * localX + localZ * localZ);
            islandPresenceMask = 1.0f - Smoothstep(CircularArenaOuterRadius - 4.0f, CircularArenaOuterRadius, r);

            if (r <= CircularArenaInnerRadius - 1.5f)
            {
                // Subtle carved concentric rune-ring stone relief (max 2.5cm so combat footing is razor-flat!)
                float ringWave = Mathf.Sin(r * 0.52f) * 0.015f;
                return ringWave;
            }

            // Southern Pass opening (+Z direction, connecting to MainVikingRoad at (-290, -412))
            float passHalfW = Mathf.Lerp(6.8f, 10.2f, Smoothstep(CircularArenaInnerRadius - 2.0f, CircularArenaOuterRadius, r));
            float inSouthDirection = Smoothstep(12.0f, 28.0f, localZ);
            float passCorridorMask = (1.0f - Smoothstep(passHalfW - 2.2f, passHalfW + 3.8f, Mathf.Abs(localX))) * inSouthDirection;

            // 360-degree Ring of Arena Mountains peaking at r = 51m (+18m..+24m rock skirt for the 24 sculpted crown massifs)
            float ang = Mathf.Atan2(localZ, localX);
            float innerRise = Smoothstep(CircularArenaInnerRadius - 1.0f, CircularArenaCrestRadius - 1.5f, r);
            float outerDrop = 1.0f - Smoothstep(CircularArenaCrestRadius + 1.5f, CircularArenaOuterRadius, r);
            float mountainBell = innerRise * outerDrop;

            float ridgedCrag = 1.0f - Mathf.Abs(Mathf.Sin(localX * 0.19f + localZ * 0.16f + 0.6f * Mathf.Cos(ang * 5f)));
            float gully = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 12.0f + 0.4f)), 1.6f);
            float peakVariation = 0.90f
                                + 0.22f * ridgedCrag
                                + 0.14f * gully
                                + 0.10f * Mathf.Cos(ang * 7.0f - 0.5f)
                                + 0.06f * Mathf.Sin(localX * 0.34f - localZ * 0.29f);
            float mountainH = 21.0f * Mathf.Pow(mountainBell, 0.86f) * peakVariation;

            // Tuck outer rim skirt (-1.8m at r = 62m) cleanly into grounded terrain socket outside the pass
            float outerTuck = -1.85f * Smoothstep(CircularArenaCrestRadius + 3.0f, CircularArenaOuterRadius, r);
            float rimH = mountainH + outerTuck;

            // Carve flat entrance gateway floor smoothly through the southern pass
            float passFloorY = -0.18f * Smoothstep(CircularArenaOuterRadius - 5.0f, CircularArenaOuterRadius, r);
            return Mathf.Lerp(rimH, passFloorY, passCorridorMask);
        }

        /// <summary>
        /// Normalized organic lake radius (< 1.0 inside Great Lake water, >= 1.0 on dry land).
        /// </summary>
        public static float EvalOrganicGreatLakeRadiusNorm(float x, float z)
        {
            float dx = (x - LakeCenterXZ.x) / LakeRadiusX;
            float dz = (z - LakeCenterXZ.y) / LakeRadiusZ;
            float ang = Mathf.Atan2(z - LakeCenterXZ.y, x - LakeCenterXZ.x);

            float fjordCoves = 0.08f * Mathf.Sin(ang * 3.0f + 0.7f)
                             + 0.06f * Mathf.Cos(ang * 5.0f - 1.1f)
                             + 0.035f * Mathf.Sin(ang * 8.0f + 0.4f);

            // Gentle cove indentation for the Drakkar anchorage (-184, -128)
            float drakkarCove = 0.08f * Mathf.Exp(
                -((x - (-185.0f)) / 14.0f) * ((x - (-185.0f)) / 14.0f)
                - ((z - (-130.0f)) / 12.0f) * ((z - (-130.0f)) / 12.0f));

            return Mathf.Sqrt(dx * dx + dz * dz) - fjordCoves - drakkarCove;
        }

        public static bool IsPointInsideDeepLakeBasin(float x, float z)
        {
            return EvalOrganicGreatLakeRadiusNorm(x, z) < 0.94f;
        }

        /// <summary>
        /// Progressive cold & snow factor [0..1] across Zone 2 for splatmap & tree frosting:
        ///   - ~0.04..0.22 near Bridge #2 & Entrance Gate (cold Nordic earth, dark grass, first hoarfrost)
        ///   - ~0.30..0.64 across Mid-Valley & Great Lake north/east bends (frozen turf & big snow patches)
        ///   - ~0.78..1.00 across Northern Ascent & Circular Arena (complete snow blanket & glacier ice)
        /// </summary>
        public static float EvalSnowProgression(float x, float z, float y = 12f)
        {
            // Keep StarterVillage border seamlessly frost-free right at the seam (0 -> full over first 22m)
            float seamFade = Smoothstep(0.0f, 22.0f, GetOutsideVillageSeamDistance(x, z));
            if (seamFade <= 0.001f) return 0f;

            // Distinct 3-stage South-to-North winter progression:
            //   1. Lower Foothills & South Lake Shore (Z > -170): 0.06..0.24 (cold Nordic earth, dark grass, subtle hoarfrost)
            //   2. Mid-Valley & East/West S-Bends (Z in [-335 .. -170]): 0.28..0.68 (frozen turf + large snowdrifts)
            //   3. Northern Snowfields & Circular Arena (Z < -335): 0.78..1.00 (complete white snow blanket!)
            float northProg = Smoothstep(-135.0f, -385.0f, z);
            float eastMidChill = Smoothstep(-260.0f, -430.0f, x) * Smoothstep(-95.0f, -210.0f, z) * 0.22f;
            float arenaBoost = 1.0f - Smoothstep(48.0f, 135.0f, Vector2.Distance(new Vector2(x, z), CircularArenaCenterXZ));
            float highPeakSnow = Smoothstep(29.0f, 48.0f, y) * 0.55f;

            float valleySnow = Mathf.Clamp01(Mathf.Max(northProg + eastMidChill, arenaBoost));
            float combined = Mathf.Clamp01(Mathf.Lerp(0.08f, 1.0f, valleySnow) + highPeakSnow);
            return Mathf.Clamp01(combined * seamFade);
        }

        /// <summary>
        /// Continuous atmosphere cold & snowfall intensity [0..1] based on player world position.
        /// Equals 0 in StarterVillage & Zone 1; ramps smoothly from Bridge #2 (-38, -46) to the Circular Arena (-290, -465).
        /// </summary>
        public static float EvalAtmosphereColdProgression(float x, float z)
        {
            // Strictly 0 inside Zone 1 or on the Village side of the river
            if (x > -20.0f && z > -142.0f) return 0f;
            if (StormHillsHeightField.IsInStormHillsCombatZone(new Vector3(x, 0f, z))) return 0f;

            // Must be beyond Hero_NE_Arched_BridgeGate (-29.5, -35.5) toward NE wildlands
            float dBridgeExit = (-(x - (-34.0f)) * 0.62f) + (-(z - (-41.0f)) * 0.78f);
            if (dBridgeExit <= 0f) return 0f;

            float entryRamp = Smoothstep(0.0f, 48.0f, dBridgeExit); // 0 -> 1 over first 48m past Bridge #2
            float valleyDepth = Mathf.Max(
                Smoothstep(-65.0f, -410.0f, z),
                Smoothstep(-125.0f, -395.0f, x) * 0.48f);
            float arenaProximity = 1.0f - Smoothstep(48.0f, 135.0f, Vector2.Distance(new Vector2(x, z), CircularArenaCenterXZ));

            float winterIntensity = Mathf.Lerp(0.16f, 1.0f, Mathf.Clamp01(Mathf.Max(valleyDepth, arenaProximity)));
            return Mathf.Clamp01(entryRamp * winterIntensity);
        }

        /// <summary>
        /// Computes vertex color splat weights for SoloLeveling/Zone2FrostTerrainURP:
        /// R = Cold Nordic Grass, G = Frost-Cobble Viking Road, B = Glacier Granite Rock, A = Snow Progression [0..1].
        /// </summary>
        public static Color EvalSplatWeights(float x, float z, float y, Vector3 worldNormal)
        {
            float slope = 1.0f - Mathf.Clamp01(worldNormal.y);
            float rockW = Smoothstep(0.15f, 0.38f, slope);

            // Underwater / rocky lake shoreline granite
            float lakeNorm = EvalOrganicGreatLakeRadiusNorm(x, z);
            if (lakeNorm < 1.14f)
            {
                float lakeRock = 1.0f - Smoothstep(0.92f, 1.12f, lakeNorm);
                rockW = Mathf.Max(rockW, lakeRock * 0.78f);
            }

            // High mountain peaks naturally expose more craggy rock beneath snow caps
            rockW = Mathf.Max(rockW, Smoothstep(30.0f, 52.0f, y) * 0.65f);

            float dTrail = GetMinZone2TrailDistance(x, z);
            float pathNoise = 0.35f * Mathf.Sin(x * 0.31f + z * 0.27f);
            float pathW = (1.0f - Smoothstep(3.4f + pathNoise, 5.8f + pathNoise, dTrail)) * (1.0f - rockW * 0.65f);

            float grassW = Mathf.Max(0.02f, 1.0f - Mathf.Clamp01(pathW + rockW));
            float sum = grassW + pathW + rockW;

            float snowProg = EvalSnowProgression(x, z, y);
            return new Color(grassW / sum, pathW / sum, rockW / sum, snowProg);
        }

        public static Color EvalModularArenaSplatWeights(float localX, float localZ, float localY, Vector3 worldNormal)
        {
            float r = Mathf.Sqrt(localX * localX + localZ * localZ);
            float slope = 1.0f - Mathf.Clamp01(worldNormal.y);
            float rockW = Smoothstep(0.14f, 0.36f, slope);

            // Carved stone ring accents on the circular arena floor
            float centerStone = (1.0f - Smoothstep(6.5f, 11.5f, r)) * 0.65f;
            float outerRingStone = Smoothstep(26.0f, 30.0f, r) * (1.0f - Smoothstep(36.0f, 39.5f, r)) * 0.58f;
            float passStone = Smoothstep(15.0f, 32.0f, localZ) * (1.0f - Smoothstep(4.2f, 7.5f, Mathf.Abs(localX))) * 0.72f;

            float pathW = Mathf.Max(centerStone, Mathf.Max(outerRingStone, passStone)) * (1.0f - rockW * 0.6f);
            rockW = Mathf.Max(rockW, Smoothstep(1.2f, 5.5f, localY) * 0.92f);

            float grassW = Mathf.Max(0.02f, 1.0f - Mathf.Clamp01(pathW + rockW));
            float sum = grassW + pathW + rockW;

            // Circular Arena floor stays snowy; steep ring walls shed snow to expose granite while upper shelves stay snow-capped
            float slopeSnow = Smoothstep(0.32f, 0.65f, worldNormal.y);
            float floorMask = 1.0f - Smoothstep(CircularArenaInnerRadius - 2.0f, CircularArenaInnerRadius + 3.0f, r);
            float snowProg = Mathf.Lerp(0.86f * slopeSnow, 0.96f, Mathf.Max(floorMask, Smoothstep(14.0f, 22.0f, localY) * slopeSnow));
            return new Color(grassW / sum, pathW / sum, rockW / sum, Mathf.Clamp01(snowProg));
        }

        public static bool IsInFrostlandsCombatZone(Vector3 pos)
        {
            return (pos.x < -138.0f && pos.z < -16.0f) || (pos.x <= 8.0f && pos.z < -142.0f);
        }

        public static Vector3 ClampEntityInZone2(Vector3 desiredPos, Vector3 spawnPos, out bool hitBarrier)
        {
            hitBarrier = false;
            Vector3 p = desiredPos;

            const float minPlayX = -515.0f;
            const float maxPlayX = -42.0f;
            const float minPlayZ = -530.0f;
            const float maxPlayZ = -32.0f;

            if (p.x < minPlayX) { p.x = minPlayX; hitBarrier = true; }
            else if (p.x > maxPlayX) { p.x = maxPlayX; hitBarrier = true; }

            if (p.z < minPlayZ) { p.z = minPlayZ; hitBarrier = true; }
            else if (p.z > maxPlayZ) { p.z = maxPlayZ; hitBarrier = true; }

            p.y = WorldHeightField.GetHeight(p.x, p.z);
            return p;
        }

        public static float GetMinZone2TrailDistance(float x, float z)
        {
            float best = 9999f;
            for (int i = 1; i < AllZone2Trails.Length; i++) // MainVikingRoad + South/North Lake Dock trails
            {
                EvalPolylineDistance(x, z, AllZone2Trails[i], out float d, out _);
                if (d < best) best = d;
            }
            return best;
        }

        public static void EvalPolylineDistance(float x, float z, Vector2[] poly, out float minD, out float arcT)
        {
            minD = 9999f;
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
