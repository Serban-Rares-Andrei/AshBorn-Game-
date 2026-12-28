using System;
using System.Collections.Generic;
using SoloLeveling.Inventory;
using UnityEngine;

namespace SoloLeveling.Core
{
    public enum WeaponType
    {
        Melee = 0,
        Bow = 1,
        Shuriken = 2
    }

    public enum HeroClassType
    {
        Knight = 0,
        Archer = 1,
        Ninja = 2
    }

    public class HunterStats : MonoBehaviour
    {
        public static HunterStats Instance { get; private set; }

        [Header("Centralized Balance Reference (Auto-loaded if empty)")]
        public GameBalanceConfig balanceOverride;

        [Header("Progression (Hardcore Solo Leveling Curve)")]
        public int level = 25;
        public float currentXP = 0f;
        public float xpToNextLevel = 180f;
        public int availableStatPoints = 100;
        public int totalSkillPointsEarned = 99;
        public bool infiniteSkillPointsForTesting = true;
        public bool infiniteHealthForTesting = true;
        public bool enableTestDamageOverride = true;
        public float testDamageOverride = 420f;
        public long essenceStones = 0;
        public int worldTier = 1;

        [Header("Core Attributes (Start Weak at 1)")]
        public int strength = 25;     // Global Attack Damage (primary for Melee, boosts all weapons)
        public int dexterity = 25;    // Evasion / Incoming Hit Miss chance (soft-capped)
        public int agility = 25;      // Move speed, crit chance, Shuriken
        public int vitality = 25;     // Max HP & physical armor
        public int perception = 25;   // Bow damage & crit multiplier
        public int intelligence = 25; // Skill / Shockwave power & MP
        public int arcana = 25;       // Max Mana capacity & Mana regeneration

        [Header("Vitals")]
        public float currentHP = 50f;
        public float maxHP = 50f;
        public float currentMP = 21f;
        public float maxMP = 21f;

        [Header("Training Mastery")]
        public int dummyHits = 0;
        public int archeryScore = 0;
        public int shurikenScore = 0;
        public int appleBestRound = 0;
        public int appleTotalHits = 0;
        public int parryBestRound = 0;
        public int parryTotalCount = 0;
        public int monstersDefeated = 0;

        public WeaponType activeWeapon = WeaponType.Melee;
        public HeroClassType selectedClass = HeroClassType.Knight;

        public event Action OnStatsChanged;
        public event Action<int, string> OnLevelUp;
        public event Action<string> OnSystemMessage;
        public event Action OnPlayerRespawned;
        public event Action<float> OnPlayerDamaged;
        public event Action<HeroClassType> OnHeroClassSelected;

        private float _outOfCombatTimer = 20f;
        private float _secondWindCdTimer;
        private float _onKillSpeedTimer;
        private float _bloodLeechCdTimer;
        private float _lifestealProcCdTimer;
        private float _hitMpRestoreCdTimer;
        private float _parryHealCdTimer;
        private float _bulwarkMitigationTimer;
        private int _vanguardBannerStacks;
        private float _vanguardBannerTimer;
        private int _vanguardHitCounter;
        private float _lifetimeTrainingXpEarned;
        private float _flaskRefillKillPoints;

        // Capped training attribute bonuses tracked separately so class selection never wipes or double-stacks them
        private int _trainingBonusStr;
        private int _trainingBonusDex;
        private int _trainingBonusAgi;
        private int _trainingBonusPer;

        private readonly Dictionary<HeroClassType, HashSet<string>> _unlockedSkillsPerClass =
            new Dictionary<HeroClassType, HashSet<string>>();
        private readonly HashSet<string> _slainBossKeysThisTier = new HashSet<string>();
        private readonly HashSet<string> _claimedFirstKillBossKeys = new HashSet<string>();

        private SkillBonusSummary _activeSkillBonuses = SkillTreeCatalog.ComputeBonuses(HeroClassType.Knight, null);
        private EquipmentBonusSummary _equipBonuses = EquipmentBonusSummary.Identity;

        public GameBalanceConfig Balance => balanceOverride != null ? balanceOverride : GameBalanceConfig.Instance;
        public SkillBonusSummary SkillBonuses => _activeSkillBonuses;
        public EquipmentBonusSummary EquipBonuses => _equipBonuses;

        public bool IsDebugInfiniteHealthActive => infiniteHealthForTesting && Balance.allowDebugInfiniteHealth;
        public bool IsDebugInfiniteSkillPointsActive => infiniteSkillPointsForTesting && Balance.allowDebugInfiniteSkillPoints;
        public bool IsInCombat => _outOfCombatTimer < Balance.outOfCombatRegenDelay;

        public int EffectiveStrength => Mathf.Max(1, strength + _trainingBonusStr + _equipBonuses.bonusStrength);
        public int EffectiveDexterity => Mathf.Max(1, dexterity + _trainingBonusDex + _equipBonuses.bonusDexterity);
        public int EffectiveVitality => Mathf.Max(1, vitality + _equipBonuses.bonusVitality);
        public int EffectiveAgility => Mathf.Max(1, agility + _trainingBonusAgi + _equipBonuses.bonusAgility);
        public int EffectivePerception => Mathf.Max(1, perception + _trainingBonusPer + _equipBonuses.bonusPerception);
        public int EffectiveIntelligence => Mathf.Max(1, intelligence + _equipBonuses.bonusIntelligence);
        public int EffectiveArcana => Mathf.Max(1, arcana + _equipBonuses.bonusArcana);

        public int AvailableSkillPoints => IsDebugInfiniteSkillPointsActive
            ? 999
            : Mathf.Max(0, totalSkillPointsEarned - GetSpentSkillPoints(selectedClass));

        public bool IsDarkSkillContext { get; set; }
        public float ExtraSituationalHitBonus { get; set; }
        public bool IsLowHpFrenzyActive =>
            _activeSkillBonuses.lowHpThreshold > 0f && maxHP > 0f && (currentHP / maxHP) <= _activeSkillBonuses.lowHpThreshold;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Enforce safe runtime defaults even if an old scene serialized debug testing flags or old Lv.1 XP values
            if (!Balance.allowDebugInfiniteHealth)
                infiniteHealthForTesting = false;
            if (!Balance.allowDebugInfiniteSkillPoints)
                infiniteSkillPointsForTesting = false;

            level = Mathf.Clamp(level, 1, Balance.maxPlayerLevel);
            if (level == 1)
            {
                totalSkillPointsEarned = Balance.startingSkillPoints;
            }
            xpToNextLevel = Balance.GetXpRequiredForLevel(level);

            if (GetComponent<InventoryManager>() == null)
            {
                gameObject.AddComponent<InventoryManager>();
            }
            RefreshSkillBonuses();
            RecalculateVitals(true);
        }

        public void SetEquipmentBonuses(EquipmentBonusSummary summary)
        {
            _equipBonuses = summary;
            RecalculateVitals(false);
        }

        public void ResetTransientCombatBuffs()
        {
            _onKillSpeedTimer = 0f;
            _bulwarkMitigationTimer = 0f;
            _vanguardBannerStacks = 0;
            _vanguardBannerTimer = 0f;
            _vanguardHitCounter = 0;
            IsDarkSkillContext = false;
            ExtraSituationalHitBonus = 0f;
        }

        public string GetRank()
        {
            if (level >= 24) return "MONARCH";
            if (level >= 20) return "NATIONAL";
            if (level >= 16) return "S-RANK";
            if (level >= 12) return "A-RANK";
            if (level >= 8) return "B-RANK";
            if (level >= 5) return "C-RANK";
            if (level >= 3) return "D-RANK";
            return "E-RANK";
        }

        public Color GetRankColor()
        {
            if (level >= 24) return new Color(0.76f, 0.52f, 0.98f);
            if (level >= 20) return new Color(0.96f, 0.80f, 0.35f);
            if (level >= 16) return new Color(0.92f, 0.34f, 0.30f);
            if (level >= 12) return new Color(0.92f, 0.58f, 0.26f);
            if (level >= 8) return new Color(0.42f, 0.78f, 0.95f);
            if (level >= 5) return new Color(0.48f, 0.84f, 0.56f);
            if (level >= 3) return new Color(0.78f, 0.82f, 0.86f);
            return new Color(0.68f, 0.66f, 0.62f);
        }

        private float GetLowHpAdditiveBonus()
        {
            return IsLowHpFrenzyActive ? _activeSkillBonuses.lowHpDamageBonus : 0f;
        }

        private float GetBannerAdditiveBonus()
        {
            return (_activeSkillBonuses.knightVanguardBanner && _vanguardBannerTimer > 0f && _vanguardBannerStacks > 0)
                ? (_vanguardBannerStacks * 0.03f)
                : 0f;
        }

        public void ActivateBulwarkMitigation(float duration = 2.5f)
        {
            _bulwarkMitigationTimer = Mathf.Max(_bulwarkMitigationTimer, duration);
        }

        public bool CanTriggerParryHeal()
        {
            if (_parryHealCdTimer > 0f) return false;
            _parryHealCdTimer = Balance.parryHealInternalCooldown;
            return true;
        }

        public float GetEffectiveMpCost(float baseCost)
        {
            if (baseCost <= 0f) return 0f;
            float netMod = 1f - Mathf.Clamp(_activeSkillBonuses.mpCostReduction, 0f, 0.35f) + Mathf.Max(0f, _activeSkillBonuses.mpCostPenaltyMult);
            return Mathf.Max(1f, baseCost * Mathf.Clamp(netMod, 0.60f, 1.80f));
        }

        /// <summary>
        /// Soft-capped Cooldown Reduction % combining skill tree node CDR% and any flat item CDR%.
        /// </summary>
        public float GetEffectiveCooldownReduction(float rawSkillCdrPct)
        {
            var cfg = Balance;
            return GameBalanceConfig.ApplySoftCap(Mathf.Max(0f, rawSkillCdrPct), cfg.cdrSoftCap, cfg.cdrHardCap);
        }

        /// <summary>
        /// Soft-capped Attack Speed multiplier across equipment and Low-HP frenzy.
        /// </summary>
        public float GetEffectiveAttackSpeedMultiplier()
        {
            var cfg = Balance;
            float frenzyBonus = IsLowHpFrenzyActive ? _activeSkillBonuses.lowHpSpeedBonus : 0f;
            float rawMult = Mathf.Max(0.70f, _equipBonuses.attackSpeedMult + frenzyBonus);
            return GameBalanceConfig.ApplySoftCap(rawMult, cfg.attackSpeedSoftCap, cfg.attackSpeedHardCap);
        }

        // =====================================================================
        // NORMALIZED DAMAGE & DEFENSIVE FORMULAS
        // StatFinal = (StatBaza + SumaFlat) * (1 + SumaAdditivePct) * MultiplicatorCapped
        // =====================================================================

        public float GetMeleeDamage()
        {
            if (enableTestDamageOverride && testDamageOverride > 0f) return testDamageOverride;
            var cfg = Balance;
            float masteryCap = cfg.maxTrainingMasteryFlatDamage;
            float baseAndFlat = cfg.baseMeleeDamage
                              + EffectiveStrength * cfg.meleeStrScale
                              + EffectiveAgility * cfg.meleeAgiScale
                              + Mathf.Min(dummyHits * 0.015f, masteryCap)
                              + _activeSkillBonuses.flatMeleeDamage
                              + _equipBonuses.flatMeleeDamage
                              + _equipBonuses.flatAllDamage;

            float additivePct = (_activeSkillBonuses.meleeDamageMult - 1f)
                              + (_activeSkillBonuses.allDamageMult - 1f)
                              + (_equipBonuses.allDamageMult - 1f)
                              + GetLowHpAdditiveBonus()
                              + GetBannerAdditiveBonus();

            return cfg.ComputeNormalizedDamage(baseAndFlat, additivePct, 1f);
        }

        public float GetBowDamage()
        {
            if (enableTestDamageOverride && testDamageOverride > 0f) return testDamageOverride;
            var cfg = Balance;
            float masteryCap = cfg.maxTrainingMasteryFlatDamage;
            float baseAndFlat = cfg.baseBowDamage
                              + EffectivePerception * cfg.bowPerScale
                              + EffectiveStrength * cfg.bowStrScale
                              + EffectiveAgility * cfg.bowAgiScale
                              + Mathf.Min(archeryScore * 0.03f, masteryCap)
                              + _activeSkillBonuses.flatBowDamage
                              + _equipBonuses.flatBowDamage
                              + _equipBonuses.flatAllDamage;

            float additivePct = (_activeSkillBonuses.bowDamageMult - 1f)
                              + (_activeSkillBonuses.allDamageMult - 1f)
                              + (_equipBonuses.allDamageMult - 1f)
                              + GetLowHpAdditiveBonus();

            return cfg.ComputeNormalizedDamage(baseAndFlat, additivePct, 1f);
        }

        public float GetShurikenDamage()
        {
            if (enableTestDamageOverride && testDamageOverride > 0f) return testDamageOverride;
            var cfg = Balance;
            float masteryCap = cfg.maxTrainingMasteryFlatDamage;
            float baseAndFlat = cfg.baseShurikenDamage
                              + EffectiveAgility * cfg.shurikenAgiScale
                              + EffectivePerception * cfg.shurikenPerScale
                              + EffectiveStrength * cfg.shurikenStrScale
                              + Mathf.Min(shurikenScore * 0.025f, masteryCap)
                              + _activeSkillBonuses.flatShurikenDamage
                              + _equipBonuses.flatShurikenDamage
                              + _equipBonuses.flatAllDamage;

            float additivePct = (_activeSkillBonuses.shurikenDamageMult - 1f)
                              + (_activeSkillBonuses.allDamageMult - 1f)
                              + (_equipBonuses.allDamageMult - 1f)
                              + GetLowHpAdditiveBonus();

            return cfg.ComputeNormalizedDamage(baseAndFlat, additivePct, 1f);
        }

        public float GetDefense()
        {
            var cfg = Balance;
            float rawArmor = (EffectiveVitality - 1) * cfg.armorPerVitality
                           + _activeSkillBonuses.flatDefense
                           + _equipBonuses.flatDefense;
            float afterPenalty = rawArmor * Mathf.Clamp01(1f - _activeSkillBonuses.armorPenaltyMult);
            return Mathf.Max(0f, afterPenalty);
        }

        public float GetArmorDamageReduction(int attackerLevel = 0)
        {
            int refLvl = attackerLevel > 0 ? attackerLevel : level;
            return Balance.GetPlayerArmorDamageReduction(GetDefense(), refLvl);
        }

        public float GetEvasionChance()
        {
            var cfg = Balance;
            int bonusDex = Mathf.Max(0, EffectiveDexterity - 1);
            float raw = 0.16f * (bonusDex / (bonusDex + 45f)) + _equipBonuses.flatEvasionChance;
            return Mathf.Clamp(GameBalanceConfig.ApplySoftCap(raw, cfg.evasionSoftCap, cfg.evasionHardCap), 0f, cfg.evasionHardCap);
        }

        public float GetMoveSpeed()
        {
            var cfg = Balance;
            float killBonus = _onKillSpeedTimer > 0f ? _activeSkillBonuses.onKillMoveSpeedBonus : 0f;
            float agiBonusPct = Mathf.Max(0, EffectiveAgility - 1) * cfg.moveSpeedPctPerAgility;
            float rawBonusPct = agiBonusPct
                              + (_activeSkillBonuses.moveSpeedMult - 1f)
                              + (_equipBonuses.moveSpeedMult - 1f)
                              + killBonus;

            float cappedBonusPct = rawBonusPct >= 0f
                ? GameBalanceConfig.ApplySoftCap(rawBonusPct, cfg.moveSpeedBonusSoftCap, cfg.moveSpeedBonusHardCap)
                : Mathf.Max(-0.35f, rawBonusPct);

            return Mathf.Max(3.2f, cfg.baseMoveSpeed * (1f + cappedBonusPct));
        }

        public float GetCritChance()
        {
            var cfg = Balance;
            float raw = cfg.baseCritChance
                      + Mathf.Max(0, EffectiveAgility - 1) * cfg.critChancePerAgility
                      + Mathf.Max(0, EffectivePerception - 1) * cfg.critChancePerPerception
                      + _activeSkillBonuses.flatCritChance
                      + _equipBonuses.flatCritChance;
            return Mathf.Clamp(GameBalanceConfig.ApplySoftCap(raw, cfg.critChanceSoftCap, cfg.critChanceHardCap), cfg.baseCritChance, cfg.critChanceHardCap);
        }

        public float GetCritMultiplier()
        {
            var cfg = Balance;
            float raw = cfg.baseCritMultiplier
                      + Mathf.Max(0, EffectivePerception - 1) * cfg.critMultPerPerception
                      + _activeSkillBonuses.flatCritMult
                      + _equipBonuses.flatCritMult;
            return Mathf.Clamp(GameBalanceConfig.ApplySoftCap(raw, cfg.critMultSoftCap, cfg.critMultHardCap), cfg.baseCritMultiplier, cfg.critMultHardCap);
        }

        public float GetEffectiveLifestealPercent(bool includeChargedDarkBonus = false)
        {
            var cfg = Balance;
            float raw = _activeSkillBonuses.lifestealPercent
                      + _equipBonuses.lifestealPercent
                      + (includeChargedDarkBonus ? _activeSkillBonuses.lifestealChargedBonus : 0f);
            if (raw <= 0f) return 0f;
            return Mathf.Clamp(GameBalanceConfig.ApplySoftCap(raw, cfg.lifestealSoftCap, cfg.lifestealHardCap), 0f, cfg.lifestealHardCap);
        }

        public void RecalculateVitals(bool fillToMax = false)
        {
            var cfg = Balance;
            float rawHp = cfg.basePlayerHp
                        + Mathf.Max(0, EffectiveVitality - 1) * cfg.hpPerVitality
                        + Mathf.Max(0, level - 1) * cfg.hpPerLevel
                        + _activeSkillBonuses.flatMaxHp
                        + _equipBonuses.flatMaxHp;

            float rawMp = cfg.basePlayerMp
                        + Mathf.Max(0, EffectiveArcana - 1) * cfg.mpPerArcana
                        + Mathf.Max(0, EffectiveIntelligence - 1) * cfg.mpPerIntelligence
                        + Mathf.Max(0, level - 1) * cfg.mpPerLevel
                        + _activeSkillBonuses.flatMaxMp
                        + _equipBonuses.flatMaxMp;

            maxHP = Mathf.Max(20f, Mathf.Round(rawHp * Mathf.Clamp(1f - _activeSkillBonuses.maxHpPenaltyMult, 0.55f, 1f)));
            maxMP = Mathf.Max(10f, Mathf.Round(rawMp * Mathf.Clamp(1f - _activeSkillBonuses.maxMpPenaltyMult, 0.55f, 1f)));

            if (fillToMax)
            {
                currentHP = maxHP;
                currentMP = maxMP;
            }
            else
            {
                currentHP = Mathf.Clamp(currentHP, 0f, maxHP);
                currentMP = Mathf.Clamp(currentMP, 0f, maxMP);
            }
            OnStatsChanged?.Invoke();
        }

        private void Update()
        {
            var cfg = Balance;
            float dt = Time.deltaTime;
            _outOfCombatTimer += dt;
            if (_secondWindCdTimer > 0f) _secondWindCdTimer -= dt;
            if (_onKillSpeedTimer > 0f) _onKillSpeedTimer -= dt;
            if (_bloodLeechCdTimer > 0f) _bloodLeechCdTimer -= dt;
            if (_lifestealProcCdTimer > 0f) _lifestealProcCdTimer -= dt;
            if (_hitMpRestoreCdTimer > 0f) _hitMpRestoreCdTimer -= dt;
            if (_parryHealCdTimer > 0f) _parryHealCdTimer -= dt;
            if (_bulwarkMitigationTimer > 0f) _bulwarkMitigationTimer -= dt;
            if (_vanguardBannerTimer > 0f)
            {
                _vanguardBannerTimer -= dt;
                if (_vanguardBannerTimer <= 0f) _vanguardBannerStacks = 0;
            }

            // Controlled Mana regeneration
            if (currentMP < maxMP)
            {
                float mpPerSec = ((cfg.baseMpRegen
                                 + EffectiveArcana * cfg.mpRegenPerArcana
                                 + EffectiveIntelligence * cfg.mpRegenPerIntelligence) * _activeSkillBonuses.mpRegenMult
                                 + _equipBonuses.mpRegenBonus) * cfg.globalPlayerSustainMultiplier;
                currentMP = Mathf.Min(maxMP, currentMP + Mathf.Max(0f, mpPerSec) * dt);
            }

            // Strictly limited HP regeneration: only out-of-combat after delay, capped % MaxHP/s
            float regenPenalty = Mathf.Clamp01(1f - _activeSkillBonuses.hpRegenPenaltyMult);
            if (_outOfCombatTimer >= cfg.outOfCombatRegenDelay && currentHP < maxHP && regenPenalty > 0.01f)
            {
                float rawHpPerSec = ((cfg.baseOutOfCombatHpRegen + EffectiveVitality * cfg.hpRegenPerVitality) * _activeSkillBonuses.hpRegenMult
                                    + _equipBonuses.hpRegenBonus) * regenPenalty * cfg.globalPlayerSustainMultiplier;
                float maxAllowedPerSec = maxHP * cfg.maxOutOfCombatHpRegenPctPerSec * cfg.globalPlayerSustainMultiplier;
                float finalHpPerSec = Mathf.Min(Mathf.Max(0f, rawHpPerSec), maxAllowedPerSec);
                currentHP = Mathf.Min(maxHP, currentHP + finalHpPerSec * dt);
            }
            else if (currentHP < maxHP && _equipBonuses.hpRegenBonus > 0f && regenPenalty > 0.01f && cfg.inCombatEquipHpRegenEfficiency > 0f)
            {
                float trickle = _equipBonuses.hpRegenBonus * cfg.inCombatEquipHpRegenEfficiency * regenPenalty * cfg.globalPlayerSustainMultiplier;
                currentHP = Mathf.Min(maxHP, currentHP + trickle * dt);
            }
        }

        // =====================================================================
        // XP PROGRESSION & ANTI-FARMING
        // =====================================================================

        public int ComputeAdjustedMonsterXp(int baseXp, int enemyLevel, string bossUniqueKey = null)
        {
            if (baseXp <= 0) return 0;
            var cfg = Balance;
            if (level >= cfg.maxPlayerLevel) return 0;

            float mult = cfg.GetLevelDifferenceXpMultiplier(level, enemyLevel);
            if (!string.IsNullOrEmpty(bossUniqueKey))
            {
                string tierKey = $"{worldTier}:{bossUniqueKey}";
                if (_slainBossKeysThisTier.Contains(tierKey))
                {
                    mult *= cfg.bossRepeatKillXpMult;
                }
            }
            if (mult <= 0.001f) return 0;
            return Mathf.Max(1, Mathf.RoundToInt(baseXp * mult));
        }

        public void MarkBossSlainInCurrentTier(string bossUniqueKey)
        {
            if (string.IsNullOrEmpty(bossUniqueKey)) return;
            _slainBossKeysThisTier.Add($"{worldTier}:{bossUniqueKey}");
        }

        public bool HasClaimedFirstBossReward(string bossUniqueKey)
        {
            return !string.IsNullOrEmpty(bossUniqueKey) && _claimedFirstKillBossKeys.Contains(bossUniqueKey);
        }

        public void MarkFirstBossRewardClaimed(string bossUniqueKey)
        {
            if (string.IsNullOrEmpty(bossUniqueKey)) return;
            _claimedFirstKillBossKeys.Add(bossUniqueKey);
        }

        public void AdvanceWorldTier(string defeatedBossName)
        {
            worldTier = Mathf.Clamp(worldTier + 1, 1, 6);
            availableStatPoints += 2;
            NotifySystem($"[VICTORY] {defeatedBossName.ToUpperInvariant()} SLAIN! WORLD TIER {worldTier} UNLOCKED (+2 STAT PTS)");
            OnStatsChanged?.Invoke();
        }

        public bool TryGrantTrainingBonusAttribute(string statKey)
        {
            int cap = Balance.maxTrainingBonusPerAttribute;
            if (cap <= 0) return false;

            switch (statKey.ToUpperInvariant())
            {
                case "STR":
                    if (_trainingBonusStr >= cap) return false;
                    _trainingBonusStr++;
                    break;
                case "DEX":
                    if (_trainingBonusDex >= cap) return false;
                    _trainingBonusDex++;
                    break;
                case "AGI":
                    if (_trainingBonusAgi >= cap) return false;
                    _trainingBonusAgi++;
                    break;
                case "PER":
                    if (_trainingBonusPer >= cap) return false;
                    _trainingBonusPer++;
                    break;
                default:
                    return false;
            }
            RecalculateVitals(false);
            return true;
        }

        public float AddTrainingXP(float rawAmount)
        {
            if (rawAmount <= 0f) return 0f;
            float remainingCap = Mathf.Max(0f, Balance.maxLifetimeTrainingXp - _lifetimeTrainingXpEarned);
            if (remainingCap <= 0.05f) return 0f;

            float granted = Mathf.Min(rawAmount, remainingCap);
            _lifetimeTrainingXpEarned += granted;
            AddXP(granted);
            return granted;
        }

        public void AddXP(float amount, int sourceEnemyLevel = 0)
        {
            if (amount <= 0f) return;
            var cfg = Balance;
            if (level >= cfg.maxPlayerLevel)
            {
                currentXP = 0f;
                OnStatsChanged?.Invoke();
                return;
            }

            float finalAmount = sourceEnemyLevel > 0
                ? amount * cfg.GetLevelDifferenceXpMultiplier(level, sourceEnemyLevel)
                : amount;
            if (finalAmount <= 0.01f) return;

            currentXP += finalAmount;
            xpToNextLevel = cfg.GetXpRequiredForLevel(level);
            string oldRank = GetRank();

            int safetyCounter = 0;
            while (currentXP >= xpToNextLevel && level < cfg.maxPlayerLevel && safetyCounter < 50)
            {
                safetyCounter++;
                currentXP -= xpToNextLevel;
                level++;

                int statGain = cfg.statPointsPerLevel
                             + ((cfg.milestoneLevelInterval > 0 && level % cfg.milestoneLevelInterval == 0) ? cfg.milestoneBonusStatPoints : 0);
                int spGain = cfg.skillPointsPerLevel;

                availableStatPoints += statGain;
                totalSkillPointsEarned += spGain;
                xpToNextLevel = cfg.GetXpRequiredForLevel(level);

                if (level >= cfg.maxPlayerLevel)
                {
                    currentXP = 0f;
                }

                bool outOfCombat = !IsInCombat;
                RecalculateVitals(fillToMax: outOfCombat);
                if (!outOfCombat)
                {
                    float partial = cfg.inCombatLevelUpHealPct;
                    currentHP = Mathf.Min(maxHP, currentHP + maxHP * partial);
                    currentMP = Mathf.Min(maxMP, currentMP + maxMP * partial);
                }

                string newRank = GetRank();
                OnLevelUp?.Invoke(level, newRank);

                if (newRank != oldRank)
                {
                    NotifySystem($"RANK ASCENSION  —  {newRank} HUNTER (+{statGain} STAT, +{spGain} SKILL PT)");
                    oldRank = newRank;
                }
                else
                {
                    NotifySystem($"LEVEL {level} AWAKENED  (+{statGain} ATTRIBUTE, +{spGain} SKILL POINT)");
                }
            }

            OnStatsChanged?.Invoke();
        }

        public void AddEssence(long amount)
        {
            essenceStones = Math.Max(0L, essenceStones + amount);
            OnStatsChanged?.Invoke();
        }

        public bool AllocateStat(string statKey)
        {
            if (availableStatPoints <= 0) return false;
            availableStatPoints--;

            float prevMaxHp = maxHP;
            float prevMaxMp = maxMP;

            switch (statKey.ToUpperInvariant())
            {
                case "STR": strength++; break;
                case "DEX": dexterity++; break;
                case "VIT": vitality++; break;
                case "ARC": arcana++; break;
                case "AGI": agility++; break;
                case "PER": perception++; break;
                case "INT": intelligence++; break;
                default:
                    availableStatPoints++;
                    return false;
            }

            RecalculateVitals(false);
            if (maxHP > prevMaxHp) currentHP = Mathf.Min(maxHP, currentHP + (maxHP - prevMaxHp));
            if (maxMP > prevMaxMp) currentMP = Mathf.Min(maxMP, currentMP + (maxMP - prevMaxMp));
            OnStatsChanged?.Invoke();
            return true;
        }

        public void SwitchWeapon(WeaponType type)
        {
            if (activeWeapon == type) return;
            activeWeapon = type;
            OnStatsChanged?.Invoke();
        }

        public void SelectHeroClass(HeroClassType heroClass)
        {
            selectedClass = heroClass;
            ResetTransientCombatBuffs();

            switch (heroClass)
            {
                case HeroClassType.Knight:
                    activeWeapon = WeaponType.Melee;
                    strength = 3; dexterity = 1; vitality = 3; arcana = 1; agility = 1; perception = 1; intelligence = 1;
                    break;
                case HeroClassType.Archer:
                    activeWeapon = WeaponType.Bow;
                    strength = 1; dexterity = 2; vitality = 2; arcana = 1; agility = 3; perception = 3; intelligence = 1;
                    break;
                case HeroClassType.Ninja:
                    activeWeapon = WeaponType.Shuriken;
                    strength = 1; dexterity = 2; vitality = 2; arcana = 2; agility = 3; perception = 2; intelligence = 1;
                    break;
            }
            if (IsDebugInfiniteSkillPointsActive)
            {
                strength = 25; dexterity = 25; vitality = 25; arcana = 25; agility = 25; perception = 25; intelligence = 25;
            }
            RefreshSkillBonuses();
            if (InventoryManager.Instance != null)
                InventoryManager.Instance.ApplyClassStarterLoadout(heroClass);
            RecalculateVitals(true);
            OnHeroClassSelected?.Invoke(heroClass);
            OnStatsChanged?.Invoke();
        }

        public void AddSkillPoints(int amount)
        {
            if (amount <= 0) return;
            totalSkillPointsEarned += amount;
            OnStatsChanged?.Invoke();
        }

        private HashSet<string> GetOrCreateUnlockedSet(HeroClassType heroClass)
        {
            if (!_unlockedSkillsPerClass.TryGetValue(heroClass, out var set))
            {
                set = new HashSet<string>();
                _unlockedSkillsPerClass[heroClass] = set;
            }
            return set;
        }

        public int GetSpentSkillPoints(HeroClassType heroClass)
        {
            if (!_unlockedSkillsPerClass.TryGetValue(heroClass, out var set)) return 0;
            int spent = 0;
            foreach (string id in set)
            {
                var def = SkillTreeCatalog.FindNode(heroClass, id);
                spent += def != null ? Mathf.Max(1, def.cost) : 1;
            }
            return spent;
        }

        public bool IsSkillPurchased(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return false;
            return GetOrCreateUnlockedSet(selectedClass).Contains(nodeId);
        }

        public int GetEffectiveStat(HunterStatType stat)
        {
            switch (stat)
            {
                case HunterStatType.Strength: return EffectiveStrength;
                case HunterStatType.Dexterity: return EffectiveDexterity;
                case HunterStatType.Vitality: return EffectiveVitality;
                case HunterStatType.Agility: return EffectiveAgility;
                case HunterStatType.Perception: return EffectivePerception;
                case HunterStatType.Intelligence: return EffectiveIntelligence;
                case HunterStatType.Arcana: return EffectiveArcana;
                default: return 1;
            }
        }

        public static string GetStatDisplayName(HunterStatType stat)
        {
            switch (stat)
            {
                case HunterStatType.Strength: return "Strength";
                case HunterStatType.Dexterity: return "Dexterity";
                case HunterStatType.Vitality: return "Vitality";
                case HunterStatType.Agility: return "Agility";
                case HunterStatType.Perception: return "Perception";
                case HunterStatType.Intelligence: return "Intelligence";
                case HunterStatType.Arcana: return "Arcana";
                default: return stat.ToString();
            }
        }

        public static string GetStatShortCode(HunterStatType stat)
        {
            switch (stat)
            {
                case HunterStatType.Strength: return "STR";
                case HunterStatType.Dexterity: return "DEX";
                case HunterStatType.Vitality: return "VIT";
                case HunterStatType.Agility: return "AGI";
                case HunterStatType.Perception: return "PER";
                case HunterStatType.Intelligence: return "INT";
                case HunterStatType.Arcana: return "ARC";
                default: return stat.ToString().ToUpperInvariant();
            }
        }

        public bool AreStatRequirementsMet(SkillNodeDef node)
        {
            if (node == null || node.statRequirements == null || node.statRequirements.Length == 0)
                return true;

            for (int i = 0; i < node.statRequirements.Length; i++)
            {
                var req = node.statRequirements[i];
                if (GetEffectiveStat(req.stat) < req.minValue)
                    return false;
            }
            return true;
        }

        public SkillNodeState GetSkillNodeState(SkillNodeDef node)
        {
            if (node == null) return SkillNodeState.Locked;
            if (node.isDormantRoot) return SkillNodeState.DormantRoot;

            var unlocked = GetOrCreateUnlockedSet(selectedClass);
            if (unlocked.Contains(node.id)) return SkillNodeState.Purchased;

            bool parentMet = string.IsNullOrEmpty(node.parentId) || unlocked.Contains(node.parentId);
            bool levelMet = level >= node.requiredLevel;
            bool statsMet = AreStatRequirementsMet(node);
            bool pointsMet = AvailableSkillPoints >= node.cost;
            return (parentMet && levelMet && statsMet && pointsMet) ? SkillNodeState.Available : SkillNodeState.Locked;
        }

        public bool CanPurchaseSkill(SkillNodeDef node, out string reason)
        {
            reason = string.Empty;
            if (node == null)
            {
                reason = "Invalid skill node";
                return false;
            }
            if (node.isDormantRoot)
            {
                reason = "Sealed Shadow Root — not yet awakened";
                return false;
            }

            var unlocked = GetOrCreateUnlockedSet(selectedClass);
            if (unlocked.Contains(node.id))
            {
                reason = "Already unlocked";
                return false;
            }

            var missing = new List<string>(4);
            if (!string.IsNullOrEmpty(node.parentId) && !unlocked.Contains(node.parentId))
            {
                var parent = SkillTreeCatalog.FindNode(selectedClass, node.parentId);
                string parentName = parent != null ? parent.displayName : node.parentId;
                missing.Add($"Prerequisite: {parentName}");
            }
            if (level < node.requiredLevel)
            {
                missing.Add($"Hunter Lv.{node.requiredLevel} (Current: {level})");
            }
            if (node.statRequirements != null)
            {
                for (int i = 0; i < node.statRequirements.Length; i++)
                {
                    var req = node.statRequirements[i];
                    int cur = GetEffectiveStat(req.stat);
                    if (cur < req.minValue)
                    {
                        missing.Add($"{GetStatDisplayName(req.stat)} {req.minValue} (Current: {cur})");
                    }
                }
            }
            if (AvailableSkillPoints < node.cost)
            {
                missing.Add($"{node.cost} Skill Pt(s)");
            }

            if (missing.Count > 0)
            {
                reason = "Requires " + string.Join("  ·  ", missing);
                return false;
            }
            return true;
        }

        public bool TryPurchaseSkill(string nodeId)
        {
            var node = SkillTreeCatalog.FindNode(selectedClass, nodeId);
            if (!CanPurchaseSkill(node, out _)) return false;

            float prevMaxHp = maxHP;
            float prevMaxMp = maxMP;

            GetOrCreateUnlockedSet(selectedClass).Add(node.id);
            RefreshSkillBonuses();
            RecalculateVitals(false);

            // Cleanly add only the actual max-vital delta gained from this specific node (no phantom repeated heals!)
            if (!IsInCombat)
            {
                if (maxHP > prevMaxHp) currentHP = Mathf.Min(maxHP, currentHP + (maxHP - prevMaxHp));
                if (maxMP > prevMaxMp) currentMP = Mathf.Min(maxMP, currentMP + (maxMP - prevMaxMp));
            }
            OnStatsChanged?.Invoke();
            return true;
        }

        public void ResetSkillsForCurrentClass()
        {
            var unlocked = GetOrCreateUnlockedSet(selectedClass);
            if (unlocked.Count == 0) return;
            unlocked.Clear();
            ResetTransientCombatBuffs();
            RefreshSkillBonuses();
            RecalculateVitals(false);
            OnStatsChanged?.Invoke();
        }

        public void RefreshSkillBonuses()
        {
            _activeSkillBonuses = SkillTreeCatalog.ComputeBonuses(selectedClass, GetOrCreateUnlockedSet(selectedClass));
        }

        public bool IsSkillQUnlocked()
        {
            switch (activeWeapon)
            {
                case WeaponType.Melee: return _activeSkillBonuses.unlocksKnightWhirlwindQ;
                case WeaponType.Bow: return _activeSkillBonuses.unlocksArcherArrowRainQ;
                case WeaponType.Shuriken: return _activeSkillBonuses.unlocksNinjaFanQ;
                default: return true;
            }
        }

        public bool IsSkillRUnlocked()
        {
            switch (activeWeapon)
            {
                case WeaponType.Melee: return _activeSkillBonuses.unlocksKnightLeapSlamR;
                case WeaponType.Shuriken: return _activeSkillBonuses.unlocksNinjaGiantShurikenR;
                default: return true;
            }
        }

        public void OnSkillTreeHitFeedback(WeaponType wType, bool isCrit)
        {
            if (SoloLeveling.Combat.EnemyStatusDebuff.IsStatusTickContext) return;

            if (wType == WeaponType.Melee)
            {
                if (_activeSkillBonuses.meleeHitMpRestore > 0f && _hitMpRestoreCdTimer <= 0f)
                {
                    _hitMpRestoreCdTimer = 0.60f;
                    currentMP = Mathf.Min(maxMP, currentMP + _activeSkillBonuses.meleeHitMpRestore);
                }

                if (_activeSkillBonuses.knightVanguardBanner)
                {
                    _vanguardHitCounter++;
                    if (_vanguardHitCounter % 3 == 0)
                    {
                        _vanguardBannerStacks = Mathf.Min(4, _vanguardBannerStacks + 1);
                    }
                    _vanguardBannerTimer = 5.0f;
                }
                OnStatsChanged?.Invoke();
            }
            else if (wType == WeaponType.Bow)
            {
                if (_activeSkillBonuses.bowHitMpRestore > 0f && _hitMpRestoreCdTimer <= 0f)
                {
                    _hitMpRestoreCdTimer = 0.60f;
                    currentMP = Mathf.Min(maxMP, currentMP + _activeSkillBonuses.bowHitMpRestore);
                }

                if (isCrit && _activeSkillBonuses.archerDarkBloodLeechCrit && _bloodLeechCdTimer <= 0f)
                {
                    _bloodLeechCdTimer = 2.0f;
                    float sMult = Balance.globalPlayerSustainMultiplier;
                    currentHP = Mathf.Min(maxHP, currentHP + 1.5f * sMult);
                    currentMP = Mathf.Min(maxMP, currentMP + 2.0f * sMult);
                }
                OnStatsChanged?.Invoke();
            }
            else if (wType == WeaponType.Shuriken && isCrit && _activeSkillBonuses.critRestoresShurikenAndMp && _hitMpRestoreCdTimer <= 0f)
            {
                _hitMpRestoreCdTimer = 0.60f;
                currentMP = Mathf.Min(maxMP, currentMP + 0.8f * Balance.globalPlayerSustainMultiplier);
                var hc = SoloLeveling.Player.HunterController.Instance;
                if (hc != null) hc.RestoreShurikenAmmo(1);
                OnStatsChanged?.Invoke();
            }
        }

        public bool TrySpendMP(float amount)
        {
            if (amount <= 0f) return true;
            if (currentMP < amount) return false;
            currentMP -= amount;
            OnStatsChanged?.Invoke();
            return true;
        }

        public void TakeDamage(float dmg, int attackerLevel = 0, bool isBossHeavyAttack = false)
        {
            if (dmg <= 0f) return;
            _outOfCombatTimer = 0f;
            var cfg = Balance;

            var hc = SoloLeveling.Player.HunterController.Instance;
            if (hc != null && hc.TryHandleGuardOrParry(ref dmg, attackerLevel))
            {
                OnStatsChanged?.Invoke();
                return;
            }

            // Passive Evasion (halved against telegraphed Boss heavy slams so players must actively dodge/parry)
            float evasionChance = GetEvasionChance() * (isBossHeavyAttack ? 0.50f : 1.0f);
            if (evasionChance > 0f && UnityEngine.Random.value < evasionChance)
            {
                if (hc != null)
                {
                    SoloLeveling.UI.FloatingTextManager.SpawnText(hc.transform.position + Vector3.up * 2.15f, "MISS!", new Color(0.72f, 0.94f, 1.0f), 24);
                }
                if (SoloLeveling.Audio.ProceduralSFX.Instance != null)
                    SoloLeveling.Audio.ProceduralSFX.Instance.Play("swing", 0.04f);
                return;
            }

            // Hyperbolic Armor Mitigation: DR = Armor / (Armor + K * LevelFactor)
            float armorDr = GetArmorDamageReduction(attackerLevel);
            float dmgAfterArmor = dmg * (1f - armorDr);

            if (_activeSkillBonuses.evasiveSurvivalBonus > 0f)
            {
                dmgAfterArmor *= (1f - Mathf.Clamp(_activeSkillBonuses.evasiveSurvivalBonus, 0f, 0.25f));
            }
            if (_bulwarkMitigationTimer > 0f)
            {
                dmgAfterArmor *= 0.88f;
            }
            if (_activeSkillBonuses.incomingDamageTakenMult > 0f)
            {
                dmgAfterArmor *= (1f + _activeSkillBonuses.incomingDamageTakenMult);
            }

            float finalDmg = Mathf.Max(1f, dmgAfterArmor);
            bool invulnerableDebug = IsDebugInfiniteHealthActive;

            if (!invulnerableDebug)
            {
                currentHP = Mathf.Max(0f, currentHP - finalDmg);
            }
            else
            {
                currentHP = maxHP;
            }

            if (hc != null)
            {
                if (hc.rigAnimator != null) hc.rigAnimator.TriggerHitRecoil(0.30f);
                SoloLeveling.Visuals.CombatVFX.SpawnBloodSplatter(hc.transform.position + Vector3.up * 1.15f, 20);
                string dmgLabel = invulnerableDebug ? $"-{finalDmg:F0} (DEBUG INF)" : $"-{finalDmg:F0} HP";
                SoloLeveling.UI.FloatingTextManager.SpawnText(hc.transform.position + Vector3.up * 2.05f, dmgLabel, new Color(1f, 0.26f, 0.22f), 25);
            }
            if (SoloLeveling.Audio.ProceduralSFX.Instance != null)
                SoloLeveling.Audio.ProceduralSFX.Instance.Play("hit", 0.04f);
            if (SoloLeveling.Player.ThirdPersonCamera.Instance != null)
                SoloLeveling.Player.ThirdPersonCamera.Instance.TriggerShake(0.11f, 0.16f);

            OnPlayerDamaged?.Invoke(finalDmg);

            if (invulnerableDebug)
            {
                OnStatsChanged?.Invoke();
                return;
            }

            if (currentHP <= 0f)
            {
                if (_activeSkillBonuses.hasSecondWind && _secondWindCdTimer <= 0f)
                {
                    _secondWindCdTimer = 120f;
                    currentHP = Mathf.Max(1f, maxHP * Mathf.Clamp(_activeSkillBonuses.secondWindHealPct, 0.15f, 0.35f));
                    currentMP = Mathf.Min(maxMP, currentMP + maxMP * 0.20f);
                    if (hc != null)
                    {
                        SoloLeveling.Visuals.CombatVFX.SpawnShockwaveRing(hc.transform.position, new Color(0.58f, 0.20f, 0.90f), 7.5f, 0.36f);
                        SoloLeveling.Visuals.CombatVFX.SpawnShadowSmokeBurst(hc.transform.position, 44);
                        SoloLeveling.UI.FloatingTextManager.SpawnText(hc.transform.position + Vector3.up * 2.35f, "SECOND WIND!", new Color(0.78f, 0.42f, 1.0f), 28);
                    }
                    NotifySystem("MONARCH'S SECOND WIND TRIGGERED  (120s COOLDOWN)");
                    OnStatsChanged?.Invoke();
                    return;
                }

                // Punishing Defeat Penalty: lose 25% of current level XP progress and reset buffs
                currentXP = Mathf.Max(0f, currentXP - xpToNextLevel * cfg.deathXpLossPct);
                ResetTransientCombatBuffs();
                currentHP = maxHP;
                currentMP = maxMP;
                _flaskRefillKillPoints = 0f;
                InventoryManager.Instance?.ResetFlaskCooldownsAndFill();
                OnPlayerRespawned?.Invoke();
                NotifySystem($"YOU WERE DEFEATED  (-{Mathf.RoundToInt(cfg.deathXpLossPct * 100f)}% LEVEL XP)  —  RETURNED TO SAFE COURTYARD");
            }
            OnStatsChanged?.Invoke();
        }

        /// <summary>
        /// Applies capped situational outgoing modifiers (Execute / Abyssal Crit) and soft-capped, cooldown-gated Lifesteal.
        /// </summary>
        public float ProcessDarkRootOutgoingHit(
            float incomingDmg,
            float targetHpRatio,
            bool isCrit,
            WeaponType weapon,
            bool targetIsBoss,
            out float staggerMult)
        {
            _outOfCombatTimer = 0f;
            float weaponStagger = weapon == WeaponType.Melee
                ? _activeSkillBonuses.meleeStaggerBonus
                : (weapon == WeaponType.Bow ? _activeSkillBonuses.arrowStaggerBonus : 0f);
            staggerMult = 1f + weaponStagger + (IsDarkSkillContext ? _activeSkillBonuses.darkOverloadStaggerBonus : 0f);

            if (SoloLeveling.Combat.EnemyStatusDebuff.IsStatusTickContext || incomingDmg <= 0f)
            {
                return Mathf.Max(0f, incomingDmg);
            }

            float situationalBonus = Mathf.Max(0f, ExtraSituationalHitBonus);
            if (weapon == WeaponType.Shuriken && isCrit && _activeSkillBonuses.abyssalCritBonusDamage > 0f)
            {
                situationalBonus += _activeSkillBonuses.abyssalCritBonusDamage;
                staggerMult += _activeSkillBonuses.darkOverloadStaggerBonus;
            }

            if (_activeSkillBonuses.executeHpThreshold > 0f && targetHpRatio > 0f && targetHpRatio <= _activeSkillBonuses.executeHpThreshold)
            {
                situationalBonus += _activeSkillBonuses.executeBonusDamage;
            }

            float cappedMult = Mathf.Clamp(1f + situationalBonus, 1f, Balance.maxSituationalDamageMultiplier);
            float finalDmg = incomingDmg * cappedMult;

            // Soft-capped Lifesteal with internal proc cooldown, %MaxHP cap, and reduced Boss effectiveness
            float leechPct = GetEffectiveLifestealPercent(IsDarkSkillContext);
            if (leechPct > 0f && currentHP < maxHP && _lifestealProcCdTimer <= 0f)
            {
                var cfg = Balance;
                _lifestealProcCdTimer = cfg.lifestealInternalCooldown;
                float bossFactor = targetIsBoss ? cfg.bossLifestealEffectiveness : 1f;
                float maxPerHit = Mathf.Max(1f, maxHP * cfg.lifestealMaxPerHitHpPct);
                float heal = Mathf.Min(maxPerHit, finalDmg * leechPct * bossFactor) * cfg.globalPlayerSustainMultiplier;
                if (heal > 0.05f)
                {
                    currentHP = Mathf.Min(maxHP, currentHP + heal);
                    OnStatsChanged?.Invoke();
                }
            }

            return finalDmg;
        }

        public float ProcessDarkRootOutgoingHit(float incomingDmg, float targetHpRatio, bool isCrit, WeaponType weapon, out float staggerMult)
        {
            return ProcessDarkRootOutgoingHit(incomingDmg, targetHpRatio, isCrit, weapon, false, out staggerMult);
        }

        public void NotifyEnemyKillHarvest(Vector3 deathPos, int enemyLevel, EnemyRankCategory rankCategory)
        {
            var cfg = Balance;
            float xpRelevance = enemyLevel > 0 ? cfg.GetLevelDifferenceXpMultiplier(level, enemyLevel) : 1f;

            // Trivial far-below-level mobs cannot be farmed for free HP/MP/Cooldowns/Flask charges!
            if (xpRelevance <= 0.01f)
            {
                OnStatsChanged?.Invoke();
                return;
            }

            float sustainMult = cfg.globalPlayerSustainMultiplier * Mathf.Clamp01(xpRelevance);

            if (_activeSkillBonuses.onKillRestoreMpPct > 0f)
            {
                currentMP = Mathf.Min(maxMP, currentMP + maxMP * _activeSkillBonuses.onKillRestoreMpPct * sustainMult);
            }
            if (_activeSkillBonuses.onKillRestoreHpPct > 0f)
            {
                currentHP = Mathf.Min(maxHP, currentHP + maxHP * _activeSkillBonuses.onKillRestoreHpPct * sustainMult);
            }
            if (_activeSkillBonuses.onKillMoveSpeedBonus > 0f && _activeSkillBonuses.onKillMoveSpeedDuration > 0f)
            {
                _onKillSpeedTimer = _activeSkillBonuses.onKillMoveSpeedDuration;
            }
            if (_activeSkillBonuses.executeBonusDamage > 0f)
            {
                SoloLeveling.Visuals.CombatVFX.SpawnShadowSmokeBurst(deathPos, 28);
            }
            if (_activeSkillBonuses.archerShadowKillExplosionRatio > 0f && selectedClass == HeroClassType.Archer)
            {
                SoloLeveling.Visuals.CombatVFX.SpawnShadowSmokeBurst(deathPos, 36);
                SoloLeveling.Visuals.CombatVFX.SpawnShockwaveRing(deathPos, new Color(0.62f, 0.22f, 0.92f), 5.2f, 0.28f);
                float trapDmg = GetBowDamage() * _activeSkillBonuses.archerShadowKillExplosionRatio;
                Collider[] trapHits = Physics.OverlapSphere(deathPos + Vector3.up * 0.8f, 3.0f);
                var seen = new HashSet<SoloLeveling.Combat.IDamageable>();
                for (int i = 0; i < trapHits.Length; i++)
                {
                    if (trapHits[i].CompareTag("Player")) continue;
                    var t = trapHits[i].GetComponentInParent<SoloLeveling.Combat.IDamageable>();
                    if (t != null && seen.Add(t))
                    {
                        t.TakeHit(trapDmg, false, deathPos + Vector3.up * 0.9f, WeaponType.Bow);
                    }
                }
            }

            var hc = SoloLeveling.Player.HunterController.Instance;
            if (hc != null)
            {
                hc.OnDarkRootKillHarvest(_activeSkillBonuses);
            }

            // Require multiple meaningful kills (default 4 normal kills) to earn 1 Flask charge!
            _flaskRefillKillPoints += cfg.GetKillPointsForFlask(rankCategory) * Mathf.Clamp01(xpRelevance);
            int earnedCharges = Mathf.FloorToInt(_flaskRefillKillPoints / Mathf.Max(1f, cfg.killPointsPerFlaskCharge));
            if (earnedCharges > 0)
            {
                _flaskRefillKillPoints -= earnedCharges * Mathf.Max(1f, cfg.killPointsPerFlaskCharge);
                InventoryManager.Instance?.RestoreFlaskCharges(earnedCharges);
            }

            OnStatsChanged?.Invoke();
        }

        public void NotifyDarkRootKillHarvest(Vector3 deathPos)
        {
            NotifyEnemyKillHarvest(deathPos, level, EnemyRankCategory.Normal);
        }

        public void NotifySystem(string message)
        {
            OnSystemMessage?.Invoke(message);
        }

        public void NotifyStatsChanged()
        {
            OnStatsChanged?.Invoke();
        }
    }
}
