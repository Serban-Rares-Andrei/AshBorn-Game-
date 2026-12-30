using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SoloLeveling.World
{
    /// <summary>
    /// Dedicated distant horizon & vista backdrop controller for StarterVillage.unity.
    /// Surrounds StarterVillage + Zone1_StormHills (~135m out to ~650m radius) with organic
    /// forested hills, multi-layered mountain peaks, and seamless visual continuations of the
    /// Western River Gorge (beyond X = 240), Eastern River Ravine (beyond X = -140), and
    /// South-West Lake Fjord (beyond Z = +140) with zero gameplay colliders and zero changes
    /// to WorldHeightField.cs or StormHillsHeightField.cs.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class DistantVistaBackdrop : MonoBehaviour
    {
        public const string RootObjectName = "Map_DistantVista_Backdrop";
        public const string BuildVersionMarker = "DistantVista_BuildVersion_v7_Mountains";

        public const float WaterLevelY = -1.45f;
        public static readonly Vector2 MapGeometricCenterXZ = new Vector2(-135.0f, -205.0f);
        public const float MaxHorizonRadius = 860.0f;

        [Header("Horizon Camera & Atmospheric Fog Tuning")]
        public float minStarterVillageFarClip = 1250.0f;
        public bool applyHarmonizedBaselineFog = true;
        public Color villageHorizonFogColor = new Color(0.90f, 0.81f, 0.66f, 1.0f);
        public float villageFogStartDistance = 125.0f;
        public float villageFogEndDistance = 580.0f;

        // 10-vertex closed rectilinear outer boundary of (StarterVillage_Terrain U Zone1_StormHills U Zone2_Frostlands)
        // Ordered counter-clockwise in (X, Z) with zero internal/buried seam segments!
        public static readonly Vector2[] PlayableOuterPerimeterLoop =
        {
            new Vector2(-140.0f,  140.0f),
            new Vector2(-140.0f,  -15.0f),
            new Vector2(-560.0f,  -15.0f),
            new Vector2(-560.0f, -580.0f),
            new Vector2(  10.0f, -580.0f),
            new Vector2(  10.0f, -340.0f),
            new Vector2( 240.0f, -340.0f),
            new Vector2( 240.0f,  -15.0f),
            new Vector2( 140.0f,  -15.0f),
            new Vector2( 140.0f,  140.0f),
        };

        // Seamless Western River Gorge continuation beyond X = 240, curving NW behind towering canyon walls
        public static readonly Vector2[] VistaWestRiverPolyline =
        {
            new Vector2(202.0f,  -45.500f), // Collinear anchor matching StormHillsHeightField
            new Vector2(240.0f,  -52.625f), // Exact end of WestRiver_WaterExtension
            new Vector2(276.0f,  -60.500f),
            new Vector2(314.0f,  -77.000f),
            new Vector2(348.0f, -104.000f),
            new Vector2(378.0f, -140.000f),
            new Vector2(404.0f, -182.000f),
        };

        // Seamless Eastern River Ravine continuation beyond X = -140, curving SE behind forested bluffs
        public static readonly Vector2[] VistaEastRiverPolyline =
        {
            new Vector2( -96.0f, -10.000f), // Collinear anchor matching StarterRiverPolyline
            new Vector2(-140.0f,   1.478f), // Exact East edge of StarterVillage_Terrain
            new Vector2(-176.0f,  12.500f),
            new Vector2(-214.0f,  32.000f),
            new Vector2(-248.0f,  63.000f),
            new Vector2(-274.0f, 102.000f),
            new Vector2(-292.0f, 146.000f),
        };

        // Scenic rocky pine-crowned islet inside the extended South-West Lake bay
        public static readonly Vector2 SouthWestLakeIsletXZ = new Vector2(76.0f, 182.0f);

        private struct LandmarkPeak
        {
            public Vector2 center;
            public float radius;
            public float bonusHeight;
            public float ridgeAngleDeg;
            public float elongation;
        }

        // Strategic gorge-screening bluffs & eroded alpine horizon mountain ridges around all 360 degrees
        private static readonly LandmarkPeak[] HorizonPeaksAndBluffs =
        {
            // West River Canyon framing bluffs (hide far end of West River from Dragon Bridge & Zone 1)
            new LandmarkPeak { center = new Vector2( 324.0f,  -34.0f), radius =  72.0f, bonusHeight = 32.0f, ridgeAngleDeg =  28f, elongation = 1.45f },
            new LandmarkPeak { center = new Vector2( 342.0f, -162.0f), radius =  84.0f, bonusHeight = 40.0f, ridgeAngleDeg = -35f, elongation = 1.55f },
            new LandmarkPeak { center = new Vector2( 448.0f, -112.0f), radius = 138.0f, bonusHeight = 68.0f, ridgeAngleDeg =  62f, elongation = 1.70f },
            new LandmarkPeak { center = new Vector2( 485.0f, -245.0f), radius = 158.0f, bonusHeight = 78.0f, ridgeAngleDeg =  18f, elongation = 1.65f },

            // East River Ravine framing bluffs (hide far end of East River from NE Bridge & Farm)
            new LandmarkPeak { center = new Vector2(-236.0f,   28.0f), radius =  66.0f, bonusHeight = 28.0f, ridgeAngleDeg = -42f, elongation = 1.40f },
            new LandmarkPeak { center = new Vector2(-198.0f,   82.0f), radius =  64.0f, bonusHeight = 25.0f, ridgeAngleDeg =  35f, elongation = 1.45f },
            new LandmarkPeak { center = new Vector2(-355.0f,  110.0f), radius = 145.0f, bonusHeight = 62.0f, ridgeAngleDeg = -22f, elongation = 1.68f },
            new LandmarkPeak { center = new Vector2(-520.0f,   95.0f), radius = 165.0f, bonusHeight = 68.0f, ridgeAngleDeg =  48f, elongation = 1.75f },

            // Far North Storm & Zone 2 Arctic Mountain Ranges (towering eroded crests behind Zone 1 & Zone 2 Frostlands)
            new LandmarkPeak { center = new Vector2( 132.0f, -495.0f), radius = 168.0f, bonusHeight = 82.0f, ridgeAngleDeg =  12f, elongation = 1.72f },
            new LandmarkPeak { center = new Vector2( 295.0f, -465.0f), radius = 160.0f, bonusHeight = 76.0f, ridgeAngleDeg = -28f, elongation = 1.65f },
            new LandmarkPeak { center = new Vector2( -45.0f, -735.0f), radius = 188.0f, bonusHeight = 90.0f, ridgeAngleDeg =   8f, elongation = 1.80f },
            new LandmarkPeak { center = new Vector2(-285.0f, -750.0f), radius = 198.0f, bonusHeight = 98.0f, ridgeAngleDeg = -14f, elongation = 1.85f },
            new LandmarkPeak { center = new Vector2(-535.0f, -720.0f), radius = 192.0f, bonusHeight = 92.0f, ridgeAngleDeg =  24f, elongation = 1.78f },
            new LandmarkPeak { center = new Vector2(-730.0f, -475.0f), radius = 185.0f, bonusHeight = 86.0f, ridgeAngleDeg =  78f, elongation = 1.72f },
            new LandmarkPeak { center = new Vector2(-725.0f, -210.0f), radius = 180.0f, bonusHeight = 80.0f, ridgeAngleDeg = -72f, elongation = 1.68f },

            // South & South-West Lake Fjord Amphitheater Mountains
            new LandmarkPeak { center = new Vector2(  84.0f,  325.0f), radius = 144.0f, bonusHeight = 60.0f, ridgeAngleDeg =  15f, elongation = 1.65f },
            new LandmarkPeak { center = new Vector2( 228.0f,  235.0f), radius = 138.0f, bonusHeight = 58.0f, ridgeAngleDeg = -48f, elongation = 1.60f },
            new LandmarkPeak { center = new Vector2( 365.0f,   95.0f), radius = 150.0f, bonusHeight = 64.0f, ridgeAngleDeg =  68f, elongation = 1.70f },
            new LandmarkPeak { center = new Vector2( -88.0f,  310.0f), radius = 144.0f, bonusHeight = 58.0f, ridgeAngleDeg = -18f, elongation = 1.62f },
            new LandmarkPeak { center = new Vector2(-255.0f,  255.0f), radius = 152.0f, bonusHeight = 62.0f, ridgeAngleDeg =  42f, elongation = 1.68f },
        };

        private static bool _hookedSceneLoad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _hookedSceneLoad = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            if (!_hookedSceneLoad)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                _hookedSceneLoad = true;
            }
            EnsurePresentInScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsurePresentInScene(scene);
        }

        private static void EnsurePresentInScene(Scene scene)
        {
            if (!scene.IsValid() || scene.name != "StarterVillage") return;
            var existing = FindAnyObjectByType<DistantVistaBackdrop>();
            if (existing != null)
            {
                existing.ApplyCameraAndFogBaseline();
                return;
            }

            // Runtime procedural fallback if scene was loaded without baked backdrop GameObject
            var rootGo = GameObject.Find(RootObjectName);
            if (rootGo == null)
            {
                rootGo = new GameObject(RootObjectName);
                var comp = rootGo.AddComponent<DistantVistaBackdrop>();
                comp.BuildRuntimeFallbackIfEmpty();
            }
            else if (rootGo.GetComponent<DistantVistaBackdrop>() == null)
            {
                rootGo.AddComponent<DistantVistaBackdrop>();
            }
        }

        private void Awake()
        {
            if (SceneManager.GetActiveScene().name == "StarterVillage")
            {
                ApplyCameraAndFogBaseline();
            }
        }

        private void Start()
        {
            if (SceneManager.GetActiveScene().name == "StarterVillage")
            {
                EnsureCameraFarClip();
            }
        }

        public void ApplyCameraAndFogBaseline()
        {
            EnsureCameraFarClip();

            if (applyHarmonizedBaselineFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = villageHorizonFogColor;
                RenderSettings.fogStartDistance = villageFogStartDistance;
                RenderSettings.fogEndDistance = villageFogEndDistance;
            }

            // Also ensure ZoneAtmosphereTrigger's storm fog reaches distant storm peaks smoothly
            ZoneAtmosphereTrigger atmo = FindAnyObjectByType<ZoneAtmosphereTrigger>();
            if (atmo != null && atmo.stormFogEndDistance < 280f)
            {
                atmo.stormFogStartDistance = 36f;
                atmo.stormFogEndDistance = 340f;
                atmo.stormFogColor = new Color(0.21f, 0.26f, 0.36f, 1f);
            }
        }

        private void EnsureCameraFarClip()
        {
            Camera cam = Camera.main;
            if (cam != null && cam.farClipPlane < minStarterVillageFarClip)
            {
                cam.farClipPlane = minStarterVillageFarClip;
            }

            Camera[] allCams = FindObjectsByType<Camera>();
            for (int i = 0; i < allCams.Length; i++)
            {
                if (allCams[i] != null && allCams[i].CompareTag("MainCamera") && allCams[i].farClipPlane < minStarterVillageFarClip)
                {
                    allCams[i].farClipPlane = minStarterVillageFarClip;
                }
            }
        }

        // =========================================================================================
        // ANALYTICAL TOPOLOGY & SEAMLESS HEIGHTFIELD FOR THE OUTER VISTA (135m .. 650m)
        // =========================================================================================

        /// <summary>
        /// Exact signed distance outside the union of StarterVillage_Terrain [-140..140]^2
        /// and Zone1_StormHills_TerrainMesh [10..240] x [-340..-15].
        /// Returns 0 right on the exposed outer perimeter, < 0 inside playable terrain, > 0 outside.
        /// </summary>
        public static float SignedDistanceOutsidePlayable(float x, float z)
        {
            float dVillage = SignedBoxDist(x, z, -140.0f, 140.0f, -140.0f, 140.0f);
            float dZone1 = SignedBoxDist(x, z, 10.0f, 240.0f, -340.0f, -15.0f);
            float dZone2 = SignedBoxDist(x, z, Zone2FrostlandsHeightField.MinX, Zone2FrostlandsHeightField.MaxX, Zone2FrostlandsHeightField.MinZ, Zone2FrostlandsHeightField.MaxZ);
            return Mathf.Min(dVillage, Mathf.Min(dZone1, dZone2));
        }

        public static bool IsInsideHorizonDisc(float x, float z, float padding = 0f)
        {
            float dx = (x - MapGeometricCenterXZ.x) / (MaxHorizonRadius + padding);
            float dz = (z - MapGeometricCenterXZ.y) / (MaxHorizonRadius + 55.0f + padding);
            return (dx * dx + dz * dz) <= 1.0f;
        }

        /// <summary>
        /// Evaluates the smooth border reference height on the exposed 8-segment outer perimeter
        /// of (StarterVillage_Terrain U Zone1_StormHills_TerrainMesh) using inverse-4th-power Shepard
        /// weights so every boundary edge & concave corner matches WorldHeightField to 0.0000m.
        /// </summary>
        public static float SampleExposedPerimeterHeight(float x, float z)
        {
            Vector2 pt = new Vector2(x, z);
            int count = PlayableOuterPerimeterLoop.Length;

            double weightSum = 0.0;
            double heightSum = 0.0;

            for (int i = 0; i < count; i++)
            {
                Vector2 a = PlayableOuterPerimeterLoop[i];
                Vector2 b = PlayableOuterPerimeterLoop[(i + 1) % count];
                Vector2 ab = b - a;
                float lenSq = Mathf.Max(ab.sqrMagnitude, 1e-6f);
                float t = Mathf.Clamp01(Vector2.Dot(pt - a, ab) / lenSq);
                Vector2 closest = a + ab * t;
                float dSq = (pt - closest).sqrMagnitude;
                float hSeg = WorldHeightField.GetHeight(closest.x, closest.y);

                if (dSq < 1e-6f)
                    return hSeg;

                double w = 1.0 / ((double)dSq * (double)dSq + 1e-7);
                weightSum += w;
                heightSum += w * hSeg;
            }

            return weightSum > 0.0 ? (float)(heightSum / weightSum) : 0f;
        }

        /// <summary>
        /// Smooth biome blend factor: 0.0 around StarterVillage (temperate olive-emerald forest),
        /// 1.0 around Zone 1 Storm Hills (dark moody storm grass & cold basalt mountains).
        /// </summary>
        public static float EvalStormBiomeFactor(float x, float z)
        {
            // Zone 1 lies in Z < -140 (X > 10) and West River Gorge (X > 140, Z < -15)
            float northFactor = Smoothstep(-118.0f, -172.0f, z) * Smoothstep(-38.0f, 32.0f, x);
            float westGorgeNorthBank = Smoothstep(145.0f, 205.0f, x) * Smoothstep(-32.0f, -88.0f, z);
            return Mathf.Clamp01(Mathf.Max(northFactor, westGorgeNorthBank));
        }

        /// <summary>
        /// Master height evaluation for the distant vista mesh, including a gentle tucked overlap
        /// skirt (-3.6m <= dOut < 0m) beneath existing terrain and seamless 0.000m seam at dOut = 0.
        /// </summary>
        public static float EvalVistaHeight(float x, float z)
        {
            float dOut = SignedDistanceOutsidePlayable(x, z);

            if (dOut <= 0.0001f)
            {
                float exactInner = WorldHeightField.GetHeight(x, z);
                if (dOut >= -0.02f)
                    return exactInner;

                // Tuck overlap skirt smoothly beneath playable terrain to prevent T-junction pinholes & Z-fighting
                float tuckDepth = Mathf.Clamp(-dOut * 0.075f, 0.015f, 0.34f);
                return exactInner - tuckDepth;
            }

            float borderH = SampleExposedPerimeterHeight(x, z);
            float pureVistaH = EvalOuterVistaTopography(x, z, dOut);

            float wVista = Smoothstep(0.0f, 30.0f, dOut);
            return Mathf.Lerp(borderH, pureVistaH, wVista);
        }

        private static float EvalOuterVistaTopography(float x, float z, float dOut)
        {
            float stormBiome = EvalStormBiomeFactor(x, z);

            // 1. Base rolling foothills (continuous elevation with Village ~9m rim & StormHills ~24m rim)
            float fbmLow =
                3.4f * Mathf.Sin(x * 0.019f + 0.5f) * Mathf.Cos(z * 0.018f - 0.4f)
                + 2.3f * Mathf.Cos(x * 0.031f - z * 0.027f + 1.2f)
                + 1.1f * Mathf.Sin(x * 0.062f + z * 0.054f);

            float baseElevation = Mathf.Lerp(8.8f, 21.5f, stormBiome) + fbmLow;

            // 2. Mid-distance layered forested ridges (dOut = 35..220m)
            float ridgeA = 1.0f - Mathf.Abs(Mathf.Sin(x * 0.0088f + z * 0.0064f + 0.9f * Mathf.Sin(z * 0.012f)));
            float ridgeB = 1.0f - Mathf.Abs(Mathf.Cos(x * 0.0062f - z * 0.0094f + 0.8f * Mathf.Cos(x * 0.011f)));
            float midRidges = (Mathf.Pow(ridgeA, 1.55f) * 20.0f + Mathf.Pow(ridgeB, 1.75f) * 16.0f)
                            * Smoothstep(26.0f, 165.0f, dOut);

            // 3. Far horizon eroded alpine mountain chains (multi-octave ridged multifractal)
            float ang = Mathf.Atan2(z - MapGeometricCenterXZ.y, x - MapGeometricCenterXZ.x);
            float radialWave = 0.55f + 0.45f * Mathf.Sin(ang * 5.0f + 0.7f) * Mathf.Cos(ang * 3.0f - 0.4f);
            float alpineRidged = EvalRidgedMultifractal2D(x * 0.0042f, z * 0.0042f, octaves: 3);
            float farMountains = (20.0f + Mathf.Pow(alpineRidged, 1.35f) * 54.0f * (0.72f + 0.44f * radialWave))
                               * Smoothstep(130.0f, 370.0f, dOut);

            float h = baseElevation + midRidges + farMountains;

            // 4. Eroded alpine ridge massifs with secondary shoulders, couloirs & ridged crests
            for (int i = 0; i < HorizonPeaksAndBluffs.Length; i++)
            {
                LandmarkPeak pk = HorizonPeaksAndBluffs[i];
                float dx = x - pk.center.x;
                float dz = z - pk.center.y;
                float maxR = pk.radius * 1.35f;
                if (Mathf.Abs(dx) > maxR || Mathf.Abs(dz) > maxR) continue;

                float radA = pk.ridgeAngleDeg * Mathf.Deg2Rad;
                float ca = Mathf.Cos(radA);
                float sa = Mathf.Sin(radA);
                float along = dx * ca + dz * sa;
                float across = -dx * sa + dz * ca;

                // Anisotropic ridge footprint (knife-edge crest + broad eroded shoulders)
                float rPrimary = Mathf.Sqrt((along / (pk.radius * pk.elongation)) * (along / (pk.radius * pk.elongation))
                                          + (across / (pk.radius * 0.78f)) * (across / (pk.radius * 0.78f)));

                // Secondary shoulder peak offset along a branching spur
                float shOffAlong = pk.radius * 0.48f * ((i % 2 == 0) ? 1f : -1f);
                float shOffAcross = pk.radius * 0.34f * ((i % 3 == 0) ? 1f : -1f);
                float shR = Mathf.Sqrt(((along - shOffAlong) / (pk.radius * 0.72f)) * ((along - shOffAlong) / (pk.radius * 0.72f))
                                     + ((across - shOffAcross) / (pk.radius * 0.58f)) * ((across - shOffAcross) / (pk.radius * 0.58f)));

                if (rPrimary < 1.0f || shR < 1.0f)
                {
                    float envPrimary = Mathf.Pow(1.0f - Smoothstep(0.0f, 1.0f, rPrimary), 1.35f);
                    float envShoulder = Mathf.Pow(1.0f - Smoothstep(0.0f, 1.0f, shR), 1.45f) * 0.64f;
                    float ridgeShape = Mathf.Max(envPrimary, envShoulder);

                    // Eroded alpine couloirs (radial gullies) + 3-octave ridged rock crags
                    float localAng = Mathf.Atan2(across, along);
                    float couloir = 1.0f - 0.24f * Mathf.Pow(Mathf.Abs(Mathf.Sin(localAng * 5.0f + i * 1.3f)), 2.2f) * Smoothstep(0.15f, 0.75f, rPrimary);
                    float ridgedRock = EvalRidgedMultifractal2D((x + i * 37.0f) * 0.021f, (z - i * 29.0f) * 0.021f, octaves: 3);
                    float strataTerrace = 1.0f + 0.06f * Mathf.Sin(ridgeShape * 16.0f + ridgedRock * 2.5f);

                    float sculptedPeak = pk.bonusHeight * ridgeShape * (0.72f + 0.54f * ridgedRock) * couloir * strataTerrace;
                    h += sculptedPeak;
                }
            }

            // 5. Outer horizon falloff skirt so outer edge tucks cleanly below horizon line
            float dxNorm = (x - MapGeometricCenterXZ.x) / MaxHorizonRadius;
            float dzNorm = (z - MapGeometricCenterXZ.y) / (MaxHorizonRadius + 55.0f);
            float rHorizon = Mathf.Sqrt(dxNorm * dxNorm + dzNorm * dzNorm);
            h -= Smoothstep(0.86f, 1.02f, rHorizon) * 42.0f;

            // 6. Carve Western River Canyon continuation (X > 230, curving NW to (404, -182))
            if (x > 224.0f && z > -225.0f && z < 16.0f)
            {
                EvalPolylineDistance(x, z, VistaWestRiverPolyline, out float dRivW, out float arcTW);
                float bankWob = 1.05f * Mathf.Sin(x * 0.095f + 0.6f) * Mathf.Cos(z * 0.085f - 0.3f);
                float endPinch = 1.0f - 0.48f * Smoothstep(0.82f, 1.0f, arcTW);
                float halfW = (11.0f + bankWob) * endPinch;
                float bankSlopeW = 13.0f;

                // Carve natural terraced river valley floor flanking the canyon walls
                float valleyMask = 1.0f - Smoothstep(halfW + 6.0f, halfW + 46.0f, dRivW);
                float bankShelfY = 1.65f + 0.55f * Mathf.Sin(x * 0.05f + z * 0.04f) + 3.5f * Smoothstep(0.3f, 0.9f, arcTW);
                h = Mathf.Lerp(h, Mathf.Min(h, bankShelfY + 8.0f), valleyMask * 0.85f);
                h = Mathf.Lerp(h, bankShelfY, (1.0f - Smoothstep(halfW + 2.0f, halfW + 22.0f, dRivW)) * 0.92f);

                float rMaskW = 1.0f - Smoothstep(halfW - 1.5f, halfW + bankSlopeW, dRivW);
                float riverBedW = -4.25f + 0.25f * Mathf.Sin(x * 0.18f) * Mathf.Cos(z * 0.18f);
                // At the very far hidden canyon tip (arcTW > 0.94), close rocky bed gently into mountain cleft
                float cleftClose = Smoothstep(0.95f, 1.0f, arcTW);
                riverBedW = Mathf.Lerp(riverBedW, 4.5f, cleftClose);
                h = Mathf.Lerp(h, riverBedW, rMaskW);
            }

            // 7. Carve Eastern River Ravine continuation (X < -130, curving SE to (-292, +146)), strictly south of Zone 2 (Z > -15)
            if (x < -126.0f && z > -14.8f && z < 185.0f)
            {
                EvalPolylineDistance(x, z, VistaEastRiverPolyline, out float dRivE, out float arcTE);
                float southOfZone2Guard = Smoothstep(-14.5f, 4.0f, z);
                float bx = -x;
                float by = -z;
                float bankWob = 1.15f * Mathf.Sin(bx * 0.095f + 0.6f) * Mathf.Cos(by * 0.085f - 0.3f)
                              + 0.65f * Mathf.Sin(bx * 0.21f - by * 0.17f);
                float endPinch = 1.0f - 0.50f * Smoothstep(0.84f, 1.0f, arcTE);
                float baseHalfW = Mathf.Lerp(4.6f, 7.4f, Smoothstep(0.10f, 0.52f, arcTE));
                float halfW = (baseHalfW + bankWob) * endPinch;
                float bankSlopeW = Mathf.Lerp(3.81f, 8.2f, Smoothstep(0.10f, 0.45f, arcTE));

                float valleyMask = (1.0f - Smoothstep(halfW + 4.0f, halfW + 38.0f, dRivE)) * southOfZone2Guard;
                float bankShelfY = 1.35f + 0.45f * Mathf.Sin(x * 0.06f - z * 0.05f) + 2.8f * Smoothstep(0.35f, 0.9f, arcTE);
                h = Mathf.Lerp(h, bankShelfY, (1.0f - Smoothstep(halfW + 1.5f, halfW + 18.0f, dRivE)) * 0.90f * southOfZone2Guard);
                h = Mathf.Lerp(h, Mathf.Min(h, bankShelfY + 7.5f), valleyMask * 0.80f);

                float rMaskE = (1.0f - Smoothstep(halfW - 1.5f, halfW + bankSlopeW, dRivE)) * Smoothstep(-14.8f, -4.0f, z);
                float riverBedE = -4.25f + 0.28f * Mathf.Sin(bx * 0.18f) * Mathf.Cos(by * 0.18f);
                riverBedE = Mathf.Lerp(riverBedE, 4.0f, Smoothstep(0.95f, 1.0f, arcTE));
                h = Mathf.Lerp(h, riverBedE, rMaskE);
            }

            // 8. Carve Extended South-West Lake Fjord / Bay (Z >= 136, X in [-25..185]) + Scenic Rocky Islet
            if (z > 132.0f && x > -30.0f && x < 195.0f)
            {
                float lMask = EvalExtendedSouthWestLakeMask(x, z, out float shoreApronMask, out float isletMask);
                if (shoreApronMask > 0.001f)
                {
                    float gentleShoreY = 0.85f + 1.15f * Mathf.Sin(x * 0.045f + 0.4f) * Mathf.Cos(z * 0.042f);
                    h = Mathf.Lerp(h, gentleShoreY, shoreApronMask * 0.88f);
                }
                if (lMask > 0.0001f)
                {
                    float bx = -x;
                    float by = -z;
                    float lakeBedY = -4.45f + 0.28f * Mathf.Sin(bx * 0.11f + by * 0.09f);
                    h = Mathf.Lerp(h, lakeBedY, lMask);
                }
                if (isletMask > 0.001f)
                {
                    float isletCrag = 0.45f * Mathf.Sin(x * 0.28f + z * 0.24f);
                    float isletY = Mathf.Lerp(-2.2f, 4.15f + isletCrag, isletMask);
                    h = Mathf.Max(h, isletY);
                }
            }

            return h;
        }

        /// <summary>
        /// C1-continuous southern extension of StarterVillage's EvalOrganicLakeMask across Z = +140.0.
        /// At Z = 140.0 (dzSouth = 0), matches StarterVillage's exact lake shoreline & depth 100.000%.
        /// Beyond Z = 140.0, opens into an organic curved mountain-backed bay closing around Z = 232m.
        /// </summary>
        public static float EvalExtendedSouthWestLakeMask(float unityX, float unityZ, out float shoreApronMask, out float isletMask)
        {
            float dzSouth = Mathf.Max(0.0f, unityZ - 140.0f);

            // Remap coordinates smoothly for Z > 140 (value & slope continuity at Z = 140!)
            float bayBendX = 20.0f * Smoothstep(0.0f, 82.0f, dzSouth);
            float bayOpenDip = 14.5f * Mathf.Sin(Mathf.Clamp01(dzSouth / 68.0f) * Mathf.PI) * Smoothstep(0.0f, 10.0f, dzSouth);
            float bayFarClose = Mathf.Pow(Mathf.Max(0.0f, dzSouth - 48.0f) / 38.0f, 1.85f) * 26.0f;
            float zVirtual = (unityZ <= 140.0f)
                ? unityZ
                : (140.0f - bayOpenDip + bayFarClose);

            float bx = -(unityX - bayBendX);
            float by = -zVirtual;

            float cx = -56.0f;
            float cy = -88.0f;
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

            // Additional organic fjord coves strictly for Z > 140 (0 at Z = 140)
            float extraFjordCoves = (0.09f * Mathf.Sin(dzSouth * 0.085f + unityX * 0.055f)
                                   + 0.06f * Mathf.Cos(dzSouth * 0.13f - unityX * 0.07f))
                                   * Smoothstep(0.0f, 16.0f, dzSouth);

            float rNorm = Mathf.Sqrt(dx * dx + dy * dy) - wobble - dockCove - millCove - headland - extraFjordCoves;

            shoreApronMask = 1.0f - Smoothstep(0.95f, 1.42f, rNorm);
            float lakeMask = 1.0f - Smoothstep(0.84f, 1.05f, rNorm);

            // Scenic rocky islet well inside the southern bay around (76, 182), zero influence near Z = 140
            float dIsletX = (unityX - SouthWestLakeIsletXZ.x) / 13.5f;
            float dIsletZ = (unityZ - SouthWestLakeIsletXZ.y) / 10.5f;
            float angIsl = Mathf.Atan2(dIsletZ, dIsletX);
            float rIslet = Mathf.Sqrt(dIsletX * dIsletX + dIsletZ * dIsletZ)
                         - 0.14f * Mathf.Sin(angIsl * 3.0f + 0.8f)
                         - 0.08f * Mathf.Cos(angIsl * 5.0f);
            isletMask = (1.0f - Smoothstep(0.32f, 1.05f, rIslet)) * Smoothstep(148.0f, 158.0f, unityZ);

            return lakeMask;
        }

        /// <summary>
        /// Computes vertex color for DistantVistaTerrainURP:
        /// R = Grass/Forest, G = Soil/Shore/Scree, B = Cliff/Alpine Rock, A = Storm Biome Blend [0..1].
        /// </summary>
        public static Color EvalVistaSplatAndBiomeColor(float x, float z, float y, Vector3 worldNormal)
        {
            float stormBiome = EvalStormBiomeFactor(x, z);
            float slope = 1.0f - Mathf.Clamp01(worldNormal.y);

            float rockW = Smoothstep(0.14f, 0.36f, slope);

            // High mountain crests & alpine ridges naturally expose more craggy rock
            float highRock = Smoothstep(32.0f, 66.0f, y) * (0.48f + 0.42f * Smoothstep(0.06f, 0.24f, slope));
            rockW = Mathf.Max(rockW, highRock);

            // Shoreline / riverbed mud, sand & wet rock below Y = 0.2m
            float shoreSoilW = (1.0f - Smoothstep(WaterLevelY - 0.2f, WaterLevelY + 1.85f, y)) * (1.0f - rockW * 0.45f);
            float submergedRock = (1.0f - Smoothstep(WaterLevelY - 1.8f, WaterLevelY - 0.3f, y)) * 0.55f;
            rockW = Mathf.Max(rockW, submergedRock);

            // Subtle scree patches at mid-altitude transitions
            float screeNoise = 0.5f + 0.5f * Mathf.Sin(x * 0.055f + z * 0.048f) * Mathf.Cos(x * 0.037f - z * 0.061f);
            float screeW = Smoothstep(18.0f, 36.0f, y) * (1.0f - Smoothstep(42.0f, 62.0f, y)) * screeNoise * 0.28f;
            float soilW = Mathf.Clamp01(Mathf.Max(shoreSoilW, screeW)) * (1.0f - rockW * 0.65f);

            float grassW = Mathf.Max(0.01f, 1.0f - Mathf.Clamp01(rockW + soilW));
            float sum = grassW + soilW + rockW;

            return new Color(grassW / sum, soilW / sum, rockW / sum, stormBiome);
        }

        public static Vector3 EstimateVistaNormal(float x, float z)
        {
            const float eps = 1.6f;
            float hL = EvalVistaHeight(x - eps, z);
            float hR = EvalVistaHeight(x + eps, z);
            float hD = EvalVistaHeight(x, z - eps);
            float hU = EvalVistaHeight(x, z + eps);
            return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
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

        public static float SignedBoxDist(float x, float z, float minX, float maxX, float minZ, float maxZ)
        {
            float dx = Mathf.Max(minX - x, x - maxX);
            float dz = Mathf.Max(minZ - z, z - maxZ);
            float outX = Mathf.Max(dx, 0f);
            float outZ = Mathf.Max(dz, 0f);
            float outside = Mathf.Sqrt(outX * outX + outZ * outZ);
            float inside = Mathf.Min(Mathf.Max(dx, dz), 0f);
            return outside + inside;
        }

        private static float EvalRidgedMultifractal2D(float x, float z, int octaves)
        {
            float sum = 0f;
            float amp = 0.56f;
            float norm = 0f;
            float px = x;
            float pz = z;
            for (int o = 0; o < octaves; o++)
            {
                float n = Mathf.PerlinNoise(px + 31.7f, pz + 17.3f);
                float r = 1.0f - Mathf.Abs(n * 2.0f - 1.0f);
                sum += amp * (r * r);
                norm += amp;
                // Rotate & scale between octaves for natural geological ridge crossings
                float nx = px * 1.65f - pz * 1.22f + 13.7f;
                float nz = px * 1.22f + pz * 1.65f + 29.1f;
                px = nx;
                pz = nz;
                amp *= 0.48f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        public static float Smoothstep(float e0, float e1, float x)
        {
            float d = e1 - e0;
            float t = Mathf.Clamp01((x - e0) / (Mathf.Abs(d) < 1e-6f ? 1e-6f : d));
            return t * t * (3.0f - 2.0f * t);
        }

        // =========================================================================================
        // LIGHTWEIGHT RUNTIME FALLBACK (ONLY RUNS IF SCENE OBJECT WAS NOT BAKED IN EDITOR)
        // =========================================================================================
        private void BuildRuntimeFallbackIfEmpty()
        {
            if (transform.childCount > 0) return;

            ApplyCameraAndFogBaseline();

            Shader vistaShader = Shader.Find("SoloLeveling/DistantVistaTerrainURP")
                              ?? Shader.Find("Universal Render Pipeline/Lit");
            Material runtimeTerrainMat = new Material(vistaShader) { name = "RuntimeVistaTerrainMat" };
            if (runtimeTerrainMat.HasProperty("_BaseColor"))
                runtimeTerrainMat.SetColor("_BaseColor", new Color(0.24f, 0.34f, 0.19f, 1f));

            float[] xs = BuildGradedAxisCoordinates(-960f, 710f, new[] { -560f, -140f, 10f, 140f, 240f });
            float[] zs = BuildGradedAxisCoordinates(-1060f, 650f, new[] { -580f, -340f, -140f, -15f, 140f });

            Mesh[] sectorMeshes = GenerateVistaTerrainSectorMeshes(xs, zs);
            for (int s = 0; s < sectorMeshes.Length; s++)
            {
                if (sectorMeshes[s] == null || sectorMeshes[s].vertexCount == 0) continue;
                var go = new GameObject($"RuntimeVistaSector_{s}");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = sectorMeshes[s];
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = runtimeTerrainMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        public static float[] BuildGradedAxisCoordinates(float minVal, float maxVal, float[] seamKnots)
        {
            var pts = new List<float>(240);
            float cur = minVal;
            while (cur < maxVal - 0.5f)
            {
                pts.Add(cur);

                float minSeamDist = 9999f;
                for (int k = 0; k < seamKnots.Length; k++)
                {
                    float d = Mathf.Abs(cur - seamKnots[k]);
                    if (d < minSeamDist) minSeamDist = d;
                }

                // 2.5m step right across seams & river/lake exits, 5.5m across mid-ground, 16m..22m in far mountains
                float step;
                if (minSeamDist < 16.0f) step = 2.5f;
                else if (cur >= -165f && cur <= 265f) step = 4.5f;
                else if (minSeamDist < 145.0f) step = 6.5f;
                else if (minSeamDist < 280.0f) step = 12.5f;
                else step = 20.0f;

                cur += step;
            }
            pts.Add(maxVal);

            // Insert exact seam lines & 3.5m inner overlap skirt lines so boundary alignment is 0.000m
            for (int k = 0; k < seamKnots.Length; k++)
            {
                InsertUniqueKnot(pts, seamKnots[k]);
                InsertUniqueKnot(pts, seamKnots[k] - 3.5f);
                InsertUniqueKnot(pts, seamKnots[k] + 3.5f);
            }

            pts.Sort();

            // Merge knots closer than 0.65m (always preserving exact seamKnots!)
            var cleaned = new List<float>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                float v = pts[i];
                bool isExactSeam = IsExactKnot(v, seamKnots);
                if (cleaned.Count == 0)
                {
                    cleaned.Add(v);
                    continue;
                }

                float prev = cleaned[cleaned.Count - 1];
                if (v - prev < 0.65f)
                {
                    if (isExactSeam)
                        cleaned[cleaned.Count - 1] = v;
                }
                else
                {
                    cleaned.Add(v);
                }
            }
            return cleaned.ToArray();
        }

        private static bool IsExactKnot(float val, float[] knots)
        {
            for (int i = 0; i < knots.Length; i++)
            {
                if (Mathf.Abs(val - knots[i]) < 0.001f) return true;
            }
            return false;
        }

        private static void InsertUniqueKnot(List<float> list, float val)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (Mathf.Abs(list[i] - val) < 0.001f) return;
            }
            list.Add(val);
        }

        /// <summary>
        /// Generates 6 spatial sector meshes (3x2 layout around the map) for clean frustum culling,
        /// skipping interior playable cells deeper than the 3.6m tucked overlap skirt.
        /// </summary>
        public static Mesh[] GenerateVistaTerrainSectorMeshes(float[] xs, float[] zs)
        {
            int nx = xs.Length;
            int nz = zs.Length;

            var gridPos = new Vector3[nx * nz];
            var gridSignDist = new float[nx * nz];
            var gridInDisc = new bool[nx * nz];

            for (int iz = 0; iz < nz; iz++)
            {
                float z = zs[iz];
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = xs[ix];
                    int idx = iz * nx + ix;
                    float dOut = SignedDistanceOutsidePlayable(x, z);
                    gridSignDist[idx] = dOut;
                    gridInDisc[idx] = IsInsideHorizonDisc(x, z, padding: 28f);

                    float y = (dOut > -22.0f && gridInDisc[idx]) ? EvalVistaHeight(x, z) : -10f;
                    gridPos[idx] = new Vector3(x, y, z);
                }
            }

            // Compute smooth grid normals across all active vertices so sector borders have zero normal seams!
            var gridNormals = new Vector3[nx * nz];
            for (int iz = 0; iz < nz; iz++)
            {
                int izD = Mathf.Max(0, iz - 1);
                int izU = Mathf.Min(nz - 1, iz + 1);
                float dz = Mathf.Max(0.5f, zs[izU] - zs[izD]);

                for (int ix = 0; ix < nx; ix++)
                {
                    int idx = iz * nx + ix;
                    if (gridSignDist[idx] <= -8.0f || !gridInDisc[idx])
                    {
                        gridNormals[idx] = Vector3.up;
                        continue;
                    }

                    int ixL = Mathf.Max(0, ix - 1);
                    int ixR = Mathf.Min(nx - 1, ix + 1);
                    float dx = Mathf.Max(0.5f, xs[ixR] - xs[ixL]);

                    float hL = gridPos[iz * nx + ixL].y;
                    float hR = gridPos[iz * nx + ixR].y;
                    float hD = gridPos[izD * nx + ix].y;
                    float hU = gridPos[izU * nx + ix].y;

                    Vector3 n = new Vector3((hL - hR) / dx, 1.0f, (hD - hU) / dz).normalized;
                    gridNormals[idx] = n;
                }
            }

            // 6 sectors: 2 columns in X (split at X = 50) x 3 rows in Z (splits at Z = -180 and Z = +10)
            const int sectorCount = 6;
            var sectorVerts = new List<Vector3>[sectorCount];
            var sectorNorms = new List<Vector3>[sectorCount];
            var sectorUvs = new List<Vector2>[sectorCount];
            var sectorCols = new List<Color>[sectorCount];
            var sectorTris = new List<int>[sectorCount];
            var sectorVertMap = new Dictionary<int, int>[sectorCount];

            for (int s = 0; s < sectorCount; s++)
            {
                sectorVerts[s] = new List<Vector3>(6000);
                sectorNorms[s] = new List<Vector3>(6000);
                sectorUvs[s] = new List<Vector2>(6000);
                sectorCols[s] = new List<Color>(6000);
                sectorTris[s] = new List<int>(18000);
                sectorVertMap[s] = new Dictionary<int, int>(6000);
            }

            int GetOrAddSectorVert(int s, int globalIdx)
            {
                if (sectorVertMap[s].TryGetValue(globalIdx, out int localIdx))
                    return localIdx;

                localIdx = sectorVerts[s].Count;
                Vector3 p = gridPos[globalIdx];
                Vector3 n = gridNormals[globalIdx];
                sectorVerts[s].Add(p);
                sectorNorms[s].Add(n);
                sectorUvs[s].Add(new Vector2(p.x * 0.10f, p.z * 0.10f));
                sectorCols[s].Add(EvalVistaSplatAndBiomeColor(p.x, p.z, p.y, n));
                sectorVertMap[s][globalIdx] = localIdx;
                return localIdx;
            }

            for (int iz = 0; iz < nz - 1; iz++)
            {
                float midZ = 0.5f * (zs[iz] + zs[iz + 1]);
                int row = (midZ < -290f) ? 0 : (midZ < 10f ? 1 : 2);

                for (int ix = 0; ix < nx - 1; ix++)
                {
                    int i00 = iz * nx + ix;
                    int i10 = i00 + 1;
                    int i01 = (iz + 1) * nx + ix;
                    int i11 = i01 + 1;

                    // Skip cells completely deep inside playable terrain (keep cells touching dOut > -3.55m skirt!)
                    float maxD = Mathf.Max(
                        Mathf.Max(gridSignDist[i00], gridSignDist[i10]),
                        Mathf.Max(gridSignDist[i01], gridSignDist[i11]));
                    if (maxD < -0.05f)
                        continue;

                    // Skip cells completely outside the outer horizon disc
                    if (!gridInDisc[i00] && !gridInDisc[i10] && !gridInDisc[i01] && !gridInDisc[i11])
                        continue;

                    float midX = 0.5f * (xs[ix] + xs[ix + 1]);
                    int col = (midX < -90f) ? 0 : 1;
                    int sector = row * 2 + col;

                    int v00 = GetOrAddSectorVert(sector, i00);
                    int v10 = GetOrAddSectorVert(sector, i10);
                    int v01 = GetOrAddSectorVert(sector, i01);
                    int v11 = GetOrAddSectorVert(sector, i11);

                    // Left-handed +Y upward winding: (x,z) -> (x,z+dz) -> (x+dx,z+dz)
                    sectorTris[sector].Add(v00);
                    sectorTris[sector].Add(v01);
                    sectorTris[sector].Add(v11);

                    sectorTris[sector].Add(v00);
                    sectorTris[sector].Add(v11);
                    sectorTris[sector].Add(v10);
                }
            }

            string[] sectorNames =
            {
                "DistantVista_Terrain_NE_StormEast",
                "DistantVista_Terrain_NW_StormPeaks",
                "DistantVista_Terrain_East_RavineHills",
                "DistantVista_Terrain_West_RiverCanyon",
                "DistantVista_Terrain_SE_ForestRange",
                "DistantVista_Terrain_SW_LakeFjordRange",
            };

            var meshes = new Mesh[sectorCount];
            for (int s = 0; s < sectorCount; s++)
            {
                var m = new Mesh
                {
                    name = sectorNames[s],
                    indexFormat = sectorVerts[s].Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                };
                m.SetVertices(sectorVerts[s]);
                m.SetNormals(sectorNorms[s]);
                m.SetUVs(0, sectorUvs[s]);
                m.SetColors(sectorCols[s]);
                m.SetTriangles(sectorTris[s], 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
                meshes[s] = m;
            }
            return meshes;
        }
    }
}
