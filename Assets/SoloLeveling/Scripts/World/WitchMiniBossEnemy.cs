using System.Collections;
using SoloLeveling.Audio;
using SoloLeveling.Combat;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace SoloLeveling.World
{
    /// <summary>
    /// Cabin Witch Mini-Boss ("Morwenna, Vrăjitoarea Cabanei") guarding the Witch's Hut ("Cabanuta de Vrajitoare").
    ///
    /// Progressive 4-Stage Battle Damage:
    ///   - Stage 0 (> 75% HP): Intact Coven robes, shoulder mantle & potion flasks, crooked witch hat worn on head.
    ///   - Stage 1 (<= 75% HP): Shoulder mantle & potion belt shatter, revealing bleeding slashes & spilled emerald brew.
    ///   - Stage 2 (<= 50% HP): UNLOCKS POWER 2 — Hurls her Crooked Witch Hat into the sky!
    ///                          Hides Witch_Hat_Worn, reveals wild unbound silver hair & glowing hex fissures,
    ///                          and spawns WitchFlyingHatMinion which attacks autonomously with 100% SHARED HEALTH!
    ///   - Stage 3 (<= 25% HP): Hex-Burned Frenzy — glowing eyes burn out into weeping hex sockets, scars & back thorns erupt,
    ///                          and both Witch & Flying Hat enter enraged casting cadence!
    ///
    /// Two Signature Powers:
    ///   - Power 1 (100%..0% HP): Casts Green Wand Magic (Witch_Cast_GreenMagic) firing emerald hex bolts from Wand_Tip.
    ///   - Power 2 (<= 50% HP):   Throws her Hat (Witch_Throw_Hat) -> Flying Hat attacks autonomously + Witch commands
    ///                            synchronized Hat Buzzsaw Dives (Witch_Command_Hat), sharing a single HP bar!
    /// </summary>
    [RequireComponent(typeof(BoarHealthAndXP))]
    public class WitchMiniBossEnemy : MonoBehaviour
    {
        [Header("Mini-Boss Identity & Centralized Balance Scaling")]
        public string bossTitle = "Morwenna, Vrăjitoarea Cabanei";
        public string bossRank = "[LV.5 · MINI-BOSS CABANĂ]";
        public int resolvedWitchLevel = 5;
        public float bossMaxHealth = 460f;
        public float greenMagicDamage = 16.5f;
        public float flyingHatDamage = 13.5f;
        public float meleeWandDamage = 15.0f;
        public int bossXpReward = 165;
        public long bossEssenceReward = 65;
        public float nameplateHeight = 2.65f;
        public float hudVisibleDistance = 40f;

        [Header("Injury & Phase Thresholds")]
        [Range(0.55f, 0.90f)] public float stage1Threshold = 0.75f;
        [Range(0.35f, 0.65f)] public float stage2HatUnlockThreshold = 0.50f;
        [Range(0.10f, 0.40f)] public float stage3FrenzyThreshold = 0.25f;

        [Header("Combat & Positioning")]
        public float walkSpeed = 3.65f;
        public float pursuitSpeed = 6.25f;
        public float aggroRange = 46f;
        public float leashRange = 78f;
        public float preferredCastMinDist = 5.4f;
        public float preferredCastMaxDist = 17.5f;
        public float meleeRange = 2.75f;
        public bool snapToWorldHeightField = true;

        [Header("Flying Hat Prefab & Stage Meshes (auto-bound)")]
        public GameObject flyingHatPrefab;
        public GameObject eyesIntactMesh;
        public GameObject mantleIntactMesh;
        public GameObject hatWornMesh;
        public GameObject stage1TornRobesMesh;
        public GameObject stage2UnboundHairMesh;
        public GameObject stage3FrenzyMesh;

        private BoarHealthAndXP _health;
        private Animator _animator;
        private Transform _wandTipBone;
        private Transform _headBone;
        private Transform _player;
        private Camera _cam;
        private AudioSource _audioSource;
        private static AudioClip _witchLaughClip;

        private Vector3 _spawnPos;
        private bool _spawnedInSafeZone;
        private int _currentStage; // 0..3
        private bool _hatDeployed;
        private bool _hatPhaseTransitionPending;
        private WitchFlyingHatMinion _activeFlyingHat;

        private bool _isExecutingAction;
        private bool _isReturningToSpawn;
        private bool _isInIntroCutscene;
        private float _actionCooldown;
        private float _commandHatCooldown;
        private float _steerSign = 1f;
        private float _steerHoldTimer;
        private Coroutine _activeRoutine;

        public event System.Action OnWitchDefeated;

        private GameObject _hudRoot;
        private Image _hpFill;
        private Text _titleLabel;
        private static Sprite _solidWhiteSprite;
        private static Font _cachedHudFont;

        private static readonly int HashIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int HashCastGreenMagic = Animator.StringToHash("CastGreenMagic");
        private static readonly int HashThrowHat = Animator.StringToHash("ThrowHat");
        private static readonly int HashCommandHat = Animator.StringToHash("CommandHat");
        private static readonly int HashMeleeSlash = Animator.StringToHash("MeleeSlash");
        private static readonly int HashAppearFromSmoke = Animator.StringToHash("AppearFromSmoke");

        public bool IsDead => _health != null && _health.IsDead;
        public bool IsInIntroCutscene => _isInIntroCutscene;
        public float SharedHealthRatio => _health != null && _health.maxHealth > 0f
            ? Mathf.Clamp01(_health.currentHealth / _health.maxHealth)
            : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _witchLaughClip = null;
            _solidWhiteSprite = null;
            _cachedHudFont = null;
        }

        private void Awake()
        {
            _health = GetComponent<BoarHealthAndXP>();
            _animator = GetComponentInChildren<Animator>();

            AutoBindRigAndStageMeshes();
            ConfigureHealthComponent();
            SetupAudio();
            BuildOverheadBossBar();

            _health.OnHealthRatioUpdated += HandleHealthRatioUpdated;
            _health.OnBoarDied += HandleWitchDied;
        }

        private void Start()
        {
            _cam = Camera.main;
            RefreshPlayerRef();

            if (snapToWorldHeightField) SnapToTerrain();
            _spawnPos = transform.position;
            _spawnedInSafeZone = WorldHeightField.IsInSpawnSafeZoneOrBridge(_spawnPos);

            ApplyStageVisuals(0, announce: false);
        }

        private void OnDestroy()
        {
            if (_health != null)
            {
                _health.OnHealthRatioUpdated -= HandleHealthRatioUpdated;
                _health.OnBoarDied -= HandleWitchDied;
            }

            if (_activeFlyingHat != null)
                Destroy(_activeFlyingHat.gameObject);
        }

        private void AutoBindRigAndStageMeshes()
        {
            if (eyesIntactMesh == null) eyesIntactMesh = FindChildExact(transform, "Witch_Eyes_Intact");
            if (mantleIntactMesh == null) mantleIntactMesh = FindChildExact(transform, "Witch_Mantle_Intact");
            if (hatWornMesh == null) hatWornMesh = FindChildExact(transform, "Witch_Hat_Worn");
            if (stage1TornRobesMesh == null) stage1TornRobesMesh = FindChildExact(transform, "Witch_Stage1_TornRobes");
            if (stage2UnboundHairMesh == null) stage2UnboundHairMesh = FindChildExact(transform, "Witch_Stage2_UnboundHairAndCracks");
            if (stage3FrenzyMesh == null) stage3FrenzyMesh = FindChildExact(transform, "Witch_Stage3_HexBurnedFrenzy");

            _wandTipBone = FindTransformExact(transform, "Wand_Tip");
            _headBone = FindTransformExact(transform, "Hat_Base") ?? FindTransformExact(transform, "Head");

            if (flyingHatPrefab == null)
                flyingHatPrefab = Resources.Load<GameObject>("Prefabs/Witch_FlyingHat");
        }

        private void ConfigureHealthComponent()
        {
            var cfg = GameBalanceConfig.Instance;
            int worldTier = HunterStats.Instance != null ? Mathf.Max(1, HunterStats.Instance.worldTier) : 1;
            resolvedWitchLevel = cfg.ResolveWorldScaledEnemyLevel(5, worldTier);
            bossRank = $"[LV.{resolvedWitchLevel} · MINI-BOSS CABANĂ]";

            bossMaxHealth = cfg.GetEnemyMaxHp(resolvedWitchLevel, EnemyRankCategory.MiniBoss);
            meleeWandDamage = cfg.GetEnemyBaseDamage(resolvedWitchLevel, EnemyRankCategory.MiniBoss, isHeavyAttack: false);
            greenMagicDamage = cfg.GetEnemyBaseDamage(resolvedWitchLevel, EnemyRankCategory.MiniBoss, isHeavyAttack: true) * 0.88f;
            flyingHatDamage = meleeWandDamage * 0.90f;
            bossXpReward = cfg.GetEnemyXpReward(resolvedWitchLevel, EnemyRankCategory.MiniBoss);
            bossEssenceReward = cfg.GetEnemyEssenceReward(resolvedWitchLevel, EnemyRankCategory.MiniBoss);

            _health.isBoss = true;
            _health.enemyLevel = resolvedWitchLevel;
            _health.enemyArmor = cfg.GetEnemyArmor(resolvedWitchLevel, EnemyRankCategory.MiniBoss);
            _health.rankCategory = EnemyRankCategory.MiniBoss;
            _health.bossUniqueKey = "witch_morwenna";
            _health.boarDisplayName = bossTitle;
            _health.rankLabel = bossRank;
            _health.maxHealth = bossMaxHealth;
            _health.currentHealth = bossMaxHealth;
            _health.stage1WoundThreshold = stage1Threshold;
            _health.stage2WoundThreshold = stage2HatUnlockThreshold;
            _health.totalXpReward = bossXpReward;
            _health.essenceReward = bossEssenceReward;
            _health.xpOrbCount = 24;
            _health.burstRadius = 2.15f;
            _health.dissolveDelay = 2.10f;
            _health.xpOrbColor = new Color(0.20f, 0.96f, 0.48f, 1f);
        }

        /// <summary>
        /// Triggered during the Witch Hut Ambush Cutscene: Morwenna materializes out of the mysterious
        /// dark smoke in front of her locked cabin door, cackles, and points her emerald wand at the player!
        /// </summary>
        public void BeginSmokeApparitionIntro(float introDuration = 1.95f)
        {
            _isInIntroCutscene = true;
            _isExecutingAction = true;
            if (_hudRoot != null) _hudRoot.SetActive(false);

            if (_activeRoutine != null) StopCoroutine(_activeRoutine);
            _activeRoutine = StartCoroutine(SmokeApparitionIntroRoutine(introDuration));
        }

        private IEnumerator SmokeApparitionIntroRoutine(float duration)
        {
            Vector3 fullScale = Vector3.one;
            transform.localScale = fullScale * 0.18f;

            if (_animator != null)
                _animator.SetTrigger(HashAppearFromSmoke);

            PlayWitchCackle();

            float t = 0f;
            float growDur = Mathf.Min(0.52f, duration * 0.4f);
            while (t < duration)
            {
                t += Time.deltaTime;
                float g = Mathf.Clamp01(t / Mathf.Max(0.05f, growDur));
                float smoothG = 1f - Mathf.Pow(1f - g, 3f);
                transform.localScale = Vector3.Lerp(fullScale * 0.18f, fullScale, smoothG);

                if (_player != null)
                    FacePosition(_player.position, 9f);

                yield return null;
            }

            transform.localScale = fullScale;
            _isInIntroCutscene = false;
            _isExecutingAction = false;
            _actionCooldown = 0.55f;
            _activeRoutine = null;
        }

        private void SetupAudio()
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null) _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0.55f;
            _audioSource.minDistance = 4f;
            _audioSource.maxDistance = 32f;

            if (_witchLaughClip == null)
                _witchLaughClip = Resources.Load<AudioClip>("Audio/witch_laugh");
        }

        /// <summary>
        /// Called by WitchFlyingHatMinion whenever the player hits the Flying Hat -> damages the SINGLE shared health pool!
        /// </summary>
        public void ReceiveSharedHatHit(float damage, bool isCrit, Vector3 hatHitPoint, WeaponType weapon)
        {
            if (_health == null || _health.IsDead) return;
            _health.TakeHit(damage, isCrit, hatHitPoint, weapon);
            CombatVFX.SpawnHitSparks(transform.position + Vector3.up * 1.4f, new Color(0.20f, 1.0f, 0.45f), 6);
        }

        private void HandleWitchDied(BoarHealthAndXP _)
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            _isExecutingAction = false;

            if (snapToWorldHeightField)
                SnapToTerrain();

            if (_animator != null)
            {
                _animator.ResetTrigger(HashCastGreenMagic);
                _animator.ResetTrigger(HashThrowHat);
                _animator.ResetTrigger(HashCommandHat);
                _animator.ResetTrigger(HashMeleeSlash);
                _animator.ResetTrigger(HashAppearFromSmoke);
            }

            if (_activeFlyingHat != null)
                _activeFlyingHat.TriggerSharedDeath();

            ClearActiveGreenOrbs();

            if (_hudRoot != null)
                _hudRoot.SetActive(false);

            OnWitchDefeated?.Invoke();
        }

        public static void ClearActiveGreenOrbs()
        {
            foreach (var orb in FindObjectsByType<WitchGreenMagicOrb>(FindObjectsSortMode.None))
            {
                if (orb != null) Destroy(orb.gameObject);
            }
        }

        private void HandleHealthRatioUpdated(float hpRatio)
        {
            if (_health == null || _health.IsDead) return;

            int desiredStage = 0;
            if (hpRatio <= stage3FrenzyThreshold) desiredStage = 3;
            else if (hpRatio <= stage2HatUnlockThreshold) desiredStage = 2;
            else if (hpRatio <= stage1Threshold) desiredStage = 1;

            if (desiredStage > _currentStage)
            {
                bool crossingIntoHatPhase = !_hatDeployed && desiredStage >= 2;
                ApplyStageVisuals(desiredStage, announce: true, deferHatDetachUntilThrow: crossingIntoHatPhase);

                if (crossingIntoHatPhase)
                {
                    _hatPhaseTransitionPending = true;
                    // Immediately interrupt regular actions so she dramatically throws her hat at <= 50% HP!
                    if (_activeRoutine != null)
                    {
                        StopCoroutine(_activeRoutine);
                        _activeRoutine = null;
                    }
                    _isExecutingAction = false;
                    _activeRoutine = StartCoroutine(PerformThrowHatPhaseRoutine());
                }
            }
            else if (desiredStage == 0 && _currentStage != 0)
            {
                ApplyStageVisuals(0, announce: false);
            }
        }

        private void ApplyStageVisuals(int stage, bool announce, bool deferHatDetachUntilThrow = false)
        {
            _currentStage = stage;

            // Stage 1 (<= 75% HP): Torn mantle & shattered vials
            if (mantleIntactMesh != null) mantleIntactMesh.SetActive(stage < 1);
            if (stage1TornRobesMesh != null) stage1TornRobesMesh.SetActive(stage >= 1);

            // Stage 2 (<= 50% HP): Worn hat detached & thrown into battle + unbound hair & hex fissures!
            if (!deferHatDetachUntilThrow)
            {
                bool hatStillOnHead = stage < 2 && !_hatDeployed;
                if (hatWornMesh != null) hatWornMesh.SetActive(hatStillOnHead);
                if (stage2UnboundHairMesh != null) stage2UnboundHairMesh.SetActive(!hatStillOnHead);
            }

            // Stage 3 (<= 25% HP): Hex-Burned Frenzy (weeping sockets, face scars & back crystal thorns)
            if (eyesIntactMesh != null) eyesIntactMesh.SetActive(stage < 3);
            if (stage3FrenzyMesh != null) stage3FrenzyMesh.SetActive(stage >= 3);

            if (_activeFlyingHat != null)
                _activeFlyingHat.SetEnragedStage3(stage >= 3);

            RefreshOverheadLabelText();

            if (!announce) return;

            Color burstCol = stage >= 3 ? new Color(0.95f, 0.16f, 0.28f)
                           : stage == 2 ? new Color(0.20f, 1.0f, 0.45f)
                           : new Color(0.68f, 0.25f, 1.0f);
            CombatVFX.SpawnHitSparks(transform.position + Vector3.up * 1.45f, burstCol, 15);
        }

        private void Update()
        {
            if (_health == null) return;

            if (_health.IsDead)
            {
                if (_hudRoot != null && _hudRoot.activeSelf) _hudRoot.SetActive(false);
                return;
            }

            if (_cam == null) _cam = Camera.main;
            if (_player == null) RefreshPlayerRef();
            if (_isInIntroCutscene) return;
            UpdateOverheadBar();

            if (_player == null) return;

            if (_actionCooldown > 0f) _actionCooldown -= Time.deltaTime;
            if (_commandHatCooldown > 0f) _commandHatCooldown -= Time.deltaTime;

            if (_steerHoldTimer > 0f) _steerHoldTimer -= Time.deltaTime;

            bool isDamaged = _health.currentHealth < _health.maxHealth - 0.5f;
            bool isProvoked = _health.IsProvoked(28f) || isDamaged;
            float effectiveAggro = isProvoked ? Mathf.Max(aggroRange, 60f) : aggroRange;
            float effectiveLeash = isProvoked ? Mathf.Max(leashRange + 22f, 100f) : leashRange;

            bool playerInSafeZone = !_spawnedInSafeZone && WorldHeightField.IsInSpawnSafeZoneOrBridge(_player.position);
            float homeDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_spawnPos.x, _spawnPos.z));

            if (!_isReturningToSpawn && (playerInSafeZone || homeDist > effectiveLeash))
            {
                if (_isExecutingAction || homeDist > 3.0f)
                {
                    StartLeashReset();
                    return;
                }
            }

            if (_isReturningToSpawn)
            {
                float dPlayer = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(_player.position.x, _player.position.z));
                if (!playerInSafeZone && (dPlayer <= effectiveAggro || isProvoked) && homeDist <= effectiveLeash - 3.0f)
                {
                    _isReturningToSpawn = false;
                }
                else
                {
                    UpdateLeashReturn();
                    return;
                }
            }

            if (_hatPhaseTransitionPending && !_isExecutingAction)
            {
                _activeRoutine = StartCoroutine(PerformThrowHatPhaseRoutine());
                return;
            }

            if (_isExecutingAction) return;

            float xzDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_player.position.x, _player.position.z));

            if (!playerInSafeZone && (xzDist <= effectiveAggro || isProvoked))
            {
                FacePosition(_player.position, 8.0f);

                // Close-range defense if player rushes right onto her
                if (xzDist <= meleeRange && _actionCooldown <= 0f)
                {
                    _activeRoutine = StartCoroutine(PerformMeleeWandSlashRoutine());
                    return;
                }

                // Power 2 Active Command (<= 50% HP when Flying Hat is active!)
                // Only pause to command when within threat range so she never stalls far behind a kiting player.
                if (_hatDeployed && _activeFlyingHat != null && xzDist <= 26f && _commandHatCooldown <= 0f && _actionCooldown <= 0f)
                {
                    _activeRoutine = StartCoroutine(PerformCommandFlyingHatRoutine());
                    return;
                }

                // Power 1: Green Magic from Wand!
                if (xzDist <= preferredCastMaxDist && _actionCooldown <= 0f)
                {
                    _activeRoutine = StartCoroutine(PerformCastGreenMagicRoutine());
                    return;
                }

                // Maintain relentless witch pressure:
                // - Sprint in briskly whenever player backs off or kites outside optimal cast range
                // - Stand ground inside melee range so Knight can close in & trade blows!
                // - Gentle lateral strafe only at mid-range during cooldown
                if (xzDist > preferredCastMaxDist * 0.88f)
                {
                    SetWalkingAnim(true);
                    Vector3 toPlayer = (_player.position - transform.position);
                    toPlayer.y = 0f;
                    float ramp = Mathf.InverseLerp(preferredCastMaxDist * 0.88f, preferredCastMaxDist + 4.5f, xzDist);
                    float chaseSpeed = Mathf.Lerp(walkSpeed, pursuitSpeed, ramp);
                    if (_currentStage >= 2) chaseSpeed *= 1.08f;
                    MoveAlongTerrain(toPlayer.normalized, chaseSpeed);
                }
                else if (xzDist > meleeRange + 0.85f && _actionCooldown > 0.25f)
                {
                    Vector3 toPlayer = (_player.position - transform.position);
                    toPlayer.y = 0f;
                    Vector3 lateral = Vector3.Cross(Vector3.up, toPlayer.normalized);
                    float strafeSign = Mathf.Sin(Time.time * 0.85f) >= 0f ? 1f : -1f;
                    Vector3 strafeDir = (lateral * strafeSign + toPlayer.normalized * 0.15f).normalized;
                    SetWalkingAnim(true);
                    MoveAlongTerrain(strafeDir, walkSpeed * 0.48f);
                }
                else
                {
                    SetWalkingAnim(false);
                }
            }
            else
            {
                // Patrol / idle back at her cabin porch / ritual circle
                Vector3 toHome = _spawnPos - transform.position;
                toHome.y = 0f;
                if (toHome.magnitude > 1.5f)
                {
                    SetWalkingAnim(true);
                    FacePosition(_spawnPos, 4.5f);
                    MoveAlongTerrain(toHome.normalized, walkSpeed * 0.65f);
                }
                else
                {
                    SetWalkingAnim(false);
                }
            }
        }

        // =====================================================================
        // POWER 1: GREEN MAGIC FROM HER GNARLED WAND (Witch_Cast_GreenMagic)
        // =====================================================================
        private IEnumerator PerformCastGreenMagicRoutine()
        {
            _isExecutingAction = true;
            _actionCooldown = _currentStage >= 3 ? 1.55f : (_currentStage >= 2 ? 1.95f : 2.35f);
            SetWalkingAnim(false);

            if (_animator != null)
                _animator.SetTrigger(HashCastGreenMagic);

            Color emerald = new Color(0.18f, 1.0f, 0.42f);

            // Arcane green charge sparks at Wand_Tip during windup
            float windup = 0.46f;
            float t = 0f;
            bool spawnedChargeFx = false;
            while (t < windup)
            {
                if (_health.IsDead) { _isExecutingAction = false; yield break; }
                t += Time.deltaTime;
                if (_player != null) FacePosition(_player.position, 10f);

                if (!spawnedChargeFx && t >= 0.16f)
                {
                    spawnedChargeFx = true;
                    CombatVFX.SpawnHitSparks(GetWandTipWorldPos(), emerald, 10);
                }
                yield return null;
            }

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("swing", 0.09f);

            // Fire Green Magic Bolts from her wand!
            // Stage 0: 1 homing emerald bolt; Stage 1: 2 twin bolts; Stage 2-3: 3-bolt coven fan volley!
            Vector3 origin = GetWandTipWorldPos();
            Vector3 aimTarget = _player != null ? (_player.position + Vector3.up * 1.05f) : (origin + transform.forward * 8f);
            Vector3 baseDir = (aimTarget - origin).normalized;
            if (baseDir.sqrMagnitude < 0.001f) baseDir = transform.forward;

            int boltCount = _currentStage >= 2 ? 3 : (_currentStage == 1 ? 2 : 1);
            float spreadDeg = boltCount == 3 ? 15f : (boltCount == 2 ? 8f : 0f);
            float boltSpeed = _currentStage >= 3 ? 17.5f : 15.2f;

            for (int i = 0; i < boltCount; i++)
            {
                float offsetAngle = 0f;
                if (boltCount == 2) offsetAngle = (i == 0 ? -spreadDeg : spreadDeg);
                else if (boltCount == 3) offsetAngle = (i - 1) * spreadDeg;

                Vector3 dir = Quaternion.AngleAxis(offsetAngle, Vector3.up) * baseDir;
                WitchGreenMagicOrb.Spawn(
                    origin,
                    dir,
                    _player,
                    transform,
                    greenMagicDamage,
                    speed: boltSpeed,
                    homingStrength: boltCount == 1 ? 2.6f : 1.75f,
                    attackerLevel: resolvedWitchLevel);
            }

            CombatVFX.SpawnHitSparks(origin, emerald, 12);

            yield return new WaitForSeconds(0.48f);
            _isExecutingAction = false;
            _activeRoutine = null;
        }

        // =====================================================================
        // POWER 2 UNLOCK (<= 50% HP): THROWS HAT -> SPAWNS SENTIENT FLYING HAT!
        // =====================================================================
        private IEnumerator PerformThrowHatPhaseRoutine()
        {
            _hatPhaseTransitionPending = false;
            _isExecutingAction = true;
            _actionCooldown = 1.65f;
            _commandHatCooldown = 4.2f;
            SetWalkingAnim(false);

            if (_animator != null)
                _animator.SetTrigger(HashThrowHat);

            PlayWitchCackle();
            HunterStats.Instance?.NotifySystem("Morwenna își aruncă Pălăria Blestemată în luptă! (Viață Împărțită)");

            float windup = 0.48f;
            float t = 0f;
            while (t < windup)
            {
                if (_health.IsDead) { _isExecutingAction = false; yield break; }
                t += Time.deltaTime;
                if (_player != null) FacePosition(_player.position, 9f);
                yield return null;
            }

            // Detach worn hat mesh from her head & spawn the autonomous Flying Hat right there!
            _hatDeployed = true;
            if (hatWornMesh != null) hatWornMesh.SetActive(false);
            if (stage2UnboundHairMesh != null) stage2UnboundHairMesh.SetActive(true);

            SpawnSentientFlyingHat();
            RefreshOverheadLabelText();

            Color emerald = new Color(0.18f, 1.0f, 0.45f);
            Vector3 headPos = GetHeadWorldPos();
            CombatVFX.SpawnHitSparks(headPos, emerald, 22);
            CombatVFX.SpawnShockwaveRing(transform.position + Vector3.up * 0.2f, emerald, 4.2f, 0.38f);

            yield return new WaitForSeconds(0.62f);
            _isExecutingAction = false;
            _activeRoutine = null;
        }

        private void SpawnSentientFlyingHat()
        {
            if (_activeFlyingHat != null) return;

            Vector3 spawnOrigin = GetHeadWorldPos() + Vector3.up * 0.18f;
            GameObject hatInstance;

            if (flyingHatPrefab != null)
            {
                hatInstance = Instantiate(flyingHatPrefab, spawnOrigin, transform.rotation);
            }
            else
            {
                hatInstance = BuildFallbackProceduralHatObject(spawnOrigin);
            }

            hatInstance.name = "[SHARED HP] Witch_FlyingHat";
            hatInstance.transform.localScale = Vector3.one * 1.28f;

            _activeFlyingHat = hatInstance.GetComponent<WitchFlyingHatMinion>();
            if (_activeFlyingHat == null)
                _activeFlyingHat = hatInstance.AddComponent<WitchFlyingHatMinion>();

            _activeFlyingHat.Initialize(this, _player, flyingHatDamage);
            _activeFlyingHat.SetEnragedStage3(_currentStage >= 3);
        }

        private GameObject BuildFallbackProceduralHatObject(Vector3 pos)
        {
            var root = new GameObject("Witch_FlyingHat_Fallback");
            root.transform.position = pos;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var darkMat = new Material(sh);
            if (darkMat.HasProperty("_BaseColor")) darkMat.SetColor("_BaseColor", new Color(0.09f, 0.08f, 0.13f));

            GameObject brim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(brim.GetComponent<Collider>());
            brim.transform.SetParent(root.transform, false);
            brim.transform.localScale = new Vector3(0.85f, 0.025f, 0.85f);
            brim.GetComponent<Renderer>().sharedMaterial = darkMat;

            GameObject cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(cone.GetComponent<Collider>());
            cone.transform.SetParent(root.transform, false);
            cone.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            cone.transform.localScale = new Vector3(0.32f, 0.24f, 0.32f);
            cone.GetComponent<Renderer>().sharedMaterial = darkMat;

            return root;
        }

        // =====================================================================
        // POWER 2 SYNERGY: COMMANDS FLYING HAT BUZZSAW + WAND BOLT
        // =====================================================================
        private IEnumerator PerformCommandFlyingHatRoutine()
        {
            _isExecutingAction = true;
            _commandHatCooldown = _currentStage >= 3 ? 4.4f : 5.8f;
            _actionCooldown = 1.85f;
            SetWalkingAnim(false);

            if (_animator != null)
                _animator.SetTrigger(HashCommandHat);

            float t = 0f;
            while (t < 0.40f)
            {
                if (_health.IsDead) { _isExecutingAction = false; yield break; }
                t += Time.deltaTime;
                if (_player != null) FacePosition(_player.position, 10f);
                yield return null;
            }

            if (_activeFlyingHat != null)
                _activeFlyingHat.CommandImmediateBuzzsawAttack();

            // Fires a synchronized emerald magic bolt from her wand as the Hat dives!
            Vector3 origin = GetWandTipWorldPos();
            Vector3 aim = _player != null ? (_player.position + Vector3.up * 1.05f) : (origin + transform.forward * 8f);
            WitchGreenMagicOrb.Spawn(origin, (aim - origin).normalized, _player, transform, greenMagicDamage * 0.9f, 16.0f, 2.1f, resolvedWitchLevel);

            yield return new WaitForSeconds(0.52f);
            _isExecutingAction = false;
            _activeRoutine = null;
        }

        private IEnumerator PerformMeleeWandSlashRoutine()
        {
            _isExecutingAction = true;
            _actionCooldown = 1.65f;
            SetWalkingAnim(false);

            if (_animator != null)
                _animator.SetTrigger(HashMeleeSlash);

            float t = 0f;
            while (t < 0.32f)
            {
                if (_health.IsDead) { _isExecutingAction = false; yield break; }
                t += Time.deltaTime;
                if (_player != null) FacePosition(_player.position, 11f);
                yield return null;
            }

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("swing", 0.08f);

            Color emerald = new Color(0.18f, 1.0f, 0.42f);
            CombatVFX.SpawnShockwaveRing(transform.position + Vector3.up * 0.9f, emerald, 2.6f, 0.22f);

            if (_player != null && Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_player.position.x, _player.position.z)) <= meleeRange + 0.55f)
            {
                HunterStats.Instance?.TakeDamage(meleeWandDamage, resolvedWitchLevel);
                CombatVFX.SpawnHitSparks(_player.position + Vector3.up * 1.0f, emerald, 10);
            }

            yield return new WaitForSeconds(0.42f);
            _isExecutingAction = false;
            _activeRoutine = null;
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
            SetWalkingAnim(true);
        }

        private void UpdateLeashReturn()
        {
            Vector3 toHome = _spawnPos - transform.position;
            toHome.y = 0f;
            if (toHome.magnitude <= 1.5f)
            {
                _isReturningToSpawn = false;
                _actionCooldown = 0.6f;
                SetWalkingAnim(false);

                // Recall Flying Hat back onto her head & reset full shared health!
                _hatDeployed = false;
                _hatPhaseTransitionPending = false;
                if (_activeFlyingHat != null)
                {
                    Destroy(_activeFlyingHat.gameObject);
                    _activeFlyingHat = null;
                }

                _health.ResetHealthToFull();
                ApplyStageVisuals(0, announce: false);
                return;
            }

            SetWalkingAnim(true);
            FacePosition(_spawnPos, 6f);
            MoveAlongTerrain(toHome.normalized, walkSpeed * 1.45f);
        }

        private void PlayWitchCackle()
        {
            if (_witchLaughClip == null)
                _witchLaughClip = Resources.Load<AudioClip>("Audio/witch_laugh");

            if (_audioSource != null && _witchLaughClip != null)
                _audioSource.PlayOneShot(_witchLaughClip, 0.95f);
            else if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("crit", 0.08f);
        }

        private Vector3 GetWandTipWorldPos()
        {
            if (_wandTipBone != null)
                return _wandTipBone.position;
            return transform.position + Vector3.up * 1.25f + transform.forward * 0.72f + transform.right * 0.28f;
        }

        private Vector3 GetHeadWorldPos()
        {
            if (_headBone != null)
                return _headBone.position;
            return transform.position + Vector3.up * 1.75f;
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

        private void FacePosition(Vector3 targetWorld, float turnSpeed)
        {
            Vector3 dir = targetWorld - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    Quaternion.LookRotation(dir.normalized, Vector3.up),
                    turnSpeed * Time.deltaTime);
            }
        }

        private void MoveAlongTerrain(Vector3 worldDirXZ, float spd)
        {
            worldDirXZ.y = 0f;
            if (worldDirXZ.sqrMagnitude < 0.0001f) return;

            Vector3 desiredDir = worldDirXZ.normalized;
            Vector3 dir = desiredDir;
            float stepDist = spd * Time.deltaTime;
            Vector3 probeOrigin = transform.position + Vector3.up * 0.95f;
            float lookAhead = Mathf.Max(stepDist + 0.55f, 1.15f);

            // Navigate around walls, boulders, trees, or Witch Hut props instead of freezing head-on
            if (IsDirectionBlocked(probeOrigin, desiredDir, lookAhead, out Vector3 blockNormalXZ))
            {
                bool foundDetour = false;

                if (blockNormalXZ.sqrMagnitude > 0.001f)
                {
                    Vector3 slide = Vector3.ProjectOnPlane(desiredDir, blockNormalXZ.normalized);
                    slide.y = 0f;
                    if (slide.sqrMagnitude >= 0.09f)
                    {
                        Vector3 slideDir = slide.normalized;
                        if (!IsDirectionBlocked(probeOrigin, slideDir, lookAhead, out _))
                        {
                            dir = slideDir;
                            foundDetour = true;
                        }
                    }
                }

                if (!foundDetour)
                {
                    float[] yawMagnitudes = { 35f, 65f, 95f, 125f };
                    float firstSign = _steerSign >= 0f ? 1f : -1f;

                    for (int i = 0; i < yawMagnitudes.Length && !foundDetour; i++)
                    {
                        float yaw = yawMagnitudes[i];
                        Vector3 primary = Quaternion.AngleAxis(yaw * firstSign, Vector3.up) * desiredDir;
                        if (!IsDirectionBlocked(probeOrigin, primary, lookAhead, out _))
                        {
                            dir = primary.normalized;
                            _steerHoldTimer = 0.65f;
                            foundDetour = true;
                            break;
                        }

                        Vector3 secondary = Quaternion.AngleAxis(-yaw * firstSign, Vector3.up) * desiredDir;
                        if (!IsDirectionBlocked(probeOrigin, secondary, lookAhead, out _))
                        {
                            dir = secondary.normalized;
                            if (_steerHoldTimer <= 0f)
                            {
                                _steerSign = -firstSign;
                                _steerHoldTimer = 0.65f;
                            }
                            foundDetour = true;
                            break;
                        }
                    }

                    if (!foundDetour)
                        dir = Quaternion.AngleAxis(90f * firstSign, Vector3.up) * desiredDir;
                }
            }

            Vector3 nextPos = transform.position + dir * stepDist;
            nextPos = PushOutOfWitchHuts(nextPos);
            nextPos = WorldHeightField.ClampEnemyPosition(nextPos, _spawnPos, out _);
            transform.position = nextPos;
            if (snapToWorldHeightField) SnapToTerrain();
        }

        private bool IsDirectionBlocked(Vector3 probeOrigin, Vector3 dir, float distance, out Vector3 closestNormalXZ)
        {
            closestNormalXZ = Vector3.zero;
            RaycastHit[] hits = Physics.SphereCastAll(probeOrigin, 0.48f, dir, distance, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit h = hits[i];
                if (IsIgnoredObstacleCollider(h.collider)) continue;
                // Walkable slopes are handled cleanly by SnapToTerrain()
                if (h.normal.y > 0.65f) continue;

                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    closestNormalXZ = new Vector3(h.normal.x, 0f, h.normal.z);
                }
            }

            return bestDist < float.MaxValue;
        }

        private bool IsIgnoredObstacleCollider(Collider col)
        {
            if (col == null || col.isTrigger || col is TerrainCollider)
                return true;

            Transform ht = col.transform;
            if (ht.IsChildOf(transform) ||
                ht.CompareTag("Player") ||
                ht.GetComponentInParent<HunterController>() != null ||
                ht.GetComponentInParent<WitchFlyingHatMinion>() != null ||
                ht.GetComponentInParent<BoarHealthAndXP>() != null)
            {
                return true;
            }

            string colName = ht.name;
            if (!string.IsNullOrEmpty(colName))
            {
                if (colName.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Road", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 PushOutOfWitchHuts(Vector3 worldPos)
        {
            for (int i = 0; i < WitchHut.ActiveHuts.Count; i++)
            {
                WitchHut hut = WitchHut.ActiveHuts[i];
                if (hut == null) continue;

                Vector3 loc = hut.transform.InverseTransformPoint(worldPos);
                const float halfW = 3.55f;
                const float minZ = -3.65f;
                const float maxZ = 3.65f;

                if (loc.x > -halfW && loc.x < halfW && loc.z > minZ && loc.z < maxZ)
                {
                    float dLeft = Mathf.Abs(loc.x - (-halfW));
                    float dRight = Mathf.Abs(halfW - loc.x);
                    float dBack = Mathf.Abs(loc.z - minZ);
                    float dFront = Mathf.Abs(maxZ - loc.z);

                    float minD = Mathf.Min(Mathf.Min(dLeft, dRight), Mathf.Min(dBack, dFront));
                    if (minD == dFront) loc.z = maxZ;
                    else if (minD == dBack) loc.z = minZ;
                    else if (minD == dLeft) loc.x = -halfW;
                    else loc.x = halfW;

                    worldPos = hut.transform.TransformPoint(loc);
                }
            }
            return worldPos;
        }

        private void SnapToTerrain()
        {
            Vector3 p = transform.position;
            p.y = WorldHeightField.GetHeight(p.x, p.z);
            transform.position = p;
        }

        private void SetWalkingAnim(bool walking)
        {
            if (_animator == null) return;
            _animator.SetBool(HashIsWalking, walking);
        }

        // =====================================================================
        // OVERHEAD WITCH MINI-BOSS HEALTH & STAGE BAR
        // =====================================================================
        private void BuildOverheadBossBar()
        {
            if (_solidWhiteSprite == null)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                tex.Apply();
                _solidWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            }
            if (_cachedHudFont == null)
            {
                _cachedHudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_cachedHudFont == null) _cachedHudFont = Font.CreateDynamicFontFromOSFont("Arial", 18);
            }

            _hudRoot = new GameObject("WitchBossOverheadHUD");
            _hudRoot.transform.SetParent(transform, false);
            _hudRoot.transform.localPosition = new Vector3(0f, nameplateHeight, 0f);
            _hudRoot.transform.localScale = Vector3.one * 0.010f;

            var canvas = _hudRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 18;
            _hudRoot.GetComponent<RectTransform>().sizeDelta = new Vector2(360f, 82f);

            var titleGo = new GameObject("BossTitle");
            titleGo.transform.SetParent(_hudRoot.transform, false);
            var titleRt = titleGo.AddComponent<RectTransform>();
            titleRt.anchoredPosition = new Vector2(0f, 24f);
            titleRt.sizeDelta = new Vector2(440f, 34f);
            _titleLabel = titleGo.AddComponent<Text>();
            _titleLabel.font = _cachedHudFont;
            _titleLabel.fontSize = 19;
            _titleLabel.fontStyle = FontStyle.Bold;
            _titleLabel.alignment = TextAnchor.MiddleCenter;
            _titleLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _titleLabel.color = new Color(0.52f, 1.0f, 0.68f, 1f);
            var outline = titleGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.94f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);

            var bgGo = new GameObject("BarBG");
            bgGo.transform.SetParent(_hudRoot.transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchoredPosition = new Vector2(0f, -4f);
            bgRt.sizeDelta = new Vector2(280f, 17f);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = _solidWhiteSprite;
            bgImg.color = new Color(0.05f, 0.07f, 0.06f, 0.92f);

            var fillGo = new GameObject("BarFill");
            fillGo.transform.SetParent(bgGo.transform, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            _hpFill = fillGo.AddComponent<Image>();
            _hpFill.sprite = _solidWhiteSprite;
            _hpFill.type = Image.Type.Filled;
            _hpFill.fillMethod = Image.FillMethod.Horizontal;
            _hpFill.color = new Color(0.18f, 0.92f, 0.42f, 1f);

            RefreshOverheadLabelText();
        }

        private void RefreshOverheadLabelText()
        {
            if (_titleLabel == null) return;
            string stageSuffix = _currentStage >= 3 ? "  [FURIE BLESTEMATĂ · VIAȚĂ ÎMPĂRȚITĂ]"
                               : _hatDeployed || _currentStage == 2 ? "  [FAZA 2 · PĂLĂRIA ZBURĂTOARE]"
                               : _currentStage == 1 ? "  [ROBE SFÂȘIATE]"
                               : "";
            _titleLabel.text = $"{bossRank}  {bossTitle}{stageSuffix}";
        }

        private void UpdateOverheadBar()
        {
            if (_hudRoot == null || _health == null || _cam == null) return;

            float dist = Vector3.Distance(_cam.transform.position, transform.position);
            bool visible = dist <= hudVisibleDistance;
            if (_hudRoot.activeSelf != visible) _hudRoot.SetActive(visible);
            if (!visible) return;

            Vector3 fwd = transform.position - _cam.transform.position;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.001f)
                _hudRoot.transform.rotation = Quaternion.LookRotation(fwd);

            if (_hpFill != null)
            {
                _hpFill.fillAmount = SharedHealthRatio;
                _hpFill.color = _currentStage >= 3 ? new Color(0.92f, 0.16f, 0.28f, 1f)
                              : _currentStage >= 2 ? new Color(0.16f, 0.98f, 0.46f, 1f)
                              : new Color(0.24f, 0.86f, 0.42f, 1f);
            }
        }

        private static GameObject FindChildExact(Transform root, string exactName)
        {
            Transform t = FindTransformExact(root, exactName);
            return t != null ? t.gameObject : null;
        }

        private static Transform FindTransformExact(Transform root, string exactName)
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
