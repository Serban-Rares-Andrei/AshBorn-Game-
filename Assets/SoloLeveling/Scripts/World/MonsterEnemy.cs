using SoloLeveling.Audio;
using SoloLeveling.Combat;
using SoloLeveling.Core;
using SoloLeveling.Inventory;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace SoloLeveling.World
{
    public class MonsterEnemy : MonoBehaviour, IDamageable
    {
        public static MonsterEnemy ActiveBoss { get; private set; }
        public static MonsterEnemy LastDamagedEnemy { get; private set; }
        public static float LastDamagedTime { get; private set; }

        public string monsterName = "Templar Vanguard";
        public string weaponTag = "MAUL  5.80 kg";
        public string rankLabel = "[E-RANK]";
        public Color rankColor = Color.white;
        public int rankTier = 1;
        public int monsterLevel = 1;
        public float enemyArmor = 0f;
        public EnemyRankCategory rankCategory = EnemyRankCategory.Normal;
        public string bossUniqueKey = "";
        public bool isUltimateBoss = false;

        public float maxHP = 105f;
        public float currentHP = 105f;
        public float maxStagger = 100f;
        public float currentStagger = 100f;

        public float attackDamage = 13f;
        public float heavyAttackDamage = 26f;
        public float xpReward = 20f;
        public long essenceReward = 7;
        public float moveSpeed = 3.6f;
        public float aggroRange = 19f;
        public float leashRange = 32f;
        public float attackRange = 2.4f;
        public float nameplateHeight = 2.35f;

        public System.Action<MonsterEnemy> onDefeated;

        private Transform _player;
        private Camera _cam;
        private Vector3 _spawnPos;
        private float _attackCd;
        private float _bossSkillCd = 5.5f;
        private float _wanderPhase;
        private float _provokedChaseTimer;
        private bool _isReturningToSpawn;
        private bool _spawnedInSafeZone;
        private bool _isDead;
        private CharacterRigAnimator _rig;

        private GameObject _hudRoot;
        private Image _hpFill;

        public void Configure(
            string mName,
            string wTag,
            string rLabel,
            Color rCol,
            int tier,
            bool boss,
            float hp,
            float dmg,
            float xp,
            long essence,
            float speed,
            float barHeight,
            int resolvedLevel = 0,
            EnemyRankCategory category = EnemyRankCategory.Normal)
        {
            var cfg = GameBalanceConfig.Instance;
            monsterName = mName;
            weaponTag = wTag;
            rankLabel = rLabel;
            rankColor = rCol;
            rankTier = tier;
            isUltimateBoss = boss;
            rankCategory = boss ? EnemyRankCategory.Boss : category;
            monsterLevel = resolvedLevel > 0 ? resolvedLevel : Mathf.Max(1, tier * 2);

            maxHP = hp;
            currentHP = hp;
            enemyArmor = cfg.GetEnemyArmor(monsterLevel, rankCategory);
            maxStagger = (rankCategory == EnemyRankCategory.Boss ? 220f : (rankCategory == EnemyRankCategory.Elite ? 140f : 90f)) + monsterLevel * 12f;
            currentStagger = maxStagger;
            attackDamage = dmg;
            heavyAttackDamage = boss ? cfg.GetEnemyBaseDamage(monsterLevel, EnemyRankCategory.Boss, isHeavyAttack: true) : dmg * 1.4f;
            xpReward = xp;
            essenceReward = essence;
            moveSpeed = speed * cfg.GetEnemyMoveSpeedMultiplier(monsterLevel);
            nameplateHeight = barHeight;
            if (boss && string.IsNullOrEmpty(bossUniqueKey))
                bossUniqueKey = "arena_horned_sovereign";

            if (boss) ActiveBoss = this;
            _rig = GetComponentInChildren<CharacterRigAnimator>();
            BuildMinimalOverheadBar();
        }

        private void Start()
        {
            _spawnPos = transform.position;
            _wanderPhase = Random.Range(0f, 100f);
            _cam = Camera.main;
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
            SnapToTerrain(out _);
            _spawnPos = transform.position;
            _spawnedInSafeZone = WorldHeightField.IsInSpawnSafeZoneOrBridge(_spawnPos);
        }

        private void OnEnable()
        {
            if (isUltimateBoss && currentHP > 0f) ActiveBoss = this;
        }

        private void OnDisable()
        {
            if (ActiveBoss == this) ActiveBoss = null;
            if (LastDamagedEnemy == this) LastDamagedEnemy = null;
        }

        private void OnDestroy()
        {
            if (ActiveBoss == this) ActiveBoss = null;
            if (LastDamagedEnemy == this) LastDamagedEnemy = null;
        }

        private void Update()
        {
            if (_isDead) return;
            if (_cam == null) _cam = Camera.main;
            if (_player == null) return;

            if (currentStagger < maxStagger)
            {
                currentStagger = Mathf.Min(maxStagger, currentStagger + 8f * Time.deltaTime);
            }

            float dist = Vector3.Distance(transform.position, _player.position);

            if (_hudRoot != null && _cam != null)
            {
                bool showOverhead = dist <= 26f && currentHP < maxHP * 0.999f;
                _hudRoot.SetActive(showOverhead);
                if (showOverhead)
                {
                    _hudRoot.transform.rotation = Quaternion.LookRotation(_hudRoot.transform.position - _cam.transform.position);
                }
            }

            if (_attackCd > 0f) _attackCd -= Time.deltaTime;
            if (_provokedChaseTimer > 0f) _provokedChaseTimer -= Time.deltaTime;

            bool isProvoked = _provokedChaseTimer > 0f;
            float effectiveLeash = isProvoked ? Mathf.Max(leashRange + 26f, 62f) : leashRange;

            bool playerInSafeZone = !_spawnedInSafeZone && WorldHeightField.IsInSpawnSafeZoneOrBridge(_player.position);
            float homeDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_spawnPos.x, _spawnPos.z));

            if (!_isReturningToSpawn && (playerInSafeZone || homeDist > effectiveLeash))
            {
                if (homeDist > 2.5f)
                {
                    StartLeashReset();
                    return;
                }
            }

            if (_isReturningToSpawn)
            {
                if (!playerInSafeZone && (dist <= aggroRange || isProvoked) && homeDist <= effectiveLeash - 2.0f)
                {
                    _isReturningToSpawn = false;
                }
                else
                {
                    UpdateLeashReturn();
                    return;
                }
            }

            if (!playerInSafeZone && (dist <= aggroRange || isProvoked))
            {
                Vector3 dir = _player.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 8.5f * Time.deltaTime);
                }

                var cfg = GameBalanceConfig.Instance;
                float cdMult = cfg.GetEnemyAttackCooldownMultiplier(monsterLevel, rankCategory);

                if (isUltimateBoss)
                {
                    _bossSkillCd -= Time.deltaTime;
                    if (_bossSkillCd <= 0f && dist <= 9.5f)
                    {
                        _bossSkillCd = 6.0f * cdMult;
                        PerformBossShockwaveSlam(dist);
                    }
                }

                if (dist > attackRange)
                {
                    transform.position += dir.normalized * moveSpeed * Time.deltaTime;
                    if (SnapToTerrain(out bool hitBarrier) && hitBarrier)
                    {
                        StartLeashReset();
                        return;
                    }
                }
                else if (_attackCd <= 0f)
                {
                    _attackCd = (isUltimateBoss ? 1.60f : 1.80f) * cdMult;
                    if (_rig != null) _rig.TriggerAttack(Random.Range(0, 3), WeaponType.Melee, 0.45f);
                    if (HunterStats.Instance != null)
                    {
                        HunterStats.Instance.TakeDamage(attackDamage, monsterLevel, false);
                    }
                }
            }
            else
            {
                Vector3 patrolTarget = _spawnPos + new Vector3(
                    Mathf.Sin(Time.time * 0.55f + _wanderPhase) * 3.0f,
                    0f,
                    Mathf.Cos(Time.time * 0.48f + _wanderPhase) * 3.0f);
                patrolTarget = WorldHeightField.ClampEnemyPosition(patrolTarget, _spawnPos, out _);
                Vector3 toPatrol = patrolTarget - transform.position;
                toPatrol.y = 0f;
                if (toPatrol.magnitude > 0.6f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPatrol), 4f * Time.deltaTime);
                    transform.position += toPatrol.normalized * (moveSpeed * 0.40f) * Time.deltaTime;
                    SnapToTerrain(out _);
                }
            }
        }

        private void StartLeashReset()
        {
            _isReturningToSpawn = true;
        }

        private void UpdateLeashReturn()
        {
            Vector3 toHome = _spawnPos - transform.position;
            toHome.y = 0f;
            if (toHome.magnitude <= 1.25f)
            {
                _isReturningToSpawn = false;
                _provokedChaseTimer = 0f;
                currentHP = maxHP;
                currentStagger = maxStagger;
                _attackCd = 0.4f;
                _bossSkillCd = 5.5f;
                if (_hpFill != null) _hpFill.fillAmount = 1f;
                return;
            }

            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toHome.normalized), 6.5f * Time.deltaTime);
            transform.position += toHome.normalized * (moveSpeed * 1.15f * Time.deltaTime);
            SnapToTerrain(out _);
        }

        private void PerformBossShockwaveSlam(float playerDist)
        {
            if (_rig != null) _rig.TriggerAttack(2, WeaponType.Melee, 0.52f);
            CombatVFX.SpawnShockwaveRing(transform.position, new Color(0.95f, 0.45f, 0.20f), 11f, 0.45f);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("crit", 0.05f);

            if (playerDist <= 5.6f && HunterStats.Instance != null)
            {
                HunterStats.Instance.TakeDamage(heavyAttackDamage, monsterLevel, isBossHeavyAttack: true);
            }
        }

        private bool SnapToTerrain(out bool hitBarrier)
        {
            Vector3 p = WorldHeightField.ClampEnemyPosition(transform.position, _spawnPos, out hitBarrier);
            transform.position = p;
            return hitBarrier;
        }

        public void TakeHit(float damage, bool isCrit, Vector3 hitPoint, WeaponType weapon)
        {
            if (_isDead || damage <= 0f) return;

            float staggerMult = 1f;
            if (HunterStats.Instance != null)
            {
                float hpRatio = maxHP > 0f ? currentHP / maxHP : 1f;
                damage = HunterStats.Instance.ProcessDarkRootOutgoingHit(damage, hpRatio, isCrit, weapon, isUltimateBoss, out staggerMult);
            }

            float armorPen = 0f;
            var debuff = EnemyStatusDebuff.Find(this);
            if (debuff != null)
                armorPen = debuff.GetArmorPenetrationFraction();

            float enemyDr = GameBalanceConfig.Instance.GetEnemyArmorDamageReduction(enemyArmor, Mathf.Max(1, monsterLevel), armorPen);
            float finalDamage = Mathf.Max(0.5f, damage * (1f - enemyDr));

            LastDamagedEnemy = this;
            LastDamagedTime = Time.unscaledTime;
            if (!EnemyStatusDebuff.IsStatusTickContext)
                _provokedChaseTimer = 14f;

            currentHP = Mathf.Max(0f, currentHP - finalDamage);
            currentStagger = Mathf.Max(0f, currentStagger - (isCrit ? 28f : 15f) * staggerMult);

            if (_rig != null) _rig.TriggerHitRecoil(0.20f);
            if (_player != null && !isUltimateBoss)
            {
                Vector3 push = (transform.position - _player.position);
                push.y = 0f;
                if (push.sqrMagnitude > 0.01f)
                {
                    transform.position += push.normalized * (isCrit ? 0.30f : 0.16f);
                    SnapToTerrain(out _);
                }
            }

            if (currentStagger <= 0.1f && currentHP > 0f)
            {
                currentStagger = maxStagger;
                _attackCd = 2.0f;
                FloatingTextManager.SpawnText(transform.position + Vector3.up * (nameplateHeight + 0.3f), "STAGGERED!", new Color(1f, 0.82f, 0.28f), 28);
            }

            if (_hpFill != null)
            {
                _hpFill.fillAmount = Mathf.Clamp01(currentHP / Mathf.Max(1f, maxHP));
            }

            FloatingTextManager.SpawnDamage(hitPoint + Vector3.up * 0.3f, finalDamage, isCrit);

            if (currentHP <= 0f)
            {
                Die();
            }
        }

        private void Die()
        {
            if (_isDead) return;
            _isDead = true;

            int adjustedXp = Mathf.RoundToInt(xpReward);
            if (HunterStats.Instance != null)
            {
                var stats = HunterStats.Instance;
                adjustedXp = stats.ComputeAdjustedMonsterXp(Mathf.RoundToInt(xpReward), monsterLevel, bossUniqueKey);
                float xpMult = stats.Balance.GetLevelDifferenceXpMultiplier(stats.level, monsterLevel);

                stats.monstersDefeated++;
                if (adjustedXp > 0) stats.AddXP(adjustedXp, 0);
                if (essenceReward > 0 && xpMult > 0.01f)
                {
                    stats.AddEssence(System.Math.Max(1L, (long)Mathf.Round(essenceReward * Mathf.Clamp01(xpMult))));
                }
                stats.NotifyEnemyKillHarvest(transform.position, monsterLevel, rankCategory);

                if (isUltimateBoss)
                {
                    stats.MarkBossSlainInCurrentTier(bossUniqueKey);
                    stats.AdvanceWorldTier(monsterName);
                }
            }

            CombatVFX.SpawnHitSparks(transform.position + Vector3.up * 1.2f, new Color(1f, 0.80f, 0.35f), isUltimateBoss ? 18 : 9);
            string xpLabel = adjustedXp > 0 ? $"+{adjustedXp} XP" : "+0 XP (Trivial)";
            Color xpCol = adjustedXp > 0 ? new Color(0.35f, 0.92f, 0.90f) : new Color(0.58f, 0.60f, 0.65f);
            FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.0f, xpLabel, xpCol, adjustedXp > 0 ? 26 : 20);

            WorldLootDrop.SpawnMonsterLoot("templar", Mathf.Max(1, monsterLevel), rankCategory, transform.position + Vector3.up * 0.45f);

            onDefeated?.Invoke(this);
            Destroy(gameObject);
        }

        private void BuildMinimalOverheadBar()
        {
            _hudRoot = new GameObject("MinimalOverheadHP");
            _hudRoot.transform.SetParent(transform, false);
            _hudRoot.transform.localPosition = new Vector3(0f, nameplateHeight, 0f);
            _hudRoot.transform.localScale = Vector3.one * 0.0075f;

            var canvas = _hudRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            _hudRoot.GetComponent<RectTransform>().sizeDelta = new Vector2(180, 24);

            var bgObj = new GameObject("HPBg");
            bgObj.transform.SetParent(_hudRoot.transform, false);
            var bgRect = bgObj.AddComponent<RectTransform>();
            bgRect.sizeDelta = new Vector2(150, 9);
            bgObj.AddComponent<Image>().color = new Color(0.08f, 0.08f, 0.10f, 0.82f);

            var fillObj = new GameObject("HPFill");
            fillObj.transform.SetParent(bgObj.transform, false);
            var fRect = fillObj.AddComponent<RectTransform>();
            fRect.anchorMin = Vector2.zero;
            fRect.anchorMax = Vector2.one;
            fRect.offsetMin = new Vector2(1, 1);
            fRect.offsetMax = new Vector2(-1, -1);
            _hpFill = fillObj.AddComponent<Image>();
            _hpFill.color = new Color(0.84f, 0.24f, 0.22f);
            _hpFill.type = Image.Type.Filled;
            _hpFill.fillMethod = Image.FillMethod.Horizontal;
        }
    }
}
