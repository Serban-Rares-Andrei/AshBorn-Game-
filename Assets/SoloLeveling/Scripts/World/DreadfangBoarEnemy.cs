using System.Collections;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace SoloLeveling.World
{
    /// <summary>
    /// AI & Overhead Health Bar controller for Dreadfang Boar.
    /// Drives DreadfangBoarAnimator parameters (IsWalking, IsCharging, ChargeAttack)
    /// while delegating all health, progressive wound meshes, death animation, and homing Blue XP Orbs to BoarHealthAndXP.
    /// </summary>
    [RequireComponent(typeof(BoarHealthAndXP))]
    public class DreadfangBoarEnemy : MonoBehaviour
    {
        [Header("Level & Identity")]
        [Range(1, 25)] public int monsterLevel = 1;
        public bool isElite = false;
        public bool alwaysShowLevelAndBarWhenNear = true;
        public float hudVisibleDistance = 28f;

        [Header("Movement & Combat")]
        public float walkSpeed = 2.6f;
        public float chargeSpeed = 7.4f;
        public float aggroRange = 11.5f;
        public float leashRange = 22f;
        public float chargeStartMinDist = 5.0f;
        public float chargeStartMaxDist = 14.0f;
        public float meleeAttackRange = 2.45f;
        public float attackDamage = 8f;
        public float chargeDamageMultiplier = 1.45f;
        public float nameplateHeight = 1.65f;
        public bool snapToWorldHeightField = true;

        private BoarHealthAndXP _health;
        private Animator _animator;
        private Transform _player;
        private Camera _cam;
        private Vector3 _spawnPos;
        private float _wanderPhase;
        private float _attackCooldown;
        private float _chargeCooldown = 2.0f;
        private bool _isExecutingAttack;
        private bool _isReturningToSpawn;
        private bool _spawnedInSafeZone;
        private Coroutine _activeAttackRoutine;

        private GameObject _hudRoot;
        private Image _hpFill;
        private Text _levelTitleLabel;
        private static Sprite _solidWhiteSprite;
        private static Font _cachedHudFont;

        private static readonly int HashIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int HashIsCharging = Animator.StringToHash("IsCharging");
        private static readonly int HashChargeAttack = Animator.StringToHash("ChargeAttack");

        private void Awake()
        {
            _health = GetComponent<BoarHealthAndXP>();
            _animator = GetComponentInChildren<Animator>();
            BuildOverheadHealthBar();
        }

        private void OnDisable()
        {
            ZoneEnemySpawner.SetEnemyCombatEngaged(this, false);
            if (_activeAttackRoutine != null)
            {
                StopCoroutine(_activeAttackRoutine);
                _activeAttackRoutine = null;
            }
            _isExecutingAttack = false;
            _isReturningToSpawn = false;
            SetLocomotionAnim(false, false);
        }

        private void OnDestroy()
        {
            ZoneEnemySpawner.SetEnemyCombatEngaged(this, false);
        }

        private void Start()
        {
            _spawnPos = transform.position;
            _wanderPhase = Random.Range(0f, 100f);
            _cam = Camera.main;
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
            if (snapToWorldHeightField) SnapToTerrain(out _);
            _spawnPos = transform.position;
            _spawnedInSafeZone = WorldHeightField.IsInSpawnSafeZoneOrBridge(_spawnPos);
        }

        public void Configure(
            string displayName,
            string rank,
            float hp,
            float dmg,
            int xpReward,
            long essence,
            float speedScale = 1f,
            int level = 1,
            float armor = 0f,
            bool elite = false)
        {
            monsterLevel = Mathf.Max(1, level);
            isElite = elite;
            if (_health == null) _health = GetComponent<BoarHealthAndXP>();
            _health.boarDisplayName = displayName;
            _health.rankLabel = rank;
            _health.enemyLevel = monsterLevel;
            _health.enemyArmor = Mathf.Max(0f, armor);
            _health.rankCategory = elite ? EnemyRankCategory.Elite : EnemyRankCategory.Normal;
            _health.maxHealth = hp;
            _health.currentHealth = hp;
            _health.totalXpReward = xpReward;
            _health.essenceReward = essence;
            _health.UpdateWoundVisuals();

            attackDamage = dmg;
            walkSpeed = 2.6f * speedScale;
            chargeSpeed = 7.4f * speedScale;
            RefreshOverheadLabelText();
        }

        /// <summary>
        /// Configures Boar level & Normal/Elite tier directly from centralized GameBalanceConfig
        /// (preserving legacy optional parameters for serialized/editor caller compatibility).
        /// </summary>
        public void ConfigureLevel(
            int level,
            string customTitle = null,
            float minScaleLv1 = 0.95f,
            float maxScaleLv5 = 1.22f,
            float baseHp = 0f,
            float hpPerLevel = 0f,
            float baseDmg = 0f,
            float dmgPerLevel = 0f,
            int baseXp = 0,
            int xpPerLevel = 0,
            bool forceElite = false)
        {
            var cfg = GameBalanceConfig.Instance;
            monsterLevel = Mathf.Clamp(level, 1, cfg.maxPlayerLevel);
            isElite = forceElite;

            float tScale = Mathf.Clamp01((monsterLevel - 1f) / 12f);
            float scaleMul = Mathf.Lerp(minScaleLv1, maxScaleLv5, tScale) * (isElite ? 1.12f : 1.0f);
            transform.localScale = Vector3.one * scaleMul;

            EnemyRankCategory cat = isElite ? EnemyRankCategory.Elite : EnemyRankCategory.Normal;
            float scaledHp = cfg.GetEnemyMaxHp(monsterLevel, cat);
            float scaledDmg = cfg.GetEnemyBaseDamage(monsterLevel, cat, isHeavyAttack: false);
            float heavyDmg = cfg.GetEnemyBaseDamage(monsterLevel, cat, isHeavyAttack: true);
            float scaledArmor = cfg.GetEnemyArmor(monsterLevel, cat);
            int scaledXp = cfg.GetEnemyXpReward(monsterLevel, cat);
            long scaledEssence = cfg.GetEnemyEssenceReward(monsterLevel, cat);

            chargeDamageMultiplier = scaledDmg > 0.1f ? (heavyDmg / scaledDmg) : 1.35f;
            aggroRange = isElite ? 13.0f : 11.5f;
            leashRange = isElite ? 26f : 22f;

            string title = !string.IsNullOrEmpty(customTitle)
                ? customTitle
                : GetDefaultTitleForLevel(monsterLevel, isElite);
            string rank = isElite ? $"[LV.{monsterLevel} · ELITE ALPHA]"
                        : monsterLevel >= 12 ? $"[LV.{monsterLevel} · B-RANK]"
                        : monsterLevel >= 7 ? $"[LV.{monsterLevel} · C-RANK]"
                        : monsterLevel >= 4 ? $"[LV.{monsterLevel} · D-RANK]"
                        : $"[LV.{monsterLevel} · E-RANK]";

            float speedMul = cfg.GetEnemyMoveSpeedMultiplier(monsterLevel) * (isElite ? 1.06f : 1f);
            Configure(title, rank, scaledHp, scaledDmg, scaledXp, scaledEssence, speedMul, monsterLevel, scaledArmor, isElite);
        }

        private static string GetDefaultTitleForLevel(int lvl, bool elite = false)
        {
            if (elite) return "Thundertusk Alpha";
            if (lvl <= 1) return "Young Dreadfang Boar";
            if (lvl <= 2) return "Dreadfang Prowler";
            if (lvl <= 4) return "Stormhide Boar";
            if (lvl <= 8) return "Craghorn Razorback";
            return "Tempest Goreboar";
        }

        private Color GetLevelBadgeColor()
        {
            if (isElite) return new Color(1.0f, 0.34f, 0.30f, 1f);
            if (monsterLevel >= 10) return new Color(1.0f, 0.56f, 0.26f, 1f);
            if (monsterLevel >= 5) return new Color(1.0f, 0.72f, 0.30f, 1f);
            if (monsterLevel >= 3) return new Color(0.96f, 0.86f, 0.42f, 1f);
            return new Color(0.84f, 0.94f, 0.88f, 1f);
        }

        private void RefreshOverheadLabelText()
        {
            if (_levelTitleLabel == null) return;
            string bName = _health != null && !string.IsNullOrEmpty(_health.boarDisplayName)
                ? _health.boarDisplayName
                : "Dreadfang Boar";
            string elitePrefix = isElite ? "★ ELITE  ·  " : "";
            _levelTitleLabel.text = $"{elitePrefix}Lv. {monsterLevel}  ·  {bName}";
            _levelTitleLabel.color = GetLevelBadgeColor();
        }

        private void Update()
        {
            if (_health == null) return;

            if (_health.IsDead)
            {
                ZoneEnemySpawner.SetEnemyCombatEngaged(this, false);
                if (_hudRoot != null && _hudRoot.activeSelf)
                    _hudRoot.SetActive(false);
                return;
            }

            if (_cam == null) _cam = Camera.main;
            if (_player == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) _player = p.transform;
            }

            UpdateOverheadBar();

            if (_player == null) return;

            if (_attackCooldown > 0f) _attackCooldown -= Time.deltaTime;
            if (_chargeCooldown > 0f) _chargeCooldown -= Time.deltaTime;

            bool isProvoked = _health.IsProvoked(14f);
            float effectiveLeash = isProvoked ? Mathf.Max(leashRange + 14f, 36f) : leashRange;

            bool playerInSafeZone = !_spawnedInSafeZone && WorldHeightField.IsInSpawnSafeZoneOrBridge(_player.position);
            float homeDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_spawnPos.x, _spawnPos.z));

            if (!_isReturningToSpawn && (playerInSafeZone || homeDist > effectiveLeash))
            {
                if (_isExecutingAttack || homeDist > 2.5f)
                {
                    StartLeashReset();
                    return;
                }
            }

            if (_isReturningToSpawn)
            {
                ZoneEnemySpawner.SetEnemyCombatEngaged(this, false);
                float dToPlayer = Vector3.Distance(transform.position, _player.position);
                if (!playerInSafeZone && (isProvoked || (dToPlayer <= aggroRange && ZoneEnemySpawner.CanPassiveAggroEngage(this))) && homeDist <= effectiveLeash - 2.0f)
                {
                    _isReturningToSpawn = false;
                }
                else
                {
                    UpdateLeashReturn();
                    return;
                }
            }

            if (_isExecutingAttack)
            {
                ZoneEnemySpawner.SetEnemyCombatEngaged(this, true);
                return;
            }

            float dist = Vector3.Distance(transform.position, _player.position);
            bool canEngage = !playerInSafeZone && (isProvoked || (dist <= aggroRange && ZoneEnemySpawner.CanPassiveAggroEngage(this)));

            if (canEngage)
            {
                ZoneEnemySpawner.SetEnemyCombatEngaged(this, true);
                Vector3 toPlayer = _player.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(toPlayer.normalized),
                        8.5f * Time.deltaTime);
                }

                // Mid-range ferocious boar charge rush
                if (_chargeCooldown <= 0f && _attackCooldown <= 0f &&
                    dist >= chargeStartMinDist && dist <= chargeStartMaxDist)
                {
                    _activeAttackRoutine = StartCoroutine(PerformChargeRushRoutine());
                    return;
                }

                if (dist > meleeAttackRange)
                {
                    bool fastChase = dist > 6.5f;
                    float spd = fastChase ? Mathf.Lerp(walkSpeed, chargeSpeed, 0.55f) : walkSpeed * 1.25f;
                    SetLocomotionAnim(isWalking: !fastChase, isCharging: fastChase);

                    transform.position += toPlayer.normalized * (spd * Time.deltaTime);
                    if (snapToWorldHeightField && SnapToTerrain(out bool hitBarrier) && hitBarrier)
                    {
                        StartLeashReset();
                        return;
                    }
                }
                else
                {
                    SetLocomotionAnim(isWalking: false, isCharging: false);
                    if (_attackCooldown <= 0f)
                    {
                        _activeAttackRoutine = StartCoroutine(PerformTuskGoreAttackRoutine());
                    }
                }
            }
            else
            {
                ZoneEnemySpawner.SetEnemyCombatEngaged(this, false);
                // Peaceful territorial prowl around spawn point
                Vector3 patrolTarget = _spawnPos + new Vector3(
                    Mathf.Sin(Time.time * 0.52f + _wanderPhase) * 3.4f,
                    0f,
                    Mathf.Cos(Time.time * 0.44f + _wanderPhase) * 3.4f);
                patrolTarget = WorldHeightField.ClampEnemyPosition(patrolTarget, _spawnPos, out _);

                Vector3 toPatrol = patrolTarget - transform.position;
                toPatrol.y = 0f;
                if (toPatrol.magnitude > 0.65f)
                {
                    SetLocomotionAnim(isWalking: true, isCharging: false);
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(toPatrol.normalized),
                        4.2f * Time.deltaTime);
                    transform.position += toPatrol.normalized * (walkSpeed * 0.55f * Time.deltaTime);
                    if (snapToWorldHeightField) SnapToTerrain(out _);
                }
                else
                {
                    SetLocomotionAnim(isWalking: false, isCharging: false);
                }
            }
        }

        private void StartLeashReset()
        {
            ZoneEnemySpawner.SetEnemyCombatEngaged(this, false);
            if (_activeAttackRoutine != null)
            {
                StopCoroutine(_activeAttackRoutine);
                _activeAttackRoutine = null;
            }
            _isExecutingAttack = false;
            _isReturningToSpawn = true;
            SetLocomotionAnim(isWalking: true, isCharging: false);
        }

        private void UpdateLeashReturn()
        {
            Vector3 toHome = _spawnPos - transform.position;
            toHome.y = 0f;
            if (toHome.magnitude <= 1.25f)
            {
                _isReturningToSpawn = false;
                _attackCooldown = 0.5f;
                _chargeCooldown = 2.0f;
                SetLocomotionAnim(isWalking: false, isCharging: false);
                _health.ResetHealthToFull();
                return;
            }

            SetLocomotionAnim(isWalking: true, isCharging: false);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(toHome.normalized),
                6.5f * Time.deltaTime);
            transform.position += toHome.normalized * (walkSpeed * 1.45f * Time.deltaTime);
            if (snapToWorldHeightField) SnapToTerrain(out _);
        }

        private IEnumerator PerformTuskGoreAttackRoutine()
        {
            _isExecutingAttack = true;
            var cfg = GameBalanceConfig.Instance;
            EnemyRankCategory cat = isElite ? EnemyRankCategory.Elite : EnemyRankCategory.Normal;
            _attackCooldown = 1.85f * cfg.GetEnemyAttackCooldownMultiplier(monsterLevel, cat);
            SetLocomotionAnim(false, false);

            if (_animator != null)
                _animator.SetTrigger(HashChargeAttack);

            // Wind-up snort & pawing ground (frames 0..15 of Boar_Charge_Attack)
            float windup = 0.42f;
            float t = 0f;
            while (t < windup)
            {
                if (_health.IsDead) { _isExecutingAttack = false; _activeAttackRoutine = null; yield break; }
                t += Time.deltaTime;
                if (_player != null)
                {
                    Vector3 dir = _player.position - transform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * Time.deltaTime);
                }
                yield return null;
            }

            // Short forward gore lunge & tusk uppercut (frames 16..39)
            CombatVFX.SpawnSandDustCloud(transform.position, 0.72f);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.06f);

            bool dealtDamage = false;
            float lungeDur = 0.36f;
            t = 0f;
            while (t < lungeDur)
            {
                if (_health.IsDead) { _isExecutingAttack = false; _activeAttackRoutine = null; yield break; }
                t += Time.deltaTime;
                transform.position += transform.forward * (chargeSpeed * 0.78f * Time.deltaTime);
                if (snapToWorldHeightField && SnapToTerrain(out bool hitBarrier) && hitBarrier)
                {
                    _activeAttackRoutine = null;
                    StartLeashReset();
                    yield break;
                }

                if (!dealtDamage && _player != null &&
                    Vector3.Distance(transform.position, _player.position) <= meleeAttackRange + 0.35f)
                {
                    dealtDamage = true;
                    if (HunterStats.Instance != null)
                        HunterStats.Instance.TakeDamage(attackDamage, monsterLevel);
                }
                yield return null;
            }

            yield return new WaitForSeconds(0.32f);
            _isExecutingAttack = false;
            _activeAttackRoutine = null;
        }

        private IEnumerator PerformChargeRushRoutine()
        {
            _isExecutingAttack = true;
            var cfg = GameBalanceConfig.Instance;
            EnemyRankCategory cat = isElite ? EnemyRankCategory.Elite : EnemyRankCategory.Normal;
            float cdMult = cfg.GetEnemyAttackCooldownMultiplier(monsterLevel, cat);
            _chargeCooldown = (isElite ? 4.3f : 5.2f) * cdMult;
            _attackCooldown = 1.55f * cdMult;

            // Brief snort telegraph before charging
            SetLocomotionAnim(false, false);
            CombatVFX.SpawnSandDustCloud(transform.position, 0.65f);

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

            yield return new WaitForSeconds(0.24f);
            if (_health.IsDead) { _isExecutingAttack = false; _activeAttackRoutine = null; yield break; }

            // High-speed Charge_Loop gallop toward player
            SetLocomotionAnim(isWalking: false, isCharging: true);
            float chargeTime = 0f;
            float maxChargeTime = 1.15f;
            bool hitPlayer = false;

            while (chargeTime < maxChargeTime && !_health.IsDead)
            {
                chargeTime += Time.deltaTime;
                if (_player != null)
                {
                    Vector3 steer = _player.position - transform.position;
                    steer.y = 0f;
                    if (steer.sqrMagnitude > 0.05f)
                    {
                        chargeDir = Vector3.Slerp(chargeDir, steer.normalized, 2.4f * Time.deltaTime).normalized;
                        transform.rotation = Quaternion.LookRotation(chargeDir);
                    }
                }

                transform.position += chargeDir * (chargeSpeed * Time.deltaTime);
                if (snapToWorldHeightField && SnapToTerrain(out bool hitBarrier) && hitBarrier)
                {
                    _activeAttackRoutine = null;
                    StartLeashReset();
                    yield break;
                }

                if (_player != null && Vector3.Distance(transform.position, _player.position) <= meleeAttackRange)
                {
                    hitPlayer = true;
                    break;
                }
                yield return null;
            }

            SetLocomotionAnim(false, false);
            if (!_health.IsDead)
            {
                if (_animator != null)
                    _animator.SetTrigger(HashChargeAttack);

                if (hitPlayer && HunterStats.Instance != null)
                {
                    HunterStats.Instance.TakeDamage(attackDamage * chargeDamageMultiplier, monsterLevel);
                    CombatVFX.SpawnHitSparks(_player.position + Vector3.up * 1.0f, new Color(1f, 0.45f, 0.18f), 8);
                }
                yield return new WaitForSeconds(0.48f);
            }

            _isExecutingAttack = false;
            _activeAttackRoutine = null;
        }

        private void SetLocomotionAnim(bool isWalking, bool isCharging)
        {
            if (_animator == null) return;
            _animator.SetBool(HashIsWalking, isWalking);
            _animator.SetBool(HashIsCharging, isCharging);
        }

        private bool SnapToTerrain(out bool hitBarrier)
        {
            Vector3 p = WorldHeightField.ClampEnemyPosition(transform.position, _spawnPos, out hitBarrier);
            transform.position = p;
            return hitBarrier;
        }

        private void UpdateOverheadBar()
        {
            if (_hudRoot == null) return;
            if (_cam == null) _cam = Camera.main;

            float dist = _player != null ? Vector3.Distance(transform.position, _player.position) : 0f;
            bool damaged = _health.currentHealth < _health.maxHealth * 0.999f;
            bool show = !_health.IsDead && dist <= hudVisibleDistance && (alwaysShowLevelAndBarWhenNear || damaged);
            if (_hudRoot.activeSelf != show)
                _hudRoot.SetActive(show);

            if (show)
            {
                if (_cam != null)
                {
                    Vector3 lookDir = _hudRoot.transform.position - _cam.transform.position;
                    if (lookDir.sqrMagnitude > 0.001f)
                        _hudRoot.transform.rotation = Quaternion.LookRotation(lookDir);
                }
                if (_hpFill != null)
                {
                    float ratio = Mathf.Clamp01(_health.currentHealth / Mathf.Max(1f, _health.maxHealth));
                    _hpFill.fillAmount = ratio;
                    _hpFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
                }
            }
        }

        private static Sprite GetSolidWhiteSprite()
        {
            if (_solidWhiteSprite != null) return _solidWhiteSprite;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            _solidWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100f);
            return _solidWhiteSprite;
        }

        private void BuildOverheadHealthBar()
        {
            Sprite whiteSprite = GetSolidWhiteSprite();
            if (_cachedHudFont == null)
            {
                _cachedHudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_cachedHudFont == null) _cachedHudFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            _hudRoot = new GameObject("BoarOverheadHP");
            _hudRoot.transform.SetParent(transform, false);
            _hudRoot.transform.localPosition = new Vector3(0f, nameplateHeight, 0f);
            // High-DPI crisp world-space billboard scale
            _hudRoot.transform.localScale = Vector3.one * 0.0035f;

            var canvas = _hudRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;
            _hudRoot.GetComponent<RectTransform>().sizeDelta = new Vector2(520, 110);

            // Level + Name Overhead Label
            var lblObj = new GameObject("LevelAndNameLabel");
            lblObj.transform.SetParent(_hudRoot.transform, false);
            var lblRect = lblObj.AddComponent<RectTransform>();
            lblRect.anchoredPosition = new Vector2(0f, 24f);
            lblRect.sizeDelta = new Vector2(520f, 48f);
            _levelTitleLabel = lblObj.AddComponent<Text>();
            _levelTitleLabel.font = _cachedHudFont;
            _levelTitleLabel.fontSize = 31;
            _levelTitleLabel.fontStyle = FontStyle.Bold;
            _levelTitleLabel.alignment = TextAnchor.MiddleCenter;
            _levelTitleLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            var shadow = lblObj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.88f);
            shadow.effectDistance = new Vector2(2f, -2f);

            // Sleek Framed HP Bar Background
            var borderObj = new GameObject("HPBorder");
            borderObj.transform.SetParent(_hudRoot.transform, false);
            var borderRect = borderObj.AddComponent<RectTransform>();
            borderRect.anchoredPosition = new Vector2(0f, -12f);
            borderRect.sizeDelta = new Vector2(364f, 28f);
            var borderImg = borderObj.AddComponent<Image>();
            borderImg.sprite = whiteSprite;
            borderImg.color = new Color(0.03f, 0.04f, 0.06f, 0.92f);

            var bgObj = new GameObject("HPBg");
            bgObj.transform.SetParent(borderObj.transform, false);
            var bgRect = bgObj.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = new Vector2(3f, 3f);
            bgRect.offsetMax = new Vector2(-3f, -3f);
            var bgImg = bgObj.AddComponent<Image>();
            bgImg.sprite = whiteSprite;
            bgImg.color = new Color(0.14f, 0.12f, 0.15f, 0.92f);

            var fillObj = new GameObject("HPFill");
            fillObj.transform.SetParent(bgObj.transform, false);
            var fRect = fillObj.AddComponent<RectTransform>();
            fRect.anchorMin = Vector2.zero;
            fRect.anchorMax = Vector2.one;
            fRect.offsetMin = Vector2.zero;
            fRect.offsetMax = Vector2.zero;
            _hpFill = fillObj.AddComponent<Image>();
            _hpFill.sprite = whiteSprite;
            _hpFill.color = new Color(0.88f, 0.21f, 0.18f, 1f);
            _hpFill.type = Image.Type.Filled;
            _hpFill.fillMethod = Image.FillMethod.Horizontal;
            _hpFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _hpFill.fillAmount = 1f;

            RefreshOverheadLabelText();
            _hudRoot.SetActive(false);
        }
    }
}
