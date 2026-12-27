using System.Collections;
using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace SoloLeveling.World
{
    /// <summary>
    /// Colossal Zone 1 Boar Boss ("Gorgoroth, Stormtusk Monarch") with 4 progressive injury stages
    /// and centralized GameBalanceConfig Boss scaling (TTK ~70-115s, Heavy Slam/Charge 35-60% Player HP):
    ///   Stage 0 (> 75% HP): Intact obsidian carapace, twin giant siege tusks, glowing molten eyes.
    ///   Stage 1 (<= 75% HP): Left shoulder armor shatters, unlocks Ferocious Monarch Charge Rush.
    ///   Stage 2 (<= 45% HP): Right giant tusk snaps off, unlocks Seismic Tusk Slam AoE.
    ///   Stage 3 (<= 25% HP): BLINDED — glowing eyes destroyed, enters Blinded Berserk Frenzy (+20% speed & cadence)!
    /// </summary>
    [RequireComponent(typeof(BoarHealthAndXP))]
    public class BoarBossEnemy : MonoBehaviour
    {
        [Header("Boss Identity & Centralized Scaling")]
        public string bossTitle = "Gorgoroth, Stormtusk Monarch";
        public string bossRank = "[LV.6 · ZONE 1 BOSS]";
        public int resolvedBossLevel = 6;
        public float bossMaxHealth = 3510f;
        public float baseDamage = 55f;
        public float heavySlamDamage = 86f;
        public int bossXpReward = 250;
        public long bossEssenceReward = 138;
        public float nameplateHeight = 4.15f;
        public float hudVisibleDistance = 42f;

        [Header("Stage Thresholds")]
        [Range(0.1f, 0.95f)] public float stage1Threshold = 0.75f;
        [Range(0.1f, 0.95f)] public float thunderCallThreshold = 0.55f;
        [Range(0.1f, 0.85f)] public float stage2Threshold = 0.45f;
        [Range(0.05f, 0.60f)] public float stage3BlindedThreshold = 0.25f;
        [Range(0.05f, 0.50f)] public float rabbitSwarmThreshold = 0.20f;

        [Header("20% HP Mouth Rabbit Swarm (Existing Wild Rabbits)")]
        public GameObject wildRabbitPrefab;
        [Range(4, 5)] public int minLv4SwarmRabbits = 4;
        [Range(4, 5)] public int maxLv4SwarmRabbits = 5;

        [Header("Movement & Multi-Phase Combat")]
        public float walkSpeed = 3.4f;
        public float chargeSpeed = 12.5f;
        public float aggroRange = 28f;
        public float leashRange = 42f;
        public float meleeAttackRange = 3.7f;
        public float slamRadius = 6.2f;
        public float minChargeTriggerRange = 6.0f;
        public float maxChargeTriggerRange = 34.0f;
        public float thunderCallCooldownSeconds = 5.0f;
        public float thunderTelegraphDelay = 1.50f;
        public float thunderStrikeRadius = 2.65f;
        public bool snapToWorldHeightField = true;

        [Header("Progressive Injury Meshes (auto-detected)")]
        public GameObject eyesIntactMesh;
        public GameObject tuskRightIntactMesh;
        public GameObject shoulderPlateLIntactMesh;
        public GameObject stage1ArmorBrokenMesh;
        public GameObject stage2TuskBrokenMesh;
        public GameObject stage3BlindedNoEyesMesh;

        private BoarHealthAndXP _health;
        private Animator _animator;
        private Transform _player;
        private Camera _cam;
        private Vector3 _spawnPos;
        private bool _spawnedInSafeZone;

        private int _currentStage; // 0..3
        private bool _hasUnlockedThunderCall;
        private bool _hasTriggeredRabbitSwarm;
        private bool _rabbitSwarmPending;
        private bool _forceOpenJaw;
        private float _jawOpenWeight;
        private bool _isInIntroCutscene;
        private bool _hasOverrideHome;
        private Vector3 _overrideHomePos;
        private bool _isExecutingAction;
        private bool _isReturningToSpawn;
        private float _attackCooldown;
        private float _chargeCooldown = 2.0f;
        private float _slamCooldown = 6.5f;
        private float _thunderCallCooldown = 1.0f;
        private Coroutine _activeRoutine;
        private Coroutine _pendingThunderRoutine;
        private Transform _headBone;
        private Transform _jawBone;
        private readonly List<WildRabbitEnemy> _spawnedMouthRabbits = new List<WildRabbitEnemy>();
        private readonly List<GameObject> _activeTelegraphs = new List<GameObject>();
        private static Material _cachedTelegraphMat;
        private static Material _cachedHornBoltMat;
        private static Mesh _cachedDiscMesh;
        private static Mesh _cachedRingMesh;
        private AudioSource _bossVoiceAudio;
        private static AudioClip _cachedMonarchRoarClip;

        private GameObject _hudRoot;
        private Image _hpFill;
        private Text _titleLabel;
        private static Sprite _solidWhiteSprite;
        private static Font _cachedHudFont;

        private static readonly int HashIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int HashIsCharging = Animator.StringToHash("IsCharging");
        private static readonly int HashGoreAttack = Animator.StringToHash("GoreAttack");
        private static readonly int HashRoarEnrage = Animator.StringToHash("RoarEnrage");

        public bool IsInIntroCutscene => _isInIntroCutscene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticThunderCaches()
        {
            _cachedTelegraphMat = null;
            _cachedHornBoltMat = null;
            _cachedDiscMesh = null;
            _cachedRingMesh = null;
            _cachedMonarchRoarClip = null;
        }

        private void Awake()
        {
            _health = GetComponent<BoarHealthAndXP>();
            _animator = GetComponentInChildren<Animator>();
            Transform headTf = FindChildExactTransform(transform, "Head");
            _headBone = headTf;
            _jawBone = FindChildExactTransform(transform, "Jaw");

            AutoBindStageMeshes();
            ConfigureBossHealthComponent();
            BuildOverheadBossBar();

            _health.OnHealthRatioUpdated += HandleHealthRatioUpdated;
            _health.OnBoarDied += HandleBossDiedInternal;
        }

        private void Start()
        {
            _cam = Camera.main;
            RefreshPlayerRef();

            if (!_isInIntroCutscene)
            {
                if (snapToWorldHeightField) SnapToTerrain(out _);
                _spawnPos = _hasOverrideHome ? _overrideHomePos : transform.position;
                _spawnedInSafeZone = WorldHeightField.IsInSpawnSafeZoneOrBridge(_spawnPos);
            }
            else if (_hasOverrideHome)
            {
                _spawnPos = _overrideHomePos;
                _spawnedInSafeZone = WorldHeightField.IsInSpawnSafeZoneOrBridge(_spawnPos);
            }

            ApplyStageVisuals(0, announce: false);
        }

        public void SetArenaHomeAnchor(Vector3 arenaCenterPos, float arenaLeashRange = 42f)
        {
            arenaCenterPos.y = WorldHeightField.GetHeight(arenaCenterPos.x, arenaCenterPos.z);
            _hasOverrideHome = true;
            _overrideHomePos = arenaCenterPos;
            _spawnPos = arenaCenterPos;
            _spawnedInSafeZone = WorldHeightField.IsInSpawnSafeZoneOrBridge(_spawnPos);
            leashRange = Mathf.Max(leashRange, arenaLeashRange);
            aggroRange = Mathf.Max(aggroRange, 28f);
        }

        public void SetIntroCutsceneActive(bool active)
        {
            _isInIntroCutscene = active;
            if (active)
            {
                if (_activeRoutine != null)
                {
                    StopCoroutine(_activeRoutine);
                    _activeRoutine = null;
                }
                _isExecutingAction = false;
                _isReturningToSpawn = false;
                if (_hudRoot != null) _hudRoot.SetActive(false);
            }
            else
            {
                SetLocomotionAnim(false, false);
                _attackCooldown = 0.75f;
                _chargeCooldown = 1.6f;
            }
        }

        public void SetCutsceneWalking(bool walking)
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            SetLocomotionAnim(isWalking: walking, isCharging: false);
        }

        public void TriggerCutsceneRoar()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            SetLocomotionAnim(isWalking: false, isCharging: false);
            if (_animator != null)
            {
                _animator.ResetTrigger(HashGoreAttack);
                _animator.SetTrigger(HashRoarEnrage);
            }
            PlayMonarchRoarAudio();
        }

        private void PlayMonarchRoarAudio()
        {
            if (_bossVoiceAudio == null)
            {
                _bossVoiceAudio = gameObject.GetComponent<AudioSource>();
                if (_bossVoiceAudio == null) _bossVoiceAudio = gameObject.AddComponent<AudioSource>();
                _bossVoiceAudio.playOnAwake = false;
                _bossVoiceAudio.spatialBlend = 0.35f;
                _bossVoiceAudio.minDistance = 14f;
                _bossVoiceAudio.maxDistance = 120f;
            }

            if (_cachedMonarchRoarClip == null)
            {
                _cachedMonarchRoarClip = BuildMonarchBoarRoarClip();
            }

            _bossVoiceAudio.pitch = 0.96f;
            _bossVoiceAudio.PlayOneShot(_cachedMonarchRoarClip, 0.92f);
        }

        private static AudioClip BuildMonarchBoarRoarClip()
        {
            const int sampleRate = 22050;
            const float duration = 1.85f;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            float lpNoise = 0f;
            uint rng = 0xB0A47711u;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float u = t / duration;

                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1.0f;
                lpNoise += (white - lpNoise) * 0.085f;

                // Fierce rising beast attack (0..0.22s), sustained guttural bellow (0.22..1.25s), heavy chest snort tail
                float attack = Mathf.Clamp01(t / 0.14f);
                float decay = u < 0.68f ? 1.0f : Mathf.Exp(-(t - duration * 0.68f) * 3.8f);
                float env = attack * decay;

                // Sub-bass guttural pitch contour with aggressive animalistic throat growl modulation
                float growlMod = 1.0f + 0.14f * Mathf.Sin(2f * Mathf.PI * 26.0f * t) + 0.08f * Mathf.Sin(2f * Mathf.PI * 41.0f * t);
                float baseFreq = (u < 0.25f ? Mathf.Lerp(68f, 112f, u / 0.25f) : Mathf.Lerp(112f, 54f, (u - 0.25f) / 0.75f)) * growlMod;

                float saw1 = (Mathf.Repeat(t * baseFreq, 1f) * 2f - 1f) * 0.44f;
                float sub = Mathf.Sin(2f * Mathf.PI * (baseFreq * 0.5f) * t) * 0.48f;
                float formant1 = Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.1f) * t) * 0.26f;
                float formant2 = Mathf.Sin(2f * Mathf.PI * (baseFreq * 3.3f) * t) * 0.14f;
                float breathRasp = lpNoise * (0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 19f * t)) * 0.78f;

                // Soft saturation for monstrous chest resonance
                float raw = (saw1 + sub + formant1 + formant2 + breathRasp) * env * 1.35f;
                data[i] = (float)System.Math.Tanh(raw);
            }

            AudioClip clip = AudioClip.Create("StormtuskMonarchRoar", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDisable()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            if (_pendingThunderRoutine != null)
            {
                StopCoroutine(_pendingThunderRoutine);
                _pendingThunderRoutine = null;
            }
            ClearActiveTelegraphs();
            _forceOpenJaw = false;
            _jawOpenWeight = 0f;
            _isExecutingAction = false;
            _isReturningToSpawn = false;
            SetLocomotionAnim(false, false);
        }

        private void OnDestroy()
        {
            if (_health != null)
            {
                _health.OnHealthRatioUpdated -= HandleHealthRatioUpdated;
                _health.OnBoarDied -= HandleBossDiedInternal;
            }

            // Clean up any summoned mouth rabbits whenever Gorgoroth dies or is despawned.
            CleanupSummonedRabbits();
        }

        private void HandleBossDiedInternal(BoarHealthAndXP dead)
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            if (_pendingThunderRoutine != null)
            {
                StopCoroutine(_pendingThunderRoutine);
                _pendingThunderRoutine = null;
            }
            ClearActiveTelegraphs();
            CleanupSummonedRabbits();
            _forceOpenJaw = false;
            _jawOpenWeight = 0f;
            _isExecutingAction = false;
            _isReturningToSpawn = false;
            SetLocomotionAnim(false, false);
            if (_hudRoot != null) _hudRoot.SetActive(false);

            // Ensure maximum heavy battle wounds (Stage 3) are visible for the dying boss cutscene!
            ApplyStageVisuals(3, announce: false);
        }

        private void AutoBindStageMeshes()
        {
            if (eyesIntactMesh == null) eyesIntactMesh = FindChildExact(transform, "Boar_Boss_Eyes_Intact");
            if (tuskRightIntactMesh == null) tuskRightIntactMesh = FindChildExact(transform, "Boar_Boss_Tusk_Right_Intact");
            if (shoulderPlateLIntactMesh == null) shoulderPlateLIntactMesh = FindChildExact(transform, "Boar_Boss_ShoulderPlate_L_Intact");
            if (stage1ArmorBrokenMesh == null) stage1ArmorBrokenMesh = FindChildExact(transform, "Boar_Boss_Stage1_ArmorBroken");
            if (stage2TuskBrokenMesh == null) stage2TuskBrokenMesh = FindChildExact(transform, "Boar_Boss_Stage2_SkullAndTuskBroken");
            if (stage3BlindedNoEyesMesh == null) stage3BlindedNoEyesMesh = FindChildExact(transform, "Boar_Boss_Stage3_BlindedNoEyes");
        }

        private void ConfigureBossHealthComponent()
        {
            var cfg = GameBalanceConfig.Instance;
            int worldTier = HunterStats.Instance != null ? Mathf.Max(1, HunterStats.Instance.worldTier) : 1;
            resolvedBossLevel = cfg.ResolveWorldScaledEnemyLevel(6, worldTier);
            bossRank = $"[LV.{resolvedBossLevel} · ZONE 1 BOSS]";

            bossMaxHealth = cfg.GetEnemyMaxHp(resolvedBossLevel, EnemyRankCategory.Boss);
            baseDamage = cfg.GetEnemyBaseDamage(resolvedBossLevel, EnemyRankCategory.Boss, isHeavyAttack: false);
            heavySlamDamage = cfg.GetEnemyBaseDamage(resolvedBossLevel, EnemyRankCategory.Boss, isHeavyAttack: true);
            bossXpReward = cfg.GetEnemyXpReward(resolvedBossLevel, EnemyRankCategory.Boss);
            bossEssenceReward = cfg.GetEnemyEssenceReward(resolvedBossLevel, EnemyRankCategory.Boss);

            _health.isBoss = true;
            _health.enemyLevel = resolvedBossLevel;
            _health.enemyArmor = cfg.GetEnemyArmor(resolvedBossLevel, EnemyRankCategory.Boss);
            _health.rankCategory = EnemyRankCategory.Boss;
            _health.bossUniqueKey = "boar_monarch_gorgoroth";
            _health.boarDisplayName = bossTitle;
            _health.rankLabel = bossRank;
            _health.maxHealth = bossMaxHealth;
            _health.currentHealth = bossMaxHealth;
            _health.totalXpReward = bossXpReward;
            _health.essenceReward = bossEssenceReward;
            _health.xpOrbCount = 28;
            _health.burstRadius = 2.4f;
            _health.dissolveDelay = 1.65f;
        }

        private void RefreshPlayerRef()
        {
            if (_player != null) return;
            if (HunterController.Instance != null)
            {
                _player = HunterController.Instance.transform;
                return;
            }
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }

        private void HandleHealthRatioUpdated(float hpRatio)
        {
            if (_health != null && _health.IsDead) return;

            if (hpRatio <= thunderCallThreshold && !_hasUnlockedThunderCall)
            {
                _hasUnlockedThunderCall = true;
                _thunderCallCooldown = 0.5f;
                FloatingTextManager.SpawnText(transform.position + Vector3.up * 3.85f, "STORMCALL UNLOCKED!", new Color(0.45f, 0.90f, 1.0f), 26);
                CombatVFX.SpawnHitSparks(transform.position + Vector3.up * 2.5f, new Color(0.45f, 0.90f, 1.0f), 20);
                HunterStats.Instance?.NotifySystem("Gorgoroth a deblocat STORMCALL! Fugeți din cercurile roșii cu Dash!");
            }
            else if (hpRatio > 0.99f && _hasUnlockedThunderCall)
            {
                _hasUnlockedThunderCall = false;
            }

            if (hpRatio <= rabbitSwarmThreshold && !_hasTriggeredRabbitSwarm)
            {
                _hasTriggeredRabbitSwarm = true;
                _rabbitSwarmPending = true;
            }

            int desiredStage = 0;
            if (hpRatio <= stage3BlindedThreshold) desiredStage = 3;
            else if (hpRatio <= stage2Threshold) desiredStage = 2;
            else if (hpRatio <= stage1Threshold) desiredStage = 1;

            if (desiredStage > _currentStage)
            {
                ApplyStageVisuals(desiredStage, announce: true);
            }
            else if (desiredStage == 0 && _currentStage != 0)
            {
                ApplyStageVisuals(0, announce: false);
            }
        }

        private void ApplyStageVisuals(int stage, bool announce)
        {
            _currentStage = stage;

            if (shoulderPlateLIntactMesh != null) shoulderPlateLIntactMesh.SetActive(stage < 1);
            if (stage1ArmorBrokenMesh != null) stage1ArmorBrokenMesh.SetActive(stage >= 1);

            if (tuskRightIntactMesh != null) tuskRightIntactMesh.SetActive(stage < 2);
            if (stage2TuskBrokenMesh != null) stage2TuskBrokenMesh.SetActive(stage >= 2);

            if (eyesIntactMesh != null) eyesIntactMesh.SetActive(stage < 3);
            if (stage3BlindedNoEyesMesh != null) stage3BlindedNoEyesMesh.SetActive(stage >= 3);

            RefreshOverheadLabelText();

            if (!announce) return;

            Color vfxCol = stage >= 3 ? new Color(1f, 0.14f, 0.22f)
                         : stage == 2 ? new Color(0.95f, 0.22f, 0.65f)
                         : new Color(1f, 0.45f, 0.16f);
            CombatVFX.SpawnHitSparks(transform.position + Vector3.up * 2.1f, vfxCol, 14);
        }

        private void Update()
        {
            if (_health == null) return;

            if (_health.IsDead)
            {
                if (_hudRoot != null && _hudRoot.activeSelf) _hudRoot.SetActive(false);
                return;
            }

            if (_isInIntroCutscene)
            {
                if (_hudRoot != null && _hudRoot.activeSelf) _hudRoot.SetActive(false);
                return;
            }

            if (_cam == null) _cam = Camera.main;
            if (_player == null) RefreshPlayerRef();
            UpdateOverheadBar();

            if (_player == null) return;

            if (_attackCooldown > 0f) _attackCooldown -= Time.deltaTime;
            if (_chargeCooldown > 0f) _chargeCooldown -= Time.deltaTime;
            if (_slamCooldown > 0f) _slamCooldown -= Time.deltaTime;
            if (_thunderCallCooldown > 0f) _thunderCallCooldown -= Time.deltaTime;

            bool isProvoked = _health.IsProvoked(16f);
            float effectiveLeash = isProvoked ? Mathf.Max(leashRange + 28f, 68f) : leashRange;

            bool playerInSafeZone = !_spawnedInSafeZone && WorldHeightField.IsInSpawnSafeZoneOrBridge(_player.position);
            float homeDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_spawnPos.x, _spawnPos.z));

            if (!_isReturningToSpawn && (playerInSafeZone || homeDist > effectiveLeash))
            {
                if (_isExecutingAction || homeDist > 3.5f)
                {
                    StartLeashReset();
                    return;
                }
            }

            if (_isReturningToSpawn)
            {
                float dToPlayer = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(_player.position.x, _player.position.z));
                if (!playerInSafeZone && (dToPlayer <= aggroRange || isProvoked) && homeDist <= effectiveLeash - 2.0f)
                {
                    _isReturningToSpawn = false;
                }
                else
                {
                    UpdateLeashReturn();
                    return;
                }
            }

            if (_isExecutingAction) return;

            if (_rabbitSwarmPending)
            {
                _rabbitSwarmPending = false;
                _activeRoutine = StartCoroutine(PerformMouthRabbitSwarmRoutine());
                return;
            }

            float xzDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_player.position.x, _player.position.z));

            if (!playerInSafeZone && (xzDist <= aggroRange || isProvoked))
            {
                Vector3 toPlayer = _player.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(toPlayer.normalized),
                        7.0f * Time.deltaTime);
                }

                // Unlocked at <= 55% HP: Horn-to-Sky Thunder Call (every ~5s, 3 red danger zones with 1.5s to dash out)
                if (_hasUnlockedThunderCall && _thunderCallCooldown <= 0f && _attackCooldown <= 0f && xzDist <= 30f)
                {
                    _activeRoutine = StartCoroutine(PerformThunderCallRoutine());
                    return;
                }

                // Monarch Charge Rush — long-range gap-closer ability whenever player pulls away!
                if (_chargeCooldown <= 0f && _attackCooldown <= 0f && xzDist >= minChargeTriggerRange && xzDist <= maxChargeTriggerRange)
                {
                    _activeRoutine = StartCoroutine(PerformMonarchChargeRoutine());
                    return;
                }

                // Stage 2+ Seismic Tusk Slam AoE at close/mid range
                if (_currentStage >= 2 && _slamCooldown <= 0f && _attackCooldown <= 0f && xzDist <= slamRadius - 0.5f)
                {
                    _activeRoutine = StartCoroutine(PerformSeismicSlamRoutine());
                    return;
                }

                float stageSpeedMult = (_currentStage >= 3 ? 1.20f : 1.0f) * GameBalanceConfig.Instance.GetEnemyMoveSpeedMultiplier(resolvedBossLevel);
                if (xzDist > meleeAttackRange)
                {
                    SetLocomotionAnim(isWalking: true, isCharging: false);
                    transform.position += toPlayer.normalized * (walkSpeed * stageSpeedMult * Time.deltaTime);
                    if (snapToWorldHeightField) SnapToTerrain(out _);
                }
                else
                {
                    SetLocomotionAnim(isWalking: false, isCharging: false);
                    if (_attackCooldown <= 0f)
                    {
                        _activeRoutine = StartCoroutine(PerformBasicGoreRoutine());
                    }
                }
            }
            else
            {
                Vector3 toHome = _spawnPos - transform.position;
                toHome.y = 0f;
                if (toHome.magnitude > 1.8f)
                {
                    SetLocomotionAnim(isWalking: true, isCharging: false);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toHome.normalized), 4f * Time.deltaTime);
                    transform.position += toHome.normalized * (walkSpeed * 0.6f * Time.deltaTime);
                    if (snapToWorldHeightField) SnapToTerrain(out _);
                }
                else
                {
                    SetLocomotionAnim(isWalking: false, isCharging: false);
                }
            }
        }

        private float GetActiveCadenceMultiplier()
        {
            float baseCdMult = GameBalanceConfig.Instance.GetEnemyAttackCooldownMultiplier(resolvedBossLevel, EnemyRankCategory.Boss);
            return _currentStage >= 3 ? baseCdMult * 0.82f : baseCdMult;
        }

        private IEnumerator PerformBasicGoreRoutine()
        {
            _isExecutingAction = true;
            _attackCooldown = 1.85f * GetActiveCadenceMultiplier();
            SetLocomotionAnim(false, false);

            if (_animator != null)
                _animator.SetTrigger(HashGoreAttack);

            float windup = 0.36f;
            float t = 0f;
            while (t < windup)
            {
                if (_health.IsDead) { _isExecutingAction = false; yield break; }
                t += Time.deltaTime;
                if (_player != null)
                {
                    Vector3 d = _player.position - transform.position;
                    d.y = 0f;
                    if (d.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 9f * Time.deltaTime);
                }
                yield return null;
            }

            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.08f);

            if (_player != null && Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_player.position.x, _player.position.z)) <= meleeAttackRange + 0.65f)
            {
                if (HunterStats.Instance != null)
                    HunterStats.Instance.TakeDamage(baseDamage, resolvedBossLevel, isBossHeavyAttack: false);
            }

            yield return new WaitForSeconds(0.45f);
            _isExecutingAction = false;
            _activeRoutine = null;
        }

        private IEnumerator PerformMonarchChargeRoutine()
        {
            _isExecutingAction = true;
            float cdMult = GetActiveCadenceMultiplier();
            _chargeCooldown = (_currentStage >= 2 ? 5.8f : 7.0f) * cdMult;
            _attackCooldown = 1.6f * cdMult;

            SetLocomotionAnim(false, false);
            CombatVFX.SpawnSandDustCloud(transform.position, 1.35f);
            CombatVFX.SpawnShockwaveRing(transform.position + Vector3.up * 0.18f, new Color(1f, 0.42f, 0.18f), 4.6f, 0.45f);
            FloatingTextManager.SpawnText(transform.position + Vector3.up * 3.2f, "MONARCH CHARGE!", new Color(1f, 0.42f, 0.22f), 24);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.15f);

            float startDist = 10f;
            Vector3 chargeDir = transform.forward;
            float windup = 0.48f;
            float windupElapsed = 0f;
            while (windupElapsed < windup)
            {
                if (_health.IsDead) { _isExecutingAction = false; yield break; }
                windupElapsed += Time.deltaTime;
                if (_player != null)
                {
                    Vector3 toP = _player.position - transform.position;
                    toP.y = 0f;
                    if (toP.sqrMagnitude > 0.01f)
                    {
                        startDist = toP.magnitude;
                        chargeDir = toP.normalized;
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(chargeDir), 10f * Time.deltaTime);
                    }
                }
                yield return null;
            }
            if (_health.IsDead) { _isExecutingAction = false; yield break; }

            SetLocomotionAnim(isWalking: false, isCharging: true);
            float activeChargeSpeed = chargeSpeed * (_currentStage >= 3 ? 1.18f : 1.0f);
            float maxChargeDuration = Mathf.Clamp(startDist / Mathf.Max(6f, activeChargeSpeed) + 0.45f, 1.25f, 2.35f);
            float t = 0f;
            float dustTimer = 0f;
            bool hitPlayer = false;
            while (t < maxChargeDuration && !_health.IsDead)
            {
                t += Time.deltaTime;
                dustTimer += Time.deltaTime;
                if (dustTimer >= 0.22f)
                {
                    dustTimer = 0f;
                    CombatVFX.SpawnSandDustCloud(transform.position, 0.90f);
                }

                if (_player != null)
                {
                    Vector3 steer = _player.position - transform.position;
                    steer.y = 0f;
                    if (steer.sqrMagnitude > 0.05f)
                    {
                        chargeDir = Vector3.Slerp(chargeDir, steer.normalized, 2.2f * Time.deltaTime).normalized;
                        transform.rotation = Quaternion.LookRotation(chargeDir);
                    }
                }

                transform.position += chargeDir * (activeChargeSpeed * Time.deltaTime);
                if (snapToWorldHeightField && SnapToTerrain(out bool hitBarrier) && hitBarrier)
                {
                    _activeRoutine = null;
                    StartLeashReset();
                    yield break;
                }

                if (_player != null && Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(_player.position.x, _player.position.z)) <= meleeAttackRange + 0.35f)
                {
                    hitPlayer = true;
                    break;
                }
                yield return null;
            }

            SetLocomotionAnim(false, false);
            if (!_health.IsDead)
            {
                if (_animator != null) _animator.SetTrigger(HashGoreAttack);
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play(hitPlayer ? "leap_slam" : "swing", 0.08f);
                if (hitPlayer && HunterStats.Instance != null)
                {
                    var hc = HunterController.Instance;
                    if (hc != null && hc.IsDashing)
                    {
                        FloatingTextManager.SpawnText(_player.position + Vector3.up * 2.15f, "DODGE!", new Color(0.38f, 0.95f, 1f), 24);
                    }
                    else
                    {
                        HunterStats.Instance.TakeDamage(heavySlamDamage, resolvedBossLevel, isBossHeavyAttack: true);
                        CombatVFX.SpawnHitSparks(_player.position + Vector3.up * 1.1f, new Color(1f, 0.35f, 0.18f), 16);
                        ThirdPersonCamera.Instance?.TriggerShake(0.16f, 0.22f);
                    }
                }
                yield return new WaitForSeconds(0.55f);
            }

            _isExecutingAction = false;
            _activeRoutine = null;
        }

        private IEnumerator PerformSeismicSlamRoutine()
        {
            _isExecutingAction = true;
            float cdMult = GetActiveCadenceMultiplier();
            _slamCooldown = 8.5f * cdMult;
            _attackCooldown = 1.9f * cdMult;
            SetLocomotionAnim(false, false);

            // Clear ground telegraph ring before the heavy slam hits!
            CombatVFX.SpawnShockwaveRing(transform.position + Vector3.up * 0.15f, new Color(1f, 0.32f, 0.20f), slamRadius * 1.55f, 0.65f);
            FloatingTextManager.SpawnText(transform.position + Vector3.up * 3.3f, "SEISMIC SLAM!", new Color(1f, 0.28f, 0.32f), 25);

            yield return new WaitForSeconds(0.68f);
            if (_health.IsDead) { _isExecutingAction = false; yield break; }

            if (_animator != null) _animator.SetTrigger(HashGoreAttack);
            CombatVFX.SpawnShockwaveRing(transform.position + Vector3.up * 0.15f, new Color(0.95f, 0.18f, 0.32f), slamRadius * 1.85f, 0.42f);
            CombatVFX.SpawnSandDustCloud(transform.position, 1.35f);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("crit", 0.08f);
            ThirdPersonCamera.Instance?.TriggerShake(0.16f, 0.24f);

            if (_player != null && Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_player.position.x, _player.position.z)) <= slamRadius)
            {
                var hc = HunterController.Instance;
                if (hc != null && hc.IsDashing)
                {
                    FloatingTextManager.SpawnText(_player.position + Vector3.up * 2.15f, "DODGE!", new Color(0.38f, 0.95f, 1f), 24);
                }
                else if (HunterStats.Instance != null)
                {
                    HunterStats.Instance.TakeDamage(heavySlamDamage, resolvedBossLevel, isBossHeavyAttack: true);
                }
            }

            yield return new WaitForSeconds(0.55f);
            _isExecutingAction = false;
            _activeRoutine = null;
        }

        // =========================================================================================
        // 55% HP ABILITY: STORMCALL — Horn-to-Sky Lightning + 3 Delayed Red Danger Zones (1.5s)
        // =========================================================================================
        private IEnumerator PerformThunderCallRoutine()
        {
            _isExecutingAction = true;
            _thunderCallCooldown = Mathf.Max(4.5f, thunderCallCooldownSeconds);
            _attackCooldown = 1.25f;
            SetLocomotionAnim(false, false);

            if (_player != null)
            {
                Vector3 toP = _player.position - transform.position;
                toP.y = 0f;
                if (toP.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(toP.normalized);
            }

            if (_animator != null)
            {
                _animator.ResetTrigger(HashGoreAttack);
                _animator.SetTrigger(HashRoarEnrage);
            }
            PlayMonarchRoarAudio();
            FloatingTextManager.SpawnText(transform.position + Vector3.up * 3.55f, "STORMCALL!", new Color(0.45f, 0.90f, 1.0f), 26);

            // Wait briefly for head to tilt up toward the storm sky
            yield return new WaitForSeconds(0.24f);
            if (_health == null || _health.IsDead)
            {
                _isExecutingAction = false;
                _activeRoutine = null;
                yield break;
            }

            // Shoot twin jagged lightning arcs upward from the boss's horns/tusks into the sky!
            StartCoroutine(SpawnHornToSkyLightningRoutine(0.58f));
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("crit", 0.14f);
            ThirdPersonCamera.Instance?.TriggerShake(0.11f, 0.24f);

            // Lock the 3 ground strike positions: 1) On Player, 2) In Front of Player, 3) Random Arena Spot
            Vector3[] strikeSpots = BuildThreeThunderStrikeTargets();
            if (_pendingThunderRoutine != null)
            {
                StopCoroutine(_pendingThunderRoutine);
                ClearActiveTelegraphs();
            }
            _pendingThunderRoutine = StartCoroutine(ExecuteDelayedThunderZonesRoutine(strikeSpots));

                // Finish head-up roar pose (~0.42s) while the 3 red ground zones are already warning the player!
            yield return new WaitForSeconds(0.42f);
            _isExecutingAction = false;
            _activeRoutine = null;
        }

        // =========================================================================================
        // 20% HP ONE-TIME ABILITY: OPEN JAW -> SPIT 4-5 LV.4 + 1 LV.5 WILD RABBITS STRAIGHT AT PLAYER
        // =========================================================================================
        private void LateUpdate()
        {
            if (_jawBone == null) return;
            float targetW = _forceOpenJaw ? 1f : 0f;
            if (_jawOpenWeight <= 0.001f && targetW <= 0f) return;

            _jawOpenWeight = Mathf.MoveTowards(_jawOpenWeight, targetW, (_forceOpenJaw ? 6.5f : 3.5f) * Time.deltaTime);
            if (_jawOpenWeight > 0.001f)
            {
                _jawBone.localRotation *= Quaternion.Euler(26f * _jawOpenWeight, 0f, 0f);
            }
        }

        private GameObject ResolveExistingWildRabbitPrefab()
        {
            if (wildRabbitPrefab != null) return wildRabbitPrefab;
            var zoneSpawner = FindFirstObjectByType<ZoneEnemySpawner>();
            if (zoneSpawner != null && zoneSpawner.rabbitPrefab != null)
                return zoneSpawner.rabbitPrefab;
            var worldSpawner = FindFirstObjectByType<WorldMonsterSpawner>();
            if (worldSpawner != null && worldSpawner.wildRabbitPrefab != null)
                return worldSpawner.wildRabbitPrefab;
            return Resources.Load<GameObject>("Prefabs/Wild_Rabbit");
        }

        private Vector3 GetMouthWorldPosition()
        {
            if (_headBone != null && _jawBone != null)
                return Vector3.Lerp(_headBone.position, _jawBone.position, 0.55f) + transform.forward * 0.72f + Vector3.up * 0.14f;
            if (_headBone != null)
                return _headBone.position + transform.forward * 1.10f - Vector3.up * 0.18f;
            return transform.position + transform.forward * 2.35f + Vector3.up * 1.48f;
        }

        private IEnumerator PerformMouthRabbitSwarmRoutine()
        {
            _isExecutingAction = true;
            _attackCooldown = 1.8f;
            SetLocomotionAnim(false, false);

            if (_player != null)
            {
                Vector3 toP = _player.position - transform.position;
                toP.y = 0f;
                if (toP.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(toP.normalized);
            }

            if (_animator != null)
            {
                _animator.ResetTrigger(HashGoreAttack);
                _animator.SetTrigger(HashRoarEnrage);
            }
            _forceOpenJaw = true;
            PlayMonarchRoarAudio();
            FloatingTextManager.SpawnText(transform.position + Vector3.up * 3.85f, "ABYSSAL RABBIT MAW!", new Color(1.0f, 0.44f, 0.18f), 26);
            HunterStats.Instance?.NotifySystem("Gorgoroth își deschide larg gura și aruncă o haită de iepuri turbati direct pe tine!");

            // Wait briefly for the head to rear up & the jaw to hinge wide open
            float openWait = 0.30f;
            while (openWait > 0f)
            {
                if (_health == null || _health.IsDead)
                {
                    _forceOpenJaw = false;
                    _isExecutingAction = false;
                    _activeRoutine = null;
                    yield break;
                }
                openWait -= Time.deltaTime;
                if (_player != null)
                {
                    Vector3 toP = _player.position - transform.position;
                    toP.y = 0f;
                    if (toP.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toP.normalized), 8f * Time.deltaTime);
                }
                yield return null;
            }

            GameObject rabbitPref = ResolveExistingWildRabbitPrefab();
            if (rabbitPref != null)
            {
                var cfg = GameBalanceConfig.Instance;
                int worldTier = HunterStats.Instance != null ? Mathf.Max(1, HunterStats.Instance.worldTier) : 1;
                int lv4Scaled = cfg.ResolveWorldScaledEnemyLevel(4, worldTier);
                int lv5Scaled = cfg.ResolveWorldScaledEnemyLevel(5, worldTier);

                int lv4Count = Random.Range(
                    Mathf.Min(minLv4SwarmRabbits, maxLv4SwarmRabbits),
                    Mathf.Max(minLv4SwarmRabbits, maxLv4SwarmRabbits) + 1);
                int totalCount = lv4Count + 1; // 4-5 rabbits at Lv.4 + 1 rabbit at Lv.5

                Vector3 arenaAnchor = _hasOverrideHome ? _overrideHomePos : _spawnPos;

                for (int i = 0; i < totalCount; i++)
                {
                    if (_health == null || _health.IsDead) break;

                    bool isLv5Alpha = (i == totalCount - 1);
                    int rLevel = isLv5Alpha ? lv5Scaled : lv4Scaled;
                    string rTitle = isLv5Alpha ? "Stormtusk Alpha Hare" : "Maw-Spawned Storm Hare";

                    Vector3 mouthPos = GetMouthWorldPosition();
                    CombatVFX.SpawnHitSparks(mouthPos, isLv5Alpha ? new Color(1f, 0.22f, 0.34f) : new Color(1f, 0.56f, 0.22f), 10);

                    Vector3 landingOffset = Vector3.zero;
                    Vector3 toPlayerFromBoss = _player != null ? (_player.position - transform.position) : transform.forward;
                    toPlayerFromBoss.y = 0f;
                    if (toPlayerFromBoss.sqrMagnitude < 0.01f) toPlayerFromBoss = transform.forward;
                    toPlayerFromBoss.Normalize();

                    if (isLv5Alpha)
                    {
                        // Lv.5 Alpha lands cleanly right in front of the player
                        landingOffset = -toPlayerFromBoss * 0.95f;
                    }
                    else if (lv4Count > 0)
                    {
                        // Lv.4 swarm rabbits fan out wide in a ring around the player so they never stack!
                        float baseAngle = Mathf.Atan2(toPlayerFromBoss.z, toPlayerFromBoss.x);
                        float ang = baseAngle + ((i + 0.5f) / (float)lv4Count) * Mathf.PI * 2f;
                        float spreadRadius = Random.Range(2.05f, 2.55f);
                        landingOffset = new Vector3(Mathf.Cos(ang) * spreadRadius, 0f, Mathf.Sin(ang) * spreadRadius);
                    }

                    GameObject rGo = Instantiate(rabbitPref, mouthPos, transform.rotation);
                    rGo.name = $"[Lv.{rLevel}{(isLv5Alpha ? " ALPHA" : "")}] {rTitle}";
                    var rabbit = rGo.GetComponent<WildRabbitEnemy>();
                    if (rabbit == null) rabbit = rGo.AddComponent<WildRabbitEnemy>();

                    _spawnedMouthRabbits.Add(rabbit);
                    rabbit.LaunchFromBossMouth(
                        mouthPos,
                        _player,
                        rLevel,
                        rTitle,
                        landingOffset,
                        isLv5Alpha,
                        arenaAnchor);

                    if (i < totalCount - 1)
                        yield return new WaitForSeconds(0.11f);
                }
            }
            else
            {
                Debug.LogWarning("[BoarBossEnemy] Wild_Rabbit prefab not found for 20% HP Rabbit Swarm!");
            }

            yield return new WaitForSeconds(0.32f);
            _forceOpenJaw = false;
            yield return new WaitForSeconds(0.28f);

            _isExecutingAction = false;
            _activeRoutine = null;
        }

        public void CleanupSummonedRabbits()
        {
            for (int i = 0; i < _spawnedMouthRabbits.Count; i++)
            {
                if (_spawnedMouthRabbits[i] != null)
                    Destroy(_spawnedMouthRabbits[i].gameObject);
            }
            _spawnedMouthRabbits.Clear();
        }

        private Vector3[] BuildThreeThunderStrikeTargets()
        {
            Vector3 playerPos = _player != null ? _player.position : (transform.position + transform.forward * 7f);
            Vector3 playerFwd = _player != null ? _player.forward : transform.forward;
            playerFwd.y = 0f;
            if (playerFwd.sqrMagnitude < 0.01f) playerFwd = transform.forward;
            playerFwd.Normalize();

            // 1. Directly under the player's current position
            Vector3 spot0 = ClampThunderPoint(playerPos);

            // 2. Directly in front of the player (cuts off straight-line escape, pushing them to Dash!)
            Vector3 spot1 = ClampThunderPoint(playerPos + playerFwd * 3.85f);

            // 3. Random spot around the arena (well separated from spot0 & spot1)
            Vector3 spot2 = spot0;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(6.2f, 13.5f);
                Vector3 cand = ClampThunderPoint(playerPos + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist));
                if (Vector2.Distance(new Vector2(cand.x, cand.z), new Vector2(spot0.x, spot0.z)) >= 4.4f &&
                    Vector2.Distance(new Vector2(cand.x, cand.z), new Vector2(spot1.x, spot1.z)) >= 4.4f)
                {
                    spot2 = cand;
                    break;
                }
            }

            return new[] { spot0, spot1, spot2 };
        }

        private Vector3 ClampThunderPoint(Vector3 raw)
        {
            Vector3 clamped = WorldHeightField.ClampEnemyPosition(raw, _spawnPos, out _);
            clamped.y = WorldHeightField.GetHeight(clamped.x, clamped.z);
            return clamped;
        }

        private IEnumerator ExecuteDelayedThunderZonesRoutine(Vector3[] spots)
        {
            ClearActiveTelegraphs();
            float delay = Mathf.Max(0.8f, thunderTelegraphDelay);
            var fillTransforms = new List<Transform>(spots.Length);

            for (int i = 0; i < spots.Length; i++)
            {
                Transform innerFill = CreateRedThunderTelegraph(spots[i], thunderStrikeRadius);
                fillTransforms.Add(innerFill);
            }

            float elapsed = 0f;
            while (elapsed < delay)
            {
                if (_health == null || _health.IsDead)
                {
                    ClearActiveTelegraphs();
                    _pendingThunderRoutine = null;
                    yield break;
                }

                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / delay);
                float fillScale = Mathf.Lerp(0.08f, 1.0f, u);
                for (int i = 0; i < fillTransforms.Count; i++)
                {
                    if (fillTransforms[i] != null)
                        fillTransforms[i].localScale = new Vector3(fillScale, fillScale, 1f);
                }
                yield return null;
            }

            ClearActiveTelegraphs();

            if (_health == null || _health.IsDead)
            {
                _pendingThunderRoutine = null;
                yield break;
            }

            var lightningMgr = FindFirstObjectByType<StormLightningManager>();
            bool playerDamagedThisVolley = false;
            bool showedDodgeText = false;

            for (int i = 0; i < spots.Length; i++)
            {
                Vector3 hitPos = spots[i];
                if (lightningMgr != null)
                {
                    lightningMgr.TriggerScriptedStrike(
                        hitPos,
                        widthMultiplier: 1.50f,
                        flashIntensityMultiplier: 2.0f,
                        cameraShake: i == 0 ? 0.16f : 0.08f,
                        thunderVolumeBoost: i == 0 ? 1.35f : 0.65f,
                        durationMultiplier: 1.45f);
                }
                else
                {
                    CombatVFX.SpawnShockwaveRing(hitPos + Vector3.up * 0.1f, new Color(0.55f, 0.92f, 1.0f), thunderStrikeRadius * 2f, 0.35f);
                    CombatVFX.SpawnHitSparks(hitPos + Vector3.up * 0.2f, new Color(0.55f, 0.92f, 1.0f), 28);
                }

                if (_player != null)
                {
                    float d = Vector2.Distance(
                        new Vector2(_player.position.x, _player.position.z),
                        new Vector2(hitPos.x, hitPos.z));
                    if (d <= thunderStrikeRadius)
                    {
                        var hc = HunterController.Instance;
                        if (hc != null && hc.IsDashing)
                        {
                            if (!showedDodgeText)
                            {
                                showedDodgeText = true;
                                FloatingTextManager.SpawnText(_player.position + Vector3.up * 2.15f, "DODGE!", new Color(0.38f, 0.95f, 1f), 24);
                            }
                        }
                        else if (!playerDamagedThisVolley && HunterStats.Instance != null)
                        {
                            playerDamagedThisVolley = true;
                            HunterStats.Instance.TakeDamage(heavySlamDamage, resolvedBossLevel, isBossHeavyAttack: true);
                            CombatVFX.SpawnHitSparks(_player.position + Vector3.up * 1.1f, new Color(0.55f, 0.92f, 1.0f), 18);
                            ThirdPersonCamera.Instance?.TriggerShake(0.18f, 0.24f);
                        }
                    }
                }
            }

            _pendingThunderRoutine = null;
        }

        private IEnumerator SpawnHornToSkyLightningRoutine(float duration)
        {
            EnsureThunderVisualCaches();

            var boltGo = new GameObject("BossHornToSkyLightning");
            var lrL = boltGo.AddComponent<LineRenderer>();
            ConfigureHornBoltLine(lrL);

            var rightGo = new GameObject("RightHornBolt");
            rightGo.transform.SetParent(boltGo.transform, false);
            var lrR = rightGo.AddComponent<LineRenderer>();
            ConfigureHornBoltLine(lrR);

            float elapsed = 0f;
            float nextRefresh = 0f;
            while (elapsed < duration && this != null && _health != null && !_health.IsDead)
            {
                if (elapsed >= nextRefresh)
                {
                    nextRefresh += 0.08f;
                    GetHornWorldPositions(out Vector3 leftHorn, out Vector3 rightHorn);
                    Vector3 skyL = leftHorn + new Vector3(Random.Range(-3.5f, 1.5f), 46f, Random.Range(-2.5f, 2.5f));
                    Vector3 skyR = rightHorn + new Vector3(Random.Range(-1.5f, 3.5f), 46f, Random.Range(-2.5f, 2.5f));
                    SetJaggedBoltPositions(lrL, leftHorn, skyL, 14, 1.45f);
                    SetJaggedBoltPositions(lrR, rightHorn, skyR, 14, 1.45f);
                    CombatVFX.SpawnHitSparks(leftHorn, new Color(0.55f, 0.92f, 1.0f), 5);
                    CombatVFX.SpawnHitSparks(rightHorn, new Color(0.55f, 0.92f, 1.0f), 5);
                }

                float fade = 1f - Mathf.Clamp01(elapsed / duration) * 0.65f;
                lrL.startWidth = 0.24f * fade;
                lrL.endWidth = 0.48f * fade;
                lrR.startWidth = 0.24f * fade;
                lrR.endWidth = 0.48f * fade;

                elapsed += Time.deltaTime;
                yield return null;
            }

            Destroy(boltGo);
        }

        private void GetHornWorldPositions(out Vector3 leftHorn, out Vector3 rightHorn)
        {
            // Exact swept-back War Horn tips from Blender/generate_boar_boss.py: (±0.78, fwd 0.92, up 2.72) relative to Head (0, 1.55, 1.72)
            Vector3 hornAnchor = _headBone != null
                ? _headBone.position + Vector3.up * 0.98f - transform.forward * 0.35f
                : transform.position + Vector3.up * 2.72f + transform.forward * 0.92f;
            leftHorn = hornAnchor - transform.right * 0.76f;
            rightHorn = hornAnchor + transform.right * 0.76f;
        }

        private static void ConfigureHornBoltLine(LineRenderer lr)
        {
            lr.useWorldSpace = true;
            lr.sharedMaterial = _cachedHornBoltMat;
            lr.numCapVertices = 3;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
        }

        private static void SetJaggedBoltPositions(LineRenderer lr, Vector3 start, Vector3 end, int count, float spread)
        {
            Vector3[] pts = new Vector3[count];
            pts[0] = start;
            pts[count - 1] = end;
            for (int i = 1; i < count - 1; i++)
            {
                float t = (float)i / (count - 1);
                float env = Mathf.Sin(t * Mathf.PI);
                Vector3 jitter = new Vector3(Random.Range(-spread, spread), Random.Range(-0.4f, 0.4f), Random.Range(-spread, spread)) * env;
                pts[i] = Vector3.Lerp(start, end, t) + jitter;
            }
            lr.positionCount = count;
            lr.SetPositions(pts);
        }

        private Transform CreateRedThunderTelegraph(Vector3 groundPos, float radius)
        {
            EnsureThunderVisualCaches();

            var root = new GameObject("BossThunderTelegraphZone");
            root.transform.position = groundPos + Vector3.up * 0.05f;
            root.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _activeTelegraphs.Add(root);

            // Outer glowing crimson warning border ring
            var border = new GameObject("OuterWarningRing");
            border.transform.SetParent(root.transform, false);
            border.transform.localScale = new Vector3(radius, radius, 1f);
            border.AddComponent<MeshFilter>().sharedMesh = _cachedRingMesh;
            var borderMr = border.AddComponent<MeshRenderer>();
            borderMr.sharedMaterial = _cachedTelegraphMat;
            borderMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Subtle translucent red base danger disc
            var baseDisc = new GameObject("DangerBaseDisc");
            baseDisc.transform.SetParent(root.transform, false);
            baseDisc.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            baseDisc.transform.localScale = new Vector3(radius * 0.90f, radius * 0.90f, 1f);
            baseDisc.AddComponent<MeshFilter>().sharedMesh = _cachedDiscMesh;
            var baseMr = baseDisc.AddComponent<MeshRenderer>();
            baseMr.sharedMaterial = _cachedTelegraphMat;
            baseMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Expanding inner countdown fill disc (reaches outer ring right at 1.50s impact!)
            var fillDisc = new GameObject("CountdownFillDisc");
            fillDisc.transform.SetParent(root.transform, false);
            fillDisc.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            fillDisc.transform.localScale = new Vector3(0.08f, 0.08f, 1f);

            var fillChild = new GameObject("FillMesh");
            fillChild.transform.SetParent(fillDisc.transform, false);
            fillChild.transform.localScale = new Vector3(radius * 0.92f, radius * 0.92f, 1f);
            fillChild.AddComponent<MeshFilter>().sharedMesh = _cachedDiscMesh;
            var fillMr = fillChild.AddComponent<MeshRenderer>();
            fillMr.sharedMaterial = _cachedTelegraphMat;
            fillMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            return fillDisc.transform;
        }

        private void ClearActiveTelegraphs()
        {
            for (int i = 0; i < _activeTelegraphs.Count; i++)
            {
                if (_activeTelegraphs[i] != null)
                    Destroy(_activeTelegraphs[i]);
            }
            _activeTelegraphs.Clear();
        }

        private static void EnsureThunderVisualCaches()
        {
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            if (_cachedTelegraphMat == null)
            {
                _cachedTelegraphMat = new Material(urpUnlit) { name = "BossRedThunderTelegraphMat" };
                Color redFill = new Color(1.0f, 0.14f, 0.10f, 0.36f);
                if (_cachedTelegraphMat.HasProperty("_BaseColor")) _cachedTelegraphMat.SetColor("_BaseColor", redFill);
                if (_cachedTelegraphMat.HasProperty("_Color")) _cachedTelegraphMat.SetColor("_Color", redFill);
                if (_cachedTelegraphMat.HasProperty("_Surface")) _cachedTelegraphMat.SetFloat("_Surface", 1f);
                if (_cachedTelegraphMat.HasProperty("_Blend")) _cachedTelegraphMat.SetFloat("_Blend", 0f);
                if (_cachedTelegraphMat.HasProperty("_SrcBlend")) _cachedTelegraphMat.SetFloat("_SrcBlend", 5f);
                if (_cachedTelegraphMat.HasProperty("_DstBlend")) _cachedTelegraphMat.SetFloat("_DstBlend", 10f);
                if (_cachedTelegraphMat.HasProperty("_ZWrite")) _cachedTelegraphMat.SetFloat("_ZWrite", 0f);
                if (_cachedTelegraphMat.HasProperty("_Cull")) _cachedTelegraphMat.SetFloat("_Cull", 0f);
                _cachedTelegraphMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _cachedTelegraphMat.SetOverrideTag("RenderType", "Transparent");
                _cachedTelegraphMat.renderQueue = 3005;
            }

            if (_cachedHornBoltMat == null)
            {
                _cachedHornBoltMat = new Material(urpUnlit) { name = "BossHornLightningMat" };
                Color hdrCyan = new Color(0.62f, 0.94f, 1.0f, 1f) * 4.8f;
                if (_cachedHornBoltMat.HasProperty("_BaseColor")) _cachedHornBoltMat.SetColor("_BaseColor", hdrCyan);
                if (_cachedHornBoltMat.HasProperty("_Color")) _cachedHornBoltMat.SetColor("_Color", hdrCyan);
            }

            if (_cachedDiscMesh == null)
            {
                const int seg = 32;
                var verts = new Vector3[seg + 1];
                var tris = new int[seg * 6];
                verts[0] = Vector3.zero;
                for (int i = 0; i < seg; i++)
                {
                    float a = (i / (float)seg) * Mathf.PI * 2f;
                    verts[i + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    int i2 = ((i + 1) % seg) + 1;
                    tris[i * 6 + 0] = 0; tris[i * 6 + 1] = i2; tris[i * 6 + 2] = i + 1;
                    tris[i * 6 + 3] = 0; tris[i * 6 + 4] = i + 1; tris[i * 6 + 5] = i2;
                }
                _cachedDiscMesh = new Mesh { name = "BossTelegraphDisc" };
                _cachedDiscMesh.vertices = verts;
                _cachedDiscMesh.triangles = tris;
                _cachedDiscMesh.RecalculateNormals();
            }

            if (_cachedRingMesh == null)
            {
                const int seg = 36;
                const float rIn = 0.88f;
                const float rOut = 1.0f;
                var verts = new Vector3[seg * 2];
                var tris = new int[seg * 12];
                for (int i = 0; i < seg; i++)
                {
                    float a = (i / (float)seg) * Mathf.PI * 2f;
                    float cx = Mathf.Cos(a), cy = Mathf.Sin(a);
                    verts[i * 2] = new Vector3(cx * rIn, cy * rIn, 0f);
                    verts[i * 2 + 1] = new Vector3(cx * rOut, cy * rOut, 0f);
                    int n = (i + 1) % seg;
                    int a0 = i * 2, a1 = i * 2 + 1, b0 = n * 2, b1 = n * 2 + 1;
                    int t = i * 12;
                    tris[t + 0] = a0; tris[t + 1] = b1; tris[t + 2] = a1;
                    tris[t + 3] = a0; tris[t + 4] = b0; tris[t + 5] = b1;
                    tris[t + 6] = a0; tris[t + 7] = a1; tris[t + 8] = b1;
                    tris[t + 9] = a0; tris[t + 10] = b1; tris[t + 11] = b0;
                }
                _cachedRingMesh = new Mesh { name = "BossTelegraphRing" };
                _cachedRingMesh.vertices = verts;
                _cachedRingMesh.triangles = tris;
                _cachedRingMesh.RecalculateNormals();
            }
        }

        private static Transform FindChildExactTransform(Transform root, string exactName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == exactName) return t;
            }
            return null;
        }

        private void StartLeashReset()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            _isExecutingAction = false;
            _isReturningToSpawn = true;
            SetLocomotionAnim(true, false);
        }

        private void UpdateLeashReturn()
        {
            Vector3 toHome = _spawnPos - transform.position;
            toHome.y = 0f;
            if (toHome.magnitude <= 1.8f)
            {
                _isReturningToSpawn = false;
                _attackCooldown = 0.5f;
                _hasUnlockedThunderCall = false;
                _hasTriggeredRabbitSwarm = false;
                _rabbitSwarmPending = false;
                _forceOpenJaw = false;
                CleanupSummonedRabbits();
                SetLocomotionAnim(false, false);
                _health.ResetHealthToFull();
                ApplyStageVisuals(0, announce: false);
                return;
            }

            SetLocomotionAnim(true, false);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toHome.normalized), 6f * Time.deltaTime);
            transform.position += toHome.normalized * (walkSpeed * 1.4f * Time.deltaTime);
            if (snapToWorldHeightField) SnapToTerrain(out _);
        }

        private void SetLocomotionAnim(bool isWalking, bool isCharging)
        {
            if (_animator == null) return;
            _animator.SetBool(HashIsWalking, isWalking);
            _animator.SetBool(HashIsCharging, isCharging);
        }

        private bool SnapToTerrain(out bool hitBarrier)
        {
            Vector3 clamped = WorldHeightField.ClampEnemyPosition(transform.position, _spawnPos, out hitBarrier);
            clamped.y = WorldHeightField.GetHeight(clamped.x, clamped.z);
            transform.position = clamped;
            return hitBarrier;
        }

        private static GameObject FindChildExact(Transform root, string exactName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == exactName) return t.gameObject;
            }
            return null;
        }

        private void BuildOverheadBossBar()
        {
            if (_solidWhiteSprite == null)
            {
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                tex.Apply();
                _solidWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            }
            if (_cachedHudFont == null)
            {
                _cachedHudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_cachedHudFont == null)
                    _cachedHudFont = Font.CreateDynamicFontFromOSFont("Arial", 16);
            }

            _hudRoot = new GameObject("BossOverheadBar");
            _hudRoot.transform.SetParent(transform, false);
            _hudRoot.transform.localPosition = Vector3.up * nameplateHeight;

            Canvas canvas = _hudRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform cr = _hudRoot.GetComponent<RectTransform>();
            cr.sizeDelta = new Vector2(280f, 44f);
            _hudRoot.transform.localScale = Vector3.one * 0.011f;

            var bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(_hudRoot.transform, false);
            Image bg = bgGo.AddComponent<Image>();
            bg.sprite = _solidWhiteSprite;
            bg.color = new Color(0.05f, 0.04f, 0.08f, 0.90f);
            RectTransform bgR = bg.rectTransform;
            bgR.anchorMin = new Vector2(0.05f, 0.06f);
            bgR.anchorMax = new Vector2(0.95f, 0.36f);
            bgR.offsetMin = Vector2.zero;
            bgR.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(bgGo.transform, false);
            _hpFill = fillGo.AddComponent<Image>();
            _hpFill.sprite = _solidWhiteSprite;
            _hpFill.type = Image.Type.Filled;
            _hpFill.fillMethod = Image.FillMethod.Horizontal;
            _hpFill.color = new Color(0.92f, 0.16f, 0.28f, 1f);
            RectTransform fillR = _hpFill.rectTransform;
            fillR.anchorMin = new Vector2(0.02f, 0.12f);
            fillR.anchorMax = new Vector2(0.98f, 0.88f);
            fillR.offsetMin = Vector2.zero;
            fillR.offsetMax = Vector2.zero;

            var lblGo = new GameObject("Title");
            lblGo.transform.SetParent(_hudRoot.transform, false);
            _titleLabel = lblGo.AddComponent<Text>();
            _titleLabel.font = _cachedHudFont;
            _titleLabel.fontSize = 20;
            _titleLabel.fontStyle = FontStyle.Bold;
            _titleLabel.alignment = TextAnchor.MiddleCenter;
            _titleLabel.color = new Color(1f, 0.72f, 0.35f, 1f);
            RectTransform lblR = _titleLabel.rectTransform;
            lblR.anchorMin = new Vector2(0f, 0.40f);
            lblR.anchorMax = new Vector2(1f, 1f);
            lblR.offsetMin = Vector2.zero;
            lblR.offsetMax = Vector2.zero;

            RefreshOverheadLabelText();
        }

        private void RefreshOverheadLabelText()
        {
            if (_titleLabel == null) return;
            string stageTag = _currentStage >= 3 ? " [BLINDED]"
                            : _currentStage == 2 ? " [ENRAGED]"
                            : _currentStage == 1 ? " [CRACKED]"
                            : "";
            _titleLabel.text = $"★ Lv.{resolvedBossLevel} {bossTitle}{stageTag}";
            _titleLabel.color = _currentStage >= 3 ? new Color(1f, 0.30f, 0.35f, 1f) : new Color(1f, 0.76f, 0.36f, 1f);
        }

        private void UpdateOverheadBar()
        {
            if (_hudRoot == null || _health == null) return;
            bool show = _player != null && Vector3.Distance(transform.position, _player.position) <= hudVisibleDistance;
            if (_hudRoot.activeSelf != show) _hudRoot.SetActive(show);
            if (!show) return;

            if (_cam != null) _hudRoot.transform.rotation = _cam.transform.rotation;
            if (_hpFill != null) _hpFill.fillAmount = Mathf.Clamp01(_health.currentHealth / Mathf.Max(1f, _health.maxHealth));
        }
    }
}
