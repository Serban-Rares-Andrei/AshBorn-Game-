using System.Collections;
using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Inventory;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoloLeveling.World
{
    /// <summary>
    /// Controls the Blender-sculpted spooky Witch's Hut ("Cabanuta de Vrajitoare"), its animated rigged door,
    /// and the Cabin Ambush Mini-Cutscene:
    ///   1. Door starts wide open (Door_Open_Idle), luring the player inside toward the glowing cauldron.
    ///   2. Stepping through the doorway triggers a Blender-sculpted Supernatural Wind Gust (Witch_Wind_Gust)
    ///      that blasts the player backward out into the yard while the cabin door violently SLAMS SHUT
    ///      (Door_Slam_Close) and seals with an arcane rune lock so nobody can enter!
    ///   3. Plays a punchy mini-cutscene: Mysterious Dark Smoke (Witch_Mysterious_Smoke) erupts in front of
    ///      the slammed door, parting like curtains as Morwenna, Vrăjitoarea Cabanei materializes (Witch_Appear_FromSmoke),
    ///      then smoothly returns camera & control to the player to begin the battle.
    ///   4. Defeating Morwenna shatters the arcane seal and swings the cabin door back open (Door_Unlock_Open),
    ///      unlocking the indoor cauldron's Witch's Portal Emerald (mat_witch_emerald)!
    /// </summary>
    public class WitchHut : MonoBehaviour
    {
        public static readonly List<WitchHut> ActiveHuts = new List<WitchHut>();

        [Header("Ambush & Cutscene Prefabs (auto-loaded from Resources/Prefabs if empty)")]
        public GameObject animatedDoorPrefab;
        public GameObject windGustPrefab;
        public GameObject mysteriousSmokePrefab;
        public GameObject witchMiniBossPrefab;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveHuts.Clear();
            _cachedLaughClip = null;
            _runtimeMaterials.Clear();
        }

        private static AudioClip _cachedLaughClip;
        private static readonly Dictionary<string, Material> _runtimeMaterials = new Dictionary<string, Material>();

        private Transform _meshRoot;
        private Transform _indoorCauldron;
        private Transform _outdoorCauldron;
        private Light _cauldronLight;
        private Light _lanternLight;
        private Light _ritualLight;
        private AudioSource _audioSource;

        // Animated Cabin Door & Lock Barrier
        private GameObject _doorInstance;
        private Animator _doorAnimator;
        private GameObject _doorArcaneSeal;
        private BoxCollider _doorwayLockCollider;
        private float _floorTopWorldY;
        private float _doorwayLocalZ = 2.98f;
        private float _hingeLocalX = -1.06f;

        private Vector3 _chestLocalPos;
        private bool _initialized;
        private bool _emeraldClaimed;
        private bool _showingCauldronPrompt;

        // Ambush & Boss Gate State
        private bool _ambushTriggered;
        private bool _isCutscenePlaying;
        private bool _isDoorLocked;
        private bool _witchDefeated;
        private bool _isDuelIsolated;
        private bool _hookedPlayerDeath;
        private WitchMiniBossEnemy _spawnedWitch;
        private Coroutine _ambushCoroutine;
        private GameObject _activeWindVfx;
        private GameObject _activeSmokeVfx;
        private readonly List<GameObject> _suppressedEnemies = new List<GameObject>();

        private const float CauldronInteractRadius = 3.25f;
        private static readonly int HashDoorSlamClose = Animator.StringToHash("SlamClose");
        private static readonly int HashDoorUnlockOpen = Animator.StringToHash("UnlockOpen");
        private static readonly int HashDoorIsLocked = Animator.StringToHash("IsLocked");

        private void OnEnable()
        {
            if (!ActiveHuts.Contains(this))
                ActiveHuts.Add(this);
        }

        private void OnDisable()
        {
            ActiveHuts.Remove(this);
        }

        private void OnDestroy()
        {
            if (_spawnedWitch != null)
                _spawnedWitch.OnWitchDefeated -= HandleWitchDefeated;

            if (_hookedPlayerDeath && HunterStats.Instance != null)
            {
                HunterStats.Instance.OnPlayerRespawned -= HandlePlayerDiedDuringAmbush;
                _hookedPlayerDeath = false;
            }

            RestoreAllOtherMonstersAfterDuel(isVictory: false);
        }

        private void EnsurePlayerDeathHook()
        {
            if (_hookedPlayerDeath || HunterStats.Instance == null) return;
            HunterStats.Instance.OnPlayerRespawned += HandlePlayerDiedDuringAmbush;
            _hookedPlayerDeath = true;
        }

        private void Awake()
        {
            InitializeRuntimeOrEditor(isEditorSetup: false);
        }

        public static WitchHut SpawnHut(Vector3 worldPos, Vector3? faceTargetWorld = null, Transform parent = null)
        {
            float terrainY = WorldHeightField.GetHeight(worldPos.x, worldPos.z);
            worldPos.y = terrainY - 0.04f;

            var go = new GameObject("Witch_Hut");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            if (faceTargetWorld.HasValue)
            {
                Vector3 toTarget = faceTargetWorld.Value - worldPos;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.01f)
                    go.transform.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            }

            var hut = go.AddComponent<WitchHut>();
            hut.InitializeRuntimeOrEditor(isEditorSetup: false);
            return hut;
        }

        public void InitializeInEditor(Texture2D woodAlbedo = null, Texture2D stoneAlbedo = null, Texture2D stoneNormal = null)
        {
            _initialized = false;
            InitializeRuntimeOrEditor(isEditorSetup: true, woodAlbedo, stoneAlbedo, stoneNormal);
        }

        public void GetInteriorChestPlacement(out Vector3 worldPos, out float worldYawDeg)
        {
            if (!_initialized)
                InitializeRuntimeOrEditor(isEditorSetup: !Application.isPlaying);

            worldPos = transform.TransformPoint(_chestLocalPos);
            worldPos.y = _floorTopWorldY;
            worldYawDeg = transform.eulerAngles.y;
        }

        private void InitializeRuntimeOrEditor(
            bool isEditorSetup,
            Texture2D woodAlbedo = null,
            Texture2D stoneAlbedo = null,
            Texture2D stoneNormal = null)
        {
            if (_initialized && !isEditorSetup) return;
            _initialized = true;

            LoadAmbushPrefabsIfNeeded();

            Transform existingModel = transform.Find("WitchHutModel");
            if (existingModel != null)
            {
                _meshRoot = existingModel;
            }
            else if (transform.childCount > 0 && FindChildByPrefix(transform, "FloorPlanks") != null)
            {
                Transform fp = FindChildByPrefix(transform, "FloorPlanks");
                _meshRoot = fp.parent == transform ? transform : fp.parent;
            }
            else
            {
                GameObject prefab = Resources.Load<GameObject>("LootMeshes/Witch_Hut");
                if (prefab != null)
                {
                    _meshRoot = Instantiate(prefab, transform).transform;
                    _meshRoot.name = "WitchHutModel";
                    _meshRoot.localPosition = Vector3.zero;
                }
            }

            if (_meshRoot != null)
            {
                if (_meshRoot != transform)
                    AlignModelUprightAndForward();
                HideLegacyStaticDoorMeshes();
                ApplyDarkFantasyMaterials(woodAlbedo, stoneAlbedo, stoneNormal);
                GroundExteriorYardProps();
                SetupCollidersLightsAndAnchors();
                SetupAnimatedDoorAndBlocker();
                if (Application.isPlaying)
                    SetupSpookyParticles();
            }
            else
            {
                _floorTopWorldY = transform.position.y + 0.28f;
                _chestLocalPos = new Vector3(0.25f, 0.28f, -1.75f);
            }

            SetupAudio();
        }

        private void LoadAmbushPrefabsIfNeeded()
        {
            if (animatedDoorPrefab == null)
                animatedDoorPrefab = Resources.Load<GameObject>("Prefabs/Witch_Hut_Door");
            if (windGustPrefab == null)
                windGustPrefab = Resources.Load<GameObject>("Prefabs/Witch_Wind_Gust");
            if (mysteriousSmokePrefab == null)
                mysteriousSmokePrefab = Resources.Load<GameObject>("Prefabs/Witch_Mysterious_Smoke");
            if (witchMiniBossPrefab == null)
                witchMiniBossPrefab = Resources.Load<GameObject>("Prefabs/Witch_MiniBoss");
        }

        private void HideLegacyStaticDoorMeshes()
        {
            if (_meshRoot == null) return;
            foreach (Transform t in _meshRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("OpenDoor") || t.name.StartsWith("DoorBand"))
                    t.gameObject.SetActive(false);
            }
        }

        private void AlignModelUprightAndForward()
        {
            if (_meshRoot == null) return;

            Transform floorPlanks = FindChildByPrefix(_meshRoot, "FloorPlanks");
            Transform ridgeBeam = FindChildByPrefix(_meshRoot, "RidgeBeam");
            Transform step1 = FindChildByPrefix(_meshRoot, "Step1");
            Transform backWall = FindChildByPrefix(_meshRoot, "WallBackWood");

            if (floorPlanks == null || ridgeBeam == null || step1 == null || backWall == null)
                return;

            Vector3 upLocal = transform.InverseTransformPoint(ridgeBeam.position) -
                              transform.InverseTransformPoint(floorPlanks.position);
            Vector3 fwdLocal = transform.InverseTransformPoint(step1.position) -
                               transform.InverseTransformPoint(backWall.position);

            if (upLocal.sqrMagnitude < 0.05f || fwdLocal.sqrMagnitude < 0.05f)
                return;

            upLocal.Normalize();
            fwdLocal = Vector3.ProjectOnPlane(fwdLocal, upLocal);
            if (fwdLocal.sqrMagnitude < 0.05f)
                return;
            fwdLocal.Normalize();

            Quaternion currentBasis = Quaternion.LookRotation(fwdLocal, upLocal);
            if (Quaternion.Angle(currentBasis, Quaternion.identity) > 0.25f)
            {
                _meshRoot.localRotation = Quaternion.Inverse(currentBasis) * _meshRoot.localRotation;
            }
        }

        private void GroundExteriorYardProps()
        {
            if (_meshRoot == null) return;
            foreach (Transform t in _meshRoot)
            {
                if (!t.name.StartsWith("YardProp_"))
                    continue;

                Vector3 wp = t.position;
                float groundY = WorldHeightField.GetHeight(wp.x, wp.z);
                t.position = new Vector3(wp.x, groundY - 0.04f, wp.z);
            }
        }

        private void SetupAnimatedDoorAndBlocker()
        {
            Transform postL = FindChildByPrefix(_meshRoot, "DoorPostL");
            Transform postR = FindChildByPrefix(_meshRoot, "DoorPostR");
            float floorLocalY = _floorTopWorldY - transform.position.y;

            if (postL != null && postR != null)
            {
                Vector3 locA = transform.InverseTransformPoint(postL.position);
                Vector3 locB = transform.InverseTransformPoint(postR.position);
                _hingeLocalX = Mathf.Min(locA.x, locB.x) + 0.04f;
                _doorwayLocalZ = (locA.z + locB.z) * 0.5f;
            }
            else
            {
                _hingeLocalX = -1.08f;
                _doorwayLocalZ = 2.98f;
            }

            // Spawn or reuse the rigged & animated Blender Cabin Door
            Transform existingDoor = transform.Find("CabinAnimatedDoor");
            if (existingDoor != null)
            {
                _doorInstance = existingDoor.gameObject;
            }
            else if (animatedDoorPrefab != null)
            {
                _doorInstance = Instantiate(animatedDoorPrefab, transform);
                _doorInstance.name = "CabinAnimatedDoor";
            }

            if (_doorInstance != null)
            {
                _doorInstance.transform.localPosition = new Vector3(_hingeLocalX, floorLocalY, _doorwayLocalZ);
                _doorInstance.transform.localRotation = Quaternion.identity;
                _doorInstance.transform.localScale = Vector3.one;

                _doorAnimator = _doorInstance.GetComponentInChildren<Animator>(true);
                Transform sealTf = FindChildExact(_doorInstance.transform, "Door_ArcaneSeal");
                _doorArcaneSeal = sealTf != null ? sealTf.gameObject : null;
                if (_doorArcaneSeal != null)
                    _doorArcaneSeal.SetActive(_isDoorLocked);
            }

            // Solid Doorway Blocker Collider (disabled while door is open; active while Witch is alive!)
            Transform blockerTf = transform.Find("CabinDoorLockCollider");
            if (blockerTf == null)
            {
                var bGo = new GameObject("CabinDoorLockCollider");
                bGo.transform.SetParent(transform, false);
                blockerTf = bGo.transform;
            }
            blockerTf.localPosition = new Vector3(0f, floorLocalY + 1.25f, _doorwayLocalZ);
            blockerTf.localRotation = Quaternion.identity;

            _doorwayLockCollider = blockerTf.GetComponent<BoxCollider>();
            if (_doorwayLockCollider == null) _doorwayLockCollider = blockerTf.gameObject.AddComponent<BoxCollider>();
            _doorwayLockCollider.center = Vector3.zero;
            _doorwayLockCollider.size = new Vector3(2.45f, 2.60f, 0.42f);
            _doorwayLockCollider.enabled = _isDoorLocked;
        }

        private void ApplyDarkFantasyMaterials(Texture2D woodAlbedo, Texture2D stoneAlbedo, Texture2D stoneNormal)
        {
            if (_meshRoot == null) return;

            foreach (MeshRenderer mr in _meshRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] mats = mr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name.StartsWith("WitchMat_"))
                        continue;

                    string matName = mats[i] != null ? mats[i].name : mr.gameObject.name;
                    Material darkMat = ResolveWitchMaterial(matName, mr.gameObject.name, woodAlbedo, stoneAlbedo, stoneNormal);
                    if (darkMat != null && mats[i] != darkMat)
                    {
                        mats[i] = darkMat;
                        changed = true;
                    }
                }
                if (changed)
                    mr.sharedMaterials = mats;
            }
        }

        public static string GetWitchMaterialKey(string srcMatName, string objName)
        {
            if (srcMatName.Contains("BrewGlow") || objName.Contains("Brew") || objName.Contains("HangOrb") || objName.Contains("CrateBottle2") || objName.Contains("WindowPane_L"))
                return "BrewGlow";
            if (srcMatName.Contains("VioletGlow") || objName.Contains("GableCharm") || objName.Contains("Ritual_Ring") || objName.Contains("Ritual_Center") || objName.Contains("FlaskViolet") || objName.Contains("WitchRugTrim") || objName.Contains("WindowPane_R") || objName.Contains("_Eye_") || (objName.Contains("Ritual_Candles") && objName.Contains("_Flame_")))
                return "VioletGlow";
            if (srcMatName.Contains("LanternGlow") || objName.Contains("LanternCore") || objName.Contains("Flame") || objName.Contains("Embers"))
                return "LanternGlow";
            if (srcMatName.Contains("CrimsonGlow") || objName.Contains("FlaskRed") || objName.Contains("Bottle1"))
                return "CrimsonGlow";
            if (srcMatName.Contains("SkullBone") || objName.Contains("Cranium") || objName.Contains("Jaw"))
                return "SkullBone";
            if (srcMatName.Contains("CandleWax") || objName.Contains("_Wax_"))
                return "CandleWax";
            if (srcMatName.Contains("BroomStraw") || objName.Contains("Brush"))
                return "BroomStraw";
            if (srcMatName.Contains("RitualCloth") || objName.Contains("WitchRug"))
                return "RitualCloth";
            if (srcMatName.Contains("ForgedIron") || objName.Contains("Cauldron") || objName.Contains("OutCauld") || objName.Contains("Finial") || objName.Contains("WindowBar") || objName.Contains("DoorBand") || objName.Contains("LanternCap") || objName.Contains("LanternChain") || objName.Contains("LanternBracket") || objName.Contains("ChimneyCap"))
                return "ForgedIron";
            if (srcMatName.Contains("RoofSlate") || objName.Contains("Roof") || objName.Contains("Shingle"))
                return "RoofSlate";
            if (srcMatName.Contains("MossStone") || objName.Contains("Foundation") || objName.Contains("Step") || objName.Contains("Stone") || objName.Contains("ChimneyBase") || objName.Contains("RockBase") || objName.Contains("Ritual_InnerDark"))
                return "MossStone";
            if (srcMatName.Contains("DarkPlank") || objName.Contains("Wall") || objName.Contains("FloorPlanks") || objName.Contains("Gable_") || objName.Contains("Handle"))
                return "DarkPlank";
            return "CharredWood";
        }

        public static Material BuildWitchMaterialInstance(
            string key,
            Shader shader,
            Texture2D woodAlbedo,
            Texture2D stoneAlbedo,
            Texture2D stoneNormal)
        {
            Material m = new Material(shader) { name = "WitchMat_" + key };

            switch (key)
            {
                case "BrewGlow":
                    m.SetColor("_BaseColor", new Color(0.14f, 0.90f, 0.34f));
                    m.SetFloat("_Smoothness", 0.72f);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(0.24f, 1.55f, 0.48f));
                    break;
                case "VioletGlow":
                    m.SetColor("_BaseColor", new Color(0.56f, 0.18f, 0.95f));
                    m.SetFloat("_Smoothness", 0.70f);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(0.95f, 0.28f, 1.65f));
                    break;
                case "LanternGlow":
                    m.SetColor("_BaseColor", new Color(1.0f, 0.62f, 0.18f));
                    m.SetFloat("_Smoothness", 0.75f);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(1.80f, 0.92f, 0.22f));
                    break;
                case "CrimsonGlow":
                    m.SetColor("_BaseColor", new Color(0.88f, 0.12f, 0.18f));
                    m.SetFloat("_Smoothness", 0.75f);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(1.45f, 0.14f, 0.22f));
                    break;
                case "SkullBone":
                    m.SetColor("_BaseColor", new Color(0.76f, 0.71f, 0.58f));
                    m.SetFloat("_Smoothness", 0.28f);
                    break;
                case "CandleWax":
                    m.SetColor("_BaseColor", new Color(0.86f, 0.80f, 0.66f));
                    m.SetFloat("_Smoothness", 0.38f);
                    break;
                case "BroomStraw":
                    m.SetColor("_BaseColor", new Color(0.45f, 0.35f, 0.18f));
                    m.SetFloat("_Smoothness", 0.12f);
                    break;
                case "RitualCloth":
                    m.SetColor("_BaseColor", new Color(0.32f, 0.06f, 0.14f));
                    m.SetFloat("_Smoothness", 0.12f);
                    break;
                case "ForgedIron":
                    m.SetColor("_BaseColor", new Color(0.15f, 0.16f, 0.19f));
                    m.SetFloat("_Metallic", 0.82f);
                    m.SetFloat("_Smoothness", 0.54f);
                    break;
                case "RoofSlate":
                    m.SetColor("_BaseColor", new Color(0.11f, 0.10f, 0.16f));
                    m.SetFloat("_Metallic", 0.08f);
                    m.SetFloat("_Smoothness", 0.32f);
                    if (stoneAlbedo != null) m.SetTexture("_BaseMap", stoneAlbedo);
                    if (stoneNormal != null)
                    {
                        m.EnableKeyword("_NORMALMAP");
                        m.SetTexture("_BumpMap", stoneNormal);
                    }
                    break;
                case "MossStone":
                    m.SetColor("_BaseColor", new Color(0.22f, 0.25f, 0.22f));
                    m.SetFloat("_Smoothness", 0.16f);
                    if (stoneAlbedo != null) m.SetTexture("_BaseMap", stoneAlbedo);
                    if (stoneNormal != null)
                    {
                        m.EnableKeyword("_NORMALMAP");
                        m.SetTexture("_BumpMap", stoneNormal);
                    }
                    break;
                case "DarkPlank":
                    m.SetColor("_BaseColor", new Color(0.19f, 0.13f, 0.10f));
                    m.SetFloat("_Smoothness", 0.22f);
                    if (woodAlbedo != null) m.SetTexture("_BaseMap", woodAlbedo);
                    break;
                default:
                    m.SetColor("_BaseColor", new Color(0.11f, 0.085f, 0.08f));
                    m.SetFloat("_Smoothness", 0.18f);
                    if (woodAlbedo != null) m.SetTexture("_BaseMap", woodAlbedo);
                    break;
            }

            return m;
        }

        private static Material ResolveWitchMaterial(
            string srcMatName,
            string objName,
            Texture2D woodAlbedo,
            Texture2D stoneAlbedo,
            Texture2D stoneNormal)
        {
            string key = GetWitchMaterialKey(srcMatName, objName);

            if (_runtimeMaterials.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = BuildWitchMaterialInstance(key, urp, woodAlbedo, stoneAlbedo, stoneNormal);
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _runtimeMaterials[key] = m;
            return m;
        }

        private void SetupCollidersLightsAndAnchors()
        {
            _floorTopWorldY = transform.position.y + 0.30f;
            _chestLocalPos = new Vector3(0.25f, 0.30f, -1.75f);

            Transform floorTransform = null;
            Transform backWallTransform = null;
            Transform cauldronTransform = null;
            Transform lanternTransform = null;
            Transform ritualTransform = null;

            foreach (MeshFilter mf in _meshRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.gameObject.name;

                if (n.StartsWith("FloorPlanks")) floorTransform = mf.transform;
                else if (n.StartsWith("WallBackWood")) backWallTransform = mf.transform;
                else if (n.StartsWith("CauldronBrew")) { cauldronTransform = mf.transform; _indoorCauldron = mf.transform; }
                else if (n.StartsWith("OutCauld_Brew")) _outdoorCauldron = mf.transform;
                else if (n.StartsWith("LanternCore")) lanternTransform = mf.transform;
                else if (n.StartsWith("Ritual_Center")) ritualTransform = mf.transform;

                bool needsCollider =
                    n.StartsWith("FoundationSkirt") ||
                    n.StartsWith("FloorPlanks") ||
                    n.StartsWith("Step1") ||
                    n.StartsWith("Step2") ||
                    n.StartsWith("WallBack") ||
                    n.StartsWith("WallSide") ||
                    n.StartsWith("WallFrontStone") ||
                    n.StartsWith("WallFrontWood") ||
                    n.StartsWith("DoorPost") ||
                    n.StartsWith("CornerPost") ||
                    n.StartsWith("CauldronPot") ||
                    n.StartsWith("OutCauld_Pot") ||
                    n.StartsWith("PotionCrate") ||
                    n.StartsWith("AlchemyTableTop") ||
                    n.EndsWith("_Post") ||
                    n.EndsWith("_TrunkBase");

                if (needsCollider && mf.sharedMesh != null)
                {
                    var bc = mf.gameObject.GetComponent<BoxCollider>();
                    if (bc == null) bc = mf.gameObject.AddComponent<BoxCollider>();
                    Bounds b = mf.sharedMesh.bounds;
                    bc.center = b.center;
                    bc.size = b.size;
                }
            }

            if (floorTransform != null)
            {
                var rend = floorTransform.GetComponent<Renderer>();
                if (rend != null)
                    _floorTopWorldY = rend.bounds.max.y;
            }

            if (backWallTransform != null)
            {
                Vector3 backLocal = transform.InverseTransformPoint(backWallTransform.position);
                _chestLocalPos = new Vector3(0.28f, _floorTopWorldY - transform.position.y, backLocal.z * 0.60f);
            }

            _cauldronLight = EnsurePointLight("CauldronGlowLight", cauldronTransform, Vector3.up * 0.55f, new Color(0.22f, 0.98f, 0.42f), 8.5f, 2.8f);
            _lanternLight = EnsurePointLight("LanternWarmLight", lanternTransform, Vector3.down * 0.14f, new Color(1.0f, 0.60f, 0.22f), 11.0f, 2.4f);
            _ritualLight = EnsurePointLight("RitualHexLight", ritualTransform, Vector3.up * 0.85f, new Color(0.68f, 0.26f, 1.0f), 9.5f, 2.2f);
        }

        private Light EnsurePointLight(string lightName, Transform anchor, Vector3 offset, Color color, float range, float intensity)
        {
            Transform existing = transform.Find(lightName);
            if (existing != null)
            {
                Light l = existing.GetComponent<Light>();
                if (l != null) return l;
            }
            if (anchor == null) return null;

            var go = new GameObject(lightName);
            go.transform.SetParent(transform, false);
            go.transform.position = anchor.position + offset;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        private void SetupSpookyParticles()
        {
            Transform outBrew = FindChildByPrefix(_meshRoot, "OutCauld_Brew");
            if (outBrew != null && transform.Find("OutdoorCauldronSpores") == null)
                SpawnSporeEmitter("OutdoorCauldronSpores", outBrew.position + Vector3.up * 0.12f, new Color(0.25f, 1.0f, 0.45f, 0.85f), 0.35f, 12f);

            Transform inBrew = FindChildByPrefix(_meshRoot, "CauldronBrew");
            if (inBrew != null && transform.Find("IndoorCauldronSpores") == null)
                SpawnSporeEmitter("IndoorCauldronSpores", inBrew.position + Vector3.up * 0.12f, new Color(0.25f, 1.0f, 0.45f, 0.85f), 0.35f, 10f);

            Transform chimney = FindChildByPrefix(_meshRoot, "ChimneyCap");
            if (chimney != null && transform.Find("ChimneyHexEmbers") == null)
                SpawnSporeEmitter("ChimneyHexEmbers", chimney.position + Vector3.up * 0.2f, new Color(0.66f, 0.32f, 1.0f, 0.72f), 0.55f, 9f);
        }

        private void SpawnSporeEmitter(string name, Vector3 worldPos, Color col, float radius, float rate)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = worldPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 2.0f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = col;
            main.maxParticles = 48;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;

            var colOverTime = ps.colorOverLifetime;
            colOverTime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(col, 0f), new GradientColorKey(col, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            colOverTime.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (sh != null)
            {
                var pm = new Material(sh) { hideFlags = HideFlags.DontUnloadUnusedAsset };
                pm.SetColor("_BaseColor", Color.white);
                psr.sharedMaterial = pm;
            }
        }

        private void SetupAudio()
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
                _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0.35f;
            _audioSource.minDistance = 4f;
            _audioSource.maxDistance = 30f;
            _audioSource.volume = 0.95f;

            if (_cachedLaughClip == null)
                _cachedLaughClip = Resources.Load<AudioClip>("Audio/witch_laugh");
        }

        private void Update()
        {
            if (_cauldronLight != null)
            {
                float baseInt = _emeraldClaimed ? 1.15f : 2.65f;
                _cauldronLight.intensity = baseInt + Mathf.Sin(Time.time * 4.2f) * 0.40f + Mathf.Sin(Time.time * 9.7f) * 0.18f;
            }

            if (_lanternLight != null)
                _lanternLight.intensity = 2.25f + Mathf.Sin(Time.time * 5.8f + 1.1f) * 0.25f;

            if (_ritualLight != null)
                _ritualLight.intensity = 2.05f + Mathf.Sin(Time.time * 3.1f + 0.5f) * 0.35f;

            HunterController hc = HunterController.Instance;
            Transform player = hc != null ? hc.transform : null;
            if (player == null) return;

            EnsurePlayerDeathHook();

            // Safety check if Witch was killed without firing event
            if (_ambushTriggered && !_witchDefeated && _spawnedWitch != null && _spawnedWitch.IsDead)
            {
                HandleWitchDefeated();
            }

            Vector3 local = transform.InverseTransformPoint(player.position);
            bool steppedInsideDoorway =
                Mathf.Abs(local.x) <= 2.30f &&
                local.z >= -2.75f &&
                local.z <= (_doorwayLocalZ - 0.32f) &&
                local.y >= -0.45f &&
                local.y <= 3.80f;

            // 1. Trigger Cabin Ambush the moment the player walks through the open cabin door!
            if (!_ambushTriggered && !_witchDefeated && !_isCutscenePlaying && steppedInsideDoorway)
            {
                _ambushCoroutine = StartCoroutine(CabinAmbushCutsceneRoutine(hc));
                return;
            }

            // 2. While the cabin door is locked & Witch is alive, never allow any blink/clip inside the cabin!
            if (_isDoorLocked && !_witchDefeated && !_isCutscenePlaying && steppedInsideDoorway)
            {
                PushPlayerOutsideLockedDoor(hc);
                return;
            }

            // 3. Indoor Cauldron Emerald Interaction (strictly locked until the Witch Mini-Boss is defeated!)
            UpdateCauldronInteraction(player);
        }

        private void PushPlayerOutsideLockedDoor(HunterController hc)
        {
            if (hc == null) return;
            var cc = hc.GetComponent<CharacterController>();
            Vector3 safeOutside = transform.TransformPoint(new Vector3(0f, 0.1f, _doorwayLocalZ + 1.35f));
            safeOutside.y = WorldHeightField.GetHeight(safeOutside.x, safeOutside.z) + 0.05f;
            if (cc != null) cc.enabled = false;
            hc.transform.position = safeOutside;
            if (cc != null) cc.enabled = true;
            HunterStats.Instance?.NotifySystem("Ușa cabanei este sigilată magic! Învinge-o pe Morwenna ca să intri!");
        }

        // =====================================================================
        // CABIN AMBUSH: BLENDER WIND BLAST + DOOR SLAM + SMOKE APPARITION CUTSCENE
        // =====================================================================
        private IEnumerator CabinAmbushCutsceneRoutine(HunterController hc)
        {
            _ambushTriggered = true;
            _isCutscenePlaying = true;
            EnsurePlayerDeathHook();
            ClearCauldronPromptIfNeeded();
            LoadAmbushPrefabsIfNeeded();

            // Isolate the Witch Duel: hide all other monsters & pause spawners until Morwenna or the player falls!
            SuppressAllOtherMonstersForWitchDuel();

            float floorLocalY = _floorTopWorldY - transform.position.y;
            Vector3 outwardDir = transform.forward.normalized;
            if (outwardDir.sqrMagnitude < 0.01f) outwardDir = Vector3.forward;

            Vector3 doorwayWorld = transform.TransformPoint(new Vector3(0f, floorLocalY, _doorwayLocalZ));
            Vector3 doorwayLookAt = doorwayWorld + Vector3.up * 1.35f;

            // STEP 1: Supernatural Blender Wind Gust erupts from inside doorway & hurls player backward!
            if (hc != null)
            {
                // Snap player cleanly onto doorway center corridor before blasting outward so they never snag on side walls!
                var cc = hc.GetComponent<CharacterController>();
                Vector3 playerLocal = transform.InverseTransformPoint(hc.transform.position);
                playerLocal.x = Mathf.Clamp(playerLocal.x, -0.55f, 0.55f);
                if (cc != null) cc.enabled = false;
                hc.transform.position = transform.TransformPoint(playerLocal);
                if (cc != null) cc.enabled = true;

                hc.SetCutsceneLock(true, doorwayLookAt);
                hc.LaunchWindKnockback(outwardDir * 20.5f, upwardPop: 4.8f, duration: 0.96f, faceWorldTarget: doorwayLookAt);
            }

            _activeWindVfx = SpawnBlenderWindGust(doorwayWorld - outwardDir * 0.35f, outwardDir);
            Color windEmerald = new Color(0.24f, 1.0f, 0.58f);
            CombatVFX.SpawnHitSparks(doorwayWorld + Vector3.up * 1.15f, windEmerald, 24);
            CombatVFX.SpawnShockwaveRing(doorwayWorld + Vector3.up * 0.9f, windEmerald, 3.4f, 0.36f);

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("swing", 0.14f);
            ThirdPersonCamera.Instance?.TriggerShake(0.13f, 0.36f);

            // Wide exterior side shot so you clearly see yourself blown out of the cabin by the swirling wind!
            Vector3 wideFocus = doorwayWorld + outwardDir * 3.0f + Vector3.up * 1.25f;
            Vector3 shot0Pos = doorwayWorld + outwardDir * 7.8f + transform.right * 4.4f + Vector3.up * 2.45f;
            float shot0Ground = WorldHeightField.GetHeight(shot0Pos.x, shot0Pos.z) + 0.75f;
            if (shot0Pos.y < shot0Ground) shot0Pos.y = shot0Ground;
            Quaternion shot0Rot = Quaternion.LookRotation((wideFocus - shot0Pos).normalized, Vector3.up);
            ThirdPersonCamera.Instance?.SetCutsceneCamera(shot0Pos, shot0Rot, fov: 50f, blendSpeed: 3.2f);

            HunterStats.Instance?.NotifySystem("O rafală blestemată te aruncă afară din cabană!");

            // Let the player clearly watch the wind vortex blow them out onto the yard (~0.82s)
            yield return new WaitForSeconds(0.82f);

            // STEP 2: Heavy Cabin Door violently SLAMS SHUT & seals with an Arcane Lock!
            _isDoorLocked = true;
            if (_doorwayLockCollider != null) _doorwayLockCollider.enabled = true;
            if (_doorAnimator != null)
            {
                _doorAnimator.ResetTrigger(HashDoorUnlockOpen);
                _doorAnimator.SetBool(HashDoorIsLocked, true);
                _doorAnimator.SetTrigger(HashDoorSlamClose);
            }

            Vector3 shot1Pos = doorwayWorld + outwardDir * 6.4f + transform.right * 1.75f + Vector3.up * 1.80f;
            float shot1Ground = WorldHeightField.GetHeight(shot1Pos.x, shot1Pos.z) + 0.65f;
            if (shot1Pos.y < shot1Ground) shot1Pos.y = shot1Ground;
            Quaternion shot1Rot = Quaternion.LookRotation((doorwayLookAt - shot1Pos).normalized, Vector3.up);
            ThirdPersonCamera.Instance?.SetCutsceneCamera(shot1Pos, shot1Rot, fov: 46f, blendSpeed: 2.3f);

            // Wait for frame 19 of 32-frame Door_Slam_Close (~0.79s) when the door smashes into the frame!
            yield return new WaitForSeconds(0.79f);

            if (_doorArcaneSeal != null) _doorArcaneSeal.SetActive(true);
            CombatVFX.SpawnShockwaveRing(doorwayWorld + Vector3.up * 1.2f, new Color(0.18f, 1.0f, 0.44f), 4.2f, 0.42f);
            CombatVFX.SpawnHitSparks(doorwayWorld + Vector3.up * 1.2f, new Color(0.58f, 0.22f, 1.0f), 20);
            ThirdPersonCamera.Instance?.TriggerShake(0.17f, 0.26f);
            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("hit", 0.12f);

            // Pause briefly so the player clearly sees the door is sealed shut
            yield return new WaitForSeconds(0.65f);

            // STEP 3: Mysterious Blender Swirling Mist erupts right in front of the locked door!
            Vector3 witchSpawnXZ = doorwayWorld + outwardDir * 1.90f;
            float witchGroundY = WorldHeightField.GetHeight(witchSpawnXZ.x, witchSpawnXZ.z);
            Vector3 witchSpawnWorld = new Vector3(witchSpawnXZ.x, witchGroundY, witchSpawnXZ.z);
            Vector3 witchFocusPoint = witchSpawnWorld + Vector3.up * 1.32f;

            _activeSmokeVfx = SpawnBlenderMysteriousSmoke(witchSpawnWorld, outwardDir);
            CombatVFX.SpawnHitSparks(witchSpawnWorld + Vector3.up * 0.35f, new Color(0.18f, 1.0f, 0.44f), 16);

            // Gently dolly closer to frame the swirling occult smoke column & sealed door behind it!
            Vector3 shot2Pos = witchSpawnWorld + outwardDir * 4.85f - transform.right * 1.15f + Vector3.up * 1.56f;
            float shot2Ground = WorldHeightField.GetHeight(shot2Pos.x, shot2Pos.z) + 0.55f;
            if (shot2Pos.y < shot2Ground) shot2Pos.y = shot2Ground;
            Quaternion shot2Rot = Quaternion.LookRotation((witchFocusPoint - shot2Pos).normalized, Vector3.up);
            ThirdPersonCamera.Instance?.SetCutsceneCamera(shot2Pos, shot2Rot, fov: 42f, blendSpeed: 2.0f);

            // Let the swirling mist build up clearly for ~1.10s before Morwenna emerges inside it!
            yield return new WaitForSeconds(1.10f);

            SpawnWitchMiniBossFromSmoke(witchSpawnWorld, outwardDir);
            PlayWitchLaugh();
            FloatingTextManager.SpawnText(
                witchSpawnWorld + Vector3.up * 2.45f,
                "MORWENNA, VRĂJITOAREA CABANEI",
                new Color(0.28f, 1.0f, 0.52f),
                24);

            // Let her 56-frame Witch_Appear_FromSmoke reveal & parting mist veils play out completely (~2.35s)!
            yield return new WaitForSeconds(2.35f);

            if (_activeWindVfx != null) { Destroy(_activeWindVfx); _activeWindVfx = null; }
            if (_activeSmokeVfx != null) { Destroy(_activeSmokeVfx, 0.45f); _activeSmokeVfx = null; }

            // STEP 4: Smoothly return camera behind the player aimed straight at Morwenna to begin battle!
            Vector3 lookTarget = _spawnedWitch != null
                ? _spawnedWitch.transform.position + Vector3.up * 1.25f
                : witchFocusPoint;

            ThirdPersonCamera.Instance?.ReleaseCutsceneCamera(blendSpeed: 1.85f, lookAtFromPlayer: lookTarget);
            yield return new WaitForSeconds(0.85f);

            if (hc != null)
                hc.SetCutsceneLock(false);

            _isCutscenePlaying = false;
            _ambushCoroutine = null;
            HunterStats.Instance?.NotifySystem("Învinge-o pe Morwenna pentru a rupe sigiliul ușii și a lua Witch's Portal Emerald!");
        }

        private GameObject SpawnBlenderWindGust(Vector3 pos, Vector3 forwardDir)
        {
            if (windGustPrefab != null)
            {
                GameObject inst = Instantiate(windGustPrefab, pos, Quaternion.LookRotation(forwardDir, Vector3.up));
                inst.name = "Witch_Wind_Gust_VFX";
                return inst;
            }
            return null;
        }

        private GameObject SpawnBlenderMysteriousSmoke(Vector3 pos, Vector3 forwardDir)
        {
            if (mysteriousSmokePrefab != null)
            {
                GameObject inst = Instantiate(mysteriousSmokePrefab, pos, Quaternion.LookRotation(forwardDir, Vector3.up));
                inst.name = "Witch_Mysterious_Smoke_VFX";

                // Add an eerie emerald-violet occult light inside the swirling smoke column
                var lightGo = new GameObject("SmokeOccultLight");
                lightGo.transform.SetParent(inst.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 1.15f, 0.25f);
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.24f, 0.96f, 0.56f);
                l.range = 6.8f;
                l.intensity = 3.2f;
                l.shadows = LightShadows.None;
                return inst;
            }
            return null;
        }

        private void SpawnWitchMiniBossFromSmoke(Vector3 spawnPos, Vector3 faceDir)
        {
            if (_spawnedWitch != null) return;

            if (witchMiniBossPrefab == null)
                witchMiniBossPrefab = Resources.Load<GameObject>("Prefabs/Witch_MiniBoss");

            if (witchMiniBossPrefab == null)
            {
                Debug.LogWarning("[WitchHut] Could not load Witch_MiniBoss prefab from Resources/Prefabs/Witch_MiniBoss.");
                return;
            }

            GameObject witchGo = Instantiate(witchMiniBossPrefab, spawnPos, Quaternion.LookRotation(faceDir, Vector3.up));
            witchGo.name = "[MINI-BOSS] Morwenna, Vrăjitoarea Cabanei";
            if (transform.parent != null)
                witchGo.transform.SetParent(transform.parent, true);

            _spawnedWitch = witchGo.GetComponent<WitchMiniBossEnemy>();
            if (_spawnedWitch != null)
            {
                _spawnedWitch.OnWitchDefeated += HandleWitchDefeated;
                _spawnedWitch.BeginSmokeApparitionIntro(2.35f);
            }
        }

        private void HandleWitchDefeated()
        {
            if (_witchDefeated) return;
            _witchDefeated = true;
            StartCoroutine(WitchDefeatVictoryCutsceneRoutine());
        }

        private IEnumerator WitchDefeatVictoryCutsceneRoutine()
        {
            _isCutscenePlaying = true;
            ClearCauldronPromptIfNeeded();

            HunterController hc = HunterController.Instance;
            if (hc != null) hc.SetCutsceneLock(true);
            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.ClearLockOn();

            float floorLocalY = _floorTopWorldY - transform.position.y;
            Vector3 outwardDir = transform.forward.sqrMagnitude > 0.01f ? transform.forward.normalized : Vector3.forward;
            Vector3 doorwayWorld = transform.TransformPoint(new Vector3(0f, floorLocalY, _doorwayLocalZ));
            Vector3 doorwayLookAt = doorwayWorld + Vector3.up * 1.35f;

            // STEP 1: Frame Morwenna collapsing as her dark curse shatters!
            Vector3 witchPos = _spawnedWitch != null
                ? _spawnedWitch.transform.position
                : (doorwayWorld + outwardDir * 2.4f);
            Vector3 witchFocus = witchPos + Vector3.up * 0.95f;

            Vector3 camDir = (witchPos - doorwayWorld);
            camDir.y = 0f;
            if (camDir.sqrMagnitude < 0.1f) camDir = outwardDir;
            camDir.Normalize();
            Vector3 sideRight = Vector3.Cross(Vector3.up, camDir).normalized;

            Vector3 shotDeathPos = witchPos + camDir * 4.5f + sideRight * 1.65f + Vector3.up * 1.75f;
            float deathGround = WorldHeightField.GetHeight(shotDeathPos.x, shotDeathPos.z) + 0.65f;
            if (shotDeathPos.y < deathGround) shotDeathPos.y = deathGround;
            Quaternion shotDeathRot = Quaternion.LookRotation((witchFocus - shotDeathPos).normalized, Vector3.up);
            ThirdPersonCamera.Instance?.SetCutsceneCamera(shotDeathPos, shotDeathRot, fov: 44f, blendSpeed: 3.0f);

            Color emerald = new Color(0.20f, 1.0f, 0.45f);
            Color violet = new Color(0.62f, 0.24f, 1.0f);
            CombatVFX.SpawnHitSparks(witchFocus, emerald, 24);
            CombatVFX.SpawnShockwaveRing(witchPos + Vector3.up * 0.25f, violet, 4.2f, 0.45f);
            ThirdPersonCamera.Instance?.TriggerShake(0.14f, 0.25f);

            // Watch her full Witch_Death collapse before panning to the door
            yield return new WaitForSeconds(1.75f);

            // STEP 2: Pan to Cabin Doorway -> Shatter Arcane Seal & Swing Door Wide Open!
            Vector3 shotDoorPos = doorwayWorld + outwardDir * 5.8f - transform.right * 1.35f + Vector3.up * 1.75f;
            float doorGround = WorldHeightField.GetHeight(shotDoorPos.x, shotDoorPos.z) + 0.65f;
            if (shotDoorPos.y < doorGround) shotDoorPos.y = doorGround;
            Quaternion shotDoorRot = Quaternion.LookRotation((doorwayLookAt - shotDoorPos).normalized, Vector3.up);
            ThirdPersonCamera.Instance?.SetCutsceneCamera(shotDoorPos, shotDoorRot, fov: 45f, blendSpeed: 2.3f);

            yield return new WaitForSeconds(0.45f);

            _isDoorLocked = false;
            if (_doorwayLockCollider != null) _doorwayLockCollider.enabled = false;
            if (_doorArcaneSeal != null) _doorArcaneSeal.SetActive(false);

            if (_doorAnimator != null)
            {
                _doorAnimator.ResetTrigger(HashDoorSlamClose);
                _doorAnimator.SetBool(HashDoorIsLocked, false);
                _doorAnimator.SetTrigger(HashDoorUnlockOpen);
            }

            CombatVFX.SpawnHitSparks(doorwayWorld + Vector3.up * 1.1f, emerald, 26);
            CombatVFX.SpawnShockwaveRing(doorwayWorld + Vector3.up * 1.1f, emerald, 4.8f, 0.46f);
            ThirdPersonCamera.Instance?.TriggerShake(0.12f, 0.20f);
            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("loot_rare", 0.09f);

            HunterStats.Instance?.NotifySystem("Morwenna a fost înfrântă! Ușa cabanei s-a deschis — ia-ți loot-ul și Witch's Portal Emerald!");

            // Let the player see the heavy door swing open toward the glowing cauldron
            yield return new WaitForSeconds(1.15f);

            // STEP 3: Return camera smoothly to the player so they can calmly inspect loot & enter the cabin
            ThirdPersonCamera.Instance?.ReleaseCutsceneCamera(blendSpeed: 2.2f, lookAtFromPlayer: doorwayLookAt);
            yield return new WaitForSeconds(0.75f);

            if (hc != null) hc.SetCutsceneLock(false);
            _isCutscenePlaying = false;

            // Leave the player in total peace around the hut; restore far-away monsters after delay & respawn close ones far away!
            RestoreAllOtherMonstersAfterDuel(isVictory: true);
        }

        private void HandlePlayerDiedDuringAmbush()
        {
            if (_witchDefeated || (!_ambushTriggered && !_isDuelIsolated && _spawnedWitch == null))
                return;

            if (_ambushCoroutine != null)
            {
                StopCoroutine(_ambushCoroutine);
                _ambushCoroutine = null;
            }

            _ambushTriggered = false;
            _isCutscenePlaying = false;
            _isDoorLocked = false;

            if (_activeWindVfx != null) { Destroy(_activeWindVfx); _activeWindVfx = null; }
            if (_activeSmokeVfx != null) { Destroy(_activeSmokeVfx); _activeSmokeVfx = null; }

            if (HunterController.Instance != null)
                HunterController.Instance.SetCutsceneLock(false);

            if (ThirdPersonCamera.Instance != null)
            {
                ThirdPersonCamera.Instance.ClearLockOn();
                ThirdPersonCamera.Instance.ReleaseCutsceneCamera(blendSpeed: 10f);
            }

            // Despawn Morwenna, her Flying Hat, and any stray green magic bolts
            if (_spawnedWitch != null)
            {
                _spawnedWitch.OnWitchDefeated -= HandleWitchDefeated;
                Destroy(_spawnedWitch.gameObject);
                _spawnedWitch = null;
            }
            foreach (var hat in FindObjectsByType<WitchFlyingHatMinion>(FindObjectsSortMode.None))
            {
                if (hat != null) Destroy(hat.gameObject);
            }
            WitchMiniBossEnemy.ClearActiveGreenOrbs();

            // Unlock & swing the cabin door back open so the player must re-enter to retry!
            if (_doorwayLockCollider != null)
                _doorwayLockCollider.enabled = false;
            if (_doorArcaneSeal != null)
                _doorArcaneSeal.SetActive(false);
            if (_doorAnimator != null)
            {
                _doorAnimator.ResetTrigger(HashDoorSlamClose);
                _doorAnimator.SetBool(HashDoorIsLocked, false);
                _doorAnimator.SetTrigger(HashDoorUnlockOpen);
            }

            // Restore all base world monsters back to normal immediately on player death
            RestoreAllOtherMonstersAfterDuel(isVictory: false);

            HunterStats.Instance?.NotifySystem("Ai murit! Morwenna a dispărut și monștrii au revenit — întoarce-te la cabană să încerci din nou!");
        }

        private void SuppressAllOtherMonstersForWitchDuel()
        {
            if (_isDuelIsolated) return;
            _isDuelIsolated = true;

            ZoneEnemySpawner.SuppressSpawnsForWitchDuel = true;
            WorldMonsterSpawner.SuppressSpawnsForWitchDuel = true;

            if (ThirdPersonCamera.Instance != null)
                ThirdPersonCamera.Instance.ClearLockOn();

            _suppressedEnemies.Clear();

            void HideEnemy(Component comp)
            {
                if (comp == null || comp.gameObject == null) return;
                if (comp.GetComponentInParent<WitchMiniBossEnemy>() != null) return;
                if (comp.GetComponentInParent<WitchFlyingHatMinion>() != null) return;
                GameObject rootGo = comp.gameObject;
                if (rootGo.activeSelf && !_suppressedEnemies.Contains(rootGo))
                {
                    _suppressedEnemies.Add(rootGo);
                    rootGo.SetActive(false);
                }
            }

            foreach (var b in FindObjectsByType<DreadfangBoarEnemy>(FindObjectsSortMode.None)) HideEnemy(b);
            foreach (var r in FindObjectsByType<WildRabbitEnemy>(FindObjectsSortMode.None)) HideEnemy(r);
            foreach (var m in FindObjectsByType<MonsterEnemy>(FindObjectsSortMode.None)) HideEnemy(m);
            foreach (var bb in FindObjectsByType<BoarBossEnemy>(FindObjectsSortMode.None)) HideEnemy(bb);
        }

        private void RestoreAllOtherMonstersAfterDuel(bool isVictory)
        {
            if (isVictory)
            {
                StartCoroutine(RestoreMonstersPeacefullyRoutine());
                return;
            }

            ZoneEnemySpawner.SuppressSpawnsForWitchDuel = false;
            WorldMonsterSpawner.SuppressSpawnsForWitchDuel = false;

            if (!_isDuelIsolated && _suppressedEnemies.Count == 0)
                return;

            _isDuelIsolated = false;

            for (int i = 0; i < _suppressedEnemies.Count; i++)
            {
                GameObject go = _suppressedEnemies[i];
                if (go == null) continue;
                var hp = go.GetComponent<BoarHealthAndXP>();
                if (hp != null && hp.IsDead) continue;
                go.SetActive(true);
            }
            _suppressedEnemies.Clear();
        }

        private IEnumerator RestoreMonstersPeacefullyRoutine()
        {
            // Give the player ~5 seconds of total peace after victory to inspect loot & walk into the cabin
            yield return new WaitForSeconds(5.0f);

            _isDuelIsolated = false;
            Transform playerTf = HunterController.Instance != null ? HunterController.Instance.transform : null;
            const float safePeaceRadius = 28.0f;

            for (int i = 0; i < _suppressedEnemies.Count; i++)
            {
                GameObject go = _suppressedEnemies[i];
                if (go == null) continue;
                var hp = go.GetComponent<BoarHealthAndXP>();
                if (hp != null && hp.IsDead) continue;

                float distFromHut = Vector2.Distance(
                    new Vector2(go.transform.position.x, go.transform.position.z),
                    new Vector2(transform.position.x, transform.position.z));
                float distFromPlayer = playerTf != null
                    ? Vector2.Distance(
                        new Vector2(go.transform.position.x, go.transform.position.z),
                        new Vector2(playerTf.position.x, playerTf.position.z))
                    : 999f;

                if (distFromHut < safePeaceRadius || distFromPlayer < safePeaceRadius)
                {
                    // Never drop an enemy right back next to the loot / hut!
                    // Destroying it lets ZoneEnemySpawner respawn it later at >= 26-46m away from the player.
                    Destroy(go);
                }
                else
                {
                    go.SetActive(true);
                }
            }
            _suppressedEnemies.Clear();

            ZoneEnemySpawner.SuppressSpawnsForWitchDuel = false;
            WorldMonsterSpawner.SuppressSpawnsForWitchDuel = false;
        }

        private void UpdateCauldronInteraction(Transform player)
        {
            if (_emeraldClaimed || _isCutscenePlaying ||
                (SystemUI.Instance != null && (SystemUI.Instance.IsCharacterSelectOpen || SystemUI.Instance.IsBlockingCameraRotation)))
            {
                ClearCauldronPromptIfNeeded();
                return;
            }

            // ONLY the INDOOR cauldron inside the cabin holds the Witch's Portal Emerald,
            // AND it can ONLY be claimed after Morwenna has been defeated!
            if (!_witchDefeated || _indoorCauldron == null)
            {
                ClearCauldronPromptIfNeeded();
                return;
            }

            float d = Vector3.Distance(player.position, _indoorCauldron.position);
            if (d <= CauldronInteractRadius)
            {
                _showingCauldronPrompt = true;
                SystemUI.Instance?.ShowInteractPrompt("[E] Claim Witch's Portal Emerald");

                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                {
                    TryClaimWitchEmerald(_indoorCauldron.position);
                }
            }
            else
            {
                ClearCauldronPromptIfNeeded();
            }
        }

        private void ClearCauldronPromptIfNeeded()
        {
            if (!_showingCauldronPrompt) return;
            _showingCauldronPrompt = false;
            SystemUI.Instance?.ShowInteractPrompt(null);
        }

        private void TryClaimWitchEmerald(Vector3 cauldronWorldPos)
        {
            if (_emeraldClaimed || !_witchDefeated || InventoryManager.Instance == null) return;

            ItemInstance emerald = ItemDatabase.CreateItem("mat_witch_emerald", ItemRarity.Unique, 1, 1);
            if (emerald == null) return;

            if (!InventoryManager.Instance.TryAddItem(emerald))
            {
                HunterStats.Instance?.NotifySystem("Inventory full! Free a 1x1 slot for the Witch's Portal Emerald.");
                return;
            }

            _emeraldClaimed = true;
            ClearCauldronPromptIfNeeded();

            Color emeraldCol = new Color(0.18f, 0.96f, 0.42f);
            CombatVFX.SpawnHitSparks(cauldronWorldPos + Vector3.up * 0.35f, emeraldCol, 22);
            CombatVFX.SpawnShockwaveRing(cauldronWorldPos + Vector3.up * 0.15f, emeraldCol, 3.6f, 0.40f);

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("loot_rare", 0.08f);

            FloatingTextManager.SpawnText(cauldronWorldPos + Vector3.up * 1.1f, "+ Witch's Portal Emerald", emeraldCol, 24);
            HunterStats.Instance?.NotifySystem("Obtained: Witch's Portal Emerald (stored in Inventory)!");
        }

        private void PlayWitchLaugh()
        {
            if (_cachedLaughClip == null)
                _cachedLaughClip = Resources.Load<AudioClip>("Audio/witch_laugh");

            if (_audioSource != null && _cachedLaughClip != null)
                _audioSource.PlayOneShot(_cachedLaughClip, 0.95f);
        }

        private static Transform FindChildByPrefix(Transform root, string prefix)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith(prefix))
                    return t;
            }
            return null;
        }

        private static Transform FindChildExact(Transform root, string exactName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == exactName)
                    return t;
            }
            return null;
        }
    }
}
