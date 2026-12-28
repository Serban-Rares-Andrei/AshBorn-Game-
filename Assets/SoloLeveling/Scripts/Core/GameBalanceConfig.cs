using System;
using UnityEngine;

namespace SoloLeveling.Core
{
    public enum EnemyRankCategory
    {
        Swarm = 0,
        Normal = 1,
        Elite = 2,
        MiniBoss = 3,
        Boss = 4
    }

    /// <summary>
    /// Single Source of Truth for progression, XP curve, anti-farming penalties, stat scaling,
    /// soft caps, hyperbolic armor mitigation, sustain limits, loot rates, and enemy TTK / Hits-to-Die scaling.
    /// Loaded automatically from Resources/Balance/DefaultGameBalanceConfig (with deterministic fallback defaults).
    /// </summary>
    [CreateAssetMenu(fileName = "DefaultGameBalanceConfig", menuName = "Solo Leveling/Balance/Game Balance Config")]
    public class GameBalanceConfig : ScriptableObject
    {
        private const string ResourcePath = "Balance/DefaultGameBalanceConfig";
        private static GameBalanceConfig _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static GameBalanceConfig Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = Resources.Load<GameBalanceConfig>(ResourcePath);
                    if (_instance == null)
                    {
                        _instance = CreateInstance<GameBalanceConfig>();
                        _instance.name = "RuntimeDefaultGameBalanceConfig";
                        _instance.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    }
                }
                return _instance;
            }
        }

        // =====================================================================
        // 0. MASTER DIFFICULTY KNOBS & DEBUG GUARDS
        // =====================================================================
        [Header("0. Master Difficulty Multipliers (Quick Souls-Like / Gentler Tuning)")]
        [Tooltip("Multiplies all incoming enemy damage. Increase to 1.25-1.40 for Souls-like lethality, or 0.85 for a gentler curve.")]
        [Range(0.5f, 2.5f)] public float globalEnemyDamageMultiplier = 1.0f;

        [Tooltip("Multiplies all enemy health pools (controls global TTK). Keep near 1.0 to avoid bullet sponges.")]
        [Range(0.5f, 2.5f)] public float globalEnemyHpMultiplier = 1.0f;

        [Tooltip("Multiplies XP needed per level. Increase to 1.30+ for an even longer campaign.")]
        [Range(0.5f, 3.0f)] public float globalXpRequiredMultiplier = 1.0f;

        [Tooltip("Multiplies passive regen, lifesteal, and flask healing. Lower to 0.70-0.80 for brutal attrition.")]
        [Range(0.25f, 2.0f)] public float globalPlayerSustainMultiplier = 1.0f;

        [Header("Debug Safety Guards (Must remain OFF in real gameplay)")]
        public bool allowDebugInfiniteHealth = true;
        public bool allowDebugInfiniteSkillPoints = true;

        // =====================================================================
        // 1. XP CURVE, LEVEL-UP & ANTI-FARMING
        // =====================================================================
        [Header("1. XP Curve & Level-Up Progression")]
        [Min(5)] public int maxPlayerLevel = 25;
        [Tooltip("XP needed for Lv.1 -> Lv.2 before multipliers.")]
        [Min(50f)] public float baseXpToLevel = 180f;
        [Tooltip("Exponential growth factor: XP(L) = baseXP * (L ^ polyExp) * (expFactor ^ (L - 1)).")]
        [Range(1.05f, 1.60f)] public float xpExponentialFactor = 1.28f;
        [Tooltip("Optional polynomial exponent combined with exponential factor (0 = pure exponential 1.28^(L-1)).")]
        [Range(0f, 2.5f)] public float xpPolynomialExponent = 0f;

        [Min(0)] public int startingSkillPoints = 1;
        [Min(1)] public int statPointsPerLevel = 2;
        [Min(1)] public int milestoneLevelInterval = 5;
        [Min(0)] public int milestoneBonusStatPoints = 1;
        [Min(1)] public int skillPointsPerLevel = 1;
        [Range(0f, 1f)] public float inCombatLevelUpHealPct = 0.25f;
        [Range(0f, 0.75f)] public float deathXpLossPct = 0.25f;

        [Header("Anti-Farming Level-Difference XP Penalty")]
        [Tooltip("Enemies within this many levels below player grant 100% XP.")]
        [Range(0, 3)] public int xpFullRewardLevelGap = 1;
        [Tooltip("XP multiplier when enemy is 2 levels below player.")]
        [Range(0.2f, 1f)] public float xpTwoLevelsBelowMult = 0.82f;
        [Tooltip("At 3+ levels below player, XP drops sharply per level difference.")]
        [Range(0.10f, 0.50f)] public float xpPenaltyPerLevelAt3Plus = 0.25f;
        [Tooltip("Minimum non-zero XP multiplier before complete cutoff.")]
        [Range(0f, 0.25f)] public float xpMinFloorBeforeCutoff = 0.08f;
        [Tooltip("Enemies this many levels (or more) below the player grant 0 XP.")]
        [Range(3, 12)] public int xpZeroCutoffLevelGap = 6;
        [Tooltip("Small bonus per level when defeating enemies higher level than the player.")]
        [Range(0f, 0.15f)] public float xpHigherLevelBonusPerLevel = 0.05f;
        [Range(0f, 0.50f)] public float xpMaxHigherLevelBonus = 0.20f;

        [Header("Safe-Zone Training & Trial Quest Caps")]
        [Tooltip("Maximum total XP a character can ever earn from safe-zone village practice targets.")]
        [Min(0f)] public float maxLifetimeTrainingXp = 45f;
        [Range(0, 3)] public int maxTrainingBonusPerAttribute = 1;
        [Range(0f, 3f)] public float maxTrainingMasteryFlatDamage = 1.0f;
        public float quest1DummyXpReward = 15f;
        public long quest1DummyEssenceReward = 20;
        public float quest2MarksmanXpReward = 25f;
        public long quest2MarksmanEssenceReward = 30;
        public int quest3CullRequiredKills = 12;
        public float quest3CullXpReward = 45f;
        public int quest3CullStatPoints = 1;

        // =====================================================================
        // 2. PLAYER BASE STATS & MODERATE PER-LEVEL GROWTH
        // =====================================================================
        [Header("2. Player Base Vitals & Per-Level / Attribute Scaling")]
        public float basePlayerHp = 42f;
        public float hpPerVitality = 4.2f;
        public float hpPerLevel = 3.5f;

        public float basePlayerMp = 16f;
        public float mpPerArcana = 3.5f;
        public float mpPerIntelligence = 1.8f;
        public float mpPerLevel = 1.5f;

        public float armorPerVitality = 0.45f;

        [Header("Weapon Base Damage & Attribute Scaling")]
        public float baseMeleeDamage = 6.0f;
        public float meleeStrScale = 0.95f;
        public float meleeAgiScale = 0.20f;

        public float baseBowDamage = 6.6f;
        public float bowPerScale = 0.92f;
        public float bowStrScale = 0.30f;
        public float bowAgiScale = 0.25f;

        public float baseShurikenDamage = 4.6f;
        public float shurikenAgiScale = 0.74f;
        public float shurikenPerScale = 0.35f;
        public float shurikenStrScale = 0.25f;

        // =====================================================================
        // 3. HYPERBOLIC ARMOR, NORMALIZED DAMAGE & SOFT CAPS
        // =====================================================================
        [Header("3. Hyperbolic Armor Formula: DR = Armor / (Armor + K * LevelFactor)")]
        [Min(5f)] public float playerArmorConstantK = 22f;
        [Range(0.05f, 0.40f)] public float playerArmorLevelScale = 0.18f;
        [Range(0.40f, 0.85f)] public float maxPlayerArmorDR = 0.72f;

        [Min(5f)] public float enemyArmorConstantK = 24f;
        [Range(0.05f, 0.40f)] public float enemyArmorLevelScale = 0.14f;
        [Range(0.30f, 0.80f)] public float maxEnemyArmorDR = 0.65f;

        [Tooltip("Maximum combined situational multiplier (Execute, Ambush, Longshot, Point-Blank, Debuffs) in Normalized Stat Formula.")]
        [Range(1.10f, 1.75f)] public float maxSituationalDamageMultiplier = 1.35f;

        [Header("Soft Caps & Diminishing Returns on Dangerous Stats")]
        public float baseCritChance = 0.04f;
        public float critChancePerAgility = 0.0030f;
        public float critChancePerPerception = 0.0035f;
        [Range(0.15f, 0.50f)] public float critChanceSoftCap = 0.28f;
        [Range(0.25f, 0.65f)] public float critChanceHardCap = 0.45f;

        public float baseCritMultiplier = 1.40f;
        public float critMultPerPerception = 0.010f;
        [Range(1.50f, 2.20f)] public float critMultSoftCap = 1.75f;
        [Range(1.70f, 2.60f)] public float critMultHardCap = 2.10f;

        [Range(1.10f, 1.50f)] public float attackSpeedSoftCap = 1.25f;
        [Range(1.20f, 1.80f)] public float attackSpeedHardCap = 1.45f;

        public float baseMoveSpeed = 5.5f;
        public float moveSpeedPctPerAgility = 0.008f;
        [Range(0.10f, 0.35f)] public float moveSpeedBonusSoftCap = 0.18f;
        [Range(0.15f, 0.50f)] public float moveSpeedBonusHardCap = 0.30f;

        [Range(0.10f, 0.35f)] public float cdrSoftCap = 0.20f;
        [Range(0.18f, 0.50f)] public float cdrHardCap = 0.35f;

        [Range(0.08f, 0.25f)] public float evasionSoftCap = 0.14f;
        [Range(0.12f, 0.35f)] public float evasionHardCap = 0.22f;

        // =====================================================================
        // 4. TACTICAL SKILL & STAMINA/MANA COSTS
        // =====================================================================
        [Header("4. Active Skills, Dash & Guard Resource Costs")]
        [Min(0f)] public float dashMpCost = 0.0f;
        [Min(0.5f)] public float knightDashCooldown = 1.35f;
        [Min(0.5f)] public float archerDashCooldown = 1.20f;
        [Min(0.5f)] public float ninjaDashCooldown = 1.25f;

        [Min(0f)] public float guardBlockBaseMpCost = 2.0f;
        [Range(0f, 0.3f)] public float guardBlockDamageMpRatio = 0.08f;
        [Range(0.15f, 0.70f)] public float defaultBlockDamageTakenRatio = 0.38f;
        [Range(0.50f, 1.00f)] public float guardBreakDamageTakenRatio = 0.75f;
        [Min(0.5f)] public float parryHealInternalCooldown = 4.0f;

        [Min(2f)] public float skillQBaseCooldown = 8.5f;
        [Min(1f)] public float skillQBaseMpCost = 11.0f;

        [Min(5f)] public float skillRBaseCooldown = 18.0f;
        [Min(1f)] public float skillRBaseMpCost = 18.0f;
        [Range(1.0f, 3.0f)] public float skillRBaseDamageMult = 1.65f;
        public float skillRIntelligenceScale = 1.15f;

        [Header("Knight [R] — Two-Handed Overhead Leap Slam (Single-Target Execution)")]
        [Tooltip("Dedicated tactical cooldown for Knight's [R] Two-Handed Overhead Leap Slam (before soft-capped CDR).")]
        [Min(4f)] public float knightLeapSlamRCooldown = 11.5f;
        [Tooltip("Base Mana cost for Knight's [R] Two-Handed Overhead Leap Slam.")]
        [Min(1f)] public float knightLeapSlamRMpCost = 14.0f;
        [Tooltip("Base Melee Damage multiplier (~225% of GetMeleeDamage()) for single-target overhead execution.")]
        [Range(1.5f, 3.5f)] public float knightLeapSlamRDamageMult = 2.25f;
        [Tooltip("Controlled additive situational bonus (+15%) vs Sundered targets or targets at/below Execute HP threshold, capped by maxSituationalDamageMultiplier.")]
        [Range(0f, 0.35f)] public float knightLeapSlamRExecuteOrSunderBonus = 0.15f;
        [Tooltip("Target HP ratio threshold (e.g. 0.35 = 35% HP) below which Knight [R] gains its situational execute bonus.")]
        [Range(0.10f, 0.60f)] public float knightLeapSlamRExecuteHpThreshold = 0.35f;
        [Tooltip("Maximum horizontal target-lock / frontal-cone leap range in meters (before Skill Tree +[R] range bonus).")]
        [Range(4.0f, 12.0f)] public float knightLeapSlamRMaxRange = 7.8f;
        [Tooltip("Forward leap distance in meters when used without an enemy target in range.")]
        [Range(2.0f, 6.0f)] public float knightLeapSlamRFreeLeapDistance = 3.5f;
        [Tooltip("Peak vertical jump height in meters during the overhead hang-time apex.")]
        [Range(1.2f, 3.8f)] public float knightLeapSlamRArcHeight = 2.15f;

        [Header("Ninja [R] — Giant Back-Shuriken (High-Damage Piercing Throw)")]
        [Tooltip("Dedicated tactical cooldown for Ninja's [R] Giant Back-Shuriken (before soft-capped CDR).")]
        [Min(4f)] public float ninjaGiantShurikenRCooldown = 12.5f;
        [Tooltip("Base Mana cost for Ninja's [R] Giant Back-Shuriken.")]
        [Min(1f)] public float ninjaGiantShurikenRMpCost = 16.0f;
        [Tooltip("High primary Shuriken Damage multiplier (~320% of GetShurikenDamage()) when hitting enemies.")]
        [Range(1.8f, 5.0f)] public float ninjaGiantShurikenRDamageMult = 3.20f;
        [Tooltip("Flight speed in m/s for the hurled Giant Back-Shuriken.")]
        [Range(24f, 70f)] public float ninjaGiantShurikenRSpeed = 42.0f;
        [Tooltip("Number of enemies the Giant Back-Shuriken slices through before its final detonation.")]
        [Range(0, 5)] public int ninjaGiantShurikenRPierces = 2;
        [Tooltip("Crimson chakra burst radius around main/final impact.")]
        [Range(1.5f, 6.0f)] public float ninjaGiantShurikenRSplashRadius = 3.2f;

        // =====================================================================
        // 5. SUSTAIN, REGEN, LIFESTEAL & POTION COOLDOWNS
        // =====================================================================
        [Header("5. Sustain Limits & Mistake Punishment")]
        [Min(3f)] public float outOfCombatRegenDelay = 10.0f;
        public float baseOutOfCombatHpRegen = 0.18f;
        public float hpRegenPerVitality = 0.025f;
        [Range(0.003f, 0.05f)] public float maxOutOfCombatHpRegenPctPerSec = 0.012f;
        [Range(0f, 0.5f)] public float inCombatEquipHpRegenEfficiency = 0.20f;

        public float baseMpRegen = 0.45f;
        public float mpRegenPerArcana = 0.10f;
        public float mpRegenPerIntelligence = 0.05f;

        [Range(0.01f, 0.10f)] public float lifestealSoftCap = 0.035f;
        [Range(0.02f, 0.15f)] public float lifestealHardCap = 0.060f;
        [Range(0.01f, 0.10f)] public float lifestealMaxPerHitHpPct = 0.035f;
        [Range(0.10f, 1.00f)] public float bossLifestealEffectiveness = 0.50f;
        [Min(0.1f)] public float lifestealInternalCooldown = 0.35f;

        [Min(1f)] public float healthFlaskCooldown = 9.0f;
        [Min(1f)] public float manaFlaskCooldown = 8.0f;
        [Min(1f)] public float gridConsumableCooldown = 9.0f;
        [Tooltip("Kill points required to refill 1 flask charge (Normal = 1.0, Swarm = 0.5, Elite = 2.0, Boss = 4.0).")]
        [Min(1f)] public float killPointsPerFlaskCharge = 4.0f;

        // =====================================================================
        // 6. ITEMS, EQUIPMENT & LOOT ECONOMY
        // =====================================================================
        [Header("6. Item Scaling & Drop Rates")]
        [Range(0.01f, 0.15f)] public float itemBaseStatScalePerLevelAboveReq = 0.045f;
        [Range(0.02f, 0.20f)] public float itemAffixScalePerLevel = 0.085f;
        [Range(0.30f, 1.20f)] public float itemAffixGlobalMultiplier = 0.68f;

        [Range(0f, 0.50f)] public float swarmGearDropChance = 0.03f;
        [Range(0f, 0.50f)] public float swarmMaterialDropChance = 0.08f;
        [Range(0f, 0.50f)] public float normalEnemyGearDropChance = 0.07f;
        [Range(0f, 0.50f)] public float normalEnemyMaterialDropChance = 0.14f;
        [Range(0f, 0.80f)] public float eliteEnemyGearDropChance = 0.22f;
        [Range(0f, 0.80f)] public float eliteEnemyMaterialDropChance = 0.32f;
        [Range(0.02f, 0.60f)] public float bossUniqueDropChance = 0.18f;

        // =====================================================================
        // 7. ENEMY SCALING ("HARD BUT FAIR" TTK & HITS-TO-DIE)
        // =====================================================================
        [Header("7. Enemy Scaling (Normal / Elite / Boss TTK & Hits-to-Die)")]
        [Tooltip("Level increase applied to world zones each time World Tier increases (+4 => T1:1-6, T2:5-10, T3:9-14, T4:13-18, T5:17-20).")]
        [Range(2, 6)] public int worldTierLevelStep = 4;

        [Header("Normal Enemy Baseline Curve (Calibrated for ~6.5-8s TTK & ~3.2-4.2 Hits-to-Die)")]
        public float enemyBaseHp = 105f;
        public float enemyHpLinear = 36f;
        public float enemyHpQuadratic = 2.4f;

        public float enemyBaseDamage = 14.8f;
        public float enemyDamageLinear = 5.8f;
        public float enemyDamageQuadratic = 0.065f;

        public float enemyArmorPerLevel = 1.6f;

        public float enemyBaseXp = 20f;
        [Range(1.05f, 1.25f)] public float enemyXpExponentialFactor = 1.14f;

        [Header("Swarm / Ambush Enemy Multipliers (e.g. Wild Storm Rabbit)")]
        public float swarmHpMult = 0.44f;
        public float swarmDamageMult = 0.48f;
        public float swarmArmorMult = 0.50f;
        public float swarmXpMult = 0.55f;

        [Header("Elite Enemy Multipliers (Calibrated for ~17-22s TTK & ~2.2-3.0 Hits-to-Die)")]
        public float eliteHpMult = 2.45f;
        public float eliteDamageMult = 1.45f;
        public float eliteArmorMult = 1.35f;
        public float eliteXpMult = 2.35f;
        public float eliteAttackCadenceMult = 1.16f;

        [Header("Mini-Boss Multipliers (e.g. Morwenna Cabin Witch)")]
        public float miniBossHpMult = 7.8f;
        public float miniBossBasicDamageMult = 1.28f;
        public float miniBossHeavyDamageMult = 1.85f;
        public float miniBossArmorMult = 1.50f;
        public float miniBossXpMult = 4.8f;

        [Header("Full Boss Multipliers (Calibrated for ~70-115s TTK & 35-60% HP Heavy Hits)")]
        public float bossHpMult = 10.8f;
        public float bossBasicDamageMult = 1.32f;
        public float bossHeavyDamageMult = 1.92f;
        public float bossArmorMult = 1.65f;
        public float bossXpMult = 6.5f;
        [Tooltip("XP multiplier on repeat kills of the same boss in the same World Tier to prevent boss XP farming.")]
        [Range(0.10f, 1.0f)] public float bossRepeatKillXpMult = 0.35f;

        [Header("Enemy Behavioral Pressure Scaling by Level")]
        [Range(0f, 0.03f)] public float enemyCadenceBoostPerLevel = 0.011f;
        [Range(0f, 0.40f)] public float maxEnemyCadenceBoost = 0.24f;
        [Range(0f, 0.02f)] public float enemyMoveSpeedBoostPerLevel = 0.008f;
        [Range(0f, 0.35f)] public float maxEnemyMoveSpeedBoost = 0.16f;

        // =====================================================================
        // CENTRALIZED MATHEMATICAL FORMULAS
        // =====================================================================

        /// <summary>
        /// Smooth C1-continuous hyperbolic soft cap: 1:1 linear up to softCap, asymptotic approach toward hardCap above softCap.
        /// </summary>
        public static float ApplySoftCap(float rawValue, float softCap, float hardCap)
        {
            if (rawValue <= softCap) return rawValue;
            if (hardCap <= softCap) return softCap;
            float excess = rawValue - softCap;
            float span = hardCap - softCap;
            return softCap + span * (excess / (excess + span));
        }

        /// <summary>
        /// Normalized Stat Formula: (BaseStat + SumFlat) * (1 + SumAdditivePct) * CappedMultiplier.
        /// Prevents runaway chain-multiplication across skills, gear, and buffs.
        /// </summary>
        public float ComputeNormalizedDamage(float baseAndFlatSum, float additivePctSum, float situationalMultiplier = 1f)
        {
            float safeBase = Mathf.Max(1f, baseAndFlatSum);
            float safeAdd = Mathf.Max(0.25f, 1f + additivePctSum);
            float cappedMult = Mathf.Clamp(situationalMultiplier, 0.25f, maxSituationalDamageMultiplier);
            return safeBase * safeAdd * cappedMult;
        }

        /// <summary>
        /// XP required to advance from currentLevel to currentLevel + 1.
        /// </summary>
        public float GetXpRequiredForLevel(int currentLevel)
        {
            int lvl = Mathf.Clamp(currentLevel, 1, maxPlayerLevel);
            float poly = xpPolynomialExponent > 0.001f ? Mathf.Pow(lvl, xpPolynomialExponent) : 1f;
            float exp = Mathf.Pow(Mathf.Max(1.01f, xpExponentialFactor), lvl - 1);
            return Mathf.Max(50f, Mathf.Round(baseXpToLevel * poly * exp * globalXpRequiredMultiplier));
        }

        /// <summary>
        /// Computes XP multiplier based on (playerLevel - enemyLevel) to prevent farming weak enemies.
        /// </summary>
        public float GetLevelDifferenceXpMultiplier(int playerLevel, int enemyLevel)
        {
            if (enemyLevel <= 0) return 1f;
            int gap = playerLevel - enemyLevel;

            if (gap < 0)
            {
                int levelsAbove = -gap;
                return 1f + Mathf.Min(xpMaxHigherLevelBonus, levelsAbove * xpHigherLevelBonusPerLevel);
            }

            if (gap <= xpFullRewardLevelGap)
                return 1f;

            if (gap >= xpZeroCutoffLevelGap)
                return 0f;

            if (gap == 2)
                return xpTwoLevelsBelowMult;

            // gap >= 3: strong anti-farming decay (-25% per level difference from 2-level baseline)
            float penalized = xpTwoLevelsBelowMult - (gap - 2) * xpPenaltyPerLevelAt3Plus;
            return penalized <= xpMinFloorBeforeCutoff * 0.5f
                ? 0f
                : Mathf.Max(xpMinFloorBeforeCutoff, penalized);
        }

        /// <summary>
        /// Hyperbolic physical/elemental Armor damage reduction for the Player:
        /// DR = Armor / (Armor + K * (1 + scale * (attackerLevel - 1))), strictly capped below maxPlayerArmorDR.
        /// </summary>
        public float GetPlayerArmorDamageReduction(float playerArmor, int attackerLevel)
        {
            float safeArmor = Mathf.Max(0f, playerArmor);
            if (safeArmor <= 0.0001f) return 0f;
            int lvl = Mathf.Max(1, attackerLevel);
            float levelFactor = 1f + playerArmorLevelScale * (lvl - 1);
            float denom = safeArmor + Mathf.Max(1f, playerArmorConstantK * levelFactor);
            if (denom <= 0.0001f) return 0f;
            return Mathf.Clamp(safeArmor / denom, 0f, maxPlayerArmorDR);
        }

        /// <summary>
        /// Hyperbolic Armor damage reduction for Enemies (Sunder reduces effective armor, never below 0).
        /// </summary>
        public float GetEnemyArmorDamageReduction(float enemyArmor, int enemyLevel, float armorPenetrationPct = 0f)
        {
            float effectiveArmor = Mathf.Max(0f, enemyArmor * (1f - Mathf.Clamp01(armorPenetrationPct)));
            if (effectiveArmor <= 0.0001f) return 0f;
            int lvl = Mathf.Max(1, enemyLevel);
            float levelFactor = 1f + enemyArmorLevelScale * (lvl - 1);
            float denom = effectiveArmor + Mathf.Max(1f, enemyArmorConstantK * levelFactor);
            if (denom <= 0.0001f) return 0f;
            return Mathf.Clamp(effectiveArmor / denom, 0f, maxEnemyArmorDR);
        }

        /// <summary>
        /// Resolves effective enemy level from base zone/slot level and current World Tier.
        /// </summary>
        public int ResolveWorldScaledEnemyLevel(int baseSlotLevel, int worldTier)
        {
            int tierOffset = Mathf.Max(0, worldTier - 1) * worldTierLevelStep;
            return Mathf.Clamp(Mathf.Max(1, baseSlotLevel) + tierOffset, 1, maxPlayerLevel);
        }

        public float GetEnemyMaxHp(int enemyLevel, EnemyRankCategory category)
        {
            int l = Mathf.Max(1, enemyLevel);
            int d = l - 1;
            float normalHp = enemyBaseHp + enemyHpLinear * d + enemyHpQuadratic * d * d;
            float catMult = 1f;
            switch (category)
            {
                case EnemyRankCategory.Swarm: catMult = swarmHpMult; break;
                case EnemyRankCategory.Elite: catMult = eliteHpMult; break;
                case EnemyRankCategory.MiniBoss: catMult = miniBossHpMult; break;
                case EnemyRankCategory.Boss: catMult = bossHpMult; break;
            }
            return Mathf.Max(12f, Mathf.Round(normalHp * catMult * globalEnemyHpMultiplier));
        }

        public float GetEnemyBaseDamage(int enemyLevel, EnemyRankCategory category, bool isHeavyAttack = false)
        {
            int l = Mathf.Max(1, enemyLevel);
            int d = l - 1;
            float normalDmg = enemyBaseDamage + enemyDamageLinear * d + enemyDamageQuadratic * d * d;
            float catMult = 1f;
            switch (category)
            {
                case EnemyRankCategory.Swarm:
                    catMult = swarmDamageMult * (isHeavyAttack ? 1.55f : 1f);
                    break;
                case EnemyRankCategory.Normal:
                    catMult = isHeavyAttack ? 1.38f : 1f;
                    break;
                case EnemyRankCategory.Elite:
                    catMult = eliteDamageMult * (isHeavyAttack ? 1.32f : 1f);
                    break;
                case EnemyRankCategory.MiniBoss:
                    catMult = isHeavyAttack ? miniBossHeavyDamageMult : miniBossBasicDamageMult;
                    break;
                case EnemyRankCategory.Boss:
                    catMult = isHeavyAttack ? bossHeavyDamageMult : bossBasicDamageMult;
                    break;
            }
            return Mathf.Max(1f, Mathf.Round(normalDmg * catMult * globalEnemyDamageMultiplier * 10f) * 0.1f);
        }

        public float GetEnemyArmor(int enemyLevel, EnemyRankCategory category)
        {
            int l = Mathf.Max(1, enemyLevel);
            float baseArmor = (l - 1) * enemyArmorPerLevel;
            if (category == EnemyRankCategory.Boss && baseArmor < 2.2f)
                baseArmor = 2.2f;
            else if (category == EnemyRankCategory.MiniBoss && baseArmor < 1.8f)
                baseArmor = 1.8f;
            else if (category == EnemyRankCategory.Elite && baseArmor < 2.2f)
                baseArmor = 2.2f;

            float catMult = 1f;
            switch (category)
            {
                case EnemyRankCategory.Swarm: catMult = swarmArmorMult; break;
                case EnemyRankCategory.Elite: catMult = eliteArmorMult; break;
                case EnemyRankCategory.MiniBoss: catMult = miniBossArmorMult; break;
                case EnemyRankCategory.Boss: catMult = bossArmorMult; break;
            }
            return Mathf.Max(0f, Mathf.Round(baseArmor * catMult * 10f) * 0.1f);
        }

        public int GetEnemyXpReward(int enemyLevel, EnemyRankCategory category)
        {
            int l = Mathf.Max(1, enemyLevel);
            float normalXp = enemyBaseXp * Mathf.Pow(Mathf.Max(1.01f, enemyXpExponentialFactor), l - 1);
            float catMult = 1f;
            switch (category)
            {
                case EnemyRankCategory.Swarm: catMult = swarmXpMult; break;
                case EnemyRankCategory.Elite: catMult = eliteXpMult; break;
                case EnemyRankCategory.MiniBoss: catMult = miniBossXpMult; break;
                case EnemyRankCategory.Boss: catMult = bossXpMult; break;
            }
            return Mathf.Max(1, Mathf.RoundToInt(normalXp * catMult));
        }

        public long GetEnemyEssenceReward(int enemyLevel, EnemyRankCategory category)
        {
            int xp = GetEnemyXpReward(enemyLevel, category);
            float mult = category == EnemyRankCategory.Boss ? 0.55f : (category == EnemyRankCategory.Elite ? 0.45f : 0.35f);
            return Math.Max(2L, (long)Mathf.Round(xp * mult));
        }

        public float GetEnemyAttackCooldownMultiplier(int enemyLevel, EnemyRankCategory category)
        {
            int d = Mathf.Max(0, enemyLevel - 1);
            float speedBoost = Mathf.Min(maxEnemyCadenceBoost, d * enemyCadenceBoostPerLevel);
            float catSpeed = category == EnemyRankCategory.Elite ? eliteAttackCadenceMult : 1f;
            float totalSpeed = (1f + speedBoost) * catSpeed;
            return 1f / Mathf.Max(0.5f, totalSpeed);
        }

        public float GetEnemyMoveSpeedMultiplier(int enemyLevel)
        {
            int d = Mathf.Max(0, enemyLevel - 1);
            return 1f + Mathf.Min(maxEnemyMoveSpeedBoost, d * enemyMoveSpeedBoostPerLevel);
        }

        public float GetKillPointsForFlask(EnemyRankCategory category)
        {
            switch (category)
            {
                case EnemyRankCategory.Swarm: return 0.5f;
                case EnemyRankCategory.Elite: return 2.0f;
                case EnemyRankCategory.MiniBoss: return 3.0f;
                case EnemyRankCategory.Boss: return 4.0f;
                default: return 1.0f;
            }
        }
    }
}
