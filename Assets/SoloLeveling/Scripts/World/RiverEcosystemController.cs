using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SoloLeveling.World
{
    /// <summary>
    /// Populates StarterVillage's river and SW lake with living aquatic details:
    ///   - Schools of swimming 3D fish (silver trout, golden koi-carp, emerald minnows) with articulated wagging tails,
    ///     realistic upstream station-holding in river currents, shoal cruising in lake coves, and periodic parabolic
    ///     surface leaps that spawn concentric expanding water-ripple rings.
    ///   - Floating notched water-lily pads with ivory-rose lotus blossoms bobbing gently in calm coves & eddies.
    ///   - Iridescent cyan & amber dragonflies hovering and darting above the water surface.
    ///   - Downstream-drifting river surface wisps & watermill paddle-wheel splash rings.
    /// All visual meshes have zero colliders so combat, projectiles, and camera raycasts are completely unaffected.
    /// </summary>
    public class RiverEcosystemController : MonoBehaviour
    {
        public const float WaterLevelY = -1.45f;
        private const float SimulationRadius = 74f;

        // Full Unity (X, Z) river centerline flowing from Zone 1 gorge (+242, -53) through Village toward (-142, +2)
        private static readonly Vector2[] RiverCenterlineXZ =
        {
            new Vector2( 242.0f, -53.0f),
            new Vector2( 202.0f, -45.5f),
            new Vector2( 168.0f, -39.5f),
            new Vector2( 142.0f, -36.0f), // Zone 1 border
            new Vector2( 102.0f, -40.5f),
            new Vector2(  72.0f, -46.5f),
            new Vector2(  42.0f, -58.0f), // Dragon Skeleton Bridge
            new Vector2(  15.0f, -63.5f), // Northern Blacksmith Bend
            new Vector2( -10.0f, -55.0f),
            new Vector2( -29.5f, -35.5f), // NE Stone Arch Bridge
            new Vector2( -56.0f, -22.0f),
            new Vector2( -96.0f, -10.0f),
            new Vector2(-142.0f,   2.0f),
        };

        private struct FishAgent
        {
            public Transform root;
            public Transform tail;
            public float baseScale;
            public float depthOffset;
            public float orbitRadiusX;
            public float orbitRadiusZ;
            public float orbitSpeed;
            public float phase;
            public float tailFreq;
            public float stationOffsetAlong;
            public float stationOffsetAcross;
            public bool holdsInCurrent;

            // Leap state
            public bool isJumping;
            public float jumpElapsed;
            public float jumpDuration;
            public float jumpPeakHeight;
            public Vector3 jumpStartPos;
            public Vector3 jumpEndPos;
        }

        private class FishSchool
        {
            public Vector3 anchorXZ;
            public Vector2 downstreamDir;
            public bool isRiver;
            public float poolRadius;
            public float nextJumpTimer;
            public readonly List<FishAgent> fishes = new List<FishAgent>();
        }

        private struct LilyPadVisual
        {
            public Transform transform;
            public Vector3 basePos;
            public float baseYaw;
            public float bobPhase;
            public float tiltAmp;
        }

        private struct DragonflyAgent
        {
            public Transform root;
            public Transform wingPairL;
            public Transform wingPairR;
            public Vector3 homeCenter;
            public Vector3 currentPos;
            public Vector3 targetPos;
            public float hoverTimer;
            public float dartSpeed;
            public float wingPhase;
        }

        private struct ExpandingRipple
        {
            public Transform transform;
            public MeshRenderer renderer;
            public float elapsed;
            public float duration;
            public float startRadius;
            public float maxRadius;
        }

        private struct DriftingFoamWisp
        {
            public Transform transform;
            public float progressT; // 0..1 along visible river span
            public float lateralOffset;
            public float speedT;
            public float baseScale;
            public float bobPhase;
        }

        private static bool _hookedSceneLoad;
        private static Mesh _fishBodyMesh;
        private static Mesh _fishTailMesh;
        private static Mesh _lilyPadMesh;
        private static Mesh _lotusFlowerMesh;
        private static Mesh _rippleRingMesh;
        private static Mesh _dragonflyBodyMesh;
        private static Mesh _dragonflyWingMesh;
        private static Mesh _wispDiscMesh;

        private static Material _koiGoldMat;
        private static Material _troutSilverMat;
        private static Material _minnowEmeraldMat;
        private static Material _lilyPadMat;
        private static Material _lotusPetalMat;
        private static Material _dragonflyCyanMat;
        private static Material _dragonflyAmberMat;
        private static Material _dragonflyWingMat;
        private static Material _rippleSharedMat;
        private static Material _wispFoamMat;

        private readonly List<FishSchool> _schools = new List<FishSchool>();
        private readonly List<LilyPadVisual> _lilyPads = new List<LilyPadVisual>();
        private readonly List<DragonflyAgent> _dragonflies = new List<DragonflyAgent>();
        private readonly List<ExpandingRipple> _activeRipples = new List<ExpandingRipple>();
        private readonly Queue<ExpandingRipple> _ripplePool = new Queue<ExpandingRipple>();
        private readonly List<DriftingFoamWisp> _driftingWisps = new List<DriftingFoamWisp>();

        private Transform _rippleContainer;
        private Transform _playerTransform;
        private Camera _mainCam;
        private float _ambientNibbleTimer = 0.8f;
        private float _watermillChurnTimer = 0.25f;
        private MaterialPropertyBlock _rippleMpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _hookedSceneLoad = false;
            _fishBodyMesh = null;
            _fishTailMesh = null;
            _lilyPadMesh = null;
            _lotusFlowerMesh = null;
            _rippleRingMesh = null;
            _dragonflyBodyMesh = null;
            _dragonflyWingMesh = null;
            _wispDiscMesh = null;
            _koiGoldMat = null;
            _troutSilverMat = null;
            _minnowEmeraldMat = null;
            _lilyPadMat = null;
            _lotusPetalMat = null;
            _dragonflyCyanMat = null;
            _dragonflyAmberMat = null;
            _dragonflyWingMat = null;
            _rippleSharedMat = null;
            _wispFoamMat = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            if (!_hookedSceneLoad)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                _hookedSceneLoad = true;
            }
            TrySpawnForScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TrySpawnForScene(scene);
        }

        private static void TrySpawnForScene(Scene scene)
        {
            if (scene.name != "StarterVillage") return;
            if (FindAnyObjectByType<RiverEcosystemController>() != null) return;

            var go = new GameObject("RiverAndLakeEcosystem");
            go.AddComponent<RiverEcosystemController>();
        }

        private void Awake()
        {
            _rippleMpb = new MaterialPropertyBlock();
            EnsureProceduralMeshesAndMaterials();

            _rippleContainer = new GameObject("WaterSurfaceRipples").transform;
            _rippleContainer.SetParent(transform, false);

            BuildFishSchools();
            BuildLilyPadClusters();
            BuildDragonflies();
            BuildDownstreamDriftingWisps();
        }

        private void Start()
        {
            RefreshTargets();
        }

        private void RefreshTargets()
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_playerTransform == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) _playerTransform = p.transform;
            }
        }

        private void Update()
        {
            RefreshTargets();
            Vector3 observerPos = _playerTransform != null
                ? _playerTransform.position
                : (_mainCam != null ? _mainCam.transform.position : Vector3.zero);

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float t = Time.time;

            UpdateFishSchools(observerPos, t, dt);
            UpdateLilyPads(observerPos, t);
            UpdateDragonflies(observerPos, t, dt);
            UpdateDriftingWisps(observerPos, t, dt);
            UpdateAmbientRipplesAndWatermill(observerPos, dt);
        }

        // -------------------------------------------------------------------
        // 1. FISH SCHOOLS (SWIMMING, STATION-HOLDING IN CURRENT & LEAPING)
        // -------------------------------------------------------------------
        private void BuildFishSchools()
        {
            Transform schoolsRoot = new GameObject("FishSchools").transform;
            schoolsRoot.SetParent(transform, false);

            // Curated, subtle river & lake viewing spots (~21 fish total): (x, z, count, radius, isRiver)
            (float x, float z, int count, float radius, bool isRiver)[] spots =
            {
                // Dragon Skeleton Bridge (small natural groups on both sides)
                ( 33.5f, -60.2f, 3, 3.0f, true),
                ( 50.5f, -54.2f, 3, 3.2f, true),

                // Northern Blacksmith River Bend & NE Stone Arch Bridge
                ( 14.5f, -63.2f, 2, 3.0f, true),
                (-23.2f, -41.2f, 2, 2.4f, true),

                // Zone 1 Storm Hills River Crossing
                (144.0f, -36.4f, 3, 3.4f, true),

                // SW Lakeside Wooden Fishing Pier & Watermill Cove
                ( 29.8f,  55.2f, 3, 3.6f, false),
                ( 35.8f,  50.0f, 2, 2.8f, false),
                ( 13.0f,  48.2f, 3, 3.2f, false),
            };

            var rng = new System.Random(7331);

            for (int s = 0; s < spots.Length; s++)
            {
                var sp = spots[s];
                Vector2 safeCenter = EnsureDeepWaterXZ(new Vector2(sp.x, sp.z), sp.isRiver, minDepth: 0.85f);
                Vector2 flowDir = sp.isRiver ? EvaluateRiverDownstreamDir(safeCenter) : new Vector2(0.7f, 0.7f).normalized;

                var school = new FishSchool
                {
                    anchorXZ = new Vector3(safeCenter.x, WaterLevelY, safeCenter.y),
                    downstreamDir = flowDir,
                    isRiver = sp.isRiver,
                    poolRadius = sp.radius,
                    nextJumpTimer = 1.8f + (float)rng.NextDouble() * 4.5f,
                };

                Transform schoolTf = new GameObject($"School_{s}_{(sp.isRiver ? "River" : "Lake")}").transform;
                schoolTf.SetParent(schoolsRoot, false);
                schoolTf.position = school.anchorXZ;

                for (int i = 0; i < sp.count; i++)
                {
                    // Mix vibrant Golden Koi, Silver Trout & Emerald Minnows
                    int speciesRoll = (s + i * 2) % 5;
                    Material fishMat = speciesRoll == 0 || speciesRoll == 3
                        ? _koiGoldMat
                        : (speciesRoll == 1 || speciesRoll == 4 ? _troutSilverMat : _minnowEmeraldMat);

                    float scale = 0.20f + (float)rng.NextDouble() * 0.11f;
                    if (fishMat == _koiGoldMat) scale *= 1.10f;

                    var fishGo = new GameObject($"Fish_{i}");
                    fishGo.transform.SetParent(schoolTf, false);
                    var bodyMf = fishGo.AddComponent<MeshFilter>();
                    bodyMf.sharedMesh = _fishBodyMesh;
                    var bodyMr = fishGo.AddComponent<MeshRenderer>();
                    bodyMr.sharedMaterial = fishMat;
                    bodyMr.shadowCastingMode = ShadowCastingMode.Off;
                    bodyMr.receiveShadows = false;

                    var tailGo = new GameObject("TailFin");
                    tailGo.transform.SetParent(fishGo.transform, false);
                    tailGo.transform.localPosition = new Vector3(0f, 0f, -0.44f);
                    var tailMf = tailGo.AddComponent<MeshFilter>();
                    tailMf.sharedMesh = _fishTailMesh;
                    var tailMr = tailGo.AddComponent<MeshRenderer>();
                    tailMr.sharedMaterial = fishMat;
                    tailMr.shadowCastingMode = ShadowCastingMode.Off;
                    tailMr.receiveShadows = false;

                    fishGo.transform.localScale = Vector3.one * scale;

                    bool holdCurrent = sp.isRiver && (i % 3 != 2);
                    var agent = new FishAgent
                    {
                        root = fishGo.transform,
                        tail = tailGo.transform,
                        baseScale = scale,
                        depthOffset = 0.18f + (float)rng.NextDouble() * 0.28f,
                        orbitRadiusX = (0.45f + (float)rng.NextDouble() * 0.55f) * sp.radius,
                        orbitRadiusZ = (0.35f + (float)rng.NextDouble() * 0.50f) * sp.radius,
                        orbitSpeed = (0.48f + (float)rng.NextDouble() * 0.44f) * (rng.Next(2) == 0 ? 1f : -1f),
                        phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                        tailFreq = 8.5f + (float)rng.NextDouble() * 4.5f,
                        stationOffsetAlong = ((float)rng.NextDouble() * 2f - 1f) * sp.radius * 0.80f,
                        stationOffsetAcross = ((float)rng.NextDouble() * 2f - 1f) * sp.radius * 0.62f,
                        holdsInCurrent = holdCurrent,
                    };

                    school.fishes.Add(agent);
                }

                _schools.Add(school);
            }
        }

        private void UpdateFishSchools(Vector3 observerPos, float t, float dt)
        {
            const float simRadSq = SimulationRadius * SimulationRadius;

            for (int s = 0; s < _schools.Count; s++)
            {
                FishSchool school = _schools[s];
                float dx = school.anchorXZ.x - observerPos.x;
                float dz = school.anchorXZ.z - observerPos.z;
                float distSq = dx * dx + dz * dz;
                if (distSq > simRadSq) continue;

                // Startle slightly faster when player stands very close to the water edge or pier
                float scareBoost = distSq < 25f ? 1.55f : 1.0f;

                Vector3 along3 = new Vector3(school.downstreamDir.x, 0f, school.downstreamDir.y);
                Vector3 across3 = new Vector3(-school.downstreamDir.y, 0f, school.downstreamDir.x);

                // Periodic playful fish leap!
                school.nextJumpTimer -= dt;
                if (school.nextJumpTimer <= 0f && school.fishes.Count > 0)
                {
                    school.nextJumpTimer = Random.Range(5.5f, 11.0f);
                    int pick = Random.Range(0, school.fishes.Count);
                    FishAgent jumper = school.fishes[pick];
                    if (!jumper.isJumping)
                    {
                        Vector3 startPos = jumper.root.position;
                        startPos.y = WaterLevelY - 0.06f;
                        Vector3 jumpDir = school.isRiver
                            ? (-along3 + across3 * Random.Range(-0.35f, 0.35f)).normalized
                            : new Vector3(Mathf.Cos(Random.Range(0f, 6.28f)), 0f, Mathf.Sin(Random.Range(0f, 6.28f)));
                        float jumpDist = Random.Range(1.05f, 1.75f);
                        Vector3 endCandidate = startPos + jumpDir * jumpDist;
                        if (WorldHeightField.GetHeight(endCandidate.x, endCandidate.z) < WaterLevelY - 0.50f)
                        {
                            jumper.isJumping = true;
                            jumper.jumpElapsed = 0f;
                            jumper.jumpDuration = Random.Range(0.62f, 0.82f);
                            jumper.jumpPeakHeight = Random.Range(0.38f, 0.64f);
                            jumper.jumpStartPos = startPos;
                            jumper.jumpEndPos = endCandidate;
                            school.fishes[pick] = jumper;

                            SpawnWaterRipple(new Vector3(startPos.x, WaterLevelY + 0.018f, startPos.z), 0.14f, 1.25f, 1.15f);
                        }
                    }
                }

                for (int i = 0; i < school.fishes.Count; i++)
                {
                    FishAgent f = school.fishes[i];

                    if (f.isJumping)
                    {
                        f.jumpElapsed += dt;
                        float u = Mathf.Clamp01(f.jumpElapsed / f.jumpDuration);
                        Vector3 horiz = Vector3.Lerp(f.jumpStartPos, f.jumpEndPos, u);
                        float arcY = 4f * u * (1f - u) * f.jumpPeakHeight;
                        Vector3 pos = new Vector3(horiz.x, WaterLevelY - 0.06f + arcY, horiz.z);

                        // Velocity derivative for realistic pitch nose-up -> nose-down arc!
                        Vector3 vel = (f.jumpEndPos - f.jumpStartPos) / f.jumpDuration;
                        vel.y = (4f * (1f - 2f * u) * f.jumpPeakHeight) / f.jumpDuration;
                        if (vel.sqrMagnitude > 0.001f)
                        {
                            f.root.rotation = Quaternion.LookRotation(vel.normalized, Vector3.up)
                                              * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 24f + f.phase) * 14f);
                        }
                        f.root.position = pos;
                        f.tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 28f + f.phase) * 32f, 0f);

                        if (u >= 1f)
                        {
                            f.isJumping = false;
                            SpawnWaterRipple(new Vector3(f.jumpEndPos.x, WaterLevelY + 0.018f, f.jumpEndPos.z), 0.16f, 1.45f, 1.30f);
                            SpawnWaterRipple(new Vector3(f.jumpEndPos.x, WaterLevelY + 0.018f, f.jumpEndPos.z), 0.08f, 0.85f, 0.85f);
                        }

                        school.fishes[i] = f;
                        continue;
                    }

                    Vector3 desiredPos;
                    Vector3 desiredFwd;

                    if (f.holdsInCurrent)
                    {
                        // Hold station facing UPSTREAM (-along3) into the river current, darting & weaving naturally!
                        float surge = Mathf.Sin(t * (1.15f * scareBoost) + f.phase) * 0.85f
                                    + 0.35f * Mathf.Sin(t * 2.7f + f.phase * 1.7f);
                        float sway = Mathf.Sin(t * 1.45f + f.phase * 1.3f) * 0.52f;

                        float alongOff = f.stationOffsetAlong - surge * 0.55f;
                        float acrossOff = f.stationOffsetAcross + sway;
                        desiredPos = school.anchorXZ + along3 * alongOff + across3 * acrossOff;

                        float swayVel = Mathf.Cos(t * 1.45f + f.phase * 1.3f) * 0.32f;
                        desiredFwd = (-along3 + across3 * swayVel).normalized;
                    }
                    else
                    {
                        // Smooth figure-8 / elliptical shoal cruising
                        float ang = t * f.orbitSpeed * scareBoost + f.phase;
                        float ox = Mathf.Cos(ang) * f.orbitRadiusX;
                        float oz = Mathf.Sin(ang) * f.orbitRadiusZ + 0.25f * Mathf.Sin(ang * 2f) * f.orbitRadiusZ;
                        desiredPos = school.anchorXZ + along3 * ox + across3 * oz;

                        float vx = -Mathf.Sin(ang) * f.orbitRadiusX * f.orbitSpeed;
                        float vz = (Mathf.Cos(ang) * f.orbitRadiusZ + 0.5f * Mathf.Cos(ang * 2f) * f.orbitRadiusZ) * f.orbitSpeed;
                        Vector3 tangent = along3 * vx + across3 * vz;
                        desiredFwd = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : -along3;
                    }

                    // Keep fish safely underwater and clear of shallow sloped riverbanks
                    float bedY = WorldHeightField.GetHeight(desiredPos.x, desiredPos.z);
                    if (bedY > WaterLevelY - 0.38f)
                    {
                        desiredPos = Vector3.Lerp(desiredPos, school.anchorXZ, 0.65f);
                        bedY = WorldHeightField.GetHeight(desiredPos.x, desiredPos.z);
                    }

                    float bobY = Mathf.Sin(t * 1.8f + f.phase) * 0.04f;
                    float targetY = WaterLevelY - f.depthOffset + bobY;
                    targetY = Mathf.Clamp(targetY, bedY + 0.16f, WaterLevelY - 0.14f);
                    desiredPos.y = targetY;

                    f.root.position = desiredPos;

                    // Subtle body counter-yaw + lively tail propulsion wag
                    float wag = Mathf.Sin(t * f.tailFreq * scareBoost + f.phase);
                    if (desiredFwd.sqrMagnitude > 0.001f)
                    {
                        f.root.rotation = Quaternion.LookRotation(desiredFwd, Vector3.up)
                                          * Quaternion.Euler(0f, -wag * 6.5f, wag * 3.0f);
                    }
                    f.tail.localRotation = Quaternion.Euler(0f, wag * 26f, 0f);
                }
            }
        }

        // -------------------------------------------------------------------
        // 2. FLOATING WATER-LILY PADS & LOTUS BLOSSOMS
        // -------------------------------------------------------------------
        private void BuildLilyPadClusters()
        {
            Transform lilyRoot = new GameObject("WaterLilyClusters").transform;
            lilyRoot.SetParent(transform, false);

            // Calm lake coves around Wooden Pier & Watermill + sheltered riverbank eddies
            (float x, float z, int count, float spread, bool isRiver)[] clusters =
            {
                ( 24.2f,  46.8f, 9, 2.8f, false), // West side of Wooden Fishing Pier
                ( 36.8f,  47.2f, 9, 2.9f, false), // East side of Wooden Fishing Pier
                ( 16.5f,  45.5f, 8, 2.7f, false), // Watermill east cove
                (  7.2f,  45.8f, 7, 2.4f, false), // Watermill west cove
                ( 45.0f,  44.5f, 7, 2.5f, false), // Fisherman Cottage shore bay
                ( 32.5f, -51.0f, 6, 1.9f, true),  // Sheltered south eddy near Dragon Bridge
                ( 51.0f, -47.0f, 6, 1.9f, true),  // Sheltered eddy downstream of Dragon Bridge
                (-21.2f, -35.8f, 5, 1.7f, true),  // Calm bank pocket near NE Stone Arch Bridge
            };

            var rng = new System.Random(9104);

            for (int c = 0; c < clusters.Length; c++)
            {
                var cl = clusters[c];
                for (int i = 0; i < cl.count; i++)
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float rad = Mathf.Sqrt((float)rng.NextDouble()) * cl.spread;
                    float px = cl.x + Mathf.Cos(ang) * rad;
                    float pz = cl.z + Mathf.Sin(ang) * rad;

                    float groundY = WorldHeightField.GetHeight(px, pz);
                    float depth = WaterLevelY - groundY;
                    if (depth < 0.25f || depth > 3.1f)
                    {
                        Vector2 nudged = EnsureDeepWaterXZ(new Vector2(px, pz), cl.isRiver, minDepth: 0.40f);
                        px = nudged.x;
                        pz = nudged.y;
                        groundY = WorldHeightField.GetHeight(px, pz);
                        if (WaterLevelY - groundY < 0.22f) continue;
                    }

                    float padScale = 0.34f + (float)rng.NextDouble() * 0.28f;
                    float yaw = (float)rng.NextDouble() * 360f;

                    var padGo = new GameObject($"LilyPad_{c}_{i}");
                    padGo.transform.SetParent(lilyRoot, false);
                    Vector3 basePos = new Vector3(px, WaterLevelY + 0.014f + (i % 3) * 0.003f, pz);
                    padGo.transform.position = basePos;
                    padGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    padGo.transform.localScale = new Vector3(padScale, padScale, padScale);

                    var mf = padGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = _lilyPadMesh;
                    var mr = padGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = _lilyPadMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;

                    // ~38% of lily pads carry a blooming ivory-pink water-lily flower
                    if (rng.NextDouble() < 0.38)
                    {
                        var flGo = new GameObject("LotusFlower");
                        flGo.transform.SetParent(padGo.transform, false);
                        flGo.transform.localPosition = new Vector3(0.08f, 0.03f, 0.05f);
                        flGo.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                        flGo.transform.localScale = Vector3.one * 0.46f;
                        var fMf = flGo.AddComponent<MeshFilter>();
                        fMf.sharedMesh = _lotusFlowerMesh;
                        var fMr = flGo.AddComponent<MeshRenderer>();
                        fMr.sharedMaterial = _lotusPetalMat;
                        fMr.shadowCastingMode = ShadowCastingMode.Off;
                    }

                    _lilyPads.Add(new LilyPadVisual
                    {
                        transform = padGo.transform,
                        basePos = basePos,
                        baseYaw = yaw,
                        bobPhase = (float)rng.NextDouble() * Mathf.PI * 2f,
                        tiltAmp = 2.2f + (float)rng.NextDouble() * 2.0f,
                    });
                }
            }
        }

        private void UpdateLilyPads(Vector3 observerPos, float t)
        {
            const float simRadSq = SimulationRadius * SimulationRadius;
            for (int i = 0; i < _lilyPads.Count; i++)
            {
                LilyPadVisual lp = _lilyPads[i];
                float dx = lp.basePos.x - observerPos.x;
                float dz = lp.basePos.z - observerPos.z;
                if (dx * dx + dz * dz > simRadSq) continue;

                float bob = Mathf.Sin(t * 1.65f + lp.bobPhase) * 0.016f;
                float pitch = Mathf.Sin(t * 1.35f + lp.bobPhase) * lp.tiltAmp;
                float roll = Mathf.Cos(t * 1.50f + lp.bobPhase * 0.8f) * lp.tiltAmp;
                float yawSway = Mathf.Sin(t * 0.55f + lp.bobPhase) * 4.5f;

                lp.transform.position = new Vector3(lp.basePos.x, lp.basePos.y + bob, lp.basePos.z);
                lp.transform.rotation = Quaternion.Euler(pitch, lp.baseYaw + yawSway, roll);
            }
        }

        // -------------------------------------------------------------------
        // 3. IRIDESCENT RIVER DRAGONFLIES ("LIBELULE")
        // -------------------------------------------------------------------
        private void BuildDragonflies()
        {
            Transform dfRoot = new GameObject("RiverDragonflies").transform;
            dfRoot.SetParent(transform, false);

            Vector3[] habitats =
            {
                new Vector3( 33.5f, WaterLevelY + 0.45f, -54.0f), // Dragon Bridge village shore
                new Vector3( 49.0f, WaterLevelY + 0.48f, -50.5f), // Dragon Bridge downstream shore
                new Vector3( 14.5f, WaterLevelY + 0.46f, -59.5f), // Blacksmith river bend
                new Vector3(-24.0f, WaterLevelY + 0.42f, -38.5f), // NE Stone Arch Bridge
                new Vector3( 27.5f, WaterLevelY + 0.45f,  49.0f), // Lakeside Wooden Fishing Pier W
                new Vector3( 33.8f, WaterLevelY + 0.48f,  52.5f), // Lakeside Wooden Fishing Pier E
                new Vector3( 14.0f, WaterLevelY + 0.46f,  45.8f), // Watermill Cove
                new Vector3(140.0f, WaterLevelY + 0.48f, -35.5f), // Zone 1 River Crossing
            };

            var rng = new System.Random(5512);
            for (int h = 0; h < habitats.Length; h++)
            {
                int pairCount = h < 6 ? 2 : 3;
                for (int k = 0; k < pairCount; k++)
                {
                    bool isCyan = ((h + k) % 3) != 0;
                    Material bodyMat = isCyan ? _dragonflyCyanMat : _dragonflyAmberMat;

                    var dfGo = new GameObject($"Dragonfly_{h}_{k}");
                    dfGo.transform.SetParent(dfRoot, false);
                    var bMf = dfGo.AddComponent<MeshFilter>();
                    bMf.sharedMesh = _dragonflyBodyMesh;
                    var bMr = dfGo.AddComponent<MeshRenderer>();
                    bMr.sharedMaterial = bodyMat;
                    bMr.shadowCastingMode = ShadowCastingMode.Off;

                    var wingL = CreateDragonflyWing(dfGo.transform, "WingsL", isLeft: true);
                    var wingR = CreateDragonflyWing(dfGo.transform, "WingsR", isLeft: false);

                    dfGo.transform.localScale = Vector3.one * (0.85f + (float)rng.NextDouble() * 0.30f);

                    Vector3 start = habitats[h] + new Vector3(
                        ((float)rng.NextDouble() * 2f - 1f) * 2.5f,
                        (float)rng.NextDouble() * 0.35f,
                        ((float)rng.NextDouble() * 2f - 1f) * 2.5f);
                    dfGo.transform.position = start;

                    _dragonflies.Add(new DragonflyAgent
                    {
                        root = dfGo.transform,
                        wingPairL = wingL,
                        wingPairR = wingR,
                        homeCenter = habitats[h],
                        currentPos = start,
                        targetPos = start,
                        hoverTimer = 0.2f + (float)rng.NextDouble() * 1.4f,
                        dartSpeed = 4.2f + (float)rng.NextDouble() * 2.4f,
                        wingPhase = (float)rng.NextDouble() * 10f,
                    });
                }
            }
        }

        private static Transform CreateDragonflyWing(Transform parent, string name, bool isLeft)
        {
            var wGo = new GameObject(name);
            wGo.transform.SetParent(parent, false);
            wGo.transform.localPosition = new Vector3(0f, 0.015f, 0.04f);
            if (isLeft) wGo.transform.localScale = new Vector3(-1f, 1f, 1f);
            var mf = wGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _dragonflyWingMesh;
            var mr = wGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _dragonflyWingMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return wGo.transform;
        }

        private void UpdateDragonflies(Vector3 observerPos, float t, float dt)
        {
            const float simRadSq = 62f * 62f;

            for (int i = 0; i < _dragonflies.Count; i++)
            {
                DragonflyAgent df = _dragonflies[i];
                float dx = df.homeCenter.x - observerPos.x;
                float dz = df.homeCenter.z - observerPos.z;
                if (dx * dx + dz * dz > simRadSq) continue;

                df.hoverTimer -= dt;
                if (df.hoverTimer <= 0f)
                {
                    df.hoverTimer = Random.Range(0.75f, 2.15f);
                    Vector2 rnd = Random.insideUnitCircle * 3.6f;
                    df.targetPos = df.homeCenter + new Vector3(rnd.x, Random.Range(-0.18f, 0.42f), rnd.y);
                }

                Vector3 toTarget = df.targetPos - df.currentPos;
                float dist = toTarget.magnitude;
                if (dist > 0.04f)
                {
                    Vector3 step = Vector3.MoveTowards(df.currentPos, df.targetPos, df.dartSpeed * dt);
                    Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z);
                    if (flatDir.sqrMagnitude > 0.001f)
                    {
                        df.root.rotation = Quaternion.Slerp(
                            df.root.rotation,
                            Quaternion.LookRotation(flatDir.normalized, Vector3.up),
                            14f * dt);
                    }
                    df.currentPos = step;
                }

                float microHover = Mathf.Sin(t * 11f + df.wingPhase) * 0.022f;
                df.root.position = df.currentPos + new Vector3(0f, microHover, 0f);

                // Rapid 38 Hz iridescent wing flutter
                float flap = Mathf.Sin(t * 240f + df.wingPhase) * 28f;
                df.wingPairL.localRotation = Quaternion.Euler(0f, 0f, flap);
                df.wingPairR.localRotation = Quaternion.Euler(0f, 0f, flap);

                _dragonflies[i] = df;
            }
        }

        // -------------------------------------------------------------------
        // 4. DOWNSTREAM DRIFTING RIVER CURRENT WISPS & EXPANDING RIPPLE RINGS
        // -------------------------------------------------------------------
        private void BuildDownstreamDriftingWisps()
        {
            Transform wispsRoot = new GameObject("DownstreamCurrentWisps").transform;
            wispsRoot.SetParent(transform, false);

            var rng = new System.Random(3199);
            const int wispCount = 24;

            for (int i = 0; i < wispCount; i++)
            {
                var wGo = new GameObject($"CurrentWisp_{i}");
                wGo.transform.SetParent(wispsRoot, false);
                var mf = wGo.AddComponent<MeshFilter>();
                mf.sharedMesh = _wispDiscMesh;
                var mr = wGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _wispFoamMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                float sc = 0.14f + (float)rng.NextDouble() * 0.20f;
                wGo.transform.localScale = new Vector3(sc * 0.65f, 1f, sc * 2.35f);

                _driftingWisps.Add(new DriftingFoamWisp
                {
                    transform = wGo.transform,
                    progressT = (float)i / wispCount + (float)rng.NextDouble() * 0.025f,
                    lateralOffset = ((float)rng.NextDouble() * 2f - 1f) * 3.2f,
                    speedT = 0.0085f + (float)rng.NextDouble() * 0.0035f, // ~3.2 m/s downstream along 380m river!
                    baseScale = sc,
                    bobPhase = (float)rng.NextDouble() * 6.28f,
                });
            }
        }

        private void UpdateDriftingWisps(Vector3 observerPos, float t, float dt)
        {
            for (int i = 0; i < _driftingWisps.Count; i++)
            {
                DriftingFoamWisp w = _driftingWisps[i];
                w.progressT += w.speedT * dt;
                if (w.progressT > 1f) w.progressT -= 1f;

                SampleRiverPolylineByT(w.progressT, out Vector2 centerXZ, out Vector2 tangentXZ);
                Vector2 acrossXZ = new Vector2(-tangentXZ.y, tangentXZ.x);

                // Wide gorge upstream (progressT < 0.48), narrower brook downstream (progressT > 0.82)
                float widthScale = Mathf.Lerp(1.15f, 0.48f, Mathf.SmoothStep(0.48f, 0.82f, w.progressT));
                float sway = Mathf.Sin(t * 0.9f + w.bobPhase) * 0.45f;
                Vector2 posXZ = centerXZ + acrossXZ * (w.lateralOffset * widthScale + sway);

                float dx = posXZ.x - observerPos.x;
                float dz = posXZ.y - observerPos.z;
                if (dx * dx + dz * dz <= 90f * 90f)
                {
                    w.transform.position = new Vector3(posXZ.x, WaterLevelY + 0.016f, posXZ.y);
                    w.transform.rotation = Quaternion.LookRotation(new Vector3(tangentXZ.x, 0f, tangentXZ.y), Vector3.up);
                }

                _driftingWisps[i] = w;
            }
        }

        private void UpdateAmbientRipplesAndWatermill(Vector3 observerPos, float dt)
        {
            // Ambient fish surface-nibble rings
            _ambientNibbleTimer -= dt;
            if (_ambientNibbleTimer <= 0f && _schools.Count > 0)
            {
                _ambientNibbleTimer = Random.Range(0.55f, 1.25f);
                FishSchool school = _schools[Random.Range(0, _schools.Count)];
                if ((school.anchorXZ - observerPos).sqrMagnitude <= SimulationRadius * SimulationRadius)
                {
                    Vector2 off = Random.insideUnitCircle * (school.poolRadius * 0.75f);
                    Vector3 pt = new Vector3(school.anchorXZ.x + off.x, WaterLevelY + 0.017f, school.anchorXZ.z + off.y);
                    if (WorldHeightField.GetHeight(pt.x, pt.z) < WaterLevelY - 0.35f)
                    {
                        SpawnWaterRipple(pt, 0.09f, Random.Range(0.68f, 1.12f), Random.Range(0.95f, 1.35f));
                    }
                }
            }

            // Watermill Paddle-Wheel splash rings at (9.4, -1.43, 42.2) in Unity
            Vector3 millWheelSplash = new Vector3(9.4f, WaterLevelY + 0.020f, 42.2f);
            if ((millWheelSplash - observerPos).sqrMagnitude <= 68f * 68f)
            {
                _watermillChurnTimer -= dt;
                if (_watermillChurnTimer <= 0f)
                {
                    _watermillChurnTimer = Random.Range(0.32f, 0.52f);
                    Vector2 jitter = Random.insideUnitCircle * 0.85f;
                    SpawnWaterRipple(
                        millWheelSplash + new Vector3(jitter.x, 0f, jitter.y),
                        0.28f,
                        Random.Range(1.55f, 2.35f),
                        Random.Range(1.10f, 1.50f));
                }
            }

            // Animate & recycle active expanding water ripple rings
            for (int i = _activeRipples.Count - 1; i >= 0; i--)
            {
                ExpandingRipple r = _activeRipples[i];
                r.elapsed += dt;
                float u = Mathf.Clamp01(r.elapsed / r.duration);
                if (u >= 1f)
                {
                    r.transform.gameObject.SetActive(false);
                    _ripplePool.Enqueue(r);
                    _activeRipples.RemoveAt(i);
                    continue;
                }

                float radius = Mathf.Lerp(r.startRadius, r.maxRadius, 1f - (1f - u) * (1f - u));
                r.transform.localScale = new Vector3(radius, 1f, radius);

                float alpha = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.65f) * 0.52f;
                Color col = new Color(0.82f, 0.96f, 0.98f, alpha);
                _rippleMpb.SetColor(BaseColorId, col);
                _rippleMpb.SetColor(LegacyColorId, col);
                r.renderer.SetPropertyBlock(_rippleMpb);

                _activeRipples[i] = r;
            }
        }

        private void SpawnWaterRipple(Vector3 worldPos, float startRadius, float maxRadius, float duration)
        {
            if (_activeRipples.Count >= 48) return;

            ExpandingRipple r;
            if (_ripplePool.Count > 0)
            {
                r = _ripplePool.Dequeue();
                r.transform.gameObject.SetActive(true);
            }
            else
            {
                var go = new GameObject("WaterRippleRing");
                go.transform.SetParent(_rippleContainer, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _rippleRingMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _rippleSharedMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                r = new ExpandingRipple { transform = go.transform, renderer = mr };
            }

            r.elapsed = 0f;
            r.duration = Mathf.Max(0.25f, duration);
            r.startRadius = startRadius;
            r.maxRadius = maxRadius;
            r.transform.position = worldPos;
            r.transform.localScale = new Vector3(startRadius, 1f, startRadius);
            _activeRipples.Add(r);
        }

        // -------------------------------------------------------------------
        // RIVER TOPOLOGY HELPERS
        // -------------------------------------------------------------------
        public static Vector2 EvaluateRiverDownstreamDir(Vector2 posXZ)
        {
            Vector2 weighted = Vector2.zero;
            for (int i = 0; i < RiverCenterlineXZ.Length - 1; i++)
            {
                Vector2 a = RiverCenterlineXZ[i];
                Vector2 b = RiverCenterlineXZ[i + 1];
                Vector2 v = b - a;
                float lenSq = Mathf.Max(v.sqrMagnitude, 1e-4f);
                float t = Mathf.Clamp01(Vector2.Dot(posXZ - a, v) / lenSq);
                float dist = Vector2.Distance(posXZ, a + v * t);
                float w = Mathf.Exp(-dist * 0.135f);
                weighted += v.normalized * w;
            }
            return weighted.sqrMagnitude > 1e-6f ? weighted.normalized : new Vector2(-0.95f, 0.31f);
        }

        private static void SampleRiverPolylineByT(float normalizedT, out Vector2 posXZ, out Vector2 dirXZ)
        {
            float totalLen = 0f;
            for (int i = 0; i < RiverCenterlineXZ.Length - 1; i++)
                totalLen += Vector2.Distance(RiverCenterlineXZ[i], RiverCenterlineXZ[i + 1]);

            float targetDist = Mathf.Clamp01(normalizedT) * totalLen;
            float acc = 0f;
            for (int i = 0; i < RiverCenterlineXZ.Length - 1; i++)
            {
                Vector2 a = RiverCenterlineXZ[i];
                Vector2 b = RiverCenterlineXZ[i + 1];
                float segLen = Vector2.Distance(a, b);
                if (acc + segLen >= targetDist || i == RiverCenterlineXZ.Length - 2)
                {
                    float u = segLen > 1e-4f ? Mathf.Clamp01((targetDist - acc) / segLen) : 0f;
                    posXZ = Vector2.Lerp(a, b, u);
                    dirXZ = (b - a).normalized;
                    return;
                }
                acc += segLen;
            }
            posXZ = RiverCenterlineXZ[0];
            dirXZ = Vector2.right;
        }

        private static Vector2 EnsureDeepWaterXZ(Vector2 candidate, bool isRiver, float minDepth)
        {
            float groundY = WorldHeightField.GetHeight(candidate.x, candidate.y);
            if (WaterLevelY - groundY >= minDepth) return candidate;

            if (isRiver)
            {
                // Project onto nearest point along river centerline
                float bestDist = float.MaxValue;
                Vector2 bestProj = candidate;
                for (int i = 0; i < RiverCenterlineXZ.Length - 1; i++)
                {
                    Vector2 a = RiverCenterlineXZ[i];
                    Vector2 b = RiverCenterlineXZ[i + 1];
                    Vector2 v = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(candidate - a, v) / Mathf.Max(v.sqrMagnitude, 1e-4f));
                    Vector2 proj = a + v * t;
                    float d = Vector2.Distance(candidate, proj);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestProj = proj;
                    }
                }
                return Vector2.Lerp(candidate, bestProj, 0.72f);
            }

            // Nudge toward SW Lake center (+56, +88) in Unity coordinates
            Vector2 lakeCenter = new Vector2(56.0f, 88.0f);
            for (int step = 1; step <= 5; step++)
            {
                Vector2 test = Vector2.Lerp(candidate, lakeCenter, step * 0.14f);
                if (WaterLevelY - WorldHeightField.GetHeight(test.x, test.y) >= minDepth)
                    return test;
            }
            return candidate;
        }

        // -------------------------------------------------------------------
        // PROCEDURAL MESHES & MATERIALS (ZERO COLLIDERS)
        // -------------------------------------------------------------------
        private static void EnsureProceduralMeshesAndMaterials()
        {
            if (_fishBodyMesh == null) _fishBodyMesh = CreateFishBodyMesh();
            if (_fishTailMesh == null) _fishTailMesh = CreateFishTailMesh();
            if (_lilyPadMesh == null) _lilyPadMesh = CreateNotchedLilyPadMesh();
            if (_lotusFlowerMesh == null) _lotusFlowerMesh = CreateLotusFlowerMesh();
            if (_rippleRingMesh == null) _rippleRingMesh = CreateRippleRingMesh();
            if (_dragonflyBodyMesh == null) _dragonflyBodyMesh = CreateDragonflyBodyMesh();
            if (_dragonflyWingMesh == null) _dragonflyWingMesh = CreateDragonflyWingMesh();
            if (_wispDiscMesh == null) _wispDiscMesh = CreateSoftOvalDiscMesh();

            if (_koiGoldMat == null)
                _koiGoldMat = CreateOpaqueLitMat("Fish_GoldenKoi", new Color(0.96f, 0.46f, 0.12f), 0.10f, 0.85f, new Color(0.18f, 0.07f, 0.01f));
            if (_troutSilverMat == null)
                _troutSilverMat = CreateOpaqueLitMat("Fish_SilverTrout", new Color(0.70f, 0.85f, 0.94f), 0.40f, 0.88f, new Color(0.08f, 0.14f, 0.18f));
            if (_minnowEmeraldMat == null)
                _minnowEmeraldMat = CreateOpaqueLitMat("Fish_EmeraldMinnow", new Color(0.28f, 0.80f, 0.60f), 0.18f, 0.85f, new Color(0.04f, 0.14f, 0.10f));

            if (_lilyPadMat == null)
                _lilyPadMat = CreateOpaqueLitMat("WaterLilyPad", new Color(0.20f, 0.50f, 0.22f), 0.04f, 0.58f);
            if (_lotusPetalMat == null)
                _lotusPetalMat = CreateOpaqueLitMat("WaterLotusPetal", new Color(0.98f, 0.84f, 0.88f), 0.02f, 0.52f, new Color(0.16f, 0.11f, 0.13f));

            if (_dragonflyCyanMat == null)
                _dragonflyCyanMat = CreateOpaqueLitMat("DragonflyCyan", new Color(0.16f, 0.86f, 0.96f), 0.55f, 0.90f, new Color(0.06f, 0.28f, 0.34f));
            if (_dragonflyAmberMat == null)
                _dragonflyAmberMat = CreateOpaqueLitMat("DragonflyAmber", new Color(0.98f, 0.64f, 0.16f), 0.45f, 0.88f, new Color(0.26f, 0.14f, 0.02f));

            if (_dragonflyWingMat == null)
                _dragonflyWingMat = CreateTransparentUnlitMat("DragonflyWing", new Color(0.84f, 0.96f, 1.00f, 0.36f));
            if (_rippleSharedMat == null)
                _rippleSharedMat = CreateTransparentUnlitMat("WaterSurfaceRipple", new Color(0.82f, 0.96f, 0.98f, 0.45f));
            if (_wispFoamMat == null)
                _wispFoamMat = CreateTransparentUnlitMat("RiverCurrentWisp", new Color(0.80f, 0.93f, 0.96f, 0.22f));
        }

        private static Material CreateOpaqueLitMat(string name, Color albedo, float metallic, float smoothness, Color? emission = null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            var mat = new Material(sh) { name = name };
            mat.color = albedo;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided for fins & petals
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
            return mat;
        }

        private static Material CreateTransparentUnlitMat(string name, Color color)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = name };
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + 15;
            return mat;
        }

        private static Mesh CreateFishBodyMesh()
        {
            // Streamlined spindle along Z (+0.52 snout -> -0.45 tail peduncle) + dorsal & pectoral fins
            float[] zStations = { 0.52f, 0.36f, 0.14f, -0.14f, -0.45f };
            float[] rxStations = { 0.015f, 0.135f, 0.165f, 0.115f, 0.032f };
            float[] ryStations = { 0.020f, 0.165f, 0.210f, 0.145f, 0.048f };
            const int radialSegs = 8;

            var verts = new List<Vector3>();
            var tris = new List<int>();

            for (int s = 0; s < zStations.Length; s++)
            {
                for (int r = 0; r < radialSegs; r++)
                {
                    float ang = (r / (float)radialSegs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(ang) * rxStations[s], Mathf.Sin(ang) * ryStations[s], zStations[s]));
                }
            }

            for (int s = 0; s < zStations.Length - 1; s++)
            {
                int row0 = s * radialSegs;
                int row1 = (s + 1) * radialSegs;
                for (int r = 0; r < radialSegs; r++)
                {
                    int rn = (r + 1) % radialSegs;
                    int a = row0 + r;
                    int b = row0 + rn;
                    int c = row1 + r;
                    int d = row1 + rn;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            // Swept Dorsal Fin on top
            int dfBase = verts.Count;
            verts.Add(new Vector3(0f, 0.17f, 0.18f));
            verts.Add(new Vector3(0f, 0.35f, -0.05f));
            verts.Add(new Vector3(0f, 0.12f, -0.22f));
            tris.Add(dfBase); tris.Add(dfBase + 1); tris.Add(dfBase + 2);

            // Left & Right Pectoral Fins
            for (int side = -1; side <= 1; side += 2)
            {
                int pf = verts.Count;
                verts.Add(new Vector3(side * 0.12f, -0.04f, 0.22f));
                verts.Add(new Vector3(side * 0.34f, -0.10f, 0.02f));
                verts.Add(new Vector3(side * 0.11f, -0.06f, 0.04f));
                if (side > 0) { tris.Add(pf); tris.Add(pf + 1); tris.Add(pf + 2); }
                else { tris.Add(pf); tris.Add(pf + 2); tris.Add(pf + 1); }
            }

            var mesh = new Mesh { name = "ProceduralFishBody" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateFishTailMesh()
        {
            // Crescent forked caudal fin hinged at (0, 0, 0) extending backward to Z = -0.38
            var verts = new Vector3[]
            {
                new Vector3(0f,  0.04f,  0.02f),
                new Vector3(0f, -0.04f,  0.02f),
                new Vector3(0f,  0.25f, -0.36f),
                new Vector3(0f,  0.00f, -0.19f),
                new Vector3(0f, -0.25f, -0.36f),
            };
            var tris = new int[]
            {
                0, 2, 3,
                0, 3, 1,
                1, 3, 4,
            };
            var mesh = new Mesh { name = "ProceduralFishTail" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateNotchedLilyPadMesh()
        {
            const int slices = 16;
            const float startAng = 0.28f; // V-notch cut out of leaf
            const float endAng = Mathf.PI * 2f - 0.28f;

            var verts = new Vector3[slices + 2];
            var tris = new int[slices * 3];
            verts[0] = new Vector3(0f, 0.005f, 0f);

            for (int i = 0; i <= slices; i++)
            {
                float ang = Mathf.Lerp(startAng, endAng, i / (float)slices);
                float r = 1.0f + 0.04f * Mathf.Sin(ang * 5f);
                verts[i + 1] = new Vector3(Mathf.Cos(ang) * r, 0.014f * (i % 2), Mathf.Sin(ang) * r);
            }

            for (int i = 0; i < slices; i++)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 2;
                tris[i * 3 + 2] = i + 1;
            }

            var mesh = new Mesh { name = "ProceduralLilyPad" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateLotusFlowerMesh()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int petals = 7;

            for (int ring = 0; ring < 2; ring++)
            {
                float tiltY = ring == 0 ? 0.24f : 0.42f;
                float outR = ring == 0 ? 0.56f : 0.36f;
                float rotOff = ring * (Mathf.PI / petals);

                for (int p = 0; p < petals; p++)
                {
                    float a = (p / (float)petals) * Mathf.PI * 2f + rotOff;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 side = new Vector3(-dir.z, 0f, dir.x) * 0.14f;

                    int b = verts.Count;
                    verts.Add(new Vector3(0f, 0.02f, 0f));
                    verts.Add(dir * (outR * 0.55f) + side + Vector3.up * (tiltY * 0.55f));
                    verts.Add(dir * outR + Vector3.up * tiltY);
                    verts.Add(dir * (outR * 0.55f) - side + Vector3.up * (tiltY * 0.55f));

                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                }
            }

            var mesh = new Mesh { name = "ProceduralLotusFlower" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateRippleRingMesh()
        {
            const int segs = 24;
            const float innerR = 0.84f;
            const float outerR = 1.00f;

            var verts = new Vector3[segs * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float cs = Mathf.Cos(a);
                float sn = Mathf.Sin(a);
                verts[i * 2] = new Vector3(cs * innerR, 0f, sn * innerR);
                verts[i * 2 + 1] = new Vector3(cs * outerR, 0f, sn * outerR);
            }

            for (int i = 0; i < segs; i++)
            {
                int n = (i + 1) % segs;
                int i0 = i * 2;
                int i1 = i * 2 + 1;
                int n0 = n * 2;
                int n1 = n * 2 + 1;

                int t = i * 6;
                tris[t] = i0; tris[t + 1] = n1; tris[t + 2] = i1;
                tris[t + 3] = i0; tris[t + 4] = n0; tris[t + 5] = n1;
            }

            var mesh = new Mesh { name = "ProceduralRippleRing" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateDragonflyBodyMesh()
        {
            // Slender thorax + needle tail abdomen along Z (+0.11 head -> -0.24 tail)
            var verts = new Vector3[]
            {
                new Vector3( 0.000f,  0.022f,  0.12f),
                new Vector3( 0.026f,  0.000f,  0.04f),
                new Vector3(-0.026f,  0.000f,  0.04f),
                new Vector3( 0.000f, -0.020f,  0.04f),
                new Vector3( 0.000f,  0.008f, -0.25f),
            };
            var tris = new int[]
            {
                0, 1, 2,
                0, 3, 1,
                0, 2, 3,
                1, 4, 2,
                3, 4, 1,
                2, 4, 3,
            };
            var mesh = new Mesh { name = "ProceduralDragonflyBody" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateDragonflyWingMesh()
        {
            // Forewing + hindwing extending along +X (mirrored via localScale.x = -1 for left side)
            var verts = new Vector3[]
            {
                new Vector3(0.01f, 0f,  0.03f),
                new Vector3(0.24f, 0f,  0.07f),
                new Vector3(0.23f, 0f,  0.00f),
                new Vector3(0.01f, 0f, -0.02f),
                new Vector3(0.20f, 0f, -0.03f),
                new Vector3(0.18f, 0f, -0.09f),
            };
            var tris = new int[]
            {
                0, 1, 2,
                3, 4, 5,
            };
            var mesh = new Mesh { name = "ProceduralDragonflyWings" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateSoftOvalDiscMesh()
        {
            const int segs = 10;
            var verts = new Vector3[segs + 1];
            var tris = new int[segs * 3];
            verts[0] = Vector3.zero;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
            }
            for (int i = 0; i < segs; i++)
            {
                int n = (i + 1) % segs;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = n + 1;
                tris[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "ProceduralCurrentWispDisc" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
