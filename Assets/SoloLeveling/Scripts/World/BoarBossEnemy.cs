using System.Collections;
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
        [Range(0.1f, 0.85f)] public float stage2Threshold = 0.45f;
        [Range(0.05f, 0.60f)] public float stage3BlindedThreshold = 0.25f;

        [Header("Movement & Multi-Phase Combat")]
        public float walkSpeed = 3.2f;
        public float chargeSpeed = 10.5f;
        public float aggroRange = 22f;
        public float leashRange = 36f;
        public float meleeAttackRange = 3.7f;
        public float slamRadius = 6.2f;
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
        private bool _isExecutingAction;
        private bool _isReturningToSpawn;
        private float _attackCooldown;
        private float _chargeCooldown = 4.0f;
        private float _slamCooldown = 6.5f;
        private Coroutine _activeRoutine;

        private GameObject _hudRoot;
        private Image _hpFill;
        private Text _titleLabel;
        private static Sprite _solidWhiteSprite;
        private static Font _cachedHudFont;

        private static readonly int HashIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int HashIsCharging = Animator.StringToHash("IsCharging");
        private static readonly int HashGoreAttack = Animator.StringToHash("GoreAttack");

        private void Awake()
        {
            _health = GetComponent<BoarHealthAndXP>();
            _animator = GetComponentInChildren<Animator>();

            AutoBindStageMeshes();
            ConfigureBossHealthComponent();
            BuildOverheadBossBar();

            _health.OnHealthRatioUpdated += HandleHealthRatioUpdated;
        }

        private void Start()
        {
            _spawnPos = transform.position;
            _cam = Camera.main;
            RefreshPlayerRef();

            if (snapToWorldHeightField) SnapToTerrain(out _);
            _spawnPos = transform.position;
            _spawnedInSafeZone = WorldHeightField.IsInSpawnSafeZoneOrBridge(_spawnPos);

            ApplyStageVisuals(0, announce: false);
        }

        private void OnDisable()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            _isExecutingAction = false;
            _isReturningToSpawn = false;
            SetLocomotionAnim(false, false);
        }

        private void OnDestroy()
        {
            if (_health != null)
                _health.OnHealthRatioUpdated -= HandleHealthRatioUpdated;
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

            if (_cam == null) _cam = Camera.main;
            if (_player == null) RefreshPlayerRef();
            UpdateOverheadBar();

            if (_player == null) return;

            if (_attackCooldown > 0f) _attackCooldown -= Time.deltaTime;
            if (_chargeCooldown > 0f) _chargeCooldown -= Time.deltaTime;
            if (_slamCooldown > 0f) _slamCooldown -= Time.deltaTime;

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

                // Stage 1+ Monarch Charge Rush at mid-range
                if (_currentStage >= 1 && _chargeCooldown <= 0f && _attackCooldown <= 0f && xzDist >= 5.5f && xzDist <= 15.5f)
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
            _chargeCooldown = 7.0f * cdMult;
            _attackCooldown = 1.7f * cdMult;

            SetLocomotionAnim(false, false);
            CombatVFX.SpawnSandDustCloud(transform.position, 1.15f);
            FloatingTextManager.SpawnText(transform.position + Vector3.up * 3.2f, "MONARCH CHARGE!", new Color(1f, 0.42f, 0.22f), 24);

            Vector3 chargeDir = transform.forward;
            if (_player != null)
            {
                Vector3 toP = _player.position - transform.position;
                toP.y = 0f;
                if (toP.sqrMagnitude > 0.01f)
                {
                    chargeDir = toP.normalized;
                    transform.rotation = Quaternion.LookRotation(chargeDir);
                }
            }

            yield return new WaitForSeconds(0.42f);
            if (_health.IsDead) { _isExecutingAction = false; yield break; }

            SetLocomotionAnim(isWalking: false, isCharging: true);
            float t = 0f;
            bool hitPlayer = false;
            while (t < 1.20f && !_health.IsDead)
            {
                t += Time.deltaTime;
                if (_player != null)
                {
                    Vector3 steer = _player.position - transform.position;
                    steer.y = 0f;
                    if (steer.sqrMagnitude > 0.05f)
                    {
                        chargeDir = Vector3.Slerp(chargeDir, steer.normalized, 1.8f * Time.deltaTime).normalized;
                        transform.rotation = Quaternion.LookRotation(chargeDir);
                    }
                }

                transform.position += chargeDir * (chargeSpeed * Time.deltaTime);
                if (snapToWorldHeightField && SnapToTerrain(out bool hitBarrier) && hitBarrier)
                {
                    _activeRoutine = null;
                    StartLeashReset();
                    yield break;
                }

                if (_player != null && Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(_player.position.x, _player.position.z)) <= meleeAttackRange)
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
                        CombatVFX.SpawnHitSparks(_player.position + Vector3.up * 1.1f, new Color(1f, 0.35f, 0.18f), 14);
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
