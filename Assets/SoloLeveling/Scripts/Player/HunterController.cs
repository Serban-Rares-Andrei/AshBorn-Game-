using System.Collections;
using SoloLeveling.Audio;
using SoloLeveling.Combat;
using SoloLeveling.Core;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoloLeveling.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class HunterController : MonoBehaviour
    {
        public static HunterController Instance { get; private set; }

        [Header("References")]
        public Camera playerCamera;
        public CharacterRigAnimator rigAnimator;
        public Material weaponMetalMat;
        public Material weaponGlowMat;
        public Material weaponWoodMat;
        public Vector3 respawnPoint = new Vector3(0f, 0.85f, 2.0f);

        [Header("3 Playable Character Classes")]
        public GameObject knightVisualRoot;
        public GameObject archerPrefab;
        public GameObject ninjaPrefab;
        public GameObject ninjaShurikenPrefab;
        public GameObject ninjaGiantShurikenPrefab;

        [Header("Movement")]
        public float gravity = -24f;
        public float jumpHeight = 1.55f;
        public float walkSpeedMultiplier = 0.46f;
        public float dashSpeed = 23.0f;
        public float dashDuration = 0.28f;
        public float dashCooldown = 1.15f;

        [Header("Skills")]
        public float skillQCooldown = 8.5f;
        public float skillRCooldown = 18.0f;

        private CharacterController _cc;
        private Vector3 _velocity;
        private Vector3 _smoothedPlanarVel;
        private Vector3 _dashDirection;
        private Vector3 _ninjaDashStartPos;
        private bool _dashBrakingDustSpawned;
        private bool _archerRollTrailDustSpawned;
        private bool _ninjaTeleportPending;
        private float _ninjaTeleportTimer;
        private readonly System.Collections.Generic.List<Renderer> _ninjaBodyRenderers = new System.Collections.Generic.List<Renderer>();
        private bool _walkToggle;
        private float _dashTimer;
        private float _dashCdTimer;
        private float _attackCdTimer;
        private float _attackLungeTimer;
        private float _attackLungeDuration;
        private float _attackLungePeakSpeed;
        private Vector3 _attackLungeDir;
        private float _skillQCdTimer;
        private float _skillRCdTimer;
        private int _comboStep;
        private float _comboResetTimer;
        public const int ShurikenMaxAmmo = 7;
        public const float ShurikenReloadDuration = 1.5f;
        private int _shurikenAmmo = ShurikenMaxAmmo;
        private bool _isShurikenReloading;
        private float _shurikenReloadTimer;
        private float _guardStartTime = -10f;
        private bool _isGuarding;
        private bool _inHitstop;
        private float _bufferedClickTimer;
        private float _shurikenHoldTimer;
        private bool _isBowAiming;
        private bool _isNinjaAiming;
        private float _bowChargeTime;
        private bool _bowFullChargeCuePlayed;
        private bool _archerInstantDrawReady;
        private bool _ninjaSacrificeClipBuff;
        private readonly System.Collections.Generic.HashSet<IDamageable> _knightDashHitTargets =
            new System.Collections.Generic.HashSet<IDamageable>();
        private GameObject _archerInstance;
        private GameObject _ninjaInstance;
        private Animator _activeFbxAnimator;
        private HeroClassType _activeClass = HeroClassType.Knight;
        private Transform _archerHips;
        private Transform _archerThighL, _archerShinL, _archerFootL;
        private Transform _archerThighR, _archerShinR, _archerFootR;
        private bool _isJumpAirborne;
        private float _archerAirPoseWeight;
        private float _ninjaAmbushTimer;
        private float _archerRollBuffTimer;
        private float _archerSkillQLockTimer;
        private bool _isKnightLeapingR;
        private bool _isKnightWhirlwindingQ;
        private bool _isNinjaThrowingGiantR;
        private bool _backShurikenTemporarilyGone;
        private Coroutine _knightLeapSlamRoutine;
        private Coroutine _ninjaGiantRRoutine;
        private Coroutine _ninjaBackShurikenRestoreRoutine;
        private Renderer _ninjaBackShurikenRenderer;
        private Transform _ninjaHandRBone;
        private GameObject _activeHandGiantShuriken;
        private int _bowShotCounter;
        private int _meleeHitCounter;
        private bool _cutsceneLocked;
        private Vector3 _externalKnockbackVel;
        private float _externalKnockbackTimer;
        private float _externalKnockbackDuration;
        private bool _hasCutsceneFaceTarget;
        private Vector3 _cutsceneFaceTarget;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashAttack = Animator.StringToHash("Attack");
        private static readonly int HashDash = Animator.StringToHash("Dash");
        private static readonly int HashJump = Animator.StringToHash("Jump");
        private static readonly int HashIsAiming = Animator.StringToHash("IsAiming");
        private static readonly int HashIsReloading = Animator.StringToHash("IsReloading");
        private static readonly int HashSkillQ = Animator.StringToHash("SkillQ");
        private static readonly int HashSkillR = Animator.StringToHash("SkillR");

        public float SkillQReadyRemaining => Mathf.Max(0f, _skillQCdTimer);
        public float SkillRReadyRemaining => Mathf.Max(0f, _skillRCdTimer);
        public float ActiveSkillQCooldown
        {
            get
            {
                var stats = HunterStats.Instance;
                float baseCd = stats != null ? stats.Balance.skillQBaseCooldown : skillQCooldown;
                float cdr = stats != null ? stats.GetEffectiveCooldownReduction(stats.SkillBonuses.skillQCooldownReductionPct) : 0f;
                return Mathf.Max(3.5f, baseCd * (1f - cdr));
            }
        }
        public float ActiveSkillRCooldown
        {
            get
            {
                var stats = HunterStats.Instance;
                WeaponType activeWeapon = stats != null
                    ? stats.activeWeapon
                    : (_activeClass == HeroClassType.Knight ? WeaponType.Melee : (_activeClass == HeroClassType.Ninja ? WeaponType.Shuriken : WeaponType.Bow));
                float baseCd;
                float minCd;
                if (activeWeapon == WeaponType.Melee)
                {
                    baseCd = stats != null ? stats.Balance.knightLeapSlamRCooldown : skillRCooldown;
                    minCd = 5.5f;
                }
                else if (activeWeapon == WeaponType.Shuriken)
                {
                    baseCd = stats != null ? stats.Balance.ninjaGiantShurikenRCooldown : skillRCooldown;
                    minCd = 6.0f;
                }
                else
                {
                    baseCd = stats != null ? stats.Balance.skillRBaseCooldown : skillRCooldown;
                    minCd = 8.0f;
                }
                float cdr = stats != null ? stats.GetEffectiveCooldownReduction(stats.SkillBonuses.skillRCooldownReductionPct) : 0f;
                return Mathf.Max(minCd, baseCd * (1f - cdr));
            }
        }
        public float ActiveSkillRMpCost
        {
            get
            {
                var stats = HunterStats.Instance;
                if (stats == null) return 14f;
                float baseMp = stats.activeWeapon == WeaponType.Melee
                    ? stats.Balance.knightLeapSlamRMpCost
                    : (stats.activeWeapon == WeaponType.Shuriken
                        ? stats.Balance.ninjaGiantShurikenRMpCost
                        : stats.Balance.skillRBaseMpCost);
                return stats.GetEffectiveMpCost(baseMp);
            }
        }
        public float DashReadyRemaining => Mathf.Max(0f, _dashCdTimer);
        public bool IsDashing => _dashTimer > 0f;
        public bool IsKnightLeapingR => _isKnightLeapingR;
        public bool IsGuarding => _isGuarding;
        public bool IsInCutscene => _cutsceneLocked;

        public void SetCutsceneLock(bool locked, Vector3? faceWorldTarget = null)
        {
            _cutsceneLocked = locked;
            _hasCutsceneFaceTarget = locked && faceWorldTarget.HasValue;
            if (faceWorldTarget.HasValue) _cutsceneFaceTarget = faceWorldTarget.Value;

            if (locked)
            {
                CancelKnightLeapSlamIfActive();
                CancelNinjaGiantShurikenRIfActive();
                _isGuarding = false;
                _isNinjaAiming = false;
                _dashTimer = 0f;
                _attackLungeTimer = 0f;
                _smoothedPlanarVel = Vector3.zero;
                CancelBowAim();
                if (rigAnimator != null && rigAnimator.enabled)
                {
                    rigAnimator.isGuarding = false;
                    rigAnimator.SetDashState(false, 1f);
                }
                if (_activeFbxAnimator != null)
                    _activeFbxAnimator.SetFloat(HashSpeed, 0f);
            }
        }

        public void LaunchWindKnockback(Vector3 horizontalVelocity, float upwardPop = 4.6f, float duration = 0.72f, Vector3? faceWorldTarget = null)
        {
            CancelKnightLeapSlamIfActive();
            _dashTimer = 0f;
            _attackLungeTimer = 0f;
            _isGuarding = false;
            _isNinjaAiming = false;
            CancelBowAim();

            _externalKnockbackVel = new Vector3(horizontalVelocity.x, 0f, horizontalVelocity.z);
            _externalKnockbackDuration = Mathf.Max(0.1f, duration);
            _externalKnockbackTimer = _externalKnockbackDuration;
            _velocity.y = upwardPop;
            _smoothedPlanarVel = Vector3.zero;

            if (faceWorldTarget.HasValue)
            {
                _hasCutsceneFaceTarget = true;
                _cutsceneFaceTarget = faceWorldTarget.Value;
            }
        }
        public bool IsInPerfectParryWindow(float extraGrace = 0.05f)
        {
            if (!_isGuarding) return false;
            float bonus = HunterStats.Instance != null ? HunterStats.Instance.SkillBonuses.parryWindowBonus : 0f;
            return (Time.time - _guardStartTime) <= (0.25f + extraGrace + bonus);
        }
        public bool IsBowAiming => _isBowAiming;
        public bool IsNinjaAiming => _isNinjaAiming;
        public bool IsNinjaActive => _activeClass == HeroClassType.Ninja;
        public int MaxShurikenAmmo => ShurikenMaxAmmo + (HunterStats.Instance != null ? HunterStats.Instance.SkillBonuses.shurikenExtraAmmo : 0);
        public float ActiveShurikenReloadDuration
        {
            get
            {
                float mult = HunterStats.Instance != null ? Mathf.Max(1f, HunterStats.Instance.SkillBonuses.shurikenReloadSpeedMult) : 1f;
                if (HunterStats.Instance != null)
                {
                    mult *= HunterStats.Instance.GetEffectiveAttackSpeedMultiplier();
                }
                return ShurikenReloadDuration / Mathf.Min(1.75f, mult);
            }
        }
        public int ShurikenAmmo => _shurikenAmmo;
        public bool IsShurikenReloading => _isShurikenReloading;
        public float ShurikenReloadProgress => _isShurikenReloading ? 1f - Mathf.Clamp01(_shurikenReloadTimer / Mathf.Max(0.1f, ActiveShurikenReloadDuration)) : 1f;
        public float BowChargeNormalized
        {
            get
            {
                if (!_isBowAiming) return 0f;
                float mult = HunterStats.Instance != null ? Mathf.Max(0.75f, HunterStats.Instance.SkillBonuses.bowChargeSpeedMult) : 1f;
                if (HunterStats.Instance != null)
                {
                    mult *= HunterStats.Instance.GetEffectiveAttackSpeedMultiplier();
                }
                if (_archerInstantDrawReady) mult *= 1.38f;
                float fullDur = 0.85f / Mathf.Min(1.85f, mult);
                return Mathf.Clamp01(_bowChargeTime / Mathf.Max(0.24f, fullDur));
            }
        }

        public void RestoreShurikenAmmo(int count)
        {
            if (count <= 0 || _isShurikenReloading) return;
            _shurikenAmmo = Mathf.Min(MaxShurikenAmmo, _shurikenAmmo + count);
        }

        public void OnDarkRootKillHarvest(SkillBonusSummary bonuses)
        {
            if (bonuses.onKillReduceQRCooldown > 0f)
            {
                _skillQCdTimer = Mathf.Max(0f, _skillQCdTimer - bonuses.onKillReduceQRCooldown);
                _skillRCdTimer = Mathf.Max(0f, _skillRCdTimer - bonuses.onKillReduceQRCooldown);
            }
            if (bonuses.ninjaOnKillResetQ > 0f && _activeClass == HeroClassType.Ninja)
            {
                _skillQCdTimer = Mathf.Max(0f, _skillQCdTimer - bonuses.ninjaOnKillResetQ);
                _ninjaAmbushTimer = Mathf.Max(_ninjaAmbushTimer, 1.5f);
            }
            if (bonuses.onKillDashCooldownReduction > 0f && _activeClass == HeroClassType.Ninja)
            {
                _dashCdTimer = Mathf.Max(0f, _dashCdTimer - bonuses.onKillDashCooldownReduction);
            }
            if (bonuses.onKillRestoreAmmo > 0 && _activeClass == HeroClassType.Ninja)
            {
                if (_isShurikenReloading)
                {
                    _isShurikenReloading = false;
                    _shurikenReloadTimer = 0f;
                    if (_activeFbxAnimator != null) _activeFbxAnimator.SetBool(HashIsReloading, false);
                }
                _shurikenAmmo = Mathf.Min(MaxShurikenAmmo, _shurikenAmmo + bonuses.onKillRestoreAmmo);
            }
        }

        private void Awake()
        {
            Instance = this;
            _cc = GetComponent<CharacterController>();
            if (playerCamera == null) playerCamera = Camera.main;
            if (rigAnimator == null) rigAnimator = GetComponentInChildren<CharacterRigAnimator>();
            if (knightVisualRoot == null)
            {
                foreach (Transform child in transform)
                {
                    if (child.name.Contains("Player_Knight") || child.GetComponentInChildren<CharacterRigAnimator>() != null)
                    {
                        knightVisualRoot = child.gameObject;
                        break;
                    }
                }
            }
        }

        private void Start()
        {
            respawnPoint = transform.position;

            // Ensure Dragon Skeleton Bridge, Mage Hill Staircase, Gateway Arch pillars & rocks use solid colliders
            Transform dragonBridge = SoloLeveling.World.DragonBridgeColliderHelper.FindUprightObject("Hero_Dragon_Skeleton_Bridge");
            if (dragonBridge != null)
            {
                SoloLeveling.World.DragonBridgeColliderHelper.EnsureFlushColliders(dragonBridge);
            }
            Transform stair = SoloLeveling.World.DragonBridgeColliderHelper.FindUprightObject("Hero_MageHill_Staircase");
            if (stair != null)
            {
                SoloLeveling.World.DragonBridgeColliderHelper.EnsureSmoothStaircaseColliders(stair);
            }
            SoloLeveling.World.DragonBridgeColliderHelper.EnsureZoneRocksAndArchColliders();
            SoloLeveling.World.DragonBridgeColliderHelper.EnsureRiverBarriersClearBridges();

            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.OnStatsChanged += SyncWeaponVisual;
                HunterStats.Instance.OnPlayerRespawned += TeleportToRespawn;
                HunterStats.Instance.OnHeroClassSelected += ApplyHeroClassVisual;
            }
            EnsureInventoryEquipHook();
            SyncWeaponVisual();
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.OnStatsChanged -= SyncWeaponVisual;
                HunterStats.Instance.OnPlayerRespawned -= TeleportToRespawn;
                HunterStats.Instance.OnHeroClassSelected -= ApplyHeroClassVisual;
            }
            if (_hookedInventoryEquip && SoloLeveling.Inventory.InventoryManager.Instance != null)
            {
                SoloLeveling.Inventory.InventoryManager.Instance.OnItemEquipped -= HandleInventoryItemEquipped;
                _hookedInventoryEquip = false;
            }
        }

        public void ApplyHeroClassVisual(HeroClassType heroClass)
        {
            CancelKnightLeapSlamIfActive();
            CancelNinjaGiantShurikenRIfActive();
            _isKnightWhirlwindingQ = false;
            _activeClass = heroClass;
            _ninjaTeleportPending = false;
            _isNinjaAiming = false;
            _ninjaAmbushTimer = 0f;
            _archerRollBuffTimer = 0f;
            _bowShotCounter = 0;
            _meleeHitCounter = 0;
            _isShurikenReloading = false;
            _shurikenAmmo = MaxShurikenAmmo;
            _dashTimer = 0f;
            _isJumpAirborne = false;
            _archerAirPoseWeight = 0f;

            if (knightVisualRoot != null)
                knightVisualRoot.SetActive(heroClass == HeroClassType.Knight);

            if (rigAnimator != null)
                rigAnimator.enabled = (heroClass == HeroClassType.Knight);

            if (_archerInstance != null)
                _archerInstance.SetActive(heroClass == HeroClassType.Archer);

            if (_ninjaInstance != null)
                _ninjaInstance.SetActive(heroClass == HeroClassType.Ninja);

            _activeFbxAnimator = null;

            if (heroClass == HeroClassType.Archer && archerPrefab != null)
            {
                if (_archerInstance == null)
                {
                    _archerInstance = Instantiate(archerPrefab, transform);
                    _archerInstance.name = "ArcherVisual";
                    _archerInstance.transform.localPosition = Vector3.zero;
                    _archerInstance.transform.localRotation = Quaternion.identity;
                    _archerInstance.transform.localScale = Vector3.one;
                    CacheArcherBones();
                }
                _archerInstance.SetActive(true);
                _activeFbxAnimator = _archerInstance.GetComponentInChildren<Animator>();
            }
            else if (heroClass == HeroClassType.Ninja && ninjaPrefab != null)
            {
                if (_ninjaInstance == null)
                {
                    _ninjaInstance = Instantiate(ninjaPrefab, transform);
                    _ninjaInstance.name = "NinjaVisual";
                    _ninjaInstance.transform.localPosition = Vector3.zero;
                    _ninjaInstance.transform.localRotation = Quaternion.identity;
                    _ninjaInstance.transform.localScale = Vector3.one;
                    CacheNinjaRenderers();
                }
                SetNinjaBodyVisible(true);
                _ninjaInstance.SetActive(true);
                _activeFbxAnimator = _ninjaInstance.GetComponentInChildren<Animator>();
            }

            SyncWeaponVisual();
        }

        private void TeleportToRespawn()
        {
            CancelKnightLeapSlamIfActive();
            CancelNinjaGiantShurikenRIfActive();
            _isKnightWhirlwindingQ = false;
            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.ClearLockOn();
            _cc.enabled = false;
            transform.position = respawnPoint;
            _velocity = Vector3.zero;
            _cc.enabled = true;
        }

        private GameObject _boarEquippedAxeHolder;
        private GameObject _boarEquippedBowHolder;
        private GameObject _boarEquippedNinjaShurikenHolder;
        private Transform _archerHandLBone;
        private Transform _archerHandRBone;
        private Renderer _archerDefaultBowRenderer;
        private Transform _bowStringTopAnchor;
        private Transform _bowStringBotAnchor;
        private Transform _bowStringRestMidAnchor;
        private Transform _bowArrowPassAnchor;
        private LineRenderer _archerLiveBowstringLine;
        private Material _archerLiveStringMat;
        private GameObject _archerDrawnArrow;
        private Renderer _archerDrawnArrowHeadRend;
        private Renderer _archerDrawnArrowFletchRend;
        private float _bowStringTwangTimer;
        private float _bowStringTwangDuration = 0.22f;
        private Vector3 _bowLastPullAxis = Vector3.back;
        private static Material _invisibleBowstringMat;
        private Transform _ninjaHeldShurikenBone;
        private Renderer _ninjaDefaultHeldShurikenRenderer;
        private bool _ninjaBodyVisible = true;
        private bool _hookedInventoryEquip;
        private static GameObject _cachedBoarShurikenRes;

        private void EnsureInventoryEquipHook()
        {
            if (_hookedInventoryEquip || SoloLeveling.Inventory.InventoryManager.Instance == null) return;
            SoloLeveling.Inventory.InventoryManager.Instance.OnItemEquipped += HandleInventoryItemEquipped;
            _hookedInventoryEquip = true;
        }

        private void HandleInventoryItemEquipped(SoloLeveling.Inventory.ItemInstance item, SoloLeveling.Inventory.EquipmentSlot slot)
        {
            SyncWeaponVisual();
        }

        private static string GetEquippedMainHandId()
        {
            if (SoloLeveling.Inventory.InventoryManager.Instance == null) return null;
            var mainHand = SoloLeveling.Inventory.InventoryManager.Instance.GetEquipped(SoloLeveling.Inventory.EquipmentSlot.MainHand);
            return mainHand != null ? mainHand.definitionId : null;
        }

        private void SyncWeaponVisual()
        {
            EnsureInventoryEquipHook();

            string mainHandId = GetEquippedMainHandId();
            bool useBoarAxe = mainHandId == "wpn_stormtusk_waraxe";
            bool useBoarBow = mainHandId == "wpn_stormtusk_bow";
            bool useBoarShuriken = mainHandId == "wpn_stormtusk_shuriken";

            // 1. KNIGHT (Player_Knight): Gorgoroth Stormtusk Axe aligned cleanly in RightHand + LeftHandAxeGrip
            if (rigAnimator != null && HunterStats.Instance != null)
            {
                rigAnimator.SetWeaponVisual(HunterStats.Instance.activeWeapon);

                if (rigAnimator.daggerVisual != null)
                {
                    if (useBoarAxe && _boarEquippedAxeHolder == null)
                    {
                        GameObject axeRes = Resources.Load<GameObject>("EquippedMeshes/Weapon_BoarTuskAxe_Equipped");
                        if (axeRes != null)
                        {
                            _boarEquippedAxeHolder = new GameObject("BoarEquippedAxeHolder");
                            _boarEquippedAxeHolder.transform.SetParent(rigAnimator.daggerVisual.transform, false);
                            _boarEquippedAxeHolder.transform.localPosition = Vector3.zero;
                            _boarEquippedAxeHolder.transform.localRotation = Quaternion.identity;
                            _boarEquippedAxeHolder.transform.localScale = Vector3.one;

                            GameObject axeInst = Instantiate(axeRes, _boarEquippedAxeHolder.transform, false);
                            axeInst.name = "GorgorothStormtuskAxe_Model";
                            SoloLeveling.Inventory.WorldLootDrop.ApplyBoarTrophyUrpMaterials(axeInst);
                        }
                    }

                    if (_boarEquippedAxeHolder != null)
                        _boarEquippedAxeHolder.SetActive(useBoarAxe);

                    for (int i = 0; i < rigAnimator.daggerVisual.transform.childCount; i++)
                    {
                        Transform ch = rigAnimator.daggerVisual.transform.GetChild(i);
                        if (ch == null) continue;
                        if (_boarEquippedAxeHolder != null && ch == _boarEquippedAxeHolder.transform) continue;
                        if (ch.name == "LeftHandAxeGrip" || ch.name == "BladeSwingTrail") continue;
                        ch.gameObject.SetActive(!useBoarAxe);
                    }

                    if (rigAnimator.weaponSwingTrail != null && rigAnimator.weaponSwingTrail.sharedMaterial != null)
                    {
                        rigAnimator.weaponSwingTrail.sharedMaterial.color = useBoarAxe
                            ? new Color(1.0f, 0.56f, 0.16f, 0.72f)
                            : new Color(0.94f, 0.97f, 1.0f, 0.60f);
                    }
                }
            }

            // 2. ARCHER (Medieval_Archer): Gorgoroth Tusklimb Greatbow mounted onto Hand_L bone
            if (_archerInstance != null)
            {
                if (_archerDefaultBowRenderer != null)
                    _archerDefaultBowRenderer.enabled = !useBoarBow;

                if (useBoarBow && _boarEquippedBowHolder == null && _archerHandLBone != null)
                {
                    GameObject bowRes = Resources.Load<GameObject>("EquippedMeshes/Weapon_BoarTuskBow_Equipped");
                    if (bowRes != null)
                    {
                        _boarEquippedBowHolder = new GameObject("BoarEquippedBowHolder");
                        _boarEquippedBowHolder.transform.SetParent(_archerHandLBone, false);
                        _boarEquippedBowHolder.transform.localPosition = Vector3.zero;
                        _boarEquippedBowHolder.transform.localRotation = Quaternion.identity;
                        _boarEquippedBowHolder.transform.localScale = Vector3.one;

                        GameObject bowInst = Instantiate(bowRes, _boarEquippedBowHolder.transform, false);
                        bowInst.name = "GorgorothTusklimbBow_Model";
                        SoloLeveling.Inventory.WorldLootDrop.ApplyBoarTrophyUrpMaterials(bowInst);
                    }
                }

                if (_boarEquippedBowHolder != null)
                    _boarEquippedBowHolder.SetActive(useBoarBow);

                UpdateLiveBowstringAnchors(useBoarBow);
            }

            // 3. NINJA (Shadow_Ninja): Gorgoroth Quad-Tusk Star mounted onto Held_Shuriken bone
            if (_ninjaInstance != null)
            {
                if (_ninjaDefaultHeldShurikenRenderer != null)
                    _ninjaDefaultHeldShurikenRenderer.enabled = _ninjaBodyVisible && !useBoarShuriken;

                if (useBoarShuriken && _boarEquippedNinjaShurikenHolder == null && _ninjaHeldShurikenBone != null)
                {
                    GameObject starRes = Resources.Load<GameObject>("EquippedMeshes/Weapon_BoarTuskShuriken_Equipped");
                    if (starRes != null)
                    {
                        _boarEquippedNinjaShurikenHolder = new GameObject("BoarEquippedShurikenHolder");
                        _boarEquippedNinjaShurikenHolder.transform.SetParent(_ninjaHeldShurikenBone, false);
                        _boarEquippedNinjaShurikenHolder.transform.localPosition = Vector3.zero;
                        _boarEquippedNinjaShurikenHolder.transform.localRotation = Quaternion.identity;
                        _boarEquippedNinjaShurikenHolder.transform.localScale = Vector3.one;

                        GameObject starInst = Instantiate(starRes, _boarEquippedNinjaShurikenHolder.transform, false);
                        starInst.name = "GorgorothQuadTuskStar_Model";
                        SoloLeveling.Inventory.WorldLootDrop.ApplyBoarTrophyUrpMaterials(starInst);
                    }
                }

                if (_boarEquippedNinjaShurikenHolder != null)
                    _boarEquippedNinjaShurikenHolder.SetActive(_ninjaBodyVisible && useBoarShuriken);
            }
        }

        private GameObject SpawnActiveNinjaShurikenInstance(Vector3 spawnPos, string fallbackName, float fallbackRadius)
        {
            if (GetEquippedMainHandId() == "wpn_stormtusk_shuriken")
            {
                if (_cachedBoarShurikenRes == null)
                    _cachedBoarShurikenRes = Resources.Load<GameObject>("EquippedMeshes/Weapon_BoarTuskShuriken_Proj");
                if (_cachedBoarShurikenRes != null)
                {
                    var holder = new GameObject("BoarTuskShurikenProj");
                    holder.transform.position = spawnPos;
                    GameObject inst = Instantiate(_cachedBoarShurikenRes, holder.transform, false);
                    inst.transform.localScale = Vector3.one;
                    SoloLeveling.Inventory.WorldLootDrop.ApplyBoarTrophyUrpMaterials(inst);
                    return holder;
                }
            }

            if (ninjaShurikenPrefab != null)
            {
                GameObject s = Instantiate(ninjaShurikenPrefab, spawnPos, Quaternion.identity);
                s.name = fallbackName;
                return s;
            }

            var fb = new GameObject(fallbackName);
            fb.transform.position = spawnPos;
            ModelBuilder.BuildShurikenStar(fb.transform, Vector3.zero, fallbackRadius, weaponMetalMat, weaponGlowMat);
            return fb;
        }

        public bool TryHandleGuardOrParry(ref float incomingDamage)
        {
            return TryHandleGuardOrParry(ref incomingDamage, 0);
        }

        public bool TryHandleGuardOrParry(ref float incomingDamage, int attackerLevel)
        {
            if (!_isGuarding) return false;

            var stats = HunterStats.Instance;
            var cfg = stats != null ? stats.Balance : GameBalanceConfig.Instance;
            var bonuses = stats != null ? stats.SkillBonuses : default;
            bool isPerfectParry = (Time.time - _guardStartTime) <= (0.22f + bonuses.parryWindowBonus);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.05f);
            CombatVFX.SpawnHitSparks(transform.position + Vector3.up * 1.3f + transform.forward * 0.55f, new Color(1f, 0.85f, 0.35f), isPerfectParry ? 10 : 5);
            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.TriggerShake(0.06f, 0.09f);

            if (isPerfectParry)
            {
                if (stats != null)
                {
                    if ((bonuses.parryHealHp > 0f || bonuses.parryRestoreMp > 0f) && stats.CanTriggerParryHeal())
                    {
                        float sMult = cfg.globalPlayerSustainMultiplier;
                        if (bonuses.parryHealHp > 0f)
                            stats.currentHP = Mathf.Min(stats.maxHP, stats.currentHP + bonuses.parryHealHp * sMult);
                        if (bonuses.parryRestoreMp > 0f)
                            stats.currentMP = Mathf.Min(stats.maxMP, stats.currentMP + bonuses.parryRestoreMp * sMult);
                    }
                    if (bonuses.knightParryCounterWave)
                    {
                        CombatVFX.SpawnShockwaveRing(transform.position, new Color(1.0f, 0.78f, 0.30f), 5.6f, 0.30f);
                        float counterDmg = stats.GetMeleeDamage() * 0.95f;
                        DealImmediateRadialWeaponHits(transform.position + Vector3.up * 0.9f, 3.6f, counterDmg, false, WeaponType.Melee, new Color(1f, 0.80f, 0.32f));
                    }
                }
                FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.15f, "PARRY", new Color(0.96f, 0.84f, 0.42f), 26);
                incomingDamage = 0f;
                return true;
            }

            // Regular Guard Block drains Mana proportional to blow strength; insufficient Mana breaks guard!
            float armorDr = stats != null ? stats.GetArmorDamageReduction(attackerLevel) : 0f;
            float mitigatedIncoming = Mathf.Max(1f, incomingDamage * (1f - armorDr));
            float mpBlockCost = cfg.guardBlockBaseMpCost + mitigatedIncoming * cfg.guardBlockDamageMpRatio;

            if (stats != null && incomingDamage > 0.1f && stats.currentMP < mpBlockCost)
            {
                stats.currentMP = 0f;
                _isGuarding = false;
                if (rigAnimator != null) rigAnimator.isGuarding = false;
                _attackCdTimer = Mathf.Max(_attackCdTimer, 0.65f);

                float guardBreakDmg = Mathf.Max(1f, mitigatedIncoming * cfg.guardBreakDamageTakenRatio);
                if (!stats.IsDebugInfiniteHealthActive)
                {
                    stats.currentHP = Mathf.Max(1f, stats.currentHP - guardBreakDmg);
                }
                FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.15f, $"GUARD BREAK -{guardBreakDmg:F0}", new Color(1f, 0.42f, 0.25f), 24);
                return true;
            }

            if (stats != null && incomingDamage > 0.1f)
            {
                stats.currentMP = Mathf.Max(0f, stats.currentMP - mpBlockCost);
            }

            float blockRatio = bonuses.blockDamageTakenRatio > 0f ? bonuses.blockDamageTakenRatio : cfg.defaultBlockDamageTakenRatio;
            float reduced = incomingDamage > 0.1f ? Mathf.Max(1f, mitigatedIncoming * blockRatio) : 0f;
            if (stats != null && reduced > 0f)
            {
                if (!stats.IsDebugInfiniteHealthActive)
                {
                    stats.currentHP = Mathf.Max(1f, stats.currentHP - reduced);
                }
                if (bonuses.guardBlockRestoreMp > 0f)
                {
                    stats.currentMP = Mathf.Min(stats.maxMP, stats.currentMP + bonuses.guardBlockRestoreMp * cfg.globalPlayerSustainMultiplier);
                }
                if (bonuses.knightParryCounterWave)
                {
                    DealImmediateRadialWeaponHits(transform.position + Vector3.up * 0.9f, 3.4f, mitigatedIncoming * 0.20f, false, WeaponType.Melee, new Color(1f, 0.68f, 0.25f));
                }
            }
            if (reduced > 0f)
            {
                FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.0f, $"BLOCK -{reduced:F0}", new Color(0.78f, 0.84f, 0.90f), 21);
            }
            return true;
        }

        private void Update()
        {
            if (_skillQCdTimer > 0f) _skillQCdTimer -= Time.deltaTime;
            if (_skillRCdTimer > 0f) _skillRCdTimer -= Time.deltaTime;
            if (_ninjaAmbushTimer > 0f) _ninjaAmbushTimer -= Time.deltaTime;
            if (_archerRollBuffTimer > 0f) _archerRollBuffTimer -= Time.deltaTime;
            if (_archerSkillQLockTimer > 0f) _archerSkillQLockTimer -= Time.deltaTime;
            if (_bufferedClickTimer > 0f) _bufferedClickTimer -= Time.deltaTime;
            if (_comboResetTimer > 0f)
            {
                _comboResetTimer -= Time.deltaTime;
                if (_comboResetTimer <= 0f) _comboStep = 0;
            }
            if (_isShurikenReloading)
            {
                _shurikenReloadTimer -= Time.deltaTime;
                if (_shurikenReloadTimer <= 0f)
                {
                    _isShurikenReloading = false;
                    _shurikenReloadTimer = 0f;
                    _shurikenAmmo = MaxShurikenAmmo;
                    if (_activeClass == HeroClassType.Ninja && _activeFbxAnimator != null)
                    {
                        _activeFbxAnimator.SetBool(HashIsReloading, false);
                    }
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("shuriken", 0.05f);
                }
            }

            if (SystemUI.Instance != null && (SystemUI.Instance.IsStatusOpen || SystemUI.Instance.IsCharacterSelectOpen))
            {
                _isGuarding = false;
                _isNinjaAiming = false;
                CancelBowAim();
                if (rigAnimator != null && rigAnimator.enabled) rigAnimator.isGuarding = false;
                if (_activeFbxAnimator != null) _activeFbxAnimator.SetFloat(HashSpeed, 0f);
                return;
            }

            if (_externalKnockbackTimer > 0f)
            {
                _externalKnockbackTimer -= Time.deltaTime;
                float kt = Mathf.Clamp01(_externalKnockbackTimer / Mathf.Max(0.05f, _externalKnockbackDuration));
                Vector3 kbStep = _externalKnockbackVel * (kt * kt * Time.deltaTime);
                if (_cc != null && _cc.enabled)
                    _cc.Move(kbStep);
            }

            if (_cutsceneLocked)
            {
                if (_hasCutsceneFaceTarget)
                {
                    Vector3 toFace = _cutsceneFaceTarget - transform.position;
                    toFace.y = 0f;
                    if (toFace.sqrMagnitude > 0.01f)
                    {
                        transform.rotation = Quaternion.Slerp(
                            transform.rotation,
                            Quaternion.LookRotation(toFace.normalized, Vector3.up),
                            1f - Mathf.Exp(-12f * Time.deltaTime));
                    }
                }

                if (_cc != null && _cc.enabled)
                {
                    if (_cc.isGrounded && _velocity.y < 0f) _velocity.y = -2.5f;
                    _velocity.y += gravity * Time.deltaTime;
                    _cc.Move(_velocity * Time.deltaTime);
                }

                if (_activeFbxAnimator != null) _activeFbxAnimator.SetFloat(HashSpeed, 0f);
                return;
            }

            HandleGuardInput();
            HandleMovement();
            HandleCombatAndSkills();

            if (_activeFbxAnimator != null)
            {
                _activeFbxAnimator.SetFloat(HashSpeed, _smoothedPlanarVel.magnitude);
            }
        }

        private void HandleGuardInput()
        {
            if (_isKnightLeapingR || _isKnightWhirlwindingQ)
            {
                _isGuarding = false;
                _isNinjaAiming = false;
                if (rigAnimator != null) rigAnimator.isGuarding = false;
                return;
            }

            var mouse = Mouse.current;
            bool wantRmb = mouse != null && mouse.rightButton.isPressed;
            bool usingShuriken = HunterStats.Instance != null
                ? HunterStats.Instance.activeWeapon == WeaponType.Shuriken
                : _activeClass == HeroClassType.Ninja;
            if (usingShuriken)
            {
                _isGuarding = false;
                _isNinjaAiming = wantRmb && _dashTimer <= 0f;
                if (rigAnimator != null) rigAnimator.isGuarding = false;
                return;
            }

            _isNinjaAiming = false;
            if (wantRmb && !_isGuarding)
            {
                _guardStartTime = Time.time;
            }
            _isGuarding = wantRmb;
            if (rigAnimator != null) rigAnimator.isGuarding = _isGuarding;
        }

        private void HandleWeaponSwitch()
        {
            var kb = Keyboard.current;
            if (kb == null || HunterStats.Instance == null) return;

            if (kb.digit1Key.wasPressedThisFrame) HunterStats.Instance.SwitchWeapon(WeaponType.Melee);
            else if (kb.digit2Key.wasPressedThisFrame) HunterStats.Instance.SwitchWeapon(WeaponType.Bow);
            else if (kb.digit3Key.wasPressedThisFrame) HunterStats.Instance.SwitchWeapon(WeaponType.Shuriken);
        }

        private void HandleMovement()
        {
            if (_isKnightLeapingR)
            {
                if (_dashCdTimer > 0f) _dashCdTimer -= Time.deltaTime;
                _smoothedPlanarVel = Vector3.zero;
                return;
            }

            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.capsLockKey.wasPressedThisFrame) _walkToggle = !_walkToggle;
            bool isWalking = _walkToggle || kb.leftAltKey.isPressed;

            bool grounded = _cc.isGrounded;
            if (grounded && _velocity.y < 0f) _velocity.y = -2.5f;

            float h = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float v = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);

            Vector3 camForward = playerCamera != null ? Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 camRight = playerCamera != null ? Vector3.ProjectOnPlane(playerCamera.transform.right, Vector3.up).normalized : Vector3.right;
            Vector3 moveDir = (camForward * v + camRight * h).normalized;

            var bonuses = HunterStats.Instance != null ? HunterStats.Instance.SkillBonuses : default;
            float moveSpeed = HunterStats.Instance != null ? HunterStats.Instance.GetMoveSpeed() : 5.6f;
            if (_archerRollBuffTimer > 0f) moveSpeed *= (1f + bonuses.rollBuffMoveSpeed);
            if (isWalking) moveSpeed *= walkSpeedMultiplier;
            if (_isGuarding) moveSpeed *= 0.55f * Mathf.Max(1f, bonuses.guardMoveSpeedMult);
            else if (_archerSkillQLockTimer > 0f || _isNinjaThrowingGiantR) moveSpeed *= 0.35f;
            else if (_isBowAiming) moveSpeed *= 0.50f * Mathf.Max(1f, bonuses.bowAimMoveMult);
            else if (_isNinjaAiming) moveSpeed *= 0.78f;
            if (_attackCdTimer > 0.12f) moveSpeed *= 0.62f;

            if (_dashCdTimer > 0f) _dashCdTimer -= Time.deltaTime;
            if (kb.leftShiftKey.wasPressedThisFrame && _dashCdTimer <= 0f && !_isNinjaThrowingGiantR)
            {
                var stats = HunterStats.Instance;
                var cfg = stats != null ? stats.Balance : GameBalanceConfig.Instance;
                float dashMpNeeded = (cfg != null && cfg.dashMpCost > 0f && stats != null)
                    ? stats.GetEffectiveMpCost(cfg.dashMpCost)
                    : 0f;

                if (dashMpNeeded > 0f && stats != null && !stats.TrySpendMP(dashMpNeeded))
                {
                    FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.1f, "LOW MP", new Color(0.65f, 0.82f, 0.92f), 20);
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                }
                else
                {
                    if (_isBowAiming)
                    {
                        ReleaseChargedBowShot();
                    }
                    _dashDirection = moveDir.sqrMagnitude > 0.01f ? moveDir : transform.forward;
                    _dashBrakingDustSpawned = false;
                    _archerRollTrailDustSpawned = false;
                    _attackLungeTimer = 0f;

                    float dashCdr = stats != null ? stats.GetEffectiveCooldownReduction(bonuses.dashCooldownReductionPct) : 0f;

                    if (_activeClass == HeroClassType.Ninja)
                    {
                        _dashTimer = 0.34f;
                        _dashCdTimer = Mathf.Max(0.75f, (cfg.ninjaDashCooldown + bonuses.dashFlatCooldownPenalty) * (1f - dashCdr));
                        _ninjaDashStartPos = transform.position;
                        _ninjaTeleportPending = true;
                        _ninjaTeleportTimer = 0.12f;
                        if (bonuses.ambushBuffDuration > 0f) _ninjaAmbushTimer = bonuses.ambushBuffDuration;
                        if (bonuses.shadowDashRestoreMp > 0f && stats != null)
                        {
                            stats.currentMP = Mathf.Min(stats.maxMP, stats.currentMP + bonuses.shadowDashRestoreMp * cfg.globalPlayerSustainMultiplier);
                        }
                        if (bonuses.ninjaDashReloadsAmmo)
                        {
                            if (_isShurikenReloading)
                            {
                                _isShurikenReloading = false;
                                _shurikenReloadTimer = 0f;
                                if (_activeFbxAnimator != null) _activeFbxAnimator.SetBool(HashIsReloading, false);
                            }
                            _shurikenAmmo = Mathf.Min(MaxShurikenAmmo, _shurikenAmmo + 2);
                        }
                        if (bonuses.hasShadowDashClone)
                        {
                            StartCoroutine(NinjaShadowCloneDetonateRoutine(transform.position, transform.rotation));
                        }
                        CombatVFX.SpawnShadowSmokeBurst(transform.position, 44);
                        SetNinjaBodyVisible(false);
                        if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.TriggerShake(0.03f, 0.08f);
                        if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("shuriken", 0.10f);
                    }
                    else if (_activeClass == HeroClassType.Archer)
                    {
                        _dashTimer = 0.48f;
                        _dashCdTimer = Mathf.Max(0.72f, cfg.archerDashCooldown * (1f - dashCdr));
                        if (bonuses.rollBuffDuration > 0f) _archerRollBuffTimer = bonuses.rollBuffDuration;
                        if (bonuses.archerRollInstantDraw) _archerInstantDrawReady = true;
                        if (bonuses.archerGaleDecoyRoll && stats != null)
                        {
                            CombatVFX.SpawnShockwaveRing(transform.position, new Color(0.55f, 1.0f, 0.65f), 5.2f, 0.25f);
                            DealImmediateRadialWeaponHits(transform.position + Vector3.up * 0.8f, 3.4f, stats.GetBowDamage() * 0.35f, false, WeaponType.Bow, new Color(0.62f, 1.0f, 0.68f));
                        }
                        CombatVFX.SpawnArcherRollDust(transform.position, _dashDirection, 0.72f);
                        if (_activeFbxAnimator != null) _activeFbxAnimator.SetTrigger(HashDash);
                        if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.TriggerShake(0.025f, 0.08f);
                        if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("bow", 0.10f);
                    }
                    else
                    {
                        _knightDashHitTargets.Clear();
                        _dashTimer = dashDuration;
                        _dashCdTimer = Mathf.Max(0.80f, cfg.knightDashCooldown * (1f - dashCdr));
                        CombatVFX.SpawnDashLaunchBurst(transform.position, _dashDirection);
                        if (rigAnimator != null && rigAnimator.enabled) rigAnimator.TriggerDash(dashDuration);
                        if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.TriggerShake(0.035f, 0.10f);
                        if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.14f);
                    }
                }
            }

            if (_dashTimer > 0f)
            {
                _dashTimer -= Time.deltaTime;
                if (_activeClass == HeroClassType.Ninja)
                {
                    if (_ninjaTeleportPending)
                    {
                        _ninjaTeleportTimer -= Time.deltaTime;
                        _smoothedPlanarVel = Vector3.zero;
                        if (_ninjaTeleportTimer <= 0f)
                        {
                            _ninjaTeleportPending = false;
                            _cc.Move(_dashDirection * (6.8f + bonuses.shadowBlinkExtraDistance));
                            CombatVFX.SpawnDarkBlinkTrail(_ninjaDashStartPos, transform.position);
                            CombatVFX.SpawnShadowSmokeBurst(transform.position, 48);
                            SetNinjaBodyVisible(true);
                            if (_activeFbxAnimator != null)
                            {
                                _activeFbxAnimator.Play("Ninja_Dash_Teleport_Unity", 0, 0.45f);
                            }
                            if (bonuses.ninjaDashRazorNova && HunterStats.Instance != null)
                            {
                                SpawnNinjaRazorNova(3, HunterStats.Instance.GetShurikenDamage() * 0.50f);
                            }
                            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.TriggerShake(0.045f, 0.10f);
                        }
                    }
                    else
                    {
                        // Emerge forward out of the arrival smoke
                        float emergeSpeed = Mathf.Max(moveSpeed * 0.85f, 4.8f);
                        _cc.Move(_dashDirection * (emergeSpeed * Time.deltaTime));
                        _smoothedPlanarVel = _dashDirection * moveSpeed;
                    }
                }
                else
                {
                    float activeDashDur = _activeClass == HeroClassType.Archer ? 0.48f : Mathf.Max(0.05f, dashDuration);
                    float knightLowHpMult = (_activeClass == HeroClassType.Knight && bonuses.knightBloodlustDash && HunterStats.Instance != null && HunterStats.Instance.IsLowHpFrenzyActive) ? 1.15f : 1f;
                    float activeDashSpd = _activeClass == HeroClassType.Archer ? 13.5f * Mathf.Min(1.22f, Mathf.Max(1f, bonuses.dashSpeedMult)) : dashSpeed * knightLowHpMult;
                    float dashProgress = 1f - Mathf.Clamp01(_dashTimer / activeDashDur);

                    float currentDashSpeed;
                    if (dashProgress < 0.14f)
                    {
                        currentDashSpeed = Mathf.Lerp(0.76f, 1.16f, dashProgress / 0.14f) * activeDashSpd;
                    }
                    else if (dashProgress < 0.58f)
                    {
                        currentDashSpeed = Mathf.Lerp(1.16f, 0.96f, (dashProgress - 0.14f) / 0.44f) * activeDashSpd;
                    }
                    else
                    {
                        float easeOut = Mathf.SmoothStep(0f, 1f, (dashProgress - 0.58f) / 0.42f);
                        float endSpeed = moveDir.sqrMagnitude > 0.01f ? moveSpeed : moveSpeed * 0.22f;
                        currentDashSpeed = Mathf.Lerp(0.96f * activeDashSpd, endSpeed, easeOut);
                    }

                    if (_activeClass == HeroClassType.Archer && dashProgress >= 0.36f && !_archerRollTrailDustSpawned && grounded)
                    {
                        _archerRollTrailDustSpawned = true;
                        CombatVFX.SpawnArcherRollDust(transform.position, _dashDirection, 0.52f);
                    }

                    if (dashProgress >= 0.74f && !_dashBrakingDustSpawned && grounded)
                    {
                        _dashBrakingDustSpawned = true;
                        CombatVFX.SpawnSandDustCloud(transform.position, _activeClass == HeroClassType.Archer ? 0.45f : 0.58f);
                    }

                    _cc.Move(_dashDirection * (currentDashSpeed * Time.deltaTime));
                    _smoothedPlanarVel = _dashDirection * Mathf.Min(currentDashSpeed, moveSpeed);
                    if (rigAnimator != null && rigAnimator.enabled) rigAnimator.SetDashState(_dashTimer > 0f, dashProgress);

                    if (_activeClass == HeroClassType.Knight && bonuses.knightDashShieldBash && HunterStats.Instance != null)
                    {
                        Collider[] bashHits = Physics.OverlapSphere(transform.position + Vector3.up * 1.0f, 1.85f);
                        for (int bh = 0; bh < bashHits.Length; bh++)
                        {
                            if (bashHits[bh].CompareTag("Player")) continue;
                            var target = bashHits[bh].GetComponentInParent<IDamageable>();
                            if (target == null || !_knightDashHitTargets.Add(target)) continue;

                            float bashDmg = HunterStats.Instance.GetMeleeDamage() * 0.70f;
                            Vector3 pt = bashHits[bh].ClosestPoint(transform.position + Vector3.up * 1.0f);
                            target.TakeHit(bashDmg, false, pt, WeaponType.Melee);
                            HunterStats.Instance.ActivateBulwarkMitigation(2.5f);
                            if (bonuses.knightBloodlustDash && HunterStats.Instance.IsLowHpFrenzyActive)
                            {
                                HunterStats.Instance.currentHP = Mathf.Min(HunterStats.Instance.maxHP, HunterStats.Instance.currentHP + 3.5f * HunterStats.Instance.Balance.globalPlayerSustainMultiplier);
                            }
                            CombatVFX.SpawnHitSparks(pt, new Color(1.0f, 0.80f, 0.34f), 9);
                            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("hit", 0.06f);
                        }
                    }
                }
            }
            else
            {
                if (_ninjaTeleportPending)
                {
                    _ninjaTeleportPending = false;
                    SetNinjaBodyVisible(true);
                }
                if (rigAnimator != null) rigAnimator.SetDashState(false, 1f);

                // Framerate-independent heavy armored momentum for smooth Idle <-> Walk <-> Run transitions
                Vector3 targetPlanarVel = moveDir * moveSpeed;
                float accelRate = moveDir.sqrMagnitude > 0.01f ? 11.5f : 13.5f;
                float smoothT = 1f - Mathf.Exp(-accelRate * Time.deltaTime);
                _smoothedPlanarVel = Vector3.Lerp(_smoothedPlanarVel, targetPlanarVel, smoothT);

                Vector3 combatLungeVel = Vector3.zero;
                if (_attackLungeTimer > 0f)
                {
                    _attackLungeTimer -= Time.deltaTime;
                    float lt = 1f - Mathf.Clamp01(_attackLungeTimer / Mathf.Max(0.05f, _attackLungeDuration));
                    if (lt > 0.18f && lt < 0.88f)
                    {
                        float bell = Mathf.Sin(((lt - 0.18f) / 0.70f) * Mathf.PI);
                        combatLungeVel = _attackLungeDir * (_attackLungePeakSpeed * bell);
                    }
                }

                _cc.Move((_smoothedPlanarVel + combatLungeVel) * Time.deltaTime);
            }

            Transform locked = ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.LockedTarget : null;
            if (_dashTimer > 0f && _dashDirection.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_dashDirection), 1f - Mathf.Exp(-26f * Time.deltaTime));
            }
            else if (locked != null)
            {
                Vector3 toLock = Vector3.ProjectOnPlane(locked.position - transform.position, Vector3.up);
                if (toLock.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toLock.normalized), 1f - Mathf.Exp(-16f * Time.deltaTime));
                }
            }
            else if ((_isBowAiming || _isNinjaAiming) && playerCamera != null)
            {
                Vector3 aimDir = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up);
                if (aimDir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(aimDir.normalized), 1f - Mathf.Exp(-18f * Time.deltaTime));
                }
            }
            else if (moveDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-13f * Time.deltaTime));
            }

            if (grounded && kb.spaceKey.wasPressedThisFrame)
            {
                _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                _isJumpAirborne = true;
                if (_activeClass == HeroClassType.Ninja && _activeFbxAnimator != null)
                {
                    _activeFbxAnimator.SetTrigger(HashJump);
                }
            }

            _velocity.y += gravity * Time.deltaTime;
            _cc.Move(_velocity * Time.deltaTime);

            float floorY = SoloLeveling.World.WorldHeightField.GetHeight(transform.position.x, transform.position.z);
            if (transform.position.y < floorY)
            {
                _cc.enabled = false;
                transform.position = new Vector3(transform.position.x, floorY + 0.02f, transform.position.z);
                _cc.enabled = true;
                if (_velocity.y < 0f) _velocity.y = -1f;
                _isJumpAirborne = false;
            }
            else if (_cc.isGrounded && _velocity.y <= 0f)
            {
                _isJumpAirborne = false;
            }

            bool archerAirborne = _activeClass == HeroClassType.Archer
                && _dashTimer <= 0f
                && !_cc.isGrounded
                && (_isJumpAirborne || _velocity.y > 1.4f || (transform.position.y - floorY) > 0.35f);
            float targetAirWeight = archerAirborne ? (_isBowAiming ? 1f : 0.72f) : 0f;
            float airBlendRate = archerAirborne ? 10.5f : 14f;
            _archerAirPoseWeight = Mathf.MoveTowards(_archerAirPoseWeight, targetAirWeight, airBlendRate * Time.deltaTime);
        }

        private void CancelBowAim()
        {
            if (!_isBowAiming) return;
            _isBowAiming = false;
            _bowChargeTime = 0f;
            _bowFullChargeCuePlayed = false;
            if (_activeFbxAnimator != null) _activeFbxAnimator.SetBool(HashIsAiming, false);
        }

        private void ReleaseChargedBowShot()
        {
            if (!_isBowAiming || HunterStats.Instance == null) return;

            var stats = HunterStats.Instance;
            var bonuses = stats.SkillBonuses;
            float equipAtkSpd = stats.GetEffectiveAttackSpeedMultiplier();
            float agiBonus = Mathf.Min((stats.EffectiveAgility - 1) * 0.004f, 0.12f);

            float chargeMult = Mathf.Max(0.75f, bonuses.bowChargeSpeedMult) * equipAtkSpd;
            if (_archerInstantDrawReady && bonuses.archerRollInstantDraw) chargeMult *= 1.38f;
            float fullChargeDur = 0.85f / Mathf.Min(1.85f, chargeMult);

            float chargeT = Mathf.Clamp01((_bowChargeTime - 0.12f) / Mathf.Max(0.22f, fullChargeDur - 0.12f));
            float maxMult = 1.45f + bonuses.bowFullChargeBonusMult;
            float dmgMult = Mathf.Lerp(0.82f, maxMult, chargeT);
            float arrowSpeed = Mathf.Lerp(32f, 52f, chargeT) * Mathf.Max(1f, bonuses.bowVelocityMult);

            _isBowAiming = false;
            _bowChargeTime = 0f;
            _bowFullChargeCuePlayed = false;
            _archerInstantDrawReady = false;
            _bowStringTwangTimer = _bowStringTwangDuration;
            if (_archerDrawnArrow != null) _archerDrawnArrow.SetActive(false);
            if (_activeFbxAnimator != null) _activeFbxAnimator.SetBool(HashIsAiming, false);

            bool blightedShot = (chargeT >= 0.92f && bonuses.blightedFullChargeBonus > 0f);
            if (blightedShot)
            {
                dmgMult *= (1f + bonuses.blightedFullChargeBonus);
                if (!stats.IsDebugInfiniteHealthActive && bonuses.blightedFullChargeHpCostPct > 0f && stats.currentHP > stats.maxHP * 0.15f)
                {
                    float drain = Mathf.Max(1f, stats.maxHP * bonuses.blightedFullChargeHpCostPct);
                    stats.currentHP = Mathf.Max(1f, stats.currentHP - drain);
                }
            }

            int pierceCount = (chargeT >= 0.90f) ? bonuses.archerPiercingCount : 0;
            _bowShotCounter++;
            bool markOnHit = (_bowShotCounter % 3 == 0);

            _attackCdTimer = Mathf.Max(0.20f, ((0.36f - agiBonus * 0.5f) * (1f - bonuses.bowRecoveryReduction)) / equipAtkSpd);
            PerformRangedAttack(WeaponType.Bow, 1, 0f, dmgMult, arrowSpeed, triggerAttackAnim: false, darkTrail: blightedShot, yawSpreadOffset: 0f, pierceCount: pierceCount, markOnHit: markOnHit);

            if (_bowShotCounter % 3 == 0)
            {
                if (bonuses.twinArrowExtraDamageRatio > 0f)
                {
                    PerformRangedAttack(WeaponType.Bow, 1, 0f, dmgMult * bonuses.twinArrowExtraDamageRatio, arrowSpeed, triggerAttackAnim: false, darkTrail: blightedShot, yawSpreadOffset: 3.5f, pierceCount: pierceCount, markOnHit: true);
                }
                if (bonuses.hasShadowEchoArrows)
                {
                    StartCoroutine(ArcherShadowEchoArrowsRoutine(dmgMult * 0.32f, arrowSpeed * 1.05f, pierceCount, markOnHit));
                }
            }
        }

        private void HandleCombatAndSkills()
        {
            if (_attackCdTimer > 0f) _attackCdTimer -= Time.deltaTime;
            if (_isKnightLeapingR) return;

            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (HunterStats.Instance == null) return;

            var bonuses = HunterStats.Instance.SkillBonuses;
            float frenzySpeedBonus = HunterStats.Instance.IsLowHpFrenzyActive ? bonuses.lowHpSpeedBonus : 0f;

            if (kb != null && kb.qKey.wasPressedThisFrame && HunterStats.Instance.IsSkillQUnlocked() && _skillQCdTimer <= 0f)
            {
                if (HunterStats.Instance.activeWeapon == WeaponType.Melee && (_isKnightWhirlwindingQ || _dashTimer > 0f || _isGuarding))
                {
                    return;
                }
                float qMpCost = HunterStats.Instance.GetEffectiveMpCost(HunterStats.Instance.Balance.skillQBaseMpCost);
                if (HunterStats.Instance.TrySpendMP(qMpCost))
                {
                    CancelBowAim();
                    _skillQCdTimer = ActiveSkillQCooldown;
                    PerformWeaponSkillQ();
                    return;
                }
                FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.1f, "LOW MP", new Color(0.65f, 0.82f, 0.92f), 20);
            }

            if (kb != null && kb.rKey.wasPressedThisFrame && HunterStats.Instance.IsSkillRUnlocked() && _skillRCdTimer <= 0f)
            {
                WeaponType activeWeapon = HunterStats.Instance.activeWeapon;
                if (activeWeapon == WeaponType.Melee)
                {
                    // Block during another active skill, dash, guard, or external knockback without consuming MP/CD
                    if (_isKnightLeapingR || _isKnightWhirlwindingQ || _dashTimer > 0f || _isGuarding || _externalKnockbackTimer > 0f)
                    {
                        return;
                    }

                    float knightRMpCost = ActiveSkillRMpCost;
                    if (HunterStats.Instance.TrySpendMP(knightRMpCost))
                    {
                        CancelBowAim();
                        _skillRCdTimer = ActiveSkillRCooldown;
                        PerformKnightLeapSlamR();
                        return;
                    }
                    FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.1f, "LOW MP", new Color(0.65f, 0.82f, 0.92f), 20);
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                    return;
                }

                if (activeWeapon == WeaponType.Shuriken)
                {
                    if (_isNinjaThrowingGiantR || _dashTimer > 0f || _externalKnockbackTimer > 0f)
                    {
                        return;
                    }

                    float ninjaRMpCost = ActiveSkillRMpCost;
                    if (HunterStats.Instance.TrySpendMP(ninjaRMpCost))
                    {
                        CancelBowAim();
                        _skillRCdTimer = ActiveSkillRCooldown;
                        PerformNinjaGiantShurikenR();
                        return;
                    }
                    FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.1f, "LOW MP", new Color(0.65f, 0.82f, 0.92f), 20);
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                    return;
                }

                float rMpCost = HunterStats.Instance.GetEffectiveMpCost(HunterStats.Instance.Balance.skillRBaseMpCost);
                if (HunterStats.Instance.TrySpendMP(rMpCost))
                {
                    CancelBowAim();
                    _skillRCdTimer = ActiveSkillRCooldown;
                    PerformShockwaveR();
                    return;
                }
                FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.1f, "LOW MP", new Color(0.65f, 0.82f, 0.92f), 20);
            }

            WeaponType w = HunterStats.Instance.activeWeapon;
            float agiBonus = Mathf.Min((HunterStats.Instance.EffectiveAgility - 1) * 0.004f, 0.12f);
            float equipAtkSpd = HunterStats.Instance.GetEffectiveAttackSpeedMultiplier();

            // Hold-to-aim & release-to-shoot for Bow (hold LMB as long as desired, fire on release)
            if (w == WeaponType.Bow)
            {
                if (_isGuarding)
                {
                    CancelBowAim();
                    return;
                }

                bool holdingLmb = mouse != null && mouse.leftButton.isPressed;
                if (holdingLmb && !_isBowAiming && _attackCdTimer <= 0f && _dashTimer <= 0f && _archerSkillQLockTimer <= 0f)
                {
                    _isBowAiming = true;
                    _bowChargeTime = 0f;
                    _bowFullChargeCuePlayed = false;
                    if (_activeFbxAnimator != null) _activeFbxAnimator.SetBool(HashIsAiming, true);
                }

                if (_isBowAiming)
                {
                    float chargeMult = Mathf.Max(0.75f, bonuses.bowChargeSpeedMult) * equipAtkSpd;
                    if (_archerInstantDrawReady && bonuses.archerRollInstantDraw) chargeMult *= 1.38f;
                    float fullChargeDur = 0.85f / Mathf.Min(1.85f, chargeMult);
                    if (holdingLmb)
                    {
                        _bowChargeTime += Time.deltaTime;
                        if (!_bowFullChargeCuePlayed && _bowChargeTime >= fullChargeDur)
                        {
                            _bowFullChargeCuePlayed = true;
                            Vector3 bowHandPos = transform.position + Vector3.up * 1.38f + transform.forward * 0.65f;
                            CombatVFX.SpawnHitSparks(bowHandPos, new Color(0.45f, 1.0f, 0.55f), 6);
                        }
                    }
                    else
                    {
                        ReleaseChargedBowShot();
                    }
                }
                return;
            }

            CancelBowAim();

            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                _shurikenHoldTimer = 0f;
                if (_attackCdTimer <= 0.14f)
                {
                    _bufferedClickTimer = 0.15f;
                }
            }
            else if (w == WeaponType.Shuriken && mouse != null && mouse.leftButton.isPressed)
            {
                // Require an intentional hold (~0.34s) before auto-firing so a single click never throws two shurikens
                _shurikenHoldTimer += Time.deltaTime;
                if (_shurikenHoldTimer >= 0.34f && _attackCdTimer <= 0f)
                {
                    _bufferedClickTimer = 0.10f;
                }
            }
            else
            {
                _shurikenHoldTimer = 0f;
            }

            if (!_isGuarding && _bufferedClickTimer > 0f && _attackCdTimer <= 0f)
            {
                _bufferedClickTimer = 0f;

                switch (w)
                {
                    case WeaponType.Melee:
                        bool isFinisher = (_comboStep == 2);
                        float meleeRecMult = Mathf.Max(0.62f, 1f - bonuses.meleeRecoveryReduction);
                        _attackCdTimer = Mathf.Max(0.26f, (((isFinisher ? 0.92f : 0.56f) - agiBonus * 0.5f) * meleeRecMult) / equipAtkSpd);
                        PerformMeleeAttack();
                        break;

                    case WeaponType.Shuriken:
                        if (_isShurikenReloading) break;
                        bool isLastStar = bonuses.ninjaLastStarFinale && _shurikenAmmo == 1;
                        _shurikenAmmo = Mathf.Max(0, _shurikenAmmo - 1);
                        float starRecMult = Mathf.Max(0.65f, 1f - bonuses.shurikenFireRateReduction);
                        _attackCdTimer = Mathf.Max(0.20f, ((0.33f - agiBonus * 0.25f) * starRecMult) / equipAtkSpd);
                        float clipMult = _ninjaSacrificeClipBuff ? 1.14f : 1f;
                        if (isLastStar)
                        {
                            PerformRangedAttack(WeaponType.Shuriken, 1, 0f, 1.25f * clipMult, darkTrail: _ninjaSacrificeClipBuff, forceCrit: true);
                        }
                        else
                        {
                            bool twinThrow = bonuses.twinStarChance > 0f && Random.value < bonuses.twinStarChance;
                            if (twinThrow)
                                PerformRangedAttack(WeaponType.Shuriken, 2, 4.5f, 0.775f * clipMult, darkTrail: _ninjaSacrificeClipBuff);
                            else
                                PerformRangedAttack(WeaponType.Shuriken, 1, 0f, 1f * clipMult, darkTrail: _ninjaSacrificeClipBuff);
                        }
                        if (_shurikenAmmo <= 0)
                        {
                            _ninjaSacrificeClipBuff = false;
                            if (bonuses.ninjaCrimsonSacrificeClip && (HunterStats.Instance.IsDebugInfiniteHealthActive || HunterStats.Instance.currentHP > HunterStats.Instance.maxHP * 0.20f))
                            {
                                if (!HunterStats.Instance.IsDebugInfiniteHealthActive)
                                {
                                    float drain = Mathf.Max(1f, HunterStats.Instance.maxHP * 0.05f);
                                    HunterStats.Instance.currentHP = Mathf.Max(1f, HunterStats.Instance.currentHP - drain);
                                }
                                _ninjaSacrificeClipBuff = true;
                                FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.0f, "BLOOD CLIP", new Color(0.95f, 0.28f, 0.40f), 19);
                            }
                            _isShurikenReloading = true;
                            _shurikenReloadTimer = ActiveShurikenReloadDuration;
                            if (_activeClass == HeroClassType.Ninja && _activeFbxAnimator != null)
                            {
                                _activeFbxAnimator.SetBool(HashIsReloading, true);
                            }
                        }
                        break;
                }
            }
        }

        private void OrientForAttack()
        {
            Transform locked = ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.LockedTarget : null;
            if (locked != null)
            {
                Vector3 toLock = Vector3.ProjectOnPlane(locked.position - transform.position, Vector3.up);
                if (toLock.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(toLock.normalized);
                    return;
                }
            }

            if (playerCamera != null)
            {
                Vector3 lookDir = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up).normalized;
                if (lookDir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(lookDir);
            }
        }

        private void PerformMeleeAttack()
        {
            OrientForAttack();

            int step = _comboStep;
            _comboStep = (_comboStep + 1) % 3;
            _comboResetTimer = 1.45f;

            if (rigAnimator != null) rigAnimator.TriggerAttack(step, WeaponType.Melee, step == 2 ? 0.58f : 0.46f);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing");

            var stats = HunterStats.Instance;
            var bonuses = stats.SkillBonuses;
            float reachMult = Mathf.Max(1f, bonuses.meleeReachMult);

            _attackLungeDir = transform.forward;
            _attackLungeDuration = step == 2 ? 0.52f : 0.42f;
            _attackLungeTimer = _attackLungeDuration;
            _attackLungePeakSpeed = (step == 2 ? 3.8f : 2.5f) * Mathf.Max(1f, bonuses.meleeLungeMult);
            CombatVFX.SpawnSandDustCloud(transform.position, step == 2 ? 1.0f : 0.65f);

            Vector3 origin = transform.position + Vector3.up * 1.1f + transform.forward * (1.55f * reachMult);
            Collider[] hits = Physics.OverlapSphere(origin, 2.3f * reachMult);
            bool abyssalFinisher = (step == 2 && bonuses.abyssalFinisherBonus > 0f);
            float comboMult = step == 2
                ? (1.28f + bonuses.meleeFinisherBonusMult) * (abyssalFinisher ? (1f + bonuses.abyssalFinisherBonus) : 1f)
                : (step == 1 ? 1.08f : 1.0f);

            if (abyssalFinisher)
            {
                if (!stats.IsDebugInfiniteHealthActive && bonuses.abyssalFinisherHpCostPct > 0f && stats.currentHP > stats.maxHP * 0.15f)
                {
                    float drain = Mathf.Max(1f, stats.maxHP * bonuses.abyssalFinisherHpCostPct);
                    stats.currentHP = Mathf.Max(1f, stats.currentHP - drain);
                }
                CombatVFX.SpawnShockwaveRing(origin, new Color(0.58f, 0.22f, 0.90f), 3.4f, 0.24f, includeDust: false);
            }

            bool hitAnything = false;
            bool anyCrit = false;

            stats.IsDarkSkillContext = abyssalFinisher;
            try
            {
                foreach (var col in hits)
                {
                    if (col.CompareTag("Player")) continue;
                    var dmgTarget = col.GetComponentInParent<IDamageable>();
                    if (dmgTarget != null)
                    {
                        hitAnything = true;
                        bool crit = Random.value < stats.GetCritChance();
                        if (crit) anyCrit = true;
                        float dmg = stats.GetMeleeDamage() * comboMult * (crit ? stats.GetCritMultiplier() : 1f);
                        var debuff = EnemyStatusDebuff.Find(dmgTarget);
                        if (debuff != null) dmg *= debuff.GetIncomingDamageMultiplier(WeaponType.Melee);
                        Vector3 hitPt = col.ClosestPoint(origin);
                        dmgTarget.TakeHit(dmg, crit, hitPt, WeaponType.Melee);
                        if (bonuses.knightSunderArmor)
                        {
                            EnemyStatusDebuff.GetOrAdd(dmgTarget)?.ApplySunder();
                        }
                        stats.OnSkillTreeHitFeedback(WeaponType.Melee, crit);
                        CombatVFX.SpawnHitSparks(hitPt, abyssalFinisher ? new Color(0.74f, 0.30f, 1.0f) : (crit ? new Color(1f, 0.78f, 0.22f) : new Color(1f, 0.88f, 0.62f)), crit ? 9 : 5);
                    }
                }
            }
            finally
            {
                stats.IsDarkSkillContext = false;
            }

            if (hitAnything)
            {
                _meleeHitCounter++;
                if (bonuses.hasShadowMeleePulse && _meleeHitCounter % 4 == 0)
                {
                    StartCoroutine(KnightShadowPulseSingleRoutine(stats.GetMeleeDamage() * 0.35f, 3.6f));
                }

                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play(anyCrit ? "crit" : "hit");
                if (ThirdPersonCamera.Instance != null)
                    ThirdPersonCamera.Instance.TriggerShake(anyCrit || step == 2 ? 0.08f : 0.04f, 0.09f);
                if ((anyCrit || step == 2) && !_inHitstop)
                    StartCoroutine(HitstopRoutine(0.040f));
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Keep hook empty unless diagnostics are explicitly needed; avoids bottom-left console spam.
        }

        private IEnumerator HitstopRoutine(float duration)
        {
            _inHitstop = true;
            Time.timeScale = 0.08f;
            yield return new WaitForSecondsRealtime(duration);
            Time.timeScale = 1f;
            _inHitstop = false;
        }

        private void PerformRangedAttack(WeaponType wType, int count, float spreadAngleDeg, float dmgMultiplier, float customBowSpeed = 46f, bool triggerAttackAnim = true, bool darkTrail = false, float yawSpreadOffset = 0f, int pierceCount = 0, bool markOnHit = false, bool forceCrit = false)
        {
            Camera activeCam = playerCamera != null ? playerCamera : Camera.main;
            if (activeCam == null) return;
            if (playerCamera == null) playerCamera = activeCam;
            OrientForAttack();

            if (rigAnimator != null && rigAnimator.enabled) rigAnimator.TriggerAttack(0, wType, 0.30f);
            if (triggerAttackAnim && _activeFbxAnimator != null) _activeFbxAnimator.SetTrigger(HashAttack);

            Transform locked = ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.LockedTarget : null;
            Vector3 spawnPos;
            Vector3 aimPoint;

            if (wType == WeaponType.Bow)
            {
                if (locked != null)
                {
                    aimPoint = locked.position + Vector3.up * 1.25f;
                }
                else
                {
                    aimPoint = activeCam.transform.position + activeCam.transform.forward * 65f;
                    float minCamHitDist = Vector3.Distance(activeCam.transform.position, transform.position) + 0.5f;
                    RaycastHit[] camHits = Physics.RaycastAll(activeCam.transform.position, activeCam.transform.forward, 95f, ~0, QueryTriggerInteraction.Ignore);
                    float bestDist = float.MaxValue;
                    for (int h = 0; h < camHits.Length; h++)
                    {
                        if (camHits[h].distance < minCamHitDist || camHits[h].distance >= bestDist) continue;
                        if (camHits[h].collider.CompareTag("Player") || camHits[h].collider.transform.IsChildOf(transform)) continue;
                        bestDist = camHits[h].distance;
                        aimPoint = camHits[h].point;
                    }
                }

                spawnPos = transform.position + Vector3.up * 1.44f + transform.forward * 0.85f + transform.right * 0.14f;
            }
            else
            {
                spawnPos = transform.position + Vector3.up * 1.42f + transform.forward * 0.68f + transform.right * 0.16f;
                if (locked != null)
                {
                    aimPoint = locked.position + Vector3.up * 1.25f;
                }
                else
                {
                    aimPoint = ComputeShurikenAimPoint(activeCam, ref spawnPos);
                }
            }

            Vector3 toAim = aimPoint - spawnPos;
            Vector3 baseDir = toAim.sqrMagnitude > 0.0001f ? toAim.normalized : activeCam.transform.forward;

            var stats = HunterStats.Instance;
            var bonuses = stats.SkillBonuses;
            bool ambushActive = (wType == WeaponType.Shuriken && _ninjaAmbushTimer > 0f);
            bool rollCritActive = (wType == WeaponType.Bow && _archerRollBuffTimer > 0f);
            if (ProceduralSFX.Instance != null)
            {
                ProceduralSFX.Instance.Play(wType == WeaponType.Bow ? "bow" : "shuriken");
            }

            for (int i = 0; i < count; i++)
            {
                float angleOffset = (count == 1 ? 0f : Mathf.Lerp(-spreadAngleDeg, spreadAngleDeg, (float)i / (count - 1))) + yawSpreadOffset;
                Vector3 dir = Quaternion.AngleAxis(angleOffset, Vector3.up) * baseDir;

                float rawCrit = stats.GetCritChance() + (ambushActive ? bonuses.ambushBonusCrit : 0f) + (rollCritActive ? bonuses.rollBuffCrit : 0f);
                float critChance = GameBalanceConfig.ApplySoftCap(rawCrit, stats.Balance.critChanceSoftCap, stats.Balance.critChanceHardCap);
                bool crit = forceCrit || Random.value < Mathf.Clamp01(critChance);
                float baseDmg = wType == WeaponType.Bow ? stats.GetBowDamage() : stats.GetShurikenDamage();
                float ambushMult = ambushActive ? Mathf.Min(1f + bonuses.ambushBonusDamageMult, stats.Balance.maxSituationalDamageMultiplier) : 1f;
                float dmg = baseDmg * dmgMultiplier * ambushMult * (crit ? stats.GetCritMultiplier() : 1f);

                if (wType == WeaponType.Bow)
                {
                    var arrow = ModelBuilder.BuildArrowProjectileMesh(spawnPos, weaponWoodMat, weaponMetalMat);
                    Color trailCol = darkTrail ? new Color(0.66f, 0.25f, 0.96f, 0.96f) : new Color(0.75f, 1.0f, 0.58f, 0.96f);
                    CombatVFX.AttachTrail(arrow, trailCol, 0.13f, 0.34f);
                    var proj = arrow.AddComponent<Projectile>();
                    proj.darkEmpower = darkTrail;
                    proj.remainingPierces = pierceCount;
                    proj.applyHawkeyeMarkOnHit = markOnHit;
                    proj.Launch(dir, dmg, crit, WeaponType.Bow, customBowSpeed, false);
                }
                else
                {
                    GameObject starHolder = SpawnActiveNinjaShurikenInstance(spawnPos, "NinjaShurikenProj", 0.42f);
                    bool isBoarStar = GetEquippedMainHandId() == "wpn_stormtusk_shuriken";
                    Color trailCol = darkTrail
                        ? new Color(0.68f, 0.20f, 0.95f, 0.88f)
                        : (isBoarStar ? new Color(1.0f, 0.50f, 0.16f, 0.86f) : new Color(0.95f, 0.28f, 0.22f, 0.72f));
                    CombatVFX.AttachTrail(starHolder, trailCol, isBoarStar ? 0.11f : 0.08f, isBoarStar ? 0.20f : 0.14f);
                    var proj = starHolder.AddComponent<Projectile>();
                    proj.darkEmpower = darkTrail;
                    float starSpeed = 48f * Mathf.Max(1f, bonuses.shurikenVelocityMult);
                    proj.Launch(dir, dmg, crit, WeaponType.Shuriken, starSpeed, true);
                }
            }
        }

        private static bool IsValidShurikenAimTarget(IDamageable dmg)
        {
            if (dmg == null) return false;
            if (dmg is BoarHealthAndXP boar && boar.IsDead) return false;
            if (dmg is SoloLeveling.World.WitchFlyingHatMinion hat && hat.IsDead) return false;
            if (dmg is SoloLeveling.Training.ThrownAppleTarget apple && apple.IsHit) return false;
            if (dmg is SoloLeveling.Training.TrainingTarget target && target.IsHit) return false;
            return true;
        }

        private Vector3 ComputeShurikenAimPoint(Camera activeCam, ref Vector3 spawnPos)
        {
            Ray aimRay = activeCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 throwPlaneOrigin = transform.position + Vector3.up * 1.35f;
            const float maxAimDistance = 95f;

            float bestSolidDist = maxAimDistance;
            bool hasSolidHit = false;
            Vector3 bestSolidPoint = aimRay.origin + aimRay.direction * 24f;

            float bestDmgDist = float.MaxValue;
            Collider bestDmgCol = null;
            Vector3 bestDmgPoint = Vector3.zero;

            RaycastHit[] camHits = Physics.RaycastAll(aimRay.origin, aimRay.direction, maxAimDistance, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < camHits.Length; i++)
            {
                Collider col = camHits[i].collider;
                if (col == null) continue;
                if (col.CompareTag("Player") || col.transform.IsChildOf(transform)) continue;

                var dmg = col.GetComponentInParent<IDamageable>();
                if (col.isTrigger && dmg == null) continue;
                if (dmg != null && !IsValidShurikenAimTarget(dmg)) continue;

                if (Vector3.Dot(camHits[i].point - throwPlaneOrigin, aimRay.direction) <= 0.25f) continue;

                float d = camHits[i].distance;
                if (dmg != null)
                {
                    if (d < bestDmgDist)
                    {
                        bestDmgDist = d;
                        bestDmgCol = col;
                        bestDmgPoint = camHits[i].point;
                    }
                }
                else if (d < bestSolidDist)
                {
                    bestSolidDist = d;
                    hasSolidHit = true;
                    bestSolidPoint = camHits[i].point;
                }
            }

            Vector3 chosenAimPoint;
            if (bestDmgCol != null && bestDmgDist <= bestSolidDist + 0.05f)
            {
                chosenAimPoint = bestDmgPoint;
            }
            else
            {
                // Forgiving spherecast along the center crosshair ray for small or moving targets (apples, discs, flying minions)
                float sphereLimit = Mathf.Min(bestSolidDist + 0.05f, 65f);
                RaycastHit[] sphereHits = Physics.SphereCastAll(aimRay.origin, 0.24f, aimRay.direction, sphereLimit, ~0, QueryTriggerInteraction.Collide);
                float bestPerpDistSq = float.MaxValue;
                float bestAssistRayDist = float.MaxValue;
                Collider bestAssistCol = null;
                Vector3 bestAssistPoint = Vector3.zero;

                for (int i = 0; i < sphereHits.Length; i++)
                {
                    Collider col = sphereHits[i].collider;
                    if (col == null) continue;
                    if (col.CompareTag("Player") || col.transform.IsChildOf(transform)) continue;

                    var dmg = col.GetComponentInParent<IDamageable>();
                    if (!IsValidShurikenAimTarget(dmg)) continue;

                    float hitDist = sphereHits[i].distance;
                    Vector3 refOnRay = aimRay.origin + aimRay.direction * Mathf.Max(0.5f, hitDist);
                    Vector3 pt = hitDist <= 0.0001f ? col.ClosestPoint(refOnRay) : sphereHits[i].point;

                    if (Vector3.Dot(pt - throwPlaneOrigin, aimRay.direction) <= 0.25f) continue;

                    Vector3 toPt = pt - aimRay.origin;
                    float along = Vector3.Dot(toPt, aimRay.direction);
                    float perpSq = (toPt - aimRay.direction * along).sqrMagnitude;

                    if (perpSq < bestPerpDistSq - 0.001f || (Mathf.Abs(perpSq - bestPerpDistSq) <= 0.001f && along < bestAssistRayDist))
                    {
                        bestPerpDistSq = perpSq;
                        bestAssistRayDist = along;
                        bestAssistCol = col;
                        Vector3 center = col.bounds.center;
                        float inwardPull = col.bounds.extents.sqrMagnitude <= 1.2f ? 0.35f : 0.12f;
                        bestAssistPoint = Vector3.Lerp(pt, center, inwardPull);
                    }
                }

                if (bestAssistCol != null)
                {
                    chosenAimPoint = bestAssistPoint;
                }
                else if (hasSolidHit)
                {
                    chosenAimPoint = bestSolidPoint;
                }
                else
                {
                    chosenAimPoint = aimRay.origin + aimRay.direction * 24f;
                }
            }

            // Close-range guard: if target is almost touching the Ninja's chest, pull spawnPos back to shoulder
            if (Vector3.Dot(chosenAimPoint - spawnPos, aimRay.direction) < 0.35f)
            {
                spawnPos = transform.position + Vector3.up * 1.42f + transform.right * 0.16f;
            }

            return chosenAimPoint;
        }

        private void PerformWeaponSkillQ()
        {
            var stats = HunterStats.Instance;
            WeaponType w = stats.activeWeapon;

            if (w == WeaponType.Melee)
            {
                if (rigAnimator != null) rigAnimator.TriggerWhirlwindQ(2.40f);
                _attackCdTimer = Mathf.Max(_attackCdTimer, 2.20f);
                StartCoroutine(KnightWhirlwindQRoutine(2.40f));
            }
            else if (w == WeaponType.Bow)
            {
                if (_activeClass == HeroClassType.Archer && _activeFbxAnimator != null)
                {
                    _activeFbxAnimator.SetTrigger(HashSkillQ);
                }
                _attackCdTimer = Mathf.Max(_attackCdTimer, 0.85f);
                _archerSkillQLockTimer = 0.72f;
                StartCoroutine(ArcherArrowRainQRoutine());
            }
            else
            {
                var bonuses = stats.SkillBonuses;
                int fanCount = 5 + bonuses.ninjaFanExtraStars;
                float fanMult = 0.58f * (1f + bonuses.skillQDamageBonus);
                PerformRangedAttack(WeaponType.Shuriken, fanCount, fanCount > 5 ? 21f : 16f, fanMult);
            }
        }

        private IEnumerator KnightWhirlwindQRoutine(float duration)
        {
            var stats = HunterStats.Instance;
            if (stats == null) yield break;

            _isKnightWhirlwindingQ = true;
            try
            {
                var bonuses = stats.SkillBonuses;
                float radius = 4.2f * Mathf.Max(1f, bonuses.meleeReachMult);
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.02f);

                float[] strikeTimes = { 0.36f, 0.84f, 1.32f, 1.80f };
                float elapsed = 0f;
                int nextStrike = 0;

                while (elapsed < duration)
                {
                    if (_isKnightLeapingR) yield break;

                    if (nextStrike < strikeTimes.Length && elapsed >= strikeTimes[nextStrike])
                    {
                        nextStrike++;
                        if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play(nextStrike == strikeTimes.Length ? "crit" : "swing", 0.04f);

                        Collider[] hits = Physics.OverlapSphere(transform.position + Vector3.up * 1.0f, radius);
                        var hitTargets = new System.Collections.Generic.HashSet<IDamageable>();
                        foreach (var col in hits)
                        {
                            if (col.CompareTag("Player")) continue;
                            var dmgTarget = col.GetComponentInParent<IDamageable>();
                            if (dmgTarget == null || !hitTargets.Add(dmgTarget)) continue;

                            if (bonuses.knightWhirlwindPullStrength > 0f && dmgTarget is Component comp && comp != null)
                            {
                                Vector3 toKnight = transform.position - comp.transform.position;
                                toKnight.y = 0f;
                                if (toKnight.magnitude > 2.2f)
                                {
                                    comp.transform.position += toKnight.normalized * 0.55f;
                                }
                            }

                            bool crit = Random.value < stats.GetCritChance();
                            float dmg = stats.GetMeleeDamage() * 0.62f * (1f + bonuses.skillQDamageBonus) * (crit ? stats.GetCritMultiplier() : 1f);
                            var debuff = EnemyStatusDebuff.Find(dmgTarget);
                            if (debuff != null) dmg *= debuff.GetIncomingDamageMultiplier(WeaponType.Melee);
                            Vector3 pt = col.ClosestPoint(transform.position + Vector3.up * 1.0f);
                            dmgTarget.TakeHit(dmg, crit, pt, WeaponType.Melee);
                            if (bonuses.knightSunderArmor) EnemyStatusDebuff.GetOrAdd(dmgTarget)?.ApplySunder();
                            stats.OnSkillTreeHitFeedback(WeaponType.Melee, crit);
                            CombatVFX.SpawnHitSparks(pt, crit ? new Color(1f, 0.85f, 0.32f) : new Color(0.75f, 0.94f, 1.0f), 8);
                        }
                    }

                    elapsed += Time.deltaTime;
                    yield return null;
                }
            }
            finally
            {
                _isKnightWhirlwindingQ = false;
            }
        }

        private IEnumerator ArcherArrowRainQRoutine()
        {
            var stats = HunterStats.Instance;
            if (stats == null) yield break;

            var bonuses = stats.SkillBonuses;
            float circleRadius = 4.5f + bonuses.archerArrowRainRadiusBonus;
            Vector3 center = transform.position;
            center.y = SoloLeveling.World.WorldHeightField.GetHeight(center.x, center.z);

            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.10f);

            // Wait until the skyward full-draw release peak in Archer_Rain_Q (~frame 17..20 at 1.35x speed)
            yield return new WaitForSeconds(0.42f);

            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("bow", 0.04f);
            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.TriggerShake(0.06f, 0.12f);
            if (bonuses.archerCelestialHoming) SpawnCelestialHomingArrows(2, stats.GetBowDamage() * 0.65f);

            // Launch 6 visible skyward volley arrows shooting upward from the raised bow
            Vector3 skyLaunchPos = transform.position + Vector3.up * 2.15f;
            CombatVFX.SpawnHitSparks(skyLaunchPos, new Color(0.55f, 1.0f, 0.65f), 10);
            for (int u = 0; u < 6; u++)
            {
                float ang = (u / 6f) * Mathf.PI * 2f;
                Vector3 upDir = new Vector3(Mathf.Cos(ang) * 0.16f, 1.0f, Mathf.Sin(ang) * 0.16f).normalized;
                StartCoroutine(FlySkywardSignalArrowRoutine(skyLaunchPos, upDir));
            }

            yield return new WaitForSeconds(0.24f);

            // 3 tight concentric circular waves of arrows raining down close around the Archer (no ground ring VFX!)
            float[] ringRadii = { 1.45f, 2.85f + bonuses.archerArrowRainRadiusBonus * 0.45f, circleRadius - 0.25f };
            int[] arrowsPerRing = { 7, 10, 13 };
            Color emeraldGoldTrail = new Color(0.58f, 1.0f, 0.55f, 0.94f);

            for (int wave = 0; wave < ringRadii.Length; wave++)
            {
                float rBase = ringRadii[wave];
                int count = arrowsPerRing[wave];
                float phaseOffset = wave * 0.35f;

                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("bow", 0.08f);

                for (int i = 0; i < count; i++)
                {
                    float ang = (i / (float)count) * Mathf.PI * 2f + phaseOffset + Random.Range(-0.10f, 0.10f);
                    float r = rBase + Random.Range(-0.30f, 0.30f);
                    Vector3 landPos = center + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                    landPos.y = SampleGroundHeightForArrowRain(landPos.x, landPos.z, center.y);

                    StartCoroutine(RainSingleArrowRoutine(landPos, emeraldGoldTrail, Random.Range(0f, 0.14f)));
                }

                // Apply circular AoE bow damage on each wave impact
                StartCoroutine(ApplyArrowRainWaveDamageRoutine(center, circleRadius, stats, 0.28f));

                if (wave < ringRadii.Length - 1)
                {
                    yield return new WaitForSeconds(0.26f);
                }
            }
        }

        private static float SampleGroundHeightForArrowRain(float x, float z, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(x, fallbackY + 25f, z), Vector3.down, out RaycastHit hit, 55f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.CompareTag("Player"))
                    return hit.point.y;
            }
            return SoloLeveling.World.WorldHeightField.GetHeight(x, z);
        }

        private IEnumerator FlySkywardSignalArrowRoutine(Vector3 startPos, Vector3 dir)
        {
            GameObject arrow = ModelBuilder.BuildArrowProjectileMesh(startPos, weaponWoodMat, weaponMetalMat);
            arrow.transform.rotation = Quaternion.LookRotation(dir);
            CombatVFX.AttachTrail(arrow, new Color(0.65f, 1.0f, 0.60f, 0.95f), 0.12f, 0.28f);

            float t = 0f;
            const float dur = 0.28f;
            while (t < dur && arrow != null)
            {
                t += Time.deltaTime;
                arrow.transform.position += dir * (48f * Time.deltaTime);
                yield return null;
            }
            if (arrow != null) Destroy(arrow);
        }

        private IEnumerator RainSingleArrowRoutine(Vector3 landPos, Color trailColor, float startDelay)
        {
            if (startDelay > 0f) yield return new WaitForSeconds(startDelay);

            Vector3 skyPos = landPos + new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(17f, 22f), Random.Range(-1.4f, 1.4f));
            Vector3 fallDir = (landPos - skyPos).normalized;

            GameObject arrow = ModelBuilder.BuildArrowProjectileMesh(skyPos, weaponWoodMat, weaponMetalMat);
            arrow.transform.rotation = Quaternion.LookRotation(fallDir);
            CombatVFX.AttachTrail(arrow, trailColor, 0.11f, 0.26f);

            const float fallSpeed = 54f;
            float dist = Vector3.Distance(skyPos, landPos);
            float travelTime = dist / fallSpeed;
            float elapsed = 0f;

            while (elapsed < travelTime && arrow != null)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, travelTime));
                arrow.transform.position = Vector3.Lerp(skyPos, landPos, u);
                yield return null;
            }

            if (arrow != null)
            {
                arrow.transform.position = landPos + fallDir * 0.18f;
                CombatVFX.SpawnHitSparks(landPos + Vector3.up * 0.08f, new Color(0.62f, 1.0f, 0.56f), 4);
                yield return new WaitForSeconds(0.65f);
                if (arrow != null) Destroy(arrow);
            }
        }

        private IEnumerator ApplyArrowRainWaveDamageRoutine(Vector3 center, float radius, HunterStats stats, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (stats == null) yield break;

            Collider[] hits = Physics.OverlapSphere(center + Vector3.up * 0.8f, radius);
            var hitTargets = new System.Collections.Generic.HashSet<IDamageable>();
            bool hitAny = false;

            foreach (var col in hits)
            {
                if (col.CompareTag("Player")) continue;
                var dmgTarget = col.GetComponentInParent<IDamageable>();
                if (dmgTarget == null || !hitTargets.Add(dmgTarget)) continue;

                hitAny = true;
                bool crit = Random.value < stats.GetCritChance();
                float dmg = stats.GetBowDamage() * 0.85f * (1f + stats.SkillBonuses.skillQDamageBonus) * (crit ? stats.GetCritMultiplier() : 1f);
                var debuff = EnemyStatusDebuff.Find(dmgTarget);
                if (debuff != null) dmg *= debuff.GetIncomingDamageMultiplier(WeaponType.Bow);
                Vector3 pt = col.ClosestPoint(center + Vector3.up * 1.0f);
                dmgTarget.TakeHit(dmg, crit, pt, WeaponType.Bow);
                if (stats.SkillBonuses.archerHawkeyeMark && crit) EnemyStatusDebuff.GetOrAdd(dmgTarget)?.ApplyHawkeyeMark();
                stats.OnSkillTreeHitFeedback(WeaponType.Bow, crit);
                CombatVFX.SpawnHitSparks(pt, crit ? new Color(1f, 0.86f, 0.34f) : new Color(0.55f, 1.0f, 0.62f), crit ? 9 : 5);
            }

            if (hitAny && ProceduralSFX.Instance != null)
            {
                ProceduralSFX.Instance.Play("hit", 0.08f);
            }
        }

        private void CancelKnightLeapSlamIfActive()
        {
            if (_knightLeapSlamRoutine != null)
            {
                StopCoroutine(_knightLeapSlamRoutine);
                _knightLeapSlamRoutine = null;
            }
            _isKnightLeapingR = false;
        }

        private void PerformKnightLeapSlamR()
        {
            CancelKnightLeapSlamIfActive();
            _attackLungeTimer = 0f;
            _bufferedClickTimer = 0f;
            _smoothedPlanarVel = Vector3.zero;
            _knightLeapSlamRoutine = StartCoroutine(KnightLeapSlamRRoutine());
        }

        private static bool IsValidAliveKnightLeapTarget(IDamageable target, out Transform targetTransform, out bool isRealCombatEnemy)
        {
            targetTransform = null;
            isRealCombatEnemy = false;
            if (target == null) return false;
            if (!(target is Component comp) || comp == null || !comp.gameObject.activeInHierarchy) return false;
            if (comp.CompareTag("Player")) return false;

            if (target is SoloLeveling.World.MonsterEnemy monster)
            {
                if (monster.currentHP <= 0f) return false;
                targetTransform = monster.transform;
                isRealCombatEnemy = true;
                return true;
            }

            if (target is BoarHealthAndXP boar)
            {
                if (boar.IsDead || boar.currentHealth <= 0f) return false;
                targetTransform = boar.transform;
                isRealCombatEnemy = true;
                return true;
            }

            if (target is SoloLeveling.World.WitchFlyingHatMinion hat)
            {
                if (hat.IsDead) return false;
                targetTransform = hat.transform;
                isRealCombatEnemy = true;
                return true;
            }

            if (target is SoloLeveling.Training.TrainingDummy || target is SoloLeveling.Training.SpikedParryDummy)
            {
                targetTransform = comp.transform;
                isRealCombatEnemy = false;
                return true;
            }

            return false;
        }

        private static bool TryGetDamageableHpRatio(IDamageable target, out float hpRatio)
        {
            hpRatio = 1f;
            if (target is SoloLeveling.World.MonsterEnemy me)
            {
                hpRatio = me.maxHP > 0f ? Mathf.Clamp01(me.currentHP / me.maxHP) : 1f;
                return true;
            }
            if (target is BoarHealthAndXP bh)
            {
                hpRatio = bh.maxHealth > 0f ? Mathf.Clamp01(bh.currentHealth / bh.maxHealth) : 1f;
                return true;
            }
            if (target is SoloLeveling.World.WitchFlyingHatMinion hat && hat.SharedHealth != null)
            {
                var sh = hat.SharedHealth;
                hpRatio = sh.maxHealth > 0f ? Mathf.Clamp01(sh.currentHealth / sh.maxHealth) : 1f;
                return true;
            }
            return false;
        }

        private static float EstimateTargetPlanarBodyRadius(Transform targetTransform)
        {
            if (targetTransform == null) return 0.55f;
            float maxR = 0.45f;
            Collider[] cols = targetTransform.GetComponentsInChildren<Collider>();
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null || cols[i].isTrigger || !cols[i].enabled) continue;
                Vector3 ext = cols[i].bounds.extents;
                float r = Mathf.Max(ext.x, ext.z);
                if (r > maxR && r < 4.5f) maxR = r;
            }
            return maxR;
        }

        private IDamageable AcquireKnightLeapSlamTarget(float maxLeapRange, out Transform targetTransform)
        {
            targetTransform = null;
            Vector3 origin = transform.position;

            // 1. Strict priority to active camera lock-on target (LockedBoar / LockedMonster / LockedTarget) if alive & within leap range
            var tpCam = ThirdPersonCamera.Instance;
            if (tpCam != null)
            {
                IDamageable lockedCandidate = null;
                if (tpCam.LockedMonster != null)
                    lockedCandidate = tpCam.LockedMonster;
                else if (tpCam.LockedBoar != null)
                    lockedCandidate = tpCam.LockedBoar;
                else if (tpCam.LockedTarget != null)
                    lockedCandidate = tpCam.LockedTarget.GetComponentInParent<IDamageable>();

                if (IsValidAliveKnightLeapTarget(lockedCandidate, out Transform lockTf, out _))
                {
                    float planarDist = Vector3.ProjectOnPlane(lockTf.position - origin, Vector3.up).magnitude;
                    if (planarDist <= maxLeapRange)
                    {
                        targetTransform = lockTf;
                        return lockedCandidate;
                    }
                }
            }

            // 2. Otherwise select the single best IDamageable inside the frontal cone of camera/knight
            Vector3 camFwd = playerCamera != null
                ? Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up).normalized
                : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (camFwd.sqrMagnitude < 0.001f) camFwd = transform.forward;
            Vector3 knightFwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (knightFwd.sqrMagnitude < 0.001f) knightFwd = camFwd;

            Collider[] cols = Physics.OverlapSphere(origin + Vector3.up * 0.9f, maxLeapRange + 1.25f);
            var seen = new System.Collections.Generic.HashSet<IDamageable>();
            IDamageable bestTarget = null;
            Transform bestTf = null;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i].CompareTag("Player")) continue;
                var candidate = cols[i].GetComponentInParent<IDamageable>();
                if (candidate == null || !seen.Add(candidate)) continue;
                if (!IsValidAliveKnightLeapTarget(candidate, out Transform candTf, out bool isRealEnemy)) continue;

                Vector3 planarVec = Vector3.ProjectOnPlane(candTf.position - origin, Vector3.up);
                float dist = planarVec.magnitude;
                if (dist > maxLeapRange) continue;

                float alignDot = 1f;
                if (dist > 0.25f)
                {
                    Vector3 dir = planarVec / dist;
                    float dotCam = Vector3.Dot(dir, camFwd);
                    float dotKnight = Vector3.Dot(dir, knightFwd);
                    alignDot = Mathf.Max(dotCam, dotKnight * 0.95f);

                    float minConeDot = dist <= 1.6f ? 0.05f : 0.38f;
                    if (alignDot < minConeDot) continue;
                }

                float score = alignDot * 2.4f - (dist / Mathf.Max(1f, maxLeapRange)) * 0.85f + (isRealEnemy ? 2.0f : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = candidate;
                    bestTf = candTf;
                }
            }

            targetTransform = bestTf;
            return bestTarget;
        }

        private float SampleSafeLeapGroundY(float x, float z, float referenceY)
        {
            float terrainY = SoloLeveling.World.WorldHeightField.GetHeight(x, z);
            float bestSurfaceY = terrainY;
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, referenceY + 8.5f, z), Vector3.down, 24f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || c.isTrigger) continue;
                if (c.CompareTag("Player") || c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<IDamageable>() != null) continue;
                if (hits[i].point.y <= referenceY + 3.5f && hits[i].point.y > bestSurfaceY)
                {
                    bestSurfaceY = hits[i].point.y;
                }
            }
            return bestSurfaceY;
        }

        private static float EvalLeapSlamArc01(float flightT)
        {
            // Explosive upward launch (0 -> 0.54) with brief overhead hang-time plateau, then violent accelerated slam (0.54 -> 1.0)
            if (flightT <= 0f) return 0f;
            if (flightT >= 1f) return 0f;
            if (flightT <= 0.54f)
            {
                float upT = flightT / 0.54f;
                return 1f - Mathf.Pow(1f - upT, 2.25f);
            }
            float downT = (flightT - 0.54f) / 0.46f;
            return 1f - Mathf.Pow(downT, 2.40f);
        }

        private IDamageable ResolveSingleLeapSlamImpactTarget(IDamageable lockedLeapTarget, Vector3 bladeStrikeCenter, out Vector3 impactHitPoint)
        {
            impactHitPoint = bladeStrikeCenter + Vector3.up * 0.85f;
            Vector3 knightPos = transform.position;
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;

            // 1. If our acquired single target is still alive and within overhead axe reach at touchdown, hit ONLY this target!
            if (IsValidAliveKnightLeapTarget(lockedLeapTarget, out Transform lockedTf, out _))
            {
                float bodyRadius = EstimateTargetPlanarBodyRadius(lockedTf);
                float distToKnight = Vector3.ProjectOnPlane(lockedTf.position - knightPos, Vector3.up).magnitude;
                float distToBlade = Vector3.ProjectOnPlane(lockedTf.position - bladeStrikeCenter, Vector3.up).magnitude;
                if (distToBlade <= (2.15f + bodyRadius) || distToKnight <= (2.85f + bodyRadius))
                {
                    Collider targetCol = lockedTf.GetComponentInChildren<Collider>();
                    impactHitPoint = targetCol != null
                        ? targetCol.ClosestPoint(bladeStrikeCenter + Vector3.up * 1.0f)
                        : (lockedTf.position + Vector3.up * 0.95f);
                    return lockedLeapTarget;
                }
            }

            // 2. Free leap fallback (or target moved far out of reach): hit AT MOST 1 single enemy in the narrow point under the axe blade (<= 2.0m ahead)
            Collider[] cols = Physics.OverlapSphere(bladeStrikeCenter + Vector3.up * 0.8f, 1.45f);
            var seen = new System.Collections.Generic.HashSet<IDamageable>();
            IDamageable bestFallback = null;
            Collider bestCol = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i].CompareTag("Player")) continue;
                var candidate = cols[i].GetComponentInParent<IDamageable>();
                if (candidate == null || !seen.Add(candidate)) continue;
                if (!IsValidAliveKnightLeapTarget(candidate, out Transform candTf, out _)) continue;

                Vector3 closestPt = cols[i].ClosestPoint(knightPos + Vector3.up * 0.8f);
                Vector3 toPtPlanar = Vector3.ProjectOnPlane(closestPt - knightPos, Vector3.up);
                float frontDist = toPtPlanar.magnitude;
                if (frontDist > 2.05f) continue;
                if (frontDist > 0.25f && Vector3.Dot(toPtPlanar / frontDist, fwd) < 0.28f) continue;

                float bladeDist = Vector3.Distance(closestPt, bladeStrikeCenter + Vector3.up * 0.65f);
                if (bladeDist < bestDist)
                {
                    bestDist = bladeDist;
                    bestFallback = candidate;
                    bestCol = cols[i];
                }
            }

            if (bestFallback != null && bestCol != null)
            {
                impactHitPoint = bestCol.ClosestPoint(bladeStrikeCenter + Vector3.up * 1.0f);
            }
            return bestFallback;
        }

        private IEnumerator KnightLeapSlamRRoutine()
        {
            var stats = HunterStats.Instance;
            if (stats == null) yield break;

            var cfg = stats.Balance;
            var bonuses = stats.SkillBonuses;
            const float totalDuration = 1.26f;
            const float launchNormU = 0.21f;  // Frame 8 / 38 (~21.1%): end of two-handed crouch -> explosive vertical launch
            const float impactNormU = 0.71f;  // Frame 27 / 38 (~71.1%): violent overhead two-handed axe slam touchdown

            _isKnightLeapingR = true;
            _attackCdTimer = Mathf.Max(_attackCdTimer, totalDuration * 0.94f);

            float maxLeapRange = cfg.knightLeapSlamRMaxRange + bonuses.skillRRadiusBonus;
            float freeLeapDist = cfg.knightLeapSlamRFreeLeapDistance + bonuses.skillRRadiusBonus * 0.45f;
            float arcHeight = cfg.knightLeapSlamRArcHeight;

            IDamageable target = AcquireKnightLeapSlamTarget(maxLeapRange, out Transform targetTf);

            Vector3 startPos = transform.position;
            float startGroundY = SampleSafeLeapGroundY(startPos.x, startPos.z, startPos.y);

            Vector3 leapForward;
            if (targetTf != null)
            {
                Vector3 toTarget = Vector3.ProjectOnPlane(targetTf.position - startPos, Vector3.up);
                leapForward = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : transform.forward;
            }
            else if (playerCamera != null)
            {
                Vector3 camFwd = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up);
                leapForward = camFwd.sqrMagnitude > 0.01f ? camFwd.normalized : transform.forward;
            }
            else
            {
                leapForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                if (leapForward.sqrMagnitude < 0.01f) leapForward = Vector3.forward;
            }

            transform.rotation = Quaternion.LookRotation(leapForward, Vector3.up);

            Vector3 ComputeLandingXZ()
            {
                if (target != null && IsValidAliveKnightLeapTarget(target, out Transform liveTf, out _))
                {
                    targetTf = liveTf;
                    Vector3 toEnemy = Vector3.ProjectOnPlane(liveTf.position - startPos, Vector3.up);
                    float dist = toEnemy.magnitude;
                    float bodyRad = EstimateTargetPlanarBodyRadius(liveTf);
                    float ccRad = _cc != null ? _cc.radius : 0.38f;
                    float standoff = Mathf.Max(1.60f, bodyRad + ccRad + 0.58f);

                    if (dist > 0.05f)
                    {
                        leapForward = toEnemy / dist;
                    }

                    // If already within optimal melee standoff, jump vertically right in front without pushing into collider
                    float travel = dist > standoff ? Mathf.Min(dist - standoff, maxLeapRange + 1.2f) : 0f;
                    return new Vector3(startPos.x, 0f, startPos.z) + leapForward * travel;
                }

                return new Vector3(startPos.x, 0f, startPos.z) + leapForward * freeLeapDist;
            }

            Vector3 plannedLandingXZ = ComputeLandingXZ();

            if (rigAnimator != null && rigAnimator.enabled)
            {
                rigAnimator.TriggerLeapSlamR(totalDuration);
            }

            bool takeoffFired = false;
            bool impactFired = false;
            float elapsed = 0f;

            try
            {
                while (elapsed < totalDuration)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / totalDuration);

                    // Track target facing smoothly during crouch & ascent before committing the downward axe drop
                    if (u < 0.58f)
                    {
                        plannedLandingXZ = ComputeLandingXZ();
                        if (leapForward.sqrMagnitude > 0.001f)
                        {
                            transform.rotation = Quaternion.Slerp(
                                transform.rotation,
                                Quaternion.LookRotation(leapForward, Vector3.up),
                                1f - Mathf.Exp(-20f * Time.deltaTime));
                        }
                    }

                    if (u < launchNormU)
                    {
                        // Phase 1 (0%..21%): Grounded anticipation crouch & two-handed grip lock
                        if (_cc != null && _cc.enabled)
                        {
                            _velocity.y = -2.5f;
                            _cc.Move(Vector3.down * (3.0f * Time.deltaTime));
                        }
                    }
                    else if (u < impactNormU)
                    {
                        // Phase 2 & 3 (21%..71%): Explosive vertical launch, apex hang-time, and violent overhead slam arc
                        if (!takeoffFired)
                        {
                            takeoffFired = true;
                            CombatVFX.SpawnKnightLeapTakeoffBurst(transform.position, leapForward);
                            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.06f);
                            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.TriggerShake(0.045f, 0.09f);
                        }

                        float flightT = Mathf.Clamp01((u - launchNormU) / (impactNormU - launchNormU));
                        float horizU = Mathf.SmoothStep(0f, 1f, Mathf.Pow(flightT, 0.86f));
                        Vector3 desiredXZ = Vector3.Lerp(new Vector3(startPos.x, 0f, startPos.z), plannedLandingXZ, horizU);

                        // Dynamic safe standoff check against live target collider so we never enter enemy bounds mid-flight
                        if (targetTf != null)
                        {
                            Vector3 toTargetNow = Vector3.ProjectOnPlane(desiredXZ - new Vector3(targetTf.position.x, 0f, targetTf.position.z), Vector3.up);
                            float minSep = Mathf.Max(1.52f, EstimateTargetPlanarBodyRadius(targetTf) + (_cc != null ? _cc.radius : 0.38f) + 0.50f);
                            float curSep = toTargetNow.magnitude;
                            if (curSep < minSep)
                            {
                                Vector3 pushDir = curSep > 0.02f ? (toTargetNow / curSep) : -leapForward;
                                desiredXZ = new Vector3(targetTf.position.x, 0f, targetTf.position.z) + pushDir * minSep;
                            }
                        }

                        float landGroundY = SampleSafeLeapGroundY(plannedLandingXZ.x, plannedLandingXZ.z, transform.position.y);
                        float baseGroundY = Mathf.Lerp(startGroundY, landGroundY, horizU);
                        float desiredY = baseGroundY + EvalLeapSlamArc01(flightT) * arcHeight;
                        float floorAtDesired = SoloLeveling.World.WorldHeightField.GetHeight(desiredXZ.x, desiredXZ.z);
                        if (desiredY < floorAtDesired + 0.02f) desiredY = floorAtDesired + 0.02f;

                        Vector3 desiredWorld = new Vector3(desiredXZ.x, desiredY, desiredXZ.z);
                        if (_cc != null && _cc.enabled)
                        {
                            _cc.Move(desiredWorld - transform.position);
                        }
                    }
                    else
                    {
                        // Phase 4 (71%..100%): Single-Target Touchdown Impact, Heavy Knee Compression & Recovery
                        if (!impactFired)
                        {
                            impactFired = true;
                            _velocity = new Vector3(0f, -2.5f, 0f);

                            // Snap safely onto ground surface on touchdown without sinking below terrain
                            float touchdownGroundY = SampleSafeLeapGroundY(transform.position.x, transform.position.z, transform.position.y);
                            if (_cc != null && _cc.enabled && transform.position.y > touchdownGroundY + 0.04f)
                            {
                                _cc.Move(new Vector3(0f, touchdownGroundY - transform.position.y, 0f));
                            }

                            Vector3 bladeCenter = transform.position + transform.forward * 1.48f;
                            bladeCenter.y = SampleSafeLeapGroundY(bladeCenter.x, bladeCenter.z, transform.position.y);

                            IDamageable singleVictim = ResolveSingleLeapSlamImpactTarget(target, bladeCenter, out Vector3 victimHitPt);
                            bool didCrit = false;

                            if (singleVictim != null && stats != null)
                            {
                                didCrit = Random.value < stats.GetCritChance();
                                float rawDmg = stats.GetMeleeDamage()
                                             * cfg.knightLeapSlamRDamageMult
                                             * (1f + bonuses.skillRDamageBonus);
                                float hitDmg = rawDmg * (didCrit ? stats.GetCritMultiplier() : 1f);

                                // Controlled additive situational bonus (Sunder / <=35% HP Execute) capped via maxSituationalDamageMultiplier (zero chain-multiplication!)
                                var debuff = EnemyStatusDebuff.Find(singleVictim);
                                bool isSundered = debuff != null && debuff.HasActiveSunder;
                                bool isExecuteHp = TryGetDamageableHpRatio(singleVictim, out float hpRatio)
                                                   && hpRatio <= cfg.knightLeapSlamRExecuteHpThreshold;

                                float extraSituational = (isSundered ? debuff.SunderDamageBonus : 0f)
                                                       + ((isSundered || isExecuteHp) ? cfg.knightLeapSlamRExecuteOrSunderBonus : 0f);

                                stats.ExtraSituationalHitBonus = extraSituational;
                                try
                                {
                                    singleVictim.TakeHit(hitDmg, didCrit, victimHitPt, WeaponType.Melee);
                                }
                                finally
                                {
                                    stats.ExtraSituationalHitBonus = 0f;
                                }

                                if (bonuses.knightSunderArmor)
                                {
                                    EnemyStatusDebuff.GetOrAdd(singleVictim)?.ApplySunder();
                                }
                                stats.OnSkillTreeHitFeedback(WeaponType.Melee, didCrit);

                                _meleeHitCounter++;
                                if (bonuses.hasShadowMeleePulse && _meleeHitCounter % 4 == 0)
                                {
                                    StartCoroutine(KnightShadowPulseSingleRoutine(stats.GetMeleeDamage() * 0.35f, 3.6f));
                                }

                                if (!_inHitstop)
                                {
                                    StartCoroutine(HitstopRoutine(didCrit ? 0.058f : 0.046f));
                                }
                            }

                            CombatVFX.SpawnKnightLeapSlamImpact(bladeCenter, transform.forward, singleVictim != null, didCrit);
                            if (ProceduralSFX.Instance != null)
                            {
                                ProceduralSFX.Instance.Play("leap_slam", 0.04f);
                                if (didCrit) ProceduralSFX.Instance.Play("crit", 0.03f);
                            }
                            if (ThirdPersonCamera.Instance != null)
                            {
                                ThirdPersonCamera.Instance.TriggerShake(singleVictim != null ? 0.17f : 0.13f, 0.22f);
                            }
                        }

                        if (_cc != null && _cc.enabled)
                        {
                            _velocity.y = -2.5f;
                            _cc.Move(Vector3.down * (4.0f * Time.deltaTime));
                        }
                    }

                    // Strict terrain floor safety guard throughout entire Leap Slam
                    float minTerrainY = SoloLeveling.World.WorldHeightField.GetHeight(transform.position.x, transform.position.z);
                    if (transform.position.y < minTerrainY)
                    {
                        if (_cc != null) _cc.enabled = false;
                        transform.position = new Vector3(transform.position.x, minTerrainY + 0.02f, transform.position.z);
                        if (_cc != null) _cc.enabled = true;
                    }

                    yield return null;
                }
            }
            finally
            {
                _isKnightLeapingR = false;
                _knightLeapSlamRoutine = null;
                if (_velocity.y < -2.5f || _velocity.y > 0f) _velocity.y = -2.5f;
            }
        }

        private void PerformShockwaveR()
        {
            var stats = HunterStats.Instance;
            var cfg = stats.Balance;
            var bonuses = stats.SkillBonuses;
            if (rigAnimator != null) rigAnimator.TriggerAttack(2, stats.activeWeapon, 0.50f);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("crit", 0.02f);
            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.TriggerShake(0.14f, 0.20f);

            float hitRadius = 5.2f + bonuses.skillRRadiusBonus;
            CombatVFX.SpawnShockwaveRing(transform.position, new Color(0.85f, 0.76f, 0.52f), hitRadius * 1.64f, 0.40f);

            Collider[] hits = Physics.OverlapSphere(transform.position, hitRadius);
            float baseStatDmg = stats.activeWeapon == WeaponType.Bow
                ? stats.GetBowDamage()
                : (stats.activeWeapon == WeaponType.Shuriken ? stats.GetShurikenDamage() : stats.GetMeleeDamage());
            float rawBase = (baseStatDmg + stats.EffectiveIntelligence * cfg.skillRIntelligenceScale)
                          * cfg.skillRBaseDamageMult
                          * (1f + bonuses.skillRDamageBonus);

            var hitTargets = new System.Collections.Generic.HashSet<IDamageable>();
            foreach (var col in hits)
            {
                if (col.CompareTag("Player")) continue;
                var dmgTarget = col.GetComponentInParent<IDamageable>();
                if (dmgTarget != null && hitTargets.Add(dmgTarget))
                {
                    bool crit = Random.value < stats.GetCritChance();
                    float hitDmg = rawBase * (crit ? stats.GetCritMultiplier() : 1f);
                    Vector3 pt = col.ClosestPoint(transform.position);
                    dmgTarget.TakeHit(hitDmg, crit, pt, stats.activeWeapon);
                    if (stats.activeWeapon == WeaponType.Melee && bonuses.knightSunderArmor)
                        EnemyStatusDebuff.GetOrAdd(dmgTarget)?.ApplySunder();
                    else if (stats.activeWeapon == WeaponType.Shuriken && bonuses.ninjaVenomBleedRatio > 0f)
                        EnemyStatusDebuff.GetOrAdd(dmgTarget)?.ApplyVenom(dmgTarget, hitDmg * bonuses.ninjaVenomBleedRatio, 3.0f);
                    CombatVFX.SpawnHitSparks(pt, new Color(1f, 0.82f, 0.35f), crit ? 11 : 7);
                }
            }

            if (stats.activeWeapon == WeaponType.Bow && bonuses.archerCelestialHoming)
            {
                SpawnCelestialHomingArrows(2, stats.GetBowDamage() * 0.70f);
            }
        }

        private void DealImmediateRadialWeaponHits(Vector3 center, float radius, float dmg, bool isCrit, WeaponType weapon, Color sparkCol)
        {
            Collider[] cols = Physics.OverlapSphere(center, radius);
            var seen = new System.Collections.Generic.HashSet<IDamageable>();
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i].CompareTag("Player")) continue;
                var target = cols[i].GetComponentInParent<IDamageable>();
                if (target == null || !seen.Add(target)) continue;
                Vector3 pt = cols[i].ClosestPoint(center);
                target.TakeHit(dmg, isCrit, pt, weapon);
                CombatVFX.SpawnHitSparks(pt, sparkCol, 7);
            }
        }

        private void SpawnNinjaRazorNova(int count, float dmg)
        {
            Vector3 spawnPos = transform.position + Vector3.up * 1.35f;
            var candidates = FindNearestEnemyTransforms(15f, count);
            for (int i = 0; i < count; i++)
            {
                Vector3 dir;
                if (candidates.Count > 0)
                {
                    Transform t = candidates[i % candidates.Count];
                    dir = ((t.position + Vector3.up * 1.1f) - spawnPos).normalized;
                }
                else
                {
                    float ang = Mathf.Lerp(-28f, 28f, count > 1 ? (float)i / (count - 1) : 0.5f);
                    dir = Quaternion.AngleAxis(ang, Vector3.up) * transform.forward;
                }
                GameObject starHolder = SpawnActiveNinjaShurikenInstance(spawnPos, "RazorNovaShuriken", 0.40f);
                bool isBoarStar = GetEquippedMainHandId() == "wpn_stormtusk_shuriken";
                CombatVFX.AttachTrail(starHolder, isBoarStar ? new Color(1.0f, 0.50f, 0.16f, 0.88f) : new Color(0.95f, 0.25f, 0.35f, 0.85f), isBoarStar ? 0.11f : 0.08f, isBoarStar ? 0.20f : 0.16f);
                var proj = starHolder.AddComponent<Projectile>();
                proj.Launch(dir, dmg, false, WeaponType.Shuriken, 36f, true);
            }
        }

        private void SpawnCelestialHomingArrows(int count, float dmg)
        {
            Vector3 spawnPos = transform.position + Vector3.up * 1.65f;
            var candidates = FindNearestEnemyTransforms(26f, count);
            for (int i = 0; i < count; i++)
            {
                Transform target = candidates.Count > 0 ? candidates[i % candidates.Count] : null;
                float ang = Mathf.Lerp(-32f, 32f, count > 1 ? (float)i / (count - 1) : 0.5f);
                Vector3 dir = target != null
                    ? ((target.position + Vector3.up * 1.1f) - spawnPos).normalized
                    : (Quaternion.AngleAxis(ang, Vector3.up) * transform.forward);

                var arrow = ModelBuilder.BuildArrowProjectileMesh(spawnPos, weaponWoodMat, weaponMetalMat);
                CombatVFX.AttachTrail(arrow, new Color(0.42f, 1.0f, 0.72f, 0.96f), 0.12f, 0.34f);
                var proj = arrow.AddComponent<Projectile>();
                proj.homingTarget = target;
                proj.applyHawkeyeMarkOnHit = true;
                proj.Launch(dir, dmg, true, WeaponType.Bow, 42f, false);
            }
        }

        private System.Collections.Generic.List<Transform> FindNearestEnemyTransforms(float maxRange, int maxResults)
        {
            var list = new System.Collections.Generic.List<(Transform t, float dist)>();
            Collider[] cols = Physics.OverlapSphere(transform.position, maxRange);
            var seen = new System.Collections.Generic.HashSet<IDamageable>();
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i].CompareTag("Player")) continue;
                var d = cols[i].GetComponentInParent<IDamageable>();
                if (d == null || !seen.Add(d)) continue;
                if (d is BoarHealthAndXP b && b.IsDead) continue;
                if (d is Component c && c != null)
                {
                    list.Add((c.transform, Vector3.Distance(transform.position, c.transform.position)));
                }
            }
            list.Sort((a, b) => a.dist.CompareTo(b.dist));
            var result = new System.Collections.Generic.List<Transform>(Mathf.Min(maxResults, list.Count));
            for (int i = 0; i < list.Count && i < maxResults; i++) result.Add(list[i].t);
            return result;
        }

        private IEnumerator ArcherShadowEchoArrowsRoutine(float echoDmgMult, float echoSpeed, int pierceCount, bool markOnHit)
        {
            for (int i = 0; i < 2; i++)
            {
                yield return new WaitForSeconds(0.09f);
                if (HunterStats.Instance == null || HunterStats.Instance.activeWeapon != WeaponType.Bow) yield break;
                PerformRangedAttack(WeaponType.Bow, 1, 0f, echoDmgMult, echoSpeed, triggerAttackAnim: false, darkTrail: true, yawSpreadOffset: 0f, pierceCount: pierceCount, markOnHit: markOnHit);
            }
        }

        private IEnumerator KnightShadowPulseSingleRoutine(float pulseDamage, float radius)
        {
            yield return new WaitForSeconds(0.18f);
            var stats = HunterStats.Instance;
            if (stats == null) yield break;
            CombatVFX.SpawnShockwaveRing(transform.position, new Color(0.56f, 0.18f, 0.90f), radius * 1.35f, 0.28f, includeDust: false);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("crit", 0.08f);

            stats.IsDarkSkillContext = true;
            try
            {
                Collider[] hits = Physics.OverlapSphere(transform.position + Vector3.up * 0.8f, radius);
                var seen = new System.Collections.Generic.HashSet<IDamageable>();
                foreach (var col in hits)
                {
                    if (col.CompareTag("Player")) continue;
                    var dmgTarget = col.GetComponentInParent<IDamageable>();
                    if (dmgTarget != null && seen.Add(dmgTarget))
                    {
                        Vector3 pt = col.ClosestPoint(transform.position);
                        dmgTarget.TakeHit(pulseDamage, false, pt, WeaponType.Melee);
                        CombatVFX.SpawnHitSparks(pt, new Color(0.72f, 0.28f, 0.98f), 6);
                    }
                }
            }
            finally
            {
                stats.IsDarkSkillContext = false;
            }
        }

        private static bool CanShadowClonePullTarget(IDamageable dmgTarget, out Transform enemyTransform)
        {
            enemyTransform = null;
            if (!IsValidAliveKnightLeapTarget(dmgTarget, out Transform tr, out bool isRealEnemy) || !isRealEnemy)
                return false;

            if (dmgTarget is BoarHealthAndXP boar && (boar.isBoss || boar.rankCategory >= EnemyRankCategory.MiniBoss))
                return false;
            if (dmgTarget is SoloLeveling.World.MonsterEnemy monster && monster.isUltimateBoss)
                return false;

            enemyTransform = tr;
            return true;
        }

        private IEnumerator NinjaShadowCloneDetonateRoutine(Vector3 clonePos, Quaternion cloneRot)
        {
            GameObject cloneRoot = CombatVFX.SpawnDarkShadowCloneVFX(clonePos, cloneRot, _ninjaBodyRenderers);
            Transform silhouettePivot = cloneRoot != null ? cloneRoot.transform.Find("SilhouettePivot") : null;

            const float fuseDuration = 0.55f;
            const float pullRadius = 6.5f;
            const float detonateRadius = 5.2f;

            float elapsed = 0f;
            var pullSet = new System.Collections.Generic.HashSet<IDamageable>();

            while (elapsed < fuseDuration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                // Smooth dark gravity pull drawing non-boss enemies inward toward the clone
                Collider[] pullCols = Physics.OverlapSphere(clonePos + Vector3.up * 0.8f, pullRadius);
                pullSet.Clear();
                for (int i = 0; i < pullCols.Length; i++)
                {
                    if (pullCols[i].CompareTag("Player")) continue;
                    var dmgTarget = pullCols[i].GetComponentInParent<IDamageable>();
                    if (dmgTarget == null || !pullSet.Add(dmgTarget)) continue;
                    if (!CanShadowClonePullTarget(dmgTarget, out Transform enemyTr)) continue;

                    Vector3 toClone = clonePos - enemyTr.position;
                    toClone.y = 0f;
                    float dist = toClone.magnitude;
                    if (dist > 1.25f)
                    {
                        float step = Mathf.Min(dist - 1.25f, 4.2f * dt);
                        Vector3 nextPos = enemyTr.position + (toClone / dist) * step;
                        nextPos.y = SoloLeveling.World.WorldHeightField.GetHeight(nextPos.x, nextPos.z);
                        enemyTr.position = nextPos;
                    }
                }

                if (silhouettePivot != null)
                {
                    float u = Mathf.Clamp01(elapsed / fuseDuration);
                    if (u < 0.82f)
                    {
                        float sway = Mathf.Sin(elapsed * 32f) * 0.025f;
                        silhouettePivot.localPosition = new Vector3(sway, -0.05f * u, 0f);
                        silhouettePivot.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(elapsed * 22f));
                    }
                    else
                    {
                        float implodeT = (u - 0.82f) / 0.18f;
                        float s = Mathf.Lerp(1.0f, 0.20f, implodeT * implodeT);
                        silhouettePivot.localScale = new Vector3(s, Mathf.Lerp(1f, 1.20f, implodeT), s);
                    }
                }
                yield return null;
            }

            if (cloneRoot != null) Destroy(cloneRoot);

            CombatVFX.SpawnDarkShadowDetonation(clonePos, detonateRadius);
            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.TriggerShake(0.08f, 0.13f);

            var stats = HunterStats.Instance;
            if (stats == null)
            {
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("shuriken", 0.12f);
                yield break;
            }

            var bonuses = stats.SkillBonuses;
            float baseBlastDmg = stats.GetShurikenDamage() * 1.65f;
            int hitCount = 0;
            bool anyCrit = false;

            stats.IsDarkSkillContext = true;
            try
            {
                Collider[] hits = Physics.OverlapSphere(clonePos + Vector3.up * 0.9f, detonateRadius);
                var seen = new System.Collections.Generic.HashSet<IDamageable>();
                foreach (var col in hits)
                {
                    if (col.CompareTag("Player")) continue;
                    var dmgTarget = col.GetComponentInParent<IDamageable>();
                    if (dmgTarget == null || !seen.Add(dmgTarget)) continue;
                    if (!IsValidAliveKnightLeapTarget(dmgTarget, out Transform targetTr, out _)) continue;

                    hitCount++;
                    bool crit = Random.value < stats.GetCritChance();
                    if (crit) anyCrit = true;
                    float dmg = baseBlastDmg * (crit ? stats.GetCritMultiplier() : 1f);
                    Vector3 pt = col.ClosestPoint(clonePos + Vector3.up * 0.9f);
                    dmgTarget.TakeHit(dmg, crit, pt, WeaponType.Shuriken);
                    stats.OnSkillTreeHitFeedback(WeaponType.Shuriken, crit);

                    // Shadow blast ruptures enemy armor lightly and applies Sovereign Venom if unlocked
                    EnemyStatusDebuff.GetOrAdd(dmgTarget)?.ApplySunder(3.5f, 0.08f, 0.20f);
                    if (bonuses.ninjaCloneVenomAndMp)
                    {
                        EnemyStatusDebuff.GetOrAdd(dmgTarget)?.ApplyVenom(dmgTarget, stats.GetShurikenDamage() * 0.65f, 3.0f);
                    }

                    // Brief blast knockback on normal enemies
                    if (CanShadowClonePullTarget(dmgTarget, out _) && targetTr != null)
                    {
                        Vector3 away = targetTr.position - clonePos;
                        away.y = 0f;
                        if (away.sqrMagnitude > 0.01f)
                        {
                            Vector3 pushed = targetTr.position + away.normalized * 0.65f;
                            pushed.y = SoloLeveling.World.WorldHeightField.GetHeight(pushed.x, pushed.z);
                            targetTr.position = pushed;
                        }
                    }

                    CombatVFX.SpawnHitSparks(pt, crit ? new Color(1.0f, 0.35f, 0.28f) : new Color(0.84f, 0.12f, 0.16f), crit ? 12 : 8);
                }
            }
            finally
            {
                stats.IsDarkSkillContext = false;
            }

            if (bonuses.ninjaCloneVenomAndMp && hitCount > 0)
            {
                float mpGain = Mathf.Min(12f, hitCount * 4f) * stats.Balance.globalPlayerSustainMultiplier;
                stats.currentMP = Mathf.Min(stats.maxMP, stats.currentMP + mpGain);
                RestoreShurikenAmmo(1);
                stats.NotifyStatsChanged();
            }

            if (ProceduralSFX.Instance != null)
            {
                ProceduralSFX.Instance.Play(anyCrit ? "crit" : "shuriken", 0.14f);
            }
        }

        private void CacheNinjaRenderers()
        {
            _ninjaBodyRenderers.Clear();
            _ninjaDefaultHeldShurikenRenderer = null;
            _ninjaBackShurikenRenderer = null;
            _ninjaHeldShurikenBone = null;
            _ninjaHandRBone = null;
            if (_ninjaInstance == null) return;

            Transform fallbackHandR = null;
            foreach (Transform t in _ninjaInstance.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Held_Shuriken") _ninjaHeldShurikenBone = t;
                else if (t.name == "Hand_R") fallbackHandR = t;
            }
            _ninjaHandRBone = fallbackHandR != null ? fallbackHandR : _ninjaHeldShurikenBone;
            if (_ninjaHeldShurikenBone == null) _ninjaHeldShurikenBone = fallbackHandR;

            foreach (Renderer r in _ninjaInstance.GetComponentsInChildren<Renderer>(true))
            {
                // Disable built-in opaque/red-glow FBX smoke meshes so only our full-gray transparent VFX renders
                if (r.name.IndexOf("Smoke", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    r.enabled = false;
                    continue;
                }
                if (r.name == "Ninja_Held_Shuriken")
                {
                    _ninjaDefaultHeldShurikenRenderer = r;
                    continue;
                }
                if (r.name == "Ninja_Back_Shuriken")
                {
                    _ninjaBackShurikenRenderer = r;
                    continue;
                }
                _ninjaBodyRenderers.Add(r);
            }
        }

        private void SetNinjaBodyVisible(bool visible)
        {
            _ninjaBodyVisible = visible;
            for (int i = 0; i < _ninjaBodyRenderers.Count; i++)
            {
                if (_ninjaBodyRenderers[i] != null)
                    _ninjaBodyRenderers[i].enabled = visible;
            }

            bool useBoarShuriken = GetEquippedMainHandId() == "wpn_stormtusk_shuriken";
            if (_ninjaDefaultHeldShurikenRenderer != null)
                _ninjaDefaultHeldShurikenRenderer.enabled = visible && !useBoarShuriken && !_isNinjaThrowingGiantR;
            if (_boarEquippedNinjaShurikenHolder != null)
                _boarEquippedNinjaShurikenHolder.SetActive(visible && useBoarShuriken && !_isNinjaThrowingGiantR);
            if (_ninjaBackShurikenRenderer != null)
                _ninjaBackShurikenRenderer.enabled = visible && !_backShurikenTemporarilyGone;
        }

        private GameObject SpawnGiantNinjaShurikenInstance(Vector3 spawnPos, string instanceName, float uniformScale)
        {
            if (ninjaGiantShurikenPrefab != null)
            {
                GameObject s = Instantiate(ninjaGiantShurikenPrefab, spawnPos, Quaternion.identity);
                s.name = instanceName;
                s.transform.localScale = Vector3.one * uniformScale;
                return s;
            }

            GameObject fallback = SpawnActiveNinjaShurikenInstance(spawnPos, instanceName, 0.31f * uniformScale);
            if (ninjaShurikenPrefab != null)
                fallback.transform.localScale = Vector3.one * (1.85f * uniformScale);
            return fallback;
        }

        private void CancelNinjaGiantShurikenRIfActive()
        {
            if (_ninjaGiantRRoutine != null)
            {
                StopCoroutine(_ninjaGiantRRoutine);
                _ninjaGiantRRoutine = null;
            }
            if (_ninjaBackShurikenRestoreRoutine != null)
            {
                StopCoroutine(_ninjaBackShurikenRestoreRoutine);
                _ninjaBackShurikenRestoreRoutine = null;
            }
            if (_activeHandGiantShuriken != null)
            {
                Destroy(_activeHandGiantShuriken);
                _activeHandGiantShuriken = null;
            }
            _isNinjaThrowingGiantR = false;
            _backShurikenTemporarilyGone = false;
            SetNinjaBodyVisible(_ninjaBodyVisible);
        }

        private void PerformNinjaGiantShurikenR()
        {
            if (_ninjaGiantRRoutine != null) StopCoroutine(_ninjaGiantRRoutine);
            if (_ninjaBackShurikenRestoreRoutine != null)
            {
                StopCoroutine(_ninjaBackShurikenRestoreRoutine);
                _ninjaBackShurikenRestoreRoutine = null;
            }
            if (_activeHandGiantShuriken != null)
            {
                Destroy(_activeHandGiantShuriken);
                _activeHandGiantShuriken = null;
            }

            _isShurikenReloading = false;
            _shurikenReloadTimer = 0f;
            if (_activeFbxAnimator != null) _activeFbxAnimator.SetBool(HashIsReloading, false);

            _bufferedClickTimer = 0f;
            _ninjaGiantRRoutine = StartCoroutine(NinjaGiantShurikenRRoutine());
        }

        private IEnumerator NinjaGiantShurikenRRoutine()
        {
            var stats = HunterStats.Instance;
            if (stats == null) yield break;

            var cfg = stats.Balance;
            var bonuses = stats.SkillBonuses;
            // Synced to Ninja_GiantShuriken_R (frames 0..40 @ 30fps, speed 1.35x -> ~0.99s):
            // Grab at frame 10 (~0.25s), Forward release at frame 23 (~0.57s), Recovery at ~0.92s
            const float grabWait = 0.25f;
            const float windupToReleaseWait = 0.32f;
            const float recoverWait = 0.34f;

            _isNinjaThrowingGiantR = true;
            _backShurikenTemporarilyGone = false;
            _attackCdTimer = Mathf.Max(_attackCdTimer, 0.90f);
            SetNinjaBodyVisible(_ninjaBodyVisible);

            Camera cam = playerCamera != null ? playerCamera : Camera.main;
            if (cam != null)
            {
                Vector3 fwd = cam.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(fwd.normalized);
            }

            if (_activeFbxAnimator != null)
                _activeFbxAnimator.SetTrigger(HashSkillR);

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("swing", 0.10f);

            // Phase 1: Reach hand over right shoulder onto the Giant Shuriken strapped on back
            yield return new WaitForSeconds(grabWait);
            if (stats.activeWeapon != WeaponType.Shuriken) { CancelNinjaGiantShurikenRIfActive(); yield break; }

            _backShurikenTemporarilyGone = true;
            SetNinjaBodyVisible(_ninjaBodyVisible);

            if (_ninjaHandRBone != null)
            {
                _activeHandGiantShuriken = SpawnGiantNinjaShurikenInstance(_ninjaHandRBone.position, "NinjaHandGiantShuriken", 1.0f);
                _activeHandGiantShuriken.transform.SetParent(_ninjaHandRBone, false);
                _activeHandGiantShuriken.transform.localPosition = new Vector3(0.0f, 0.08f, 0.02f);
                _activeHandGiantShuriken.transform.localRotation = Quaternion.Euler(12f, 0f, 90f);
                CombatVFX.SpawnHitSparks(_ninjaHandRBone.position, new Color(0.98f, 0.24f, 0.22f), 8);
            }
            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("shuriken", 0.16f);

            // Phase 2: Pull the giant shuriken free & whip around into explosive forward throw
            yield return new WaitForSeconds(windupToReleaseWait);
            if (stats.activeWeapon != WeaponType.Shuriken) { CancelNinjaGiantShurikenRIfActive(); yield break; }

            cam = playerCamera != null ? playerCamera : Camera.main;
            Transform locked = ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.LockedTarget : null;
            Vector3 spawnPos = _activeHandGiantShuriken != null
                ? _activeHandGiantShuriken.transform.position
                : (transform.position + Vector3.up * 1.40f + transform.forward * 0.72f + transform.right * 0.18f);

            // Guard against wall clipping: ensure release point sits cleanly forward of chest height
            Vector3 fallbackShoulder = transform.position + Vector3.up * 1.40f + transform.forward * 0.65f + transform.right * 0.16f;
            if ((spawnPos - transform.position).sqrMagnitude < 0.1f) spawnPos = fallbackShoulder;

            Vector3 aimPoint;
            if (locked != null)
            {
                aimPoint = locked.position + Vector3.up * 1.25f;
            }
            else if (cam != null)
            {
                aimPoint = ComputeShurikenAimPoint(cam, ref spawnPos);
            }
            else
            {
                aimPoint = spawnPos + transform.forward * 24f;
            }

            Vector3 toAim = aimPoint - spawnPos;
            Vector3 dir = toAim.sqrMagnitude > 0.0001f ? toAim.normalized : transform.forward;
            Vector3 planarDir = new Vector3(dir.x, 0f, dir.z);
            if (planarDir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(planarDir.normalized);

            if (_activeHandGiantShuriken != null)
            {
                Destroy(_activeHandGiantShuriken);
                _activeHandGiantShuriken = null;
            }

            bool ambushActive = _ninjaAmbushTimer > 0f;
            float rawCrit = stats.GetCritChance() + (ambushActive ? bonuses.ambushBonusCrit : 0f);
            float critChance = GameBalanceConfig.ApplySoftCap(rawCrit, cfg.critChanceSoftCap, cfg.critChanceHardCap);
            bool crit = Random.value < Mathf.Clamp01(critChance);
            float ambushMult = ambushActive ? Mathf.Min(1f + bonuses.ambushBonusDamageMult, cfg.maxSituationalDamageMultiplier) : 1f;
            float giantDmg = stats.GetShurikenDamage()
                           * cfg.ninjaGiantShurikenRDamageMult
                           * (1f + bonuses.skillRDamageBonus)
                           * ambushMult
                           * (crit ? stats.GetCritMultiplier() : 1f);

            GameObject projObj = SpawnGiantNinjaShurikenInstance(spawnPos, "NinjaGiantShurikenProj", 1.24f);
            CombatVFX.AttachTrail(projObj, new Color(1.0f, 0.18f, 0.22f, 0.96f), 0.34f, 0.28f);
            CombatVFX.SpawnHitSparks(spawnPos, new Color(1.0f, 0.32f, 0.24f), 14);

            var proj = projObj.AddComponent<Projectile>();
            proj.isGiantShuriken = true;
            proj.darkEmpower = true;
            proj.remainingPierces = cfg.ninjaGiantShurikenRPierces;
            proj.giantImpactAoERadius = cfg.ninjaGiantShurikenRSplashRadius + bonuses.skillRRadiusBonus;
            proj.giantImpactAoEDamage = giantDmg * 0.42f;
            proj.lifeTime = 2.8f;
            proj.Launch(dir, giantDmg, crit, WeaponType.Shuriken, cfg.ninjaGiantShurikenRSpeed, true);

            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.TriggerShake(0.11f, 0.18f);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("crit", 0.04f);

            yield return new WaitForSeconds(recoverWait);
            _isNinjaThrowingGiantR = false;
            _ninjaGiantRRoutine = null;
            SetNinjaBodyVisible(_ninjaBodyVisible);

            _ninjaBackShurikenRestoreRoutine = StartCoroutine(RestoreNinjaBackShurikenAfterThrowRoutine(1.45f));
        }

        private IEnumerator RestoreNinjaBackShurikenAfterThrowRoutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            _backShurikenTemporarilyGone = false;
            _ninjaBackShurikenRestoreRoutine = null;
            SetNinjaBodyVisible(_ninjaBodyVisible);

            if (_ninjaInstance != null && _ninjaInstance.activeInHierarchy && _ninjaBackShurikenRenderer != null)
            {
                CombatVFX.SpawnHitSparks(_ninjaBackShurikenRenderer.bounds.center, new Color(0.95f, 0.22f, 0.22f), 7);
            }
        }

        private void CacheArcherBones()
        {
            _archerHips = null;
            _archerThighL = _archerShinL = _archerFootL = null;
            _archerThighR = _archerShinR = _archerFootR = null;
            _archerHandLBone = null;
            _archerHandRBone = null;
            _archerDefaultBowRenderer = null;
            if (_archerInstance == null) return;

            foreach (Transform t in _archerInstance.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Hips": _archerHips = t; break;
                    case "Hand_L": _archerHandLBone = t; break;
                    case "Hand_R": _archerHandRBone = t; break;
                    case "Thigh_L": _archerThighL = t; break;
                    case "Shin_L": _archerShinL = t; break;
                    case "Foot_L": _archerFootL = t; break;
                    case "Thigh_R": _archerThighR = t; break;
                    case "Shin_R": _archerShinR = t; break;
                    case "Foot_R": _archerFootR = t; break;
                }
            }

            foreach (Renderer r in _archerInstance.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "Archer_Bow")
                {
                    _archerDefaultBowRenderer = r;
                    HideStaticBowstringSubmesh(r);
                    break;
                }
            }

            EnsureArcherLiveBowstringBuilt();
            UpdateLiveBowstringAnchors(GetEquippedMainHandId() == "wpn_stormtusk_bow");
        }

        private static void HideStaticBowstringSubmesh(Renderer bowRenderer)
        {
            if (bowRenderer == null) return;
            if (_invisibleBowstringMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                _invisibleBowstringMat = new Material(sh) { name = "Archer_InvisibleStaticString" };
                if (_invisibleBowstringMat.HasProperty("_Surface")) _invisibleBowstringMat.SetFloat("_Surface", 1f);
                if (_invisibleBowstringMat.HasProperty("_SrcBlend")) _invisibleBowstringMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (_invisibleBowstringMat.HasProperty("_DstBlend")) _invisibleBowstringMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (_invisibleBowstringMat.HasProperty("_ZWrite")) _invisibleBowstringMat.SetFloat("_ZWrite", 0f);
                _invisibleBowstringMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                _invisibleBowstringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                Color clearCol = new Color(0f, 0f, 0f, 0f);
                if (_invisibleBowstringMat.HasProperty("_BaseColor")) _invisibleBowstringMat.SetColor("_BaseColor", clearCol);
                if (_invisibleBowstringMat.HasProperty("_Color")) _invisibleBowstringMat.SetColor("_Color", clearCol);
            }

            Material[] mats = bowRenderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name.IndexOf("BowString", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    mats[i] = _invisibleBowstringMat;
                    changed = true;
                }
            }
            if (changed) bowRenderer.sharedMaterials = mats;
        }

        private void EnsureArcherLiveBowstringBuilt()
        {
            if (_archerHandLBone == null || _archerLiveBowstringLine != null) return;

            Transform CreateAnchor(string n)
            {
                var g = new GameObject(n);
                g.transform.SetParent(_archerHandLBone, false);
                return g.transform;
            }

            _bowStringTopAnchor = CreateAnchor("BowStringTopAnchor");
            _bowStringBotAnchor = CreateAnchor("BowStringBotAnchor");
            _bowStringRestMidAnchor = CreateAnchor("BowStringRestMidAnchor");
            _bowArrowPassAnchor = CreateAnchor("BowArrowPassAnchor");

            var lineGo = new GameObject("ArcherLiveBowstring");
            lineGo.transform.SetParent(_archerHandLBone, false);
            _archerLiveBowstringLine = lineGo.AddComponent<LineRenderer>();
            _archerLiveBowstringLine.positionCount = 3;
            _archerLiveBowstringLine.startWidth = 0.012f;
            _archerLiveBowstringLine.endWidth = 0.012f;
            _archerLiveBowstringLine.numCapVertices = 2;
            _archerLiveBowstringLine.numCornerVertices = 2;
            _archerLiveBowstringLine.useWorldSpace = true;
            _archerLiveBowstringLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _archerLiveBowstringLine.receiveShadows = false;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _archerLiveStringMat = new Material(sh) { name = "ArcherLiveBowstring_Mat" };
            _archerLiveBowstringLine.sharedMaterial = _archerLiveStringMat;

            // Live Nocked Arrow visual (shown only while drawing/aiming a bow!)
            _archerDrawnArrow = new GameObject("ArcherDrawnArrowVisual");
            _archerDrawnArrow.transform.SetParent(_archerInstance.transform, false);

            Material shaftMat = weaponWoodMat != null ? weaponWoodMat : _archerLiveStringMat;
            Material headMat = weaponMetalMat != null ? weaponMetalMat : _archerLiveStringMat;

            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.name = "DrawnArrowShaft";
            Destroy(shaft.GetComponent<Collider>());
            shaft.transform.SetParent(_archerDrawnArrow.transform, false);
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shaft.transform.localPosition = new Vector3(0f, 0f, 0.37f);
            shaft.transform.localScale = new Vector3(0.016f, 0.37f, 0.016f);
            shaft.GetComponent<Renderer>().sharedMaterial = shaftMat;

            var tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tip.name = "DrawnArrowHead";
            Destroy(tip.GetComponent<Collider>());
            tip.transform.SetParent(_archerDrawnArrow.transform, false);
            tip.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            tip.transform.localPosition = new Vector3(0f, 0f, 0.76f);
            tip.transform.localScale = new Vector3(0.036f, 0.012f, 0.068f);
            _archerDrawnArrowHeadRend = tip.GetComponent<Renderer>();
            _archerDrawnArrowHeadRend.sharedMaterial = new Material(headMat);

            var fletch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fletch.name = "DrawnArrowFletch";
            Destroy(fletch.GetComponent<Collider>());
            fletch.transform.SetParent(_archerDrawnArrow.transform, false);
            fletch.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            fletch.transform.localPosition = new Vector3(0f, 0f, 0.045f);
            fletch.transform.localScale = new Vector3(0.042f, 0.042f, 0.085f);
            _archerDrawnArrowFletchRend = fletch.GetComponent<Renderer>();
            Shader unlitSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _archerDrawnArrowFletchRend.sharedMaterial = new Material(unlitSh);

            _archerDrawnArrow.SetActive(false);
        }

        private void UpdateLiveBowstringAnchors(bool useBoarBow)
        {
            if (_bowStringTopAnchor == null || _bowStringBotAnchor == null || _bowStringRestMidAnchor == null || _bowArrowPassAnchor == null)
                return;

            if (useBoarBow)
            {
                // Exact tip & riser shelf coordinates measured from Weapon_BoarTuskBow_Equipped in Unity Hand_L space
                _bowStringTopAnchor.localPosition = new Vector3(-0.011f, -0.200f, -0.643f);
                _bowStringBotAnchor.localPosition = new Vector3(-0.011f, -0.200f, 0.619f);
                _bowStringRestMidAnchor.localPosition = new Vector3(-0.011f, -0.200f, -0.012f);
                _bowArrowPassAnchor.localPosition = new Vector3(-0.011f, 0.095f, -0.012f);
            }
            else
            {
                // Exact tip & grip shelf coordinates measured from Archer_Bow in Unity Hand_L space
                _bowStringTopAnchor.localPosition = new Vector3(0.021f, -0.109f, -0.577f);
                _bowStringBotAnchor.localPosition = new Vector3(0.018f, -0.056f, 0.600f);
                _bowStringRestMidAnchor.localPosition = new Vector3(0.020f, -0.082f, 0.011f);
                _bowArrowPassAnchor.localPosition = new Vector3(0.018f, 0.082f, 0.011f);
            }

            if (_archerLiveBowstringLine != null)
            {
                _archerLiveBowstringLine.startWidth = useBoarBow ? 0.013f : 0.010f;
                _archerLiveBowstringLine.endWidth = useBoarBow ? 0.013f : 0.010f;
            }
        }

        private void UpdateArcherLiveBowstringAndArrow()
        {
            if (_archerLiveBowstringLine == null || _bowStringTopAnchor == null || _bowStringBotAnchor == null || _bowStringRestMidAnchor == null)
                return;

            // Hide live bowstring during SkillQ if desired? Keep active on bow! Just turn off if bow itself hidden
            Vector3 topWorld = _bowStringTopAnchor.position;
            Vector3 botWorld = _bowStringBotAnchor.position;
            Vector3 restMidWorld = _bowStringRestMidAnchor.position;
            Vector3 arrowPassWorld = _bowArrowPassAnchor != null ? _bowArrowPassAnchor.position : (restMidWorld + _archerHandLBone.up * 0.20f);

            Vector3 backDrawDir = (restMidWorld - arrowPassWorld);
            if (backDrawDir.sqrMagnitude > 1e-5f)
            {
                backDrawDir.Normalize();
                _bowLastPullAxis = backDrawDir;
            }
            else
            {
                backDrawDir = _bowLastPullAxis;
            }

            bool isBoarBow = GetEquippedMainHandId() == "wpn_stormtusk_bow";
            float drawStrength = 0f;
            float fullChargeRatio = 0f;

            if (_isBowAiming && _archerHandRBone != null)
            {
                var stats = HunterStats.Instance;
                float equipAtkSpd = stats != null ? stats.GetEffectiveAttackSpeedMultiplier() : 1f;
                var bonuses = stats != null ? stats.SkillBonuses : default;
                float chargeMult = Mathf.Max(0.75f, bonuses.bowChargeSpeedMult) * equipAtkSpd;
                if (_archerInstantDrawReady && bonuses.archerRollInstantDraw) chargeMult *= 1.38f;
                float fullChargeDur = 0.85f / Mathf.Min(1.85f, chargeMult);

                // Smoothly lock string onto right hand as fingers reach up, then pull taut with full charge!
                drawStrength = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_bowChargeTime - 0.04f) / 0.19f));
                fullChargeRatio = Mathf.Clamp01(_bowChargeTime / Mathf.Max(0.20f, fullChargeDur));
            }
            else if (_bowStringTwangTimer > 0f)
            {
                _bowStringTwangTimer = Mathf.Max(0f, _bowStringTwangTimer - Time.deltaTime);
            }

            Vector3 nockWorld = restMidWorld;
            if (drawStrength > 0.001f && _archerHandRBone != null)
            {
                Vector3 handFingerPos = _archerHandRBone.position + _archerHandRBone.forward * 0.025f - _archerHandRBone.up * 0.03f;
                float alongPull = Vector3.Dot(handFingerPos - restMidWorld, backDrawDir);
                float minPull = 0.08f + fullChargeRatio * 0.38f;
                Vector3 pulledHandTarget = (alongPull < minPull)
                    ? (handFingerPos + backDrawDir * (minPull - alongPull))
                    : (handFingerPos + backDrawDir * (fullChargeRatio * 0.055f));

                nockWorld = Vector3.Lerp(restMidWorld, pulledHandTarget, drawStrength);

                // Subtle bowstring tension tremor when held at 100% full charge
                if (fullChargeRatio >= 0.96f)
                {
                    nockWorld += _archerHandLBone.right * (Mathf.Sin(Time.time * 68f) * 0.0035f);
                }
            }
            else if (_bowStringTwangTimer > 0f)
            {
                float u = 1f - Mathf.Clamp01(_bowStringTwangTimer / _bowStringTwangDuration);
                float damp = (1f - u) * (1f - u);
                float wave = Mathf.Sin(u * Mathf.PI * 6.5f) * 0.055f * damp;
                nockWorld = restMidWorld + backDrawDir * wave;
            }

            _archerLiveBowstringLine.SetPosition(0, topWorld);
            _archerLiveBowstringLine.SetPosition(1, nockWorld);
            _archerLiveBowstringLine.SetPosition(2, botWorld);

            if (_archerLiveStringMat != null)
            {
                Color baseStr = isBoarBow ? new Color(0.98f, 0.78f, 0.42f) : new Color(0.84f, 0.78f, 0.62f);
                Color chargedGlow = isBoarBow ? new Color(1.0f, 0.50f, 0.14f) : new Color(0.45f, 1.0f, 0.55f);
                Color activeCol = Color.Lerp(baseStr, Color.Lerp(baseStr, Color.white, 0.35f), fullChargeRatio);
                if (_archerLiveStringMat.HasProperty("_BaseColor")) _archerLiveStringMat.SetColor("_BaseColor", activeCol);
                if (_archerLiveStringMat.HasProperty("_Color")) _archerLiveStringMat.SetColor("_Color", activeCol);
                if (_archerLiveStringMat.HasProperty("_EmissionColor"))
                {
                    float emMult = isBoarBow ? Mathf.Lerp(0.9f, 2.5f, fullChargeRatio) : Mathf.Lerp(0f, 1.8f, fullChargeRatio);
                    if (emMult > 0.02f)
                    {
                        _archerLiveStringMat.EnableKeyword("_EMISSION");
                        _archerLiveStringMat.SetColor("_EmissionColor", chargedGlow * emMult);
                    }
                    else
                    {
                        _archerLiveStringMat.DisableKeyword("_EMISSION");
                        _archerLiveStringMat.SetColor("_EmissionColor", Color.black);
                    }
                }
            }

            if (_archerDrawnArrow != null)
            {
                bool showArrow = _isBowAiming && drawStrength > 0.22f && Vector3.Distance(arrowPassWorld, nockWorld) > 0.12f;
                if (_archerDrawnArrow.activeSelf != showArrow)
                    _archerDrawnArrow.SetActive(showArrow);

                if (showArrow)
                {
                    Vector3 aimForward = (arrowPassWorld - nockWorld).normalized;
                    _archerDrawnArrow.transform.position = nockWorld;
                    _archerDrawnArrow.transform.rotation = Quaternion.LookRotation(aimForward, _archerHandLBone.right);

                    if (_archerDrawnArrowFletchRend != null && _archerDrawnArrowFletchRend.sharedMaterial != null)
                    {
                        Color fletchCol = isBoarBow ? new Color(1.0f, 0.48f, 0.14f) : new Color(0.28f, 0.85f, 0.36f);
                        var fm = _archerDrawnArrowFletchRend.sharedMaterial;
                        if (fm.HasProperty("_BaseColor")) fm.SetColor("_BaseColor", fletchCol);
                        if (fm.HasProperty("_Color")) fm.SetColor("_Color", fletchCol);
                    }
                    if (_archerDrawnArrowHeadRend != null && _archerDrawnArrowHeadRend.sharedMaterial != null)
                    {
                        Color tipGlow = isBoarBow ? new Color(1.0f, 0.56f, 0.18f) : new Color(0.55f, 1.0f, 0.65f);
                        var hm = _archerDrawnArrowHeadRend.sharedMaterial;
                        if (hm.HasProperty("_EmissionColor"))
                        {
                            if (fullChargeRatio >= 0.85f)
                            {
                                hm.EnableKeyword("_EMISSION");
                                hm.SetColor("_EmissionColor", tipGlow * Mathf.Lerp(0.4f, 2.6f, (fullChargeRatio - 0.85f) / 0.15f));
                            }
                            else
                            {
                                hm.DisableKeyword("_EMISSION");
                                hm.SetColor("_EmissionColor", Color.black);
                            }
                        }
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (_activeClass != HeroClassType.Archer || _archerInstance == null || !_archerInstance.activeInHierarchy)
                return;

            UpdateArcherLiveBowstringAndArrow();

            if (_archerAirPoseWeight <= 0.001f || _archerThighL == null || _archerShinL == null || _archerThighR == null || _archerShinR == null)
                return;

            float w = _archerAirPoseWeight;

            // Subtle athletic hip lean when airborne
            if (_archerHips != null)
            {
                _archerHips.rotation = Quaternion.AngleAxis(-6f * w, transform.right) * _archerHips.rotation;
            }

            // Lead leg (Left): knee tucked forward and bent sharply in mid-air
            Vector3 leadThighTarget = transform.TransformDirection(new Vector3(-0.08f, -0.42f, 0.90f).normalized);
            AimBoneSegment(_archerThighL, _archerShinL, leadThighTarget, w);

            Vector3 leadShinTarget = transform.TransformDirection(new Vector3(-0.04f, -0.80f, -0.60f).normalized);
            AimBoneSegment(_archerShinL, _archerFootL, leadShinTarget, w);

            if (_archerFootL != null)
                _archerFootL.rotation = Quaternion.AngleAxis(20f * w, transform.right) * _archerFootL.rotation;

            // Trailing leg (Right): relaxed backward sweep & soft knee bend
            Vector3 trailThighTarget = transform.TransformDirection(new Vector3(0.08f, -0.91f, -0.41f).normalized);
            AimBoneSegment(_archerThighR, _archerShinR, trailThighTarget, w);

            Vector3 trailShinTarget = transform.TransformDirection(new Vector3(0.05f, -0.64f, -0.77f).normalized);
            AimBoneSegment(_archerShinR, _archerFootR, trailShinTarget, w);

            if (_archerFootR != null)
                _archerFootR.rotation = Quaternion.AngleAxis(24f * w, transform.right) * _archerFootR.rotation;
        }

        private static void AimBoneSegment(Transform bone, Transform childBone, Vector3 targetWorldDir, float weight)
        {
            if (bone == null || childBone == null || weight <= 0.001f) return;
            Vector3 curDir = childBone.position - bone.position;
            if (curDir.sqrMagnitude < 1e-6f) return;
            curDir.Normalize();
            Quaternion delta = Quaternion.FromToRotation(curDir, targetWorldDir);
            Quaternion targetRot = delta * bone.rotation;
            bone.rotation = Quaternion.Slerp(bone.rotation, targetRot, weight);
        }
    }
}