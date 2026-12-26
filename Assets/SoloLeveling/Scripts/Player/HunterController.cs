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
                float baseCd = stats != null ? stats.Balance.skillRBaseCooldown : skillRCooldown;
                float cdr = stats != null ? stats.GetEffectiveCooldownReduction(stats.SkillBonuses.skillRCooldownReductionPct) : 0f;
                return Mathf.Max(8.0f, baseCd * (1f - cdr));
            }
        }
        public float DashReadyRemaining => Mathf.Max(0f, _dashCdTimer);
        public bool IsDashing => _dashTimer > 0f;
        public bool IsGuarding => _isGuarding;
        public bool IsInCutscene => _cutsceneLocked;

        public void SetCutsceneLock(bool locked, Vector3? faceWorldTarget = null)
        {
            _cutsceneLocked = locked;
            _hasCutsceneFaceTarget = locked && faceWorldTarget.HasValue;
            if (faceWorldTarget.HasValue) _cutsceneFaceTarget = faceWorldTarget.Value;

            if (locked)
            {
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
                SyncWeaponVisual();
            }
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
        }

        public void ApplyHeroClassVisual(HeroClassType heroClass)
        {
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
            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.ClearLockOn();
            _cc.enabled = false;
            transform.position = respawnPoint;
            _velocity = Vector3.zero;
            _cc.enabled = true;
        }

        private void SyncWeaponVisual()
        {
            if (rigAnimator != null && HunterStats.Instance != null)
            {
                rigAnimator.SetWeaponVisual(HunterStats.Instance.activeWeapon);
            }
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
            else if (_archerSkillQLockTimer > 0f) moveSpeed *= 0.35f;
            else if (_isBowAiming) moveSpeed *= 0.50f * Mathf.Max(1f, bonuses.bowAimMoveMult);
            else if (_isNinjaAiming) moveSpeed *= 0.78f;
            if (_attackCdTimer > 0.12f) moveSpeed *= 0.62f;

            if (_dashCdTimer > 0f) _dashCdTimer -= Time.deltaTime;
            if (kb.leftShiftKey.wasPressedThisFrame && _dashCdTimer <= 0f)
            {
                var stats = HunterStats.Instance;
                var cfg = stats != null ? stats.Balance : GameBalanceConfig.Instance;
                float extraSnapCost = (_activeClass == HeroClassType.Archer && bonuses.archerRollInstantDraw) ? 1.5f : 0f;
                float dashMpNeeded = stats != null ? stats.GetEffectiveMpCost(cfg.dashMpCost + extraSnapCost) : cfg.dashMpCost;

                if (stats != null && !stats.TrySpendMP(dashMpNeeded))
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
                            StartCoroutine(NinjaShadowCloneDetonateRoutine(transform.position));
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
            if (_activeFbxAnimator != null) _activeFbxAnimator.SetBool(HashIsAiming, false);

            bool blightedShot = (chargeT >= 0.92f && bonuses.blightedFullChargeBonus > 0f);
            if (blightedShot)
            {
                dmgMult *= (1f + bonuses.blightedFullChargeBonus);
                if (bonuses.blightedFullChargeHpCostPct > 0f && stats.currentHP > stats.maxHP * 0.15f)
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
                    PerformRangedAttack(WeaponType.Bow, 2, 7.5f, dmgMult * 0.32f, arrowSpeed * 1.05f, triggerAttackAnim: false, darkTrail: true);
                }
            }
        }

        private void HandleCombatAndSkills()
        {
            if (_attackCdTimer > 0f) _attackCdTimer -= Time.deltaTime;
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (HunterStats.Instance == null) return;

            var bonuses = HunterStats.Instance.SkillBonuses;
            float frenzySpeedBonus = HunterStats.Instance.IsLowHpFrenzyActive ? bonuses.lowHpSpeedBonus : 0f;

            if (kb != null && kb.qKey.wasPressedThisFrame && _skillQCdTimer <= 0f)
            {
                if (HunterStats.Instance.activeWeapon == WeaponType.Melee && !bonuses.unlocksKnightWhirlwindQ)
                {
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                    FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.1f, "LOCKED [Q]", new Color(0.88f, 0.56f, 0.34f), 20);
                    HunterStats.Instance.NotifySystem("Skill [Q] Locked! Unlock 'Cyclone Cleave [Q]' in Skill Tree [Tab].");
                    return;
                }
                if (HunterStats.Instance.activeWeapon == WeaponType.Bow && !bonuses.unlocksArcherArrowRainQ)
                {
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                    FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.1f, "LOCKED [Q]", new Color(0.88f, 0.56f, 0.34f), 20);
                    HunterStats.Instance.NotifySystem("Skill [Q] Locked! Unlock 'Skyfall Volley [Q]' in Skill Tree [Tab].");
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

            if (kb != null && kb.rKey.wasPressedThisFrame && _skillRCdTimer <= 0f)
            {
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
                            if (bonuses.ninjaCrimsonSacrificeClip && HunterStats.Instance.currentHP > HunterStats.Instance.maxHP * 0.20f)
                            {
                                float drain = Mathf.Max(1f, HunterStats.Instance.maxHP * 0.05f);
                                HunterStats.Instance.currentHP = Mathf.Max(1f, HunterStats.Instance.currentHP - drain);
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
                if (bonuses.abyssalFinisherHpCostPct > 0f && stats.currentHP > stats.maxHP * 0.15f)
                {
                    float drain = Mathf.Max(1f, stats.maxHP * bonuses.abyssalFinisherHpCostPct);
                    stats.currentHP = Mathf.Max(1f, stats.currentHP - drain);
                }
                CombatVFX.SpawnShockwaveRing(origin, new Color(0.58f, 0.22f, 0.90f), 3.4f, 0.24f);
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
            if (playerCamera == null) return;
            OrientForAttack();

            if (rigAnimator != null && rigAnimator.enabled) rigAnimator.TriggerAttack(0, wType, 0.30f);
            if (triggerAttackAnim && _activeFbxAnimator != null) _activeFbxAnimator.SetTrigger(HashAttack);

            Transform locked = ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.LockedTarget : null;
            Vector3 aimPoint;
            if (locked != null)
            {
                aimPoint = locked.position + Vector3.up * 1.25f;
            }
            else
            {
                aimPoint = playerCamera.transform.position + playerCamera.transform.forward * 65f;
                float minCamHitDist = Vector3.Distance(playerCamera.transform.position, transform.position) + 0.5f;
                RaycastHit[] camHits = Physics.RaycastAll(playerCamera.transform.position, playerCamera.transform.forward, 95f, ~0, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                for (int h = 0; h < camHits.Length; h++)
                {
                    if (camHits[h].distance < minCamHitDist || camHits[h].distance >= bestDist) continue;
                    if (camHits[h].collider.CompareTag("Player") || camHits[h].collider.transform.IsChildOf(transform)) continue;
                    bestDist = camHits[h].distance;
                    aimPoint = camHits[h].point;
                }
            }

            Vector3 spawnPos = transform.position + Vector3.up * 1.44f + transform.forward * 0.85f + transform.right * 0.14f;
            Vector3 baseDir = (aimPoint - spawnPos).normalized;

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
                    GameObject starHolder;
                    if (ninjaShurikenPrefab != null)
                    {
                        starHolder = Instantiate(ninjaShurikenPrefab, spawnPos, Quaternion.identity);
                        starHolder.name = "NinjaShurikenProj";
                    }
                    else
                    {
                        starHolder = new GameObject("SteelShurikenProj");
                        starHolder.transform.position = spawnPos;
                        ModelBuilder.BuildShurikenStar(starHolder.transform, Vector3.zero, 0.42f, weaponMetalMat, weaponGlowMat);
                    }
                    Color trailCol = darkTrail ? new Color(0.68f, 0.20f, 0.95f, 0.88f) : new Color(0.95f, 0.28f, 0.22f, 0.72f);
                    CombatVFX.AttachTrail(starHolder, trailCol, 0.08f, 0.14f);
                    var proj = starHolder.AddComponent<Projectile>();
                    proj.darkEmpower = darkTrail;
                    float starSpeed = 38f * Mathf.Max(1f, bonuses.shurikenVelocityMult);
                    proj.Launch(dir, dmg, crit, WeaponType.Shuriken, starSpeed, true);
                }
            }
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

            var bonuses = stats.SkillBonuses;
            float radius = 4.2f * Mathf.Max(1f, bonuses.meleeReachMult);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.02f);

            float[] strikeTimes = { 0.36f, 0.84f, 1.32f, 1.80f };
            float elapsed = 0f;
            int nextStrike = 0;

            while (elapsed < duration)
            {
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
                GameObject starHolder = ninjaShurikenPrefab != null
                    ? Instantiate(ninjaShurikenPrefab, spawnPos, Quaternion.identity)
                    : new GameObject("RazorNovaShuriken");
                if (ninjaShurikenPrefab == null)
                {
                    starHolder.transform.position = spawnPos;
                    ModelBuilder.BuildShurikenStar(starHolder.transform, Vector3.zero, 0.40f, weaponMetalMat, weaponGlowMat);
                }
                CombatVFX.AttachTrail(starHolder, new Color(0.95f, 0.25f, 0.35f, 0.85f), 0.08f, 0.16f);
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

        private IEnumerator KnightShadowPulseSingleRoutine(float pulseDamage, float radius)
        {
            yield return new WaitForSeconds(0.18f);
            var stats = HunterStats.Instance;
            if (stats == null) yield break;
            CombatVFX.SpawnShockwaveRing(transform.position, new Color(0.56f, 0.18f, 0.90f), radius * 1.35f, 0.28f);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("crit", 0.08f);

            stats.IsDarkSkillContext = true;
            try
            {
                Collider[] hits = Physics.OverlapSphere(transform.position + Vector3.up * 0.8f, radius);
                foreach (var col in hits)
                {
                    if (col.CompareTag("Player")) continue;
                    var dmgTarget = col.GetComponentInParent<IDamageable>();
                    if (dmgTarget != null)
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

        private IEnumerator NinjaShadowCloneDetonateRoutine(Vector3 clonePos)
        {
            GameObject cloneMarker = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            cloneMarker.name = "NinjaShadowClone";
            Destroy(cloneMarker.GetComponent<Collider>());
            cloneMarker.transform.position = clonePos + Vector3.up * 0.95f;
            cloneMarker.transform.localScale = new Vector3(0.52f, 0.85f, 0.52f);
            var rend = cloneMarker.GetComponent<Renderer>();
            if (rend != null)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.10f, 0.06f, 0.16f, 1f));
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.58f, 0.20f, 0.90f) * 1.6f);
                }
                rend.sharedMaterial = mat;
            }

            yield return new WaitForSeconds(0.45f);
            if (cloneMarker != null) Destroy(cloneMarker);

            CombatVFX.SpawnShadowSmokeBurst(clonePos, 52);
            CombatVFX.SpawnShockwaveRing(clonePos, new Color(0.62f, 0.22f, 0.92f), 5.2f, 0.30f);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("shuriken", 0.12f);

            var stats = HunterStats.Instance;
            if (stats == null) yield break;

            var bonuses = stats.SkillBonuses;
            if (bonuses.ninjaCloneVenomAndMp)
            {
                stats.currentMP = Mathf.Min(stats.maxMP, stats.currentMP + 3f * stats.Balance.globalPlayerSustainMultiplier);
            }

            float dmg = stats.GetShurikenDamage() * 0.85f;
            stats.IsDarkSkillContext = true;
            try
            {
                Collider[] hits = Physics.OverlapSphere(clonePos + Vector3.up * 0.9f, 3.8f);
                var seen = new System.Collections.Generic.HashSet<IDamageable>();
                foreach (var col in hits)
                {
                    if (col.CompareTag("Player")) continue;
                    var dmgTarget = col.GetComponentInParent<IDamageable>();
                    if (dmgTarget != null && seen.Add(dmgTarget))
                    {
                        Vector3 pt = col.ClosestPoint(clonePos);
                        dmgTarget.TakeHit(dmg, false, pt, WeaponType.Shuriken);
                        if (bonuses.ninjaCloneVenomAndMp)
                        {
                            EnemyStatusDebuff.GetOrAdd(dmgTarget)?.ApplyVenom(dmgTarget, dmg * 0.45f, 3.0f);
                        }
                        CombatVFX.SpawnHitSparks(pt, new Color(0.74f, 0.28f, 1.0f), 6);
                    }
                }
            }
            finally
            {
                stats.IsDarkSkillContext = false;
            }
        }

        private void CacheNinjaRenderers()
        {
            _ninjaBodyRenderers.Clear();
            if (_ninjaInstance == null) return;
            foreach (Renderer r in _ninjaInstance.GetComponentsInChildren<Renderer>(true))
            {
                // Disable built-in opaque/red-glow FBX smoke meshes so only our full-gray transparent VFX renders
                if (r.name.IndexOf("Smoke", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    r.enabled = false;
                    continue;
                }
                _ninjaBodyRenderers.Add(r);
            }
        }

        private void SetNinjaBodyVisible(bool visible)
        {
            for (int i = 0; i < _ninjaBodyRenderers.Count; i++)
            {
                if (_ninjaBodyRenderers[i] != null)
                    _ninjaBodyRenderers[i].enabled = visible;
            }
        }

        private void CacheArcherBones()
        {
            _archerHips = null;
            _archerThighL = _archerShinL = _archerFootL = null;
            _archerThighR = _archerShinR = _archerFootR = null;
            if (_archerInstance == null) return;

            foreach (Transform t in _archerInstance.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Hips": _archerHips = t; break;
                    case "Thigh_L": _archerThighL = t; break;
                    case "Shin_L": _archerShinL = t; break;
                    case "Foot_L": _archerFootL = t; break;
                    case "Thigh_R": _archerThighR = t; break;
                    case "Shin_R": _archerShinR = t; break;
                    case "Foot_R": _archerFootR = t; break;
                }
            }
        }

        private void LateUpdate()
        {
            if (_activeClass != HeroClassType.Archer || _archerInstance == null || !_archerInstance.activeInHierarchy)
                return;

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