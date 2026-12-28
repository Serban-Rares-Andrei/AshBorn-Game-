using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoloLeveling.Core
{
    public enum SkillBranchSide
    {
        Origin = 0,
        LeftLight = 1,
        RightLight = 2,
        DarkRoot = 3,
        CenterLight = 4
    }

    public enum SkillNodeState
    {
        Locked = 0,
        Available = 1,
        Purchased = 2,
        DormantRoot = 3
    }

    public enum SkillIconType
    {
        Awaken = 0,
        Axe = 1,
        Cleave = 2,
        Shield = 3,
        Parry = 4,
        Shockwave = 5,
        Bow = 6,
        Arrow = 7,
        MultiShot = 8,
        Feather = 9,
        Wind = 10,
        Shuriken = 11,
        Reload = 12,
        ShadowDash = 13,
        Agility = 14,
        Crown = 15,
        LockedRoot = 16,
        Blood = 17,
        Soul = 18,
        Abyss = 19
    }

    public enum HunterStatType
    {
        Strength = 0,
        Dexterity = 1,
        Vitality = 2,
        Agility = 3,
        Perception = 4,
        Intelligence = 5,
        Arcana = 6
    }

    [Serializable]
    public struct SkillStatRequirement
    {
        public HunterStatType stat;
        public int minValue;

        public SkillStatRequirement(HunterStatType stat, int minValue)
        {
            this.stat = stat;
            this.minValue = minValue;
        }
    }

    [Serializable]
    public class SkillNodeDef
    {
        public string id;
        public string displayName;
        public string branchLabel;
        public string description;
        public string parentId;
        public int cost = 1;
        public int requiredLevel = 1;
        public SkillStatRequirement[] statRequirements;
        public Vector2 treePosition;
        public SkillBranchSide side;
        public SkillIconType iconType;
        public bool isCapstone;
        public bool isDarkRoot;
        public bool isDormantRoot;
    }

    [Serializable]
    public struct SkillBonusSummary
    {
        // Universal / Vitals & Trade-Off Penalties
        public float flatMaxHp;
        public float flatMaxMp;
        public float flatDefense;
        public float hpRegenMult;
        public float mpRegenMult;
        public float moveSpeedMult;
        public float flatCritChance;
        public float flatCritMult;
        public float mpCostReduction;
        public float mpCostPenaltyMult;
        public float armorPenaltyMult;
        public float allDamageMult;

        // Active Skill Modifiers [Q] & [R] (Percentage CDR, soft-capped)
        public float skillQCooldownReductionPct;
        public float skillRCooldownReductionPct;
        public float skillQDamageBonus;
        public float skillRDamageBonus;
        public float skillRRadiusBonus;
        public float onKillReduceQRCooldown;

        // Melee / Knight
        public float flatMeleeDamage;
        public float meleeDamageMult;
        public float meleeReachMult;
        public float meleeLungeMult;
        public float meleeRecoveryReduction;
        public float meleeFinisherBonusMult;
        public float meleeHitMpRestore;
        public float blockDamageTakenRatio; // 0 = use GameBalanceConfig default (0.38f)
        public float guardMoveSpeedMult;
        public float parryWindowBonus;
        public float parryHealHp;
        public float parryRestoreMp;
        public bool knightSunderArmor;
        public bool knightParryCounterWave;
        public bool knightDashShieldBash;
        public bool knightVanguardBanner;
        public bool knightBloodlustDash;
        public float knightWhirlwindPullStrength;

        // Bow / Archer
        public float flatBowDamage;
        public float bowDamageMult;
        public float bowVelocityMult;
        public float bowChargeSpeedMult;
        public float bowRecoveryReduction;
        public float bowFullChargeBonusMult;
        public float bowAimMoveMult;
        public int bowVolleyExtraArrows;
        public float bowHitMpRestore;
        public float evasiveSurvivalBonus;
        public int archerPiercingCount;
        public float archerArrowRainRadiusBonus;
        public bool archerRollInstantDraw;
        public bool archerGaleDecoyRoll;
        public float archerLongshotMaxBonus;
        public bool archerHawkeyeMark;
        public bool archerCelestialHoming;
        public bool archerDarkBloodLeechCrit;
        public float archerShadowKillExplosionRatio;

        // Shuriken / Ninja
        public float flatShurikenDamage;
        public float shurikenDamageMult;
        public float shurikenVelocityMult;
        public int shurikenExtraAmmo;
        public float shurikenReloadSpeedMult;
        public float shurikenFireRateReduction;
        public int shurikenFanExtraCount;
        public bool critRestoresShurikenAndMp;
        public float shadowBlinkExtraDistance;
        public float shadowDashRestoreMp;
        public float ambushBuffDuration;
        public float ambushBonusDamageMult;
        public float ambushBonusCrit;
        public float ninjaVenomBleedRatio;
        public int ninjaFanExtraStars;
        public bool ninjaDashReloadsAmmo;
        public float dashFlatCooldownPenalty;
        public bool ninjaDashRazorNova;
        public float ninjaPointBlankBonus;
        public bool ninjaLastStarFinale;
        public bool ninjaCrimsonSacrificeClip;
        public float ninjaOnKillResetQ;
        public bool ninjaCloneVenomAndMp;

        // Shared Dash & Passive Hooks
        public float dashCooldownReductionPct;
        public float dashSpeedMult;
        public float guardBlockRestoreMp;
        public float meleeStaggerBonus;
        public float arrowStaggerBonus;
        public float rollBuffDuration;
        public float rollBuffMoveSpeed;
        public float rollBuffCrit;
        public float twinStarChance;
        public float twinArrowExtraDamageRatio;

        // Dark Roots (Pactul Monarhului Umbrelor — Trade-Offs & Soft-Capped Sustain)
        public float lifestealPercent;
        public float lifestealChargedBonus;
        public float hpRegenPenaltyMult;
        public float lowHpThreshold;
        public float lowHpDamageBonus;
        public float lowHpSpeedBonus;
        public float incomingDamageTakenMult;
        public float maxHpPenaltyMult;
        public float maxMpPenaltyMult;
        public float onKillRestoreMpPct;
        public float onKillRestoreHpPct;
        public float onKillDashCooldownReduction;
        public int onKillRestoreAmmo;
        public float onKillMoveSpeedBonus;
        public float onKillMoveSpeedDuration;
        public float executeHpThreshold;
        public float executeBonusDamage;
        public float darkOverloadStaggerBonus;
        public float abyssalFinisherBonus;
        public float abyssalFinisherHpCostPct;
        public float blightedFullChargeBonus;
        public float blightedFullChargeHpCostPct;
        public float abyssalCritBonusDamage;
        public bool hasSecondWind;
        public float secondWindHealPct;
        public bool hasShadowMeleePulse;
        public bool hasShadowEchoArrows;
        public bool hasShadowDashClone;
        public bool unlocksKnightWhirlwindQ;
        public bool unlocksKnightLeapSlamR;
        public bool unlocksArcherArrowRainQ;
        public bool unlocksNinjaFanQ;
        public bool unlocksNinjaGiantShurikenR;
    }

    public static class SkillTreeCatalog
    {
        // Canonical 30-node tree coordinates shared cleanly inside 1280x920 tree canvas.
        public static readonly Vector2 PosOrigin = new Vector2(0f, -86f);

        // Center Crown Branch (4 nodes)
        public static readonly Vector2 PosC1 = new Vector2(0f, 56f);
        public static readonly Vector2 PosC2 = new Vector2(-34f, 162f);
        public static readonly Vector2 PosC3 = new Vector2(34f, 268f);
        public static readonly Vector2 PosC4 = new Vector2(0f, 374f);

        // Left Light Branch (8 nodes)
        public static readonly Vector2 PosL1 = new Vector2(-168f, 74f);
        public static readonly Vector2 PosL2 = new Vector2(-308f, 158f);
        public static readonly Vector2 PosL3a = new Vector2(-192f, 266f);
        public static readonly Vector2 PosL3b = new Vector2(-456f, 146f);
        public static readonly Vector2 PosL4a = new Vector2(-345f, 278f);
        public static readonly Vector2 PosL4b = new Vector2(-552f, 250f);
        public static readonly Vector2 PosL5a = new Vector2(-232f, 384f);
        public static readonly Vector2 PosL5b = new Vector2(-446f, 376f);

        // Right Light Branch (8 nodes)
        public static readonly Vector2 PosR1 = new Vector2(168f, 74f);
        public static readonly Vector2 PosR2 = new Vector2(308f, 158f);
        public static readonly Vector2 PosR3a = new Vector2(192f, 266f);
        public static readonly Vector2 PosR3b = new Vector2(456f, 146f);
        public static readonly Vector2 PosR4a = new Vector2(345f, 278f);
        public static readonly Vector2 PosR4b = new Vector2(552f, 250f);
        public static readonly Vector2 PosR5a = new Vector2(232f, 384f);
        public static readonly Vector2 PosR5b = new Vector2(446f, 376f);

        // Dark Roots below ground line (9 nodes)
        public static readonly Vector2 PosRootC1 = new Vector2(0f, -196f);
        public static readonly Vector2 PosRootC2 = new Vector2(0f, -296f);
        public static readonly Vector2 PosRootC3 = new Vector2(0f, -396f);
        public static readonly Vector2 PosRootL1 = new Vector2(-156f, -192f);
        public static readonly Vector2 PosRootL2 = new Vector2(-298f, -264f);
        public static readonly Vector2 PosRootL3 = new Vector2(-448f, -334f);
        public static readonly Vector2 PosRootR1 = new Vector2(156f, -192f);
        public static readonly Vector2 PosRootR2 = new Vector2(298f, -264f);
        public static readonly Vector2 PosRootR3 = new Vector2(448f, -334f);

        private static readonly Dictionary<HeroClassType, List<SkillNodeDef>> CachedTrees =
            new Dictionary<HeroClassType, List<SkillNodeDef>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void InvalidateCache()
        {
            CachedTrees.Clear();
        }

        public static IReadOnlyList<SkillNodeDef> GetTreeForClass(HeroClassType heroClass)
        {
            if (CachedTrees.TryGetValue(heroClass, out var list))
                return list;

            list = BuildTreeForClass(heroClass);
            CachedTrees[heroClass] = list;
            return list;
        }

        public static SkillNodeDef FindNode(HeroClassType heroClass, string nodeId)
        {
            var nodes = GetTreeForClass(heroClass);
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].id == nodeId) return nodes[i];
            }
            return null;
        }

        public static SkillBonusSummary ComputeBonuses(HeroClassType heroClass, HashSet<string> purchasedIds)
        {
            var b = new SkillBonusSummary
            {
                hpRegenMult = 1f,
                mpRegenMult = 1f,
                moveSpeedMult = 1f,
                allDamageMult = 1f,
                meleeDamageMult = 1f,
                meleeReachMult = 1f,
                meleeLungeMult = 1f,
                guardMoveSpeedMult = 1f,
                bowDamageMult = 1f,
                bowVelocityMult = 1f,
                bowChargeSpeedMult = 1f,
                bowAimMoveMult = 1f,
                shurikenDamageMult = 1f,
                shurikenVelocityMult = 1f,
                shurikenReloadSpeedMult = 1f,
                dashSpeedMult = 1f
            };

            if (purchasedIds == null || purchasedIds.Count == 0) return b;

            switch (heroClass)
            {
                case HeroClassType.Knight:
                    ApplyKnightBonuses(purchasedIds, ref b);
                    break;
                case HeroClassType.Archer:
                    ApplyArcherBonuses(purchasedIds, ref b);
                    break;
                case HeroClassType.Ninja:
                    ApplyNinjaBonuses(purchasedIds, ref b);
                    break;
            }

            b.armorPenaltyMult = Mathf.Clamp(b.armorPenaltyMult, 0f, 0.45f);
            b.maxHpPenaltyMult = Mathf.Clamp(b.maxHpPenaltyMult, 0f, 0.35f);
            b.maxMpPenaltyMult = Mathf.Clamp(b.maxMpPenaltyMult, 0f, 0.35f);
            b.hpRegenPenaltyMult = Mathf.Clamp01(b.hpRegenPenaltyMult);
            return b;
        }

        private static void ApplyKnightBonuses(HashSet<string> ids, ref SkillBonusSummary b)
        {
            if (ids.Contains("knight_origin"))
            {
                b.flatMaxHp += 8f;
                b.flatMeleeDamage += 1.5f;
            }

            // Left: War Axe (Additive damage progression + deliberate trade-offs)
            if (ids.Contains("knight_l1")) b.meleeDamageMult += 0.08f;
            if (ids.Contains("knight_l2"))
            {
                b.unlocksKnightWhirlwindQ = true;
                b.meleeReachMult += 0.14f;
                b.meleeLungeMult += 0.08f;
            }
            if (ids.Contains("knight_l3a"))
            {
                b.flatCritChance += 0.05f;
                b.flatCritMult += 0.14f;
                b.armorPenaltyMult += 0.08f;
            }
            if (ids.Contains("knight_l3b"))
            {
                b.meleeRecoveryReduction += 0.10f;
                b.meleeFinisherBonusMult += 0.10f;
            }
            if (ids.Contains("knight_l4a"))
            {
                b.meleeDamageMult += 0.09f;
                b.meleeStaggerBonus += 0.20f;
                b.mpCostPenaltyMult += 0.12f;
            }
            if (ids.Contains("knight_l4b"))
            {
                b.knightSunderArmor = true;
            }
            if (ids.Contains("knight_l5a"))
            {
                b.skillQDamageBonus += 0.20f;
                b.skillQCooldownReductionPct += 0.12f;
                b.knightWhirlwindPullStrength += 1f;
                b.mpCostPenaltyMult += 0.15f;
            }
            if (ids.Contains("knight_l5b"))
            {
                b.meleeDamageMult += 0.14f;
                b.flatCritChance += 0.04f;
                b.meleeHitMpRestore += 0.8f;
                b.maxHpPenaltyMult += 0.06f;
            }

            // Right: Heavy Guard
            if (ids.Contains("knight_r1"))
            {
                b.flatMaxHp += 12f;
                b.flatDefense += 2.0f;
            }
            if (ids.Contains("knight_r2"))
            {
                b.blockDamageTakenRatio = 0.26f;
                b.guardMoveSpeedMult += 0.12f;
                b.allDamageMult -= 0.04f;
            }
            if (ids.Contains("knight_r3a"))
            {
                b.parryWindowBonus += 0.08f;
                b.parryHealHp += 5f;
                b.parryRestoreMp += 3f;
            }
            if (ids.Contains("knight_r3b"))
            {
                b.dashCooldownReductionPct += 0.12f;
                b.moveSpeedMult += 0.05f;
            }
            if (ids.Contains("knight_r4a"))
            {
                b.guardBlockRestoreMp += 1.2f;
                b.dashCooldownReductionPct += 0.08f;
                b.flatMaxHp += 14f;
            }
            if (ids.Contains("knight_r4b"))
            {
                b.knightParryCounterWave = true;
            }
            if (ids.Contains("knight_r5a"))
            {
                b.knightDashShieldBash = true;
            }
            if (ids.Contains("knight_r5b"))
            {
                b.flatMaxHp += 28f;
                b.flatMaxMp += 8f;
                b.flatDefense += 3.5f;
                b.hpRegenMult += 0.25f;
                b.moveSpeedMult -= 0.05f;
            }

            // Center Crown: Warlord
            if (ids.Contains("knight_c1"))
            {
                b.flatMaxHp += 10f;
                b.flatDefense += 1.2f;
                b.mpCostReduction += 0.10f;
            }
            if (ids.Contains("knight_c2"))
            {
                b.unlocksKnightLeapSlamR = true;
                b.skillRDamageBonus += 0.22f;
                b.skillRRadiusBonus += 1.2f;
            }
            if (ids.Contains("knight_c3"))
            {
                b.knightVanguardBanner = true;
            }
            if (ids.Contains("knight_c4"))
            {
                b.flatMaxHp += 22f;
                b.allDamageMult += 0.10f;
                b.skillRCooldownReductionPct += 0.15f;
            }

            // Knight Dark Roots (High Risk / Real Pact Costs)
            if (ids.Contains("knight_root_l1"))
            {
                b.lifestealPercent += 0.025f;
                b.hpRegenPenaltyMult = Mathf.Max(b.hpRegenPenaltyMult, 0.60f);
            }
            if (ids.Contains("knight_root_l2"))
            {
                b.lowHpThreshold = Mathf.Max(b.lowHpThreshold, 0.45f);
                b.lowHpDamageBonus += 0.15f;
                b.lowHpSpeedBonus += 0.10f;
                b.incomingDamageTakenMult += 0.10f;
            }
            if (ids.Contains("knight_root_l3"))
            {
                b.knightBloodlustDash = true;
                b.maxMpPenaltyMult += 0.12f;
            }
            if (ids.Contains("knight_root_r1"))
            {
                b.onKillRestoreMpPct += 0.10f;
                b.onKillRestoreHpPct += 0.04f;
                b.armorPenaltyMult += 0.08f;
            }
            if (ids.Contains("knight_root_r2"))
            {
                b.executeHpThreshold = Mathf.Max(b.executeHpThreshold, 0.28f);
                b.executeBonusDamage += 0.16f;
                b.darkOverloadStaggerBonus += 0.15f;
                b.mpCostPenaltyMult += 0.10f;
            }
            if (ids.Contains("knight_root_r3"))
            {
                b.onKillReduceQRCooldown += 0.9f;
                b.incomingDamageTakenMult += 0.08f;
            }
            if (ids.Contains("knight_root_c1"))
            {
                b.abyssalFinisherBonus += 0.18f;
                b.abyssalFinisherHpCostPct += 0.04f;
                b.darkOverloadStaggerBonus += 0.30f;
            }
            if (ids.Contains("knight_root_c2"))
            {
                b.hasShadowMeleePulse = true;
                b.maxHpPenaltyMult += 0.10f;
            }
            if (ids.Contains("knight_root_c3"))
            {
                b.hasSecondWind = true;
                b.secondWindHealPct = Mathf.Max(b.secondWindHealPct, 0.25f);
                b.executeBonusDamage += 0.08f;
                b.maxHpPenaltyMult += 0.08f;
            }
        }

        private static void ApplyArcherBonuses(HashSet<string> ids, ref SkillBonusSummary b)
        {
            if (ids.Contains("archer_origin"))
            {
                b.flatMaxHp += 7f;
                b.flatBowDamage += 1.6f;
            }

            // Left: Precision & Rapid Draw
            if (ids.Contains("archer_l1"))
            {
                b.bowDamageMult += 0.08f;
                b.bowVelocityMult += 0.10f;
            }
            if (ids.Contains("archer_l2"))
            {
                b.unlocksArcherArrowRainQ = true;
                b.bowChargeSpeedMult += 0.18f;
                b.bowRecoveryReduction += 0.08f;
            }
            if (ids.Contains("archer_l3a"))
            {
                b.flatCritChance += 0.06f;
                b.flatCritMult += 0.16f;
                b.armorPenaltyMult += 0.08f;
            }
            if (ids.Contains("archer_l3b"))
            {
                b.bowFullChargeBonusMult += 0.16f;
                b.bowChargeSpeedMult -= 0.06f;
            }
            if (ids.Contains("archer_l4a"))
            {
                b.twinArrowExtraDamageRatio = 0.42f;
                b.bowDamageMult += 0.07f;
                b.arrowStaggerBonus += 0.14f;
            }
            if (ids.Contains("archer_l4b"))
            {
                b.archerPiercingCount += 2;
                b.bowVelocityMult += 0.10f;
            }
            if (ids.Contains("archer_l5a"))
            {
                b.skillQDamageBonus += 0.20f;
                b.archerArrowRainRadiusBonus += 0.9f;
                b.skillQCooldownReductionPct += 0.12f;
                b.mpCostPenaltyMult += 0.15f;
            }
            if (ids.Contains("archer_l5b"))
            {
                b.bowDamageMult += 0.14f;
                b.flatCritChance += 0.04f;
                b.bowHitMpRestore += 0.8f;
                b.maxHpPenaltyMult += 0.06f;
            }

            // Right: Windstride & Evasion
            if (ids.Contains("archer_r1"))
            {
                b.moveSpeedMult += 0.06f;
                b.flatMaxMp += 6f;
            }
            if (ids.Contains("archer_r2"))
            {
                b.dashCooldownReductionPct += 0.12f;
                b.dashSpeedMult += 0.10f;
            }
            if (ids.Contains("archer_r3a"))
            {
                b.bowAimMoveMult += 0.22f;
            }
            if (ids.Contains("archer_r3b"))
            {
                b.mpRegenMult += 0.25f;
                b.flatMaxMp += 10f;
                b.moveSpeedMult += 0.04f;
            }
            if (ids.Contains("archer_r4a"))
            {
                b.rollBuffDuration = Mathf.Max(b.rollBuffDuration, 2.2f);
                b.rollBuffMoveSpeed += 0.10f;
                b.rollBuffCrit += 0.06f;
            }
            if (ids.Contains("archer_r4b"))
            {
                b.archerRollInstantDraw = true; // +38% faster draw on next shot after roll
            }
            if (ids.Contains("archer_r5a"))
            {
                b.archerGaleDecoyRoll = true;
            }
            if (ids.Contains("archer_r5b"))
            {
                b.moveSpeedMult += 0.08f;
                b.flatMaxHp += 16f;
                b.flatCritChance += 0.05f;
                b.evasiveSurvivalBonus += 0.08f;
                b.allDamageMult -= 0.04f;
            }

            // Center Crown: Horizon Hunter
            if (ids.Contains("archer_c1"))
            {
                b.flatMaxHp += 8f;
                b.flatMaxMp += 8f;
                b.mpCostReduction += 0.10f;
            }
            if (ids.Contains("archer_c2"))
            {
                b.archerLongshotMaxBonus += 0.18f;
            }
            if (ids.Contains("archer_c3"))
            {
                b.archerHawkeyeMark = true;
            }
            if (ids.Contains("archer_c4"))
            {
                b.bowDamageMult += 0.10f;
                b.flatCritMult += 0.16f;
                b.archerCelestialHoming = true;
                b.skillRCooldownReductionPct += 0.15f;
            }

            // Archer Dark Roots
            if (ids.Contains("archer_root_l1"))
            {
                b.lifestealPercent += 0.022f;
                b.lifestealChargedBonus += 0.012f;
                b.hpRegenPenaltyMult = Mathf.Max(b.hpRegenPenaltyMult, 0.60f);
            }
            if (ids.Contains("archer_root_l2"))
            {
                b.lowHpThreshold = Mathf.Max(b.lowHpThreshold, 0.45f);
                b.lowHpDamageBonus += 0.15f;
                b.lowHpSpeedBonus += 0.14f;
                b.maxHpPenaltyMult += 0.10f;
            }
            if (ids.Contains("archer_root_l3"))
            {
                b.archerDarkBloodLeechCrit = true;
                b.incomingDamageTakenMult += 0.10f;
            }
            if (ids.Contains("archer_root_r1"))
            {
                b.onKillRestoreMpPct += 0.12f;
                b.onKillRestoreHpPct += 0.04f;
                b.armorPenaltyMult += 0.08f;
            }
            if (ids.Contains("archer_root_r2"))
            {
                b.executeHpThreshold = Mathf.Max(b.executeHpThreshold, 0.28f);
                b.executeBonusDamage += 0.18f;
                b.onKillMoveSpeedBonus += 0.12f;
                b.onKillMoveSpeedDuration = Mathf.Max(b.onKillMoveSpeedDuration, 2.5f);
                b.mpCostPenaltyMult += 0.10f;
            }
            if (ids.Contains("archer_root_r3"))
            {
                b.archerShadowKillExplosionRatio += 0.38f;
                b.maxMpPenaltyMult += 0.12f;
            }
            if (ids.Contains("archer_root_c1"))
            {
                b.blightedFullChargeBonus += 0.18f;
                b.blightedFullChargeHpCostPct += 0.04f;
                b.darkOverloadStaggerBonus += 0.28f;
            }
            if (ids.Contains("archer_root_c2"))
            {
                b.hasShadowEchoArrows = true;
                b.maxHpPenaltyMult += 0.08f;
            }
            if (ids.Contains("archer_root_c3"))
            {
                b.hasSecondWind = true;
                b.secondWindHealPct = Mathf.Max(b.secondWindHealPct, 0.25f);
                b.arrowStaggerBonus += 0.14f;
                b.maxHpPenaltyMult += 0.08f;
            }
        }

        private static void ApplyNinjaBonuses(HashSet<string> ids, ref SkillBonusSummary b)
        {
            if (ids.Contains("ninja_origin"))
            {
                b.flatMaxHp += 6f;
                b.flatMaxMp += 6f;
                b.flatShurikenDamage += 1.2f;
            }

            // Left: Crimson Shuriken & Venom
            if (ids.Contains("ninja_l1"))
            {
                b.shurikenDamageMult += 0.08f;
                b.shurikenVelocityMult += 0.10f;
            }
            if (ids.Contains("ninja_l2"))
            {
                b.unlocksNinjaFanQ = true;
                b.shurikenExtraAmmo += 2;
                b.shurikenReloadSpeedMult += 0.20f;
            }
            if (ids.Contains("ninja_l3a"))
            {
                b.flatCritChance += 0.06f;
                b.flatCritMult += 0.16f;
                b.armorPenaltyMult += 0.08f;
            }
            if (ids.Contains("ninja_l3b"))
            {
                b.shurikenFireRateReduction += 0.12f;
                b.shurikenExtraAmmo += 1;
            }
            if (ids.Contains("ninja_l4a"))
            {
                b.twinStarChance += 0.22f;
                b.shurikenDamageMult += 0.07f;
            }
            if (ids.Contains("ninja_l4b"))
            {
                b.ninjaVenomBleedRatio += 0.22f;
            }
            if (ids.Contains("ninja_l5a"))
            {
                b.ninjaFanExtraStars += 2;
                b.skillQDamageBonus += 0.16f;
                b.skillQCooldownReductionPct += 0.12f;
                b.mpCostPenaltyMult += 0.15f;
            }
            if (ids.Contains("ninja_l5b"))
            {
                b.shurikenDamageMult += 0.14f;
                b.flatCritChance += 0.04f;
                b.critRestoresShurikenAndMp = true;
                b.maxHpPenaltyMult += 0.06f;
            }

            // Right: Shadow Dash & Mobility
            if (ids.Contains("ninja_r1"))
            {
                b.moveSpeedMult += 0.06f;
                b.flatMaxMp += 8f;
            }
            if (ids.Contains("ninja_r2"))
            {
                b.shadowBlinkExtraDistance += 1.4f;
                b.dashCooldownReductionPct += 0.12f;
            }
            if (ids.Contains("ninja_r3a"))
            {
                b.ambushBuffDuration = Mathf.Max(b.ambushBuffDuration, 2.2f);
                b.ambushBonusDamageMult += 0.18f;
                b.ambushBonusCrit += 0.10f;
            }
            if (ids.Contains("ninja_r3b"))
            {
                b.mpRegenMult += 0.25f;
                b.flatMaxMp += 10f;
                b.shadowDashRestoreMp += 2.0f;
            }
            if (ids.Contains("ninja_r4a"))
            {
                b.dashCooldownReductionPct += 0.10f;
                b.flatCritMult += 0.12f;
                b.moveSpeedMult += 0.05f;
            }
            if (ids.Contains("ninja_r4b"))
            {
                b.ninjaDashReloadsAmmo = true; // Refills +2 stars, +0.25s Dash CD trade-off
                b.dashFlatCooldownPenalty += 0.25f;
            }
            if (ids.Contains("ninja_r5a"))
            {
                b.ninjaDashRazorNova = true;
                b.mpCostPenaltyMult += 0.10f;
            }
            if (ids.Contains("ninja_r5b"))
            {
                b.moveSpeedMult += 0.08f;
                b.flatMaxHp += 16f;
                b.flatMaxMp += 10f;
                b.allDamageMult += 0.09f;
            }

            // Center Crown: Shinobi Mastery
            if (ids.Contains("ninja_c1"))
            {
                b.flatMaxHp += 8f;
                b.flatMaxMp += 8f;
                b.mpCostReduction += 0.12f;
            }
            if (ids.Contains("ninja_c2"))
            {
                b.unlocksNinjaGiantShurikenR = true;
                b.ninjaPointBlankBonus += 0.15f;
            }
            if (ids.Contains("ninja_c3"))
            {
                b.ninjaLastStarFinale = true;
            }
            if (ids.Contains("ninja_c4"))
            {
                b.shurikenDamageMult += 0.10f;
                b.flatCritMult += 0.16f;
                b.skillRCooldownReductionPct += 0.15f;
                b.skillRDamageBonus += 0.20f;
            }

            // Ninja Dark Roots
            if (ids.Contains("ninja_root_l1"))
            {
                b.lifestealPercent += 0.022f;
                b.hpRegenPenaltyMult = Mathf.Max(b.hpRegenPenaltyMult, 0.60f);
            }
            if (ids.Contains("ninja_root_l2"))
            {
                b.lowHpThreshold = Mathf.Max(b.lowHpThreshold, 0.45f);
                b.lowHpDamageBonus += 0.15f;
                b.lowHpSpeedBonus += 0.12f;
                b.incomingDamageTakenMult += 0.10f;
            }
            if (ids.Contains("ninja_root_l3"))
            {
                b.ninjaCrimsonSacrificeClip = true;
            }
            if (ids.Contains("ninja_root_r1"))
            {
                b.onKillRestoreMpPct += 0.12f;
                b.onKillRestoreAmmo += 2;
                b.onKillDashCooldownReduction += 0.35f;
                b.armorPenaltyMult += 0.08f;
            }
            if (ids.Contains("ninja_root_r2"))
            {
                b.executeHpThreshold = Mathf.Max(b.executeHpThreshold, 0.28f);
                b.executeBonusDamage += 0.18f;
                b.mpCostPenaltyMult += 0.10f;
            }
            if (ids.Contains("ninja_root_r3"))
            {
                b.ninjaOnKillResetQ += 1.0f;
                b.maxMpPenaltyMult += 0.12f;
            }
            if (ids.Contains("ninja_root_c1"))
            {
                b.abyssalCritBonusDamage += 0.15f;
                b.darkOverloadStaggerBonus += 0.28f;
                b.maxMpPenaltyMult += 0.14f;
            }
            if (ids.Contains("ninja_root_c2"))
            {
                b.hasShadowDashClone = true;
                b.maxHpPenaltyMult += 0.08f;
            }
            if (ids.Contains("ninja_root_c3"))
            {
                b.hasSecondWind = true;
                b.secondWindHealPct = Mathf.Max(b.secondWindHealPct, 0.25f);
                b.ninjaCloneVenomAndMp = true;
                b.maxHpPenaltyMult += 0.08f;
            }
        }

        private static List<SkillNodeDef> BuildTreeForClass(HeroClassType cls)
        {
            var nodes = new List<SkillNodeDef>(32);

            switch (cls)
            {
                case HeroClassType.Knight:
                    nodes.Add(Make("knight_origin", "Iron Oath", "Trunk Origin", "Bind yourself to vanguard steel.\n+8 Max HP  ·  +1.5 War Axe Damage.", null, 1, PosOrigin, SkillBranchSide.Origin, SkillIconType.Awaken));
                    // Left Branch: War Axe (8)
                    nodes.Add(Make("knight_l1", "Heavy Edge", "War Axe Branch", "Hone the weight and edge of every cleave.\n+8% War Axe Damage (Additive).", "knight_origin", 3, PosL1, SkillBranchSide.LeftLight, SkillIconType.Axe, statReqs: Req(HunterStatType.Strength, 4)));
                    nodes.Add(Make("knight_l2", "Cyclone Cleave [Q]", "Active Q Skill · War Axe", "Spin with your war axe in a roaring whirlwind.\nUnlocks Skill [Q]: Whirlwind AoE  ·  +14% Melee Reach  ·  +8% Lunge.", "knight_l1", 7, PosL2, SkillBranchSide.LeftLight, SkillIconType.Cleave, statReqs: Req(HunterStatType.Strength, 7, HunterStatType.Agility, 3)));
                    nodes.Add(Make("knight_l3a", "Executioner's Eye", "War Axe Branch", "Strike vulnerable seams in armor with reckless focus.\n+5% Crit Chance  ·  +14% Crit Multiplier.\nTrade-off: -8% Physical Armor.", "knight_l2", 10, PosL3a, SkillBranchSide.LeftLight, SkillIconType.Axe, statReqs: Req(HunterStatType.Dexterity, 7, HunterStatType.Perception, 4)));
                    nodes.Add(Make("knight_l3b", "Relentless Swing", "War Axe Branch", "Chain combos faster with heavier finishers.\n-10% Melee Recovery  ·  +10% Combo Finisher Damage.", "knight_l2", 12, PosL3b, SkillBranchSide.LeftLight, SkillIconType.Cleave, statReqs: Req(HunterStatType.Strength, 10, HunterStatType.Dexterity, 6)));
                    nodes.Add(Make("knight_l4a", "Crushing Weight", "War Axe Branch", "Put devastating momentum behind every swing.\n+9% War Axe Damage  ·  +20% Stagger.\nTrade-off: +12% Skill MP Cost.", "knight_l2", 14, PosL4a, SkillBranchSide.LeftLight, SkillIconType.Shockwave, statReqs: Req(HunterStatType.Strength, 13, HunterStatType.Vitality, 7)));
                    nodes.Add(Make("knight_l4b", "Sunder Armor", "War Axe · Debuff", "Heavy axe blows fracture enemy defenses.\nWar Axe hits shred 25% of Enemy Armor & +10% Melee Vuln for 4s.", "knight_l3b", 16, PosL4b, SkillBranchSide.LeftLight, SkillIconType.Axe, statReqs: Req(HunterStatType.Strength, 14, HunterStatType.Dexterity, 9)));
                    nodes.Add(Make("knight_l5a", "Crimson Tempest", "War Axe · [Q+]", "Turn Cyclone Cleave into a relentless vortex.\n+20% [Q] Damage  ·  +12% [Q] CDR  ·  Pulls nearby foes.\nTrade-off: +15% Skill MP Cost.", "knight_l3a", 18, PosL5a, SkillBranchSide.LeftLight, SkillIconType.Cleave, cost: 2, statReqs: Req(HunterStatType.Strength, 15, HunterStatType.Intelligence, 8)));
                    nodes.Add(Make("knight_l5b", "Monarch's Guillotine", "War Axe Capstone", "Peak mastery of the crimson axe.\n+14% War Axe Damage  ·  +4% Crit  ·  Hits restore +0.8 MP (0.6s CD).\nTrade-off: -6% Max HP.", "knight_l4a", 22, PosL5b, SkillBranchSide.LeftLight, SkillIconType.Crown, isCapstone: true, cost: 2, statReqs: Req(HunterStatType.Strength, 18, HunterStatType.Dexterity, 12)));

                    // Right Branch: Heavy Guard (8)
                    nodes.Add(Make("knight_r1", "Tempered Plate", "Heavy Guard Branch", "Reinforce your vanguard breastplate.\n+12 Max HP  ·  +2.0 Physical Armor.", "knight_origin", 3, PosR1, SkillBranchSide.RightLight, SkillIconType.Shield, statReqs: Req(HunterStatType.Vitality, 4)));
                    nodes.Add(Make("knight_r2", "Bastion Stance", "Heavy Guard Branch", "Hold the line beneath crushing blows.\nBlock damage reduced (38% -> 26%)  ·  +12% Guard Walk Speed.\nTrade-off: -4% Attack Damage.", "knight_r1", 7, PosR2, SkillBranchSide.RightLight, SkillIconType.Shield, statReqs: Req(HunterStatType.Vitality, 7, HunterStatType.Strength, 5)));
                    nodes.Add(Make("knight_r3a", "Riposte Timing", "Heavy Guard Branch", "Refine Perfect Parry timing and counter-recovery.\n+0.08s Parry Window  ·  Parry restores +5 HP & +3 MP (4s CD).", "knight_r2", 10, PosR3a, SkillBranchSide.RightLight, SkillIconType.Parry, statReqs: Req(HunterStatType.Dexterity, 8)));
                    nodes.Add(Make("knight_r3b", "Armored Momentum", "Heavy Guard Branch", "Drive forward despite heavy plate.\n+12% Armored Charge CDR  ·  +5% Move Speed.", "knight_r2", 12, PosR3b, SkillBranchSide.RightLight, SkillIconType.Agility, statReqs: Req(HunterStatType.Vitality, 9, HunterStatType.Agility, 5)));
                    nodes.Add(Make("knight_r4a", "Vanguard Resolve", "Heavy Guard Branch", "Turn blocked blows into endurance.\nBlocking restores +1.2 MP  ·  +8% Dash CDR  ·  +14 Max HP.", "knight_r2", 14, PosR4a, SkillBranchSide.RightLight, SkillIconType.Shield, statReqs: Req(HunterStatType.Vitality, 12, HunterStatType.Arcana, 6)));
                    nodes.Add(Make("knight_r4b", "Thorns Retaliation", "Heavy Guard · Counter", "Punish reckless attackers automatically.\nPerfect Parry unleashes Counter Wave (95% Dmg); Blocks reflect 20%.", "knight_r3b", 16, PosR4b, SkillBranchSide.RightLight, SkillIconType.Parry, statReqs: Req(HunterStatType.Dexterity, 11, HunterStatType.Vitality, 11)));
                    nodes.Add(Make("knight_r5a", "Bulwark Charge", "Heavy Guard · Bash", "Turn Armored Charge into a battering ram.\nDash impacts deal 70% Melee Dmg & grant 12% Mitigation for 2.5s.", "knight_r3a", 18, PosR5a, SkillBranchSide.RightLight, SkillIconType.Shield, cost: 2, statReqs: Req(HunterStatType.Strength, 13, HunterStatType.Vitality, 14)));
                    nodes.Add(Make("knight_r5b", "Unbreakable Aegis", "Heavy Guard Capstone", "Stand unyielding at the heart of battle.\n+28 Max HP  ·  +8 Max MP  ·  +3.5 Armor  ·  +25% Out-of-Combat Regen.\nTrade-off: -5% Move Speed.", "knight_r4a", 22, PosR5b, SkillBranchSide.RightLight, SkillIconType.Crown, isCapstone: true, cost: 2, statReqs: Req(HunterStatType.Vitality, 18, HunterStatType.Dexterity, 11)));

                    // Center Crown: Warlord (4)
                    nodes.Add(Make("knight_c1", "Battlefield Grit", "Warlord Crown", "Conserve mana and endure longer skirmishes.\n+10 Max HP  ·  +1.2 Armor  ·  -10% Skill MP Costs.", "knight_origin", 5, PosC1, SkillBranchSide.CenterLight, SkillIconType.Shield, statReqs: Req(HunterStatType.Vitality, 5, HunterStatType.Arcana, 3)));
                    nodes.Add(Make("knight_c2", "Skybreaker Leap [R]", "Active R Skill · Warlord", "Leap into the air and crush a single foe with a two-handed overhead war-axe slam.\nUnlocks Skill [R]: Overhead Leap Slam  ·  +22% [R] Slam Dmg  ·  +1.2m Leap Target Range.", "knight_c1", 12, PosC2, SkillBranchSide.CenterLight, SkillIconType.Axe, statReqs: Req(HunterStatType.Strength, 10, HunterStatType.Dexterity, 7)));
                    nodes.Add(Make("knight_c3", "Vanguard Banner", "Warlord · Momentum", "Build steady frontline battle fervor.\nEvery 3rd melee hit grants +3% Damage (up to 4 stacks for 5s).", "knight_c2", 16, PosC3, SkillBranchSide.CenterLight, SkillIconType.Axe, cost: 2, statReqs: Req(HunterStatType.Strength, 13, HunterStatType.Intelligence, 7)));
                    nodes.Add(Make("knight_c4", "Colossus Crown", "Warlord Capstone", "Ascend to supreme vanguard mastery.\n+22 Max HP  ·  +10% All Damage  ·  +15% [R] Leap Slam CDR.", "knight_c3", 25, PosC4, SkillBranchSide.CenterLight, SkillIconType.Crown, isCapstone: true, cost: 3, statReqs: Req(HunterStatType.Strength, 20, HunterStatType.Vitality, 16, HunterStatType.Dexterity, 12)));

                    // Knight Dark Roots (9)
                    nodes.Add(MakeRoot("knight_root_l1", "Bloodforged Edge", "Blood Pact (West)", "War Axe hits leech 2.5% of damage dealt (50% vs Bosses).\nPact: -60% out-of-combat HP regeneration.", "knight_origin", 1, 8, PosRootL1, SkillIconType.Blood, statReqs: Req(HunterStatType.Strength, 8, HunterStatType.Intelligence, 4)));
                    nodes.Add(MakeRoot("knight_root_l2", "Crimson Berserker", "Blood Pact (West)", "Below 45% HP: +15% Melee Damage & +10% Attack Speed.\nPact: +10% incoming damage taken.", "knight_root_l1", 1, 14, PosRootL2, SkillIconType.Axe, statReqs: Req(HunterStatType.Strength, 13, HunterStatType.Agility, 6)));
                    nodes.Add(MakeRoot("knight_root_l3", "Bloodlust Howl", "Blood Pact (West)", "Below 45% HP: Charge impacts heal 3.5 HP & +10% Dash Speed.\nPact: -12% Max MP.", "knight_root_l2", 2, 20, PosRootL3, SkillIconType.Blood, statReqs: Req(HunterStatType.Strength, 16, HunterStatType.Dexterity, 10)));
                    nodes.Add(MakeRoot("knight_root_r1", "Soul Siphon", "Shadow Harvest (East)", "Slaying non-trivial enemies restores +10% Max MP & +4% Max HP.\nPact: -8% Physical Armor.", "knight_origin", 1, 8, PosRootR1, SkillIconType.Soul, statReqs: Req(HunterStatType.Arcana, 5, HunterStatType.Intelligence, 4)));
                    nodes.Add(MakeRoot("knight_root_r2", "Guillotine Pact", "Shadow Harvest (East)", "Enemies below 28% HP take +16% Damage & +15% Stagger.\nPact: +10% Skill MP Cost.", "knight_root_r1", 1, 14, PosRootR2, SkillIconType.Cleave, statReqs: Req(HunterStatType.Dexterity, 9, HunterStatType.Intelligence, 7)));
                    nodes.Add(MakeRoot("knight_root_r3", "Reaper's Momentum", "Shadow Harvest (East)", "Non-trivial kills shave 0.9s off [Q] & [R] cooldowns.\nPact: +8% incoming damage taken.", "knight_root_r2", 2, 20, PosRootR3, SkillIconType.Soul, statReqs: Req(HunterStatType.Arcana, 10, HunterStatType.Dexterity, 11)));
                    nodes.Add(MakeRoot("knight_root_c1", "Abyssal Cleave", "Abyss Core (Center)", "3rd combo finisher deals +18% Dmg & +30% Stagger.\nPact: Costs 4% of Max HP per finisher (above 15% HP).", "knight_origin", 1, 10, PosRootC1, SkillIconType.Abyss, statReqs: Req(HunterStatType.Strength, 9, HunterStatType.Intelligence, 6)));
                    nodes.Add(MakeRoot("knight_root_c2", "Rupture Pulse", "Abyss Core (Center)", "Every 4th melee hit emits a Shadow Pulse (35% Dmg AoE).\nPact: -10% Max HP.", "knight_root_c1", 2, 18, PosRootC2, SkillIconType.Abyss, statReqs: Req(HunterStatType.Intelligence, 10, HunterStatType.Arcana, 8)));
                    nodes.Add(MakeRoot("knight_root_c3", "Undying Monarch", "Dark Capstone (Center)", "Second Wind (120s CD): survive fatal hit at 25% HP  ·  +8% Execute Dmg.\nPact: -8% Max HP.", "knight_root_c2", 2, 22, PosRootC3, SkillIconType.Crown, isCapstone: true, statReqs: Req(HunterStatType.Vitality, 15, HunterStatType.Arcana, 11)));
                    break;

                case HeroClassType.Archer:
                    nodes.Add(Make("archer_origin", "Falcon Eye", "Trunk Origin", "Sharpen your sight across the storm winds.\n+7 Max HP  ·  +1.6 Bow Damage.", null, 1, PosOrigin, SkillBranchSide.Origin, SkillIconType.Awaken));
                    // Left Branch: Precision & Rapid Draw (8)
                    nodes.Add(Make("archer_l1", "Draw Mastery", "Precision Branch", "Pull heavier limbs with steady poise.\n+8% Bow Damage  ·  +10% Arrow Velocity.", "archer_origin", 3, PosL1, SkillBranchSide.LeftLight, SkillIconType.Bow, statReqs: Req(HunterStatType.Perception, 4)));
                    nodes.Add(Make("archer_l2", "Skyfall Volley [Q]", "Active Q Skill · Precision", "Unleash a concentrated circular storm of arrows.\nUnlocks Skill [Q]  ·  +18% Charge Speed  ·  -8% Shot Recovery.", "archer_l1", 7, PosL2, SkillBranchSide.LeftLight, SkillIconType.MultiShot, statReqs: Req(HunterStatType.Perception, 7, HunterStatType.Dexterity, 5)));
                    nodes.Add(Make("archer_l3a", "Eagle Heart", "Precision Branch", "Expose vital seams from afar.\n+6% Crit Chance  ·  +16% Crit Multiplier.\nTrade-off: -8% Physical Armor.", "archer_l2", 10, PosL3a, SkillBranchSide.LeftLight, SkillIconType.Arrow, statReqs: Req(HunterStatType.Perception, 9, HunterStatType.Dexterity, 7)));
                    nodes.Add(Make("archer_l3b", "Piercing Tension", "Precision Branch", "Overdraw heavy limbs for decisive full-charge shots.\n+16% Full-Charge Arrow Damage.\nTrade-off: -6% Draw Speed.", "archer_l2", 12, PosL3b, SkillBranchSide.LeftLight, SkillIconType.Bow, statReqs: Req(HunterStatType.Perception, 10, HunterStatType.Strength, 5)));
                    nodes.Add(Make("archer_l4a", "Twin-Notch", "Precision Branch", "Every 3rd Bow shot fires a secondary arrow (42% Dmg).\n+7% Bow Damage  ·  +14% Stagger.", "archer_l2", 14, PosL4a, SkillBranchSide.LeftLight, SkillIconType.MultiShot, statReqs: Req(HunterStatType.Dexterity, 11, HunterStatType.Perception, 12)));
                    nodes.Add(Make("archer_l4b", "Armor-Piercing Bodkin", "Precision · Pierce", "Heavy steel tips punch through frontline ranks.\nFull-charge arrows pierce up to 2 enemies  ·  +10% Arrow Speed.", "archer_l3b", 16, PosL4b, SkillBranchSide.LeftLight, SkillIconType.Arrow, statReqs: Req(HunterStatType.Perception, 14, HunterStatType.Strength, 7)));
                    nodes.Add(Make("archer_l5a", "Tempest Barrage", "Precision · [Q+]", "Intensify your Skyfall Volley storm.\n+20% [Q] Damage  ·  +0.9m Radius  ·  +12% [Q] CDR.\nTrade-off: +15% Skill MP Cost.", "archer_l3a", 18, PosL5a, SkillBranchSide.LeftLight, SkillIconType.MultiShot, cost: 2, statReqs: Req(HunterStatType.Perception, 15, HunterStatType.Intelligence, 8)));
                    nodes.Add(Make("archer_l5b", "Sovereign Marksman", "Precision Capstone", "Relentless precision under storm skies.\n+14% Bow Damage  ·  +4% Crit  ·  Hits restore +0.8 MP (0.6s CD).\nTrade-off: -6% Max HP.", "archer_l4a", 22, PosL5b, SkillBranchSide.LeftLight, SkillIconType.Crown, isCapstone: true, cost: 2, statReqs: Req(HunterStatType.Perception, 18, HunterStatType.Dexterity, 14)));

                    // Right Branch: Windstride & Mobility (8)
                    nodes.Add(Make("archer_r1", "Forest Stride", "Windstride Branch", "Move swiftly across rugged hills.\n+6% Move Speed  ·  +6 Max MP.", "archer_origin", 3, PosR1, SkillBranchSide.RightLight, SkillIconType.Feather, statReqs: Req(HunterStatType.Agility, 4)));
                    nodes.Add(Make("archer_r2", "Acrobatic Vault", "Windstride Branch", "Turn evasion into crisp repositioning.\n+12% Roll Dash CDR  ·  +10% Roll Speed.", "archer_r1", 7, PosR2, SkillBranchSide.RightLight, SkillIconType.Wind, statReqs: Req(HunterStatType.Agility, 7, HunterStatType.Dexterity, 5)));
                    nodes.Add(Make("archer_r3a", "Fluid Aim", "Windstride Branch", "Maintain footwork while drawing your bow.\n+22% Move Speed while Aiming.", "archer_r2", 10, PosR3a, SkillBranchSide.RightLight, SkillIconType.Feather, statReqs: Req(HunterStatType.Dexterity, 8, HunterStatType.Agility, 8)));
                    nodes.Add(Make("archer_r3b", "Windborne Spirit", "Windstride Branch", "Channel ambient wind into mana recovery.\n+25% MP Regen  ·  +10 Max MP  ·  +4% Move Speed.", "archer_r2", 12, PosR3b, SkillBranchSide.RightLight, SkillIconType.Wind, statReqs: Req(HunterStatType.Arcana, 6, HunterStatType.Agility, 9)));
                    nodes.Add(Make("archer_r4a", "Tempest Stride", "Windstride Branch", "Roll Dash sharpens your reflexes.\nAfter Roll: +10% Move Speed & +6% Crit for 2.2s.", "archer_r2", 14, PosR4a, SkillBranchSide.RightLight, SkillIconType.Agility, statReqs: Req(HunterStatType.Agility, 12, HunterStatType.Dexterity, 9)));
                    nodes.Add(Make("archer_r4b", "Snap-Draw Reflex", "Windstride · Tempo", "Flow from an evasive roll into a quickened shot.\nAfter Rolling, your next Bow shot charges 38% faster.", "archer_r3b", 16, PosR4b, SkillBranchSide.RightLight, SkillIconType.Bow, statReqs: Req(HunterStatType.Dexterity, 13, HunterStatType.Agility, 11)));
                    nodes.Add(Make("archer_r5a", "Gale Decoy", "Windstride · Peel", "Punish beasts that lunge into melee.\nRolling blasts nearby enemies (35% Bow Dmg).", "archer_r3a", 18, PosR5a, SkillBranchSide.RightLight, SkillIconType.Wind, cost: 2, statReqs: Req(HunterStatType.Agility, 15, HunterStatType.Intelligence, 8)));
                    nodes.Add(Make("archer_r5b", "Phantom Wind", "Windstride Capstone", "Elusive grace across the battlefield.\n+8% Move Speed  ·  +16 Max HP  ·  +5% Crit  ·  8% Evasive Mitigation.\nTrade-off: -4% Attack Damage.", "archer_r4a", 22, PosR5b, SkillBranchSide.RightLight, SkillIconType.Crown, isCapstone: true, cost: 2, statReqs: Req(HunterStatType.Agility, 18, HunterStatType.Dexterity, 14)));

                    // Center Crown: Horizon Hunter (4)
                    nodes.Add(Make("archer_c1", "Steady Quiver", "Horizon Crown", "Sustain long hunts without running dry.\n+8 Max HP  ·  +8 Max MP  ·  -10% Skill MP Costs.", "archer_origin", 5, PosC1, SkillBranchSide.CenterLight, SkillIconType.Feather, statReqs: Req(HunterStatType.Dexterity, 5, HunterStatType.Arcana, 3)));
                    nodes.Add(Make("archer_c2", "Longshot Sniper", "Horizon · Range", "Reward disciplined spacing and kiting.\nArrows hitting beyond 10m deal up to +18% distance bonus.", "archer_c1", 12, PosC2, SkillBranchSide.CenterLight, SkillIconType.Arrow, statReqs: Req(HunterStatType.Perception, 11, HunterStatType.Dexterity, 8)));
                    nodes.Add(Make("archer_c3", "Hawkeye Mark", "Horizon · Debuff", "Focus fire on priority targets.\nEvery 3rd hit or Crit marks targets (+10% Bow Vuln & -15% Armor for 5s).", "archer_c2", 16, PosC3, SkillBranchSide.CenterLight, SkillIconType.Bow, cost: 2, statReqs: Req(HunterStatType.Perception, 14, HunterStatType.Dexterity, 11)));
                    nodes.Add(Make("archer_c4", "Celestial Bowstring", "Horizon Capstone", "Command the stormwinds above.\n+10% Bow Dmg  ·  +16% Crit Mult  ·  +15% [R] CDR  ·  [Q]/[R] loose 2 homing arrows.", "archer_c3", 25, PosC4, SkillBranchSide.CenterLight, SkillIconType.Crown, isCapstone: true, cost: 3, statReqs: Req(HunterStatType.Perception, 20, HunterStatType.Dexterity, 16, HunterStatType.Agility, 14)));

                    // Archer Dark Roots (9)
                    nodes.Add(MakeRoot("archer_root_l1", "Sanguine Arrows", "Blood Pact (West)", "Arrows leech 2.2% damage (+1.2% full-charge, 50% vs Bosses).\nPact: -60% out-of-combat HP regeneration.", "archer_origin", 1, 8, PosRootL1, SkillIconType.Blood, statReqs: Req(HunterStatType.Perception, 7, HunterStatType.Intelligence, 4)));
                    nodes.Add(MakeRoot("archer_root_l2", "Desperate Draw", "Blood Pact (West)", "Below 45% HP: +14% Draw Speed & +15% Bow Damage.\nPact: -10% Max HP.", "archer_root_l1", 1, 14, PosRootL2, SkillIconType.Bow, statReqs: Req(HunterStatType.Perception, 12, HunterStatType.Dexterity, 8)));
                    nodes.Add(MakeRoot("archer_root_l3", "Heartseeker Drain", "Blood Pact (West)", "Critical hits trigger Blood Leech (+1.5 HP & +2 MP, 2.0s CD).\nPact: +10% incoming damage taken.", "archer_root_l2", 2, 20, PosRootL3, SkillIconType.Blood, statReqs: Req(HunterStatType.Perception, 15, HunterStatType.Agility, 11)));
                    nodes.Add(MakeRoot("archer_root_r1", "Soul Quiver", "Shadow Harvest (East)", "Non-trivial kills restore +12% Max MP & +4% Max HP.\nPact: -8% Physical Armor.", "archer_origin", 1, 8, PosRootR1, SkillIconType.Soul, statReqs: Req(HunterStatType.Arcana, 5, HunterStatType.Intelligence, 4)));
                    nodes.Add(MakeRoot("archer_root_r2", "Void Piercer", "Shadow Harvest (East)", "Targets below 28% HP take +18% Bow Dmg; kills grant +12% Speed (2.5s).\nPact: +10% Skill MP Cost.", "archer_root_r1", 1, 14, PosRootR2, SkillIconType.Arrow, statReqs: Req(HunterStatType.Dexterity, 10, HunterStatType.Intelligence, 7)));
                    nodes.Add(MakeRoot("archer_root_r3", "Shadow Trap", "Shadow Harvest (East)", "Slain enemies detonate in a 3.0m Shadow Burst (38% Bow Dmg).\nPact: -12% Max MP.", "archer_root_r2", 2, 20, PosRootR3, SkillIconType.Soul, statReqs: Req(HunterStatType.Arcana, 10, HunterStatType.Intelligence, 10)));
                    nodes.Add(MakeRoot("archer_root_c1", "Blighted Draw", "Abyss Core (Center)", "Full draws deal +18% Dmg & +28% Stagger.\nPact: Costs 4% of Max HP per full-charge shot (above 15% HP).", "archer_origin", 1, 10, PosRootC1, SkillIconType.Abyss, statReqs: Req(HunterStatType.Perception, 8, HunterStatType.Intelligence, 6)));
                    nodes.Add(MakeRoot("archer_root_c2", "Phantom Echo", "Abyss Core (Center)", "Every 3rd Bow shot fires 2 sequential Shadow Echo arrows straight ahead (32% Dmg each).\nPact: -8% Max HP.", "archer_root_c1", 2, 18, PosRootC2, SkillIconType.Abyss, statReqs: Req(HunterStatType.Dexterity, 12, HunterStatType.Arcana, 9)));
                    nodes.Add(MakeRoot("archer_root_c3", "Eclipse Sovereign", "Dark Capstone (Center)", "Second Wind (120s CD): survive fatal hit at 25% HP  ·  +14% Stagger.\nPact: -8% Max HP.", "archer_root_c2", 2, 22, PosRootC3, SkillIconType.Crown, isCapstone: true, statReqs: Req(HunterStatType.Perception, 16, HunterStatType.Arcana, 11)));
                    break;

                case HeroClassType.Ninja:
                    nodes.Add(Make("ninja_origin", "Shadow Initiate", "Trunk Origin", "Awaken silent reflexes and dark chakra.\n+6 Max HP  ·  +6 Max MP  ·  +1.2 Shuriken Damage.", null, 1, PosOrigin, SkillBranchSide.Origin, SkillIconType.Awaken));
                    // Left Branch: Crimson Shuriken & Venom (8)
                    nodes.Add(Make("ninja_l1", "Honed Stars", "Shuriken Branch", "Balance every crimson blade for lethal flight.\n+8% Shuriken Damage  ·  +10% Projectile Speed.", "ninja_origin", 3, PosL1, SkillBranchSide.LeftLight, SkillIconType.Shuriken, statReqs: Req(HunterStatType.Agility, 4)));
                    nodes.Add(Make("ninja_l2", "Fan Throw [Q] & Deep Pouch", "Shuriken · [Q] Unlock", "Unlocks [Q] Fan Throw (5-star spreading burst).\n+2 Max Ammo (7 -> 9)  ·  +20% Reload Speed.", "ninja_l1", 7, PosL2, SkillBranchSide.LeftLight, SkillIconType.Reload, statReqs: Req(HunterStatType.Dexterity, 6, HunterStatType.Agility, 6)));
                    nodes.Add(Make("ninja_l3a", "Lethal Edge", "Shuriken Branch", "Target vital arteries at high risk.\n+6% Crit Chance  ·  +16% Crit Multiplier.\nTrade-off: -8% Physical Armor.", "ninja_l2", 10, PosL3a, SkillBranchSide.LeftLight, SkillIconType.Shuriken, statReqs: Req(HunterStatType.Dexterity, 8, HunterStatType.Perception, 6)));
                    nodes.Add(Make("ninja_l3b", "Rapid Barrage", "Shuriken Branch", "Shorten throw recovery across volleys.\n-12% Throw Interval  ·  +1 Extra Max Ammo.", "ninja_l2", 12, PosL3b, SkillBranchSide.LeftLight, SkillIconType.Reload, statReqs: Req(HunterStatType.Dexterity, 10, HunterStatType.Agility, 9)));
                    nodes.Add(Make("ninja_l4a", "Twin-Star Throw", "Shuriken Branch", "22% chance per throw to hurl an extra star (55% Dmg).\n+7% Shuriken Damage.", "ninja_l2", 14, PosL4a, SkillBranchSide.LeftLight, SkillIconType.MultiShot, statReqs: Req(HunterStatType.Dexterity, 12, HunterStatType.Agility, 11)));
                    nodes.Add(Make("ninja_l4b", "Venom-Coated Steel", "Shuriken · Bleed", "Coat blades in lingering crimson toxin.\nShurikens inflict Venom (22% Dmg over 3s).", "ninja_l3b", 16, PosL4b, SkillBranchSide.LeftLight, SkillIconType.Blood, statReqs: Req(HunterStatType.Dexterity, 13, HunterStatType.Intelligence, 8)));
                    nodes.Add(Make("ninja_l5a", "Phantom Fan [Q+]", "Shuriken · [Q+]", "Widen your Fan Throw volley.\n[Q] fires 7 Shurikens (+16% [Q] Dmg  ·  +12% [Q] CDR).\nTrade-off: +15% Skill MP Cost.", "ninja_l3a", 18, PosL5a, SkillBranchSide.LeftLight, SkillIconType.MultiShot, cost: 2, statReqs: Req(HunterStatType.Agility, 15, HunterStatType.Dexterity, 14)));
                    nodes.Add(Make("ninja_l5b", "Bloodmoon Storm", "Shuriken Capstone", "Relentless chakra momentum through precision.\n+14% Shuriken Dmg  ·  +4% Crit  ·  Crits restore +1 Ammo & +0.8 MP (0.6s CD).\nTrade-off: -6% Max HP.", "ninja_l4a", 22, PosL5b, SkillBranchSide.LeftLight, SkillIconType.Crown, isCapstone: true, cost: 2, statReqs: Req(HunterStatType.Dexterity, 18, HunterStatType.Agility, 15)));

                    // Right Branch: Shadow Dash & Mobility (8)
                    nodes.Add(Make("ninja_r1", "Nightstep", "Shadow Dash Branch", "Flow silently across terrain.\n+6% Move Speed  ·  +8 Max MP.", "ninja_origin", 3, PosR1, SkillBranchSide.RightLight, SkillIconType.Agility, statReqs: Req(HunterStatType.Dexterity, 4)));
                    nodes.Add(Make("ninja_r2", "Void Blink", "Shadow Dash Branch", "Slip farther through the smoke veil.\n+1.4m Shadow Blink Distance  ·  +12% Dash CDR.", "ninja_r1", 7, PosR2, SkillBranchSide.RightLight, SkillIconType.ShadowDash, statReqs: Req(HunterStatType.Agility, 7, HunterStatType.Arcana, 4)));
                    nodes.Add(Make("ninja_r3a", "Ambush Veil", "Shadow Dash Branch", "Emerge from smoke primed to strike.\nShadow Dash grants +18% Dmg & +10% Crit for 2.2s.", "ninja_r2", 10, PosR3a, SkillBranchSide.RightLight, SkillIconType.ShadowDash, statReqs: Req(HunterStatType.Agility, 9, HunterStatType.Dexterity, 7)));
                    nodes.Add(Make("ninja_r3b", "Silent Flow", "Shadow Dash Branch", "Conserve inner chakra under pressure.\n+25% MP Regen  ·  +10 Max MP  ·  Dash refunds +2.0 MP.", "ninja_r2", 12, PosR3b, SkillBranchSide.RightLight, SkillIconType.Wind, statReqs: Req(HunterStatType.Arcana, 7, HunterStatType.Intelligence, 6)));
                    nodes.Add(Make("ninja_r4a", "Phantom Reflex", "Shadow Dash Branch", "Sharpen shadow footwork and critical strikes.\n+10% Dash CDR  ·  +12% Crit Multiplier  ·  +5% Move Speed.", "ninja_r2", 14, PosR4a, SkillBranchSide.RightLight, SkillIconType.Agility, statReqs: Req(HunterStatType.Agility, 12, HunterStatType.Dexterity, 10)));
                    nodes.Add(Make("ninja_r4b", "Tactical Smoke Reload", "Shadow Dash · Utility", "Slip 2 fresh stars into hand mid-blink.\nShadow Dash refills +2 Shurikens.\nTrade-off: +0.25s Shadow Dash Cooldown.", "ninja_r3b", 16, PosR4b, SkillBranchSide.RightLight, SkillIconType.Reload, statReqs: Req(HunterStatType.Dexterity, 13, HunterStatType.Arcana, 8)));
                    nodes.Add(Make("ninja_r5a", "Smoke Razor", "Shadow Dash · Nova", "Strike the instant you materialize.\nEmerging from Dash fires 3 Shurikens (50% Dmg).\nTrade-off: +10% Skill MP Cost.", "ninja_r3a", 18, PosR5a, SkillBranchSide.RightLight, SkillIconType.Shuriken, cost: 2, statReqs: Req(HunterStatType.Agility, 15, HunterStatType.Dexterity, 13)));
                    nodes.Add(Make("ninja_r5b", "Shadow Monarch", "Shadow Dash Capstone", "Ascend to sovereign agility.\n+8% Move Speed  ·  +16 Max HP  ·  +10 Max MP  ·  +9% All Damage.", "ninja_r4a", 22, PosR5b, SkillBranchSide.RightLight, SkillIconType.Crown, isCapstone: true, cost: 2, statReqs: Req(HunterStatType.Agility, 18, HunterStatType.Dexterity, 15)));

                    // Center Crown: Shinobi Mastery (4)
                    nodes.Add(Make("ninja_c1", "Chakra Efficiency", "Shinobi Crown", "Channel shadow arts cleanly under pressure.\n+8 Max HP  ·  +8 Max MP  ·  -12% Skill MP Costs.", "ninja_origin", 5, PosC1, SkillBranchSide.CenterLight, SkillIconType.Wind, statReqs: Req(HunterStatType.Arcana, 4, HunterStatType.Dexterity, 4)));
                    nodes.Add(Make("ninja_c2", "Giant Back-Shuriken [R]", "Shinobi · [R] Unlock", "Unlocks [R] Giant Back-Shuriken (tear the huge star off your back and hurl it for massive piercing damage + shockwave).\nAlso +15% Shuriken Damage within 7m.", "ninja_c1", 12, PosC2, SkillBranchSide.CenterLight, SkillIconType.Shuriken, statReqs: Req(HunterStatType.Dexterity, 9, HunterStatType.Agility, 9)));
                    nodes.Add(Make("ninja_c3", "Last-Star Finale", "Shinobi · Rhythm", "Make the final star count before reloading.\nYour final Shuriken in a clip is a guaranteed Crit (+25% Bonus Dmg).", "ninja_c2", 16, PosC3, SkillBranchSide.CenterLight, SkillIconType.Reload, cost: 2, statReqs: Req(HunterStatType.Dexterity, 13, HunterStatType.Perception, 9)));
                    nodes.Add(Make("ninja_c4", "Asura Shuriken", "Shinobi Capstone", "Master the storm of crimson chakra.\n+10% Shuriken Dmg  ·  +16% Crit Mult  ·  [R] +20% Dmg & +15% CDR.", "ninja_c3", 25, PosC4, SkillBranchSide.CenterLight, SkillIconType.Crown, isCapstone: true, cost: 3, statReqs: Req(HunterStatType.Agility, 19, HunterStatType.Dexterity, 18, HunterStatType.Intelligence, 12)));

                    // Ninja Dark Roots (9)
                    nodes.Add(MakeRoot("ninja_root_l1", "Leeching Blades", "Blood Pact (West)", "Shurikens leech 2.2% of damage dealt (50% vs Bosses).\nPact: -60% out-of-combat HP regeneration.", "ninja_origin", 1, 8, PosRootL1, SkillIconType.Blood, statReqs: Req(HunterStatType.Agility, 7, HunterStatType.Intelligence, 4)));
                    nodes.Add(MakeRoot("ninja_root_l2", "Bloodmoon Frenzy", "Blood Pact (West)", "Below 45% HP: +15% Shuriken Dmg, +12% Throw & Reload Speed.\nPact: +10% incoming damage taken.", "ninja_root_l1", 1, 14, PosRootL2, SkillIconType.Shuriken, statReqs: Req(HunterStatType.Agility, 12, HunterStatType.Dexterity, 9)));
                    nodes.Add(MakeRoot("ninja_root_l3", "Crimson Sacrifice", "Blood Pact (West)", "Reloading sacrifices 5% Max HP (above 20% HP) to empower next clip (+14% Dmg).", "ninja_root_l2", 2, 20, PosRootL3, SkillIconType.Blood, statReqs: Req(HunterStatType.Dexterity, 15, HunterStatType.Vitality, 9)));
                    nodes.Add(MakeRoot("ninja_root_r1", "Chakra Harvest", "Shadow Harvest (East)", "Non-trivial kills restore +12% Max MP, +2 Stars & -0.35s Dash CD.\nPact: -8% Physical Armor.", "ninja_origin", 1, 8, PosRootR1, SkillIconType.Soul, statReqs: Req(HunterStatType.Arcana, 5, HunterStatType.Dexterity, 5)));
                    nodes.Add(MakeRoot("ninja_root_r2", "Merciless Execute", "Shadow Harvest (East)", "Enemies below 28% HP take +18% Shuriken Damage.\nPact: +10% Skill MP Cost.", "ninja_root_r1", 1, 14, PosRootR2, SkillIconType.ShadowDash, statReqs: Req(HunterStatType.Dexterity, 11, HunterStatType.Intelligence, 7)));
                    nodes.Add(MakeRoot("ninja_root_r3", "Assassin's Reset", "Shadow Harvest (East)", "Non-trivial kills shave 1.0s off [Q] CD & grant 1.2s Ambush Veil.\nPact: -12% Max MP.", "ninja_root_r2", 2, 20, PosRootR3, SkillIconType.Soul, statReqs: Req(HunterStatType.Agility, 15, HunterStatType.Arcana, 10)));
                    nodes.Add(MakeRoot("ninja_root_c1", "Abyssal Edge", "Abyss Core (Center)", "Shuriken Crits deal +15% Bonus Dmg & +28% Stagger.\nPact: -14% Max MP.", "ninja_origin", 1, 10, PosRootC1, SkillIconType.Abyss, statReqs: Req(HunterStatType.Dexterity, 8, HunterStatType.Intelligence, 6)));
                    nodes.Add(MakeRoot("ninja_root_c2", "Shadow Clone", "Abyss Core (Center)", "Shadow Dash leaves a dark Shadow Clone that pulls nearby foes in and detonates (165% Dmg AoE, can Crit & Sunders armor).\nPact: -8% Max HP.", "ninja_root_c1", 2, 18, PosRootC2, SkillIconType.Abyss, statReqs: Req(HunterStatType.Arcana, 10, HunterStatType.Intelligence, 9)));
                    nodes.Add(MakeRoot("ninja_root_c3", "Nightmare Sovereign", "Dark Capstone (Center)", "Second Wind (120s CD): survive fatal hit at 25% HP  ·  Clone blast inflicts Venom (65% Dmg), +4 MP/hit & +1 Ammo.\nPact: -8% Max HP.", "ninja_root_c2", 2, 22, PosRootC3, SkillIconType.Crown, isCapstone: true, statReqs: Req(HunterStatType.Dexterity, 16, HunterStatType.Arcana, 12)));
                    break;
            }

            return nodes;
        }

        private static SkillStatRequirement[] Req(HunterStatType s1, int v1)
        {
            return new[] { new SkillStatRequirement(s1, v1) };
        }

        private static SkillStatRequirement[] Req(HunterStatType s1, int v1, HunterStatType s2, int v2)
        {
            return new[] { new SkillStatRequirement(s1, v1), new SkillStatRequirement(s2, v2) };
        }

        private static SkillStatRequirement[] Req(HunterStatType s1, int v1, HunterStatType s2, int v2, HunterStatType s3, int v3)
        {
            return new[] { new SkillStatRequirement(s1, v1), new SkillStatRequirement(s2, v2), new SkillStatRequirement(s3, v3) };
        }

        private static SkillNodeDef Make(
            string id,
            string name,
            string branchLabel,
            string desc,
            string parentId,
            int reqLevel,
            Vector2 pos,
            SkillBranchSide side,
            SkillIconType icon,
            bool isCapstone = false,
            int cost = 1,
            SkillStatRequirement[] statReqs = null)
        {
            return new SkillNodeDef
            {
                id = id,
                displayName = name,
                branchLabel = branchLabel,
                description = desc,
                parentId = parentId,
                cost = cost,
                requiredLevel = reqLevel,
                statRequirements = statReqs,
                treePosition = pos,
                side = side,
                iconType = icon,
                isCapstone = isCapstone,
                isDarkRoot = false,
                isDormantRoot = false
            };
        }

        private static SkillNodeDef MakeRoot(
            string id,
            string name,
            string branchLabel,
            string desc,
            string parentId,
            int cost,
            int reqLevel,
            Vector2 pos,
            SkillIconType icon,
            bool isCapstone = false,
            SkillStatRequirement[] statReqs = null)
        {
            return new SkillNodeDef
            {
                id = id,
                displayName = name,
                branchLabel = branchLabel,
                description = desc,
                parentId = parentId,
                cost = cost,
                requiredLevel = reqLevel,
                statRequirements = statReqs,
                treePosition = pos,
                side = SkillBranchSide.DarkRoot,
                iconType = icon,
                isCapstone = isCapstone,
                isDarkRoot = true,
                isDormantRoot = false
            };
        }
    }
}
