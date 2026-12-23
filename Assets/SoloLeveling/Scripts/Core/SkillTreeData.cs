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
        // Universal / Vitals
        public float flatMaxHp;
        public float flatMaxMp;
        public float flatDefense;
        public float hpRegenMult;
        public float mpRegenMult;
        public float moveSpeedMult;
        public float flatCritChance;
        public float flatCritMult;
        public float mpCostReduction;
        public float allDamageMult;

        // Active Skill Modifiers [Q] & [R]
        public float skillQCooldownReduction;
        public float skillRCooldownReduction;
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
        public float blockDamageTakenRatio; // 0 = default (0.32f), >0 overrides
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
        public bool ninjaDashRazorNova;
        public float ninjaPointBlankBonus;
        public bool ninjaLastStarFinale;
        public bool ninjaCrimsonSacrificeClip;
        public float ninjaOnKillResetQ;
        public bool ninjaCloneVenomAndMp;

        // Shared Dash & Passive Hooks
        public float dashCooldownReduction;
        public float dashSpeedMult;
        public float guardBlockRestoreMp;
        public float meleeStaggerBonus;
        public float arrowStaggerBonus;
        public float rollBuffDuration;
        public float rollBuffMoveSpeed;
        public float rollBuffCrit;
        public float twinStarChance;
        public float twinArrowExtraDamageRatio;

        // Dark Roots (Pactul Monarhului Umbrelor — Scaled & Class-Specific)
        public float lifestealPercent;
        public float lifestealMaxPerHit;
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
        public float abyssalFinisherHpCost;
        public float blightedFullChargeBonus;
        public float blightedFullChargeHpCost;
        public float abyssalCritBonusDamage;
        public bool hasSecondWind;
        public float secondWindHealPct;
        public bool hasShadowMeleePulse;
        public bool hasShadowEchoArrows;
        public bool hasShadowDashClone;
        public bool unlocksKnightWhirlwindQ;
        public bool unlocksArcherArrowRainQ;
    }

    public static class SkillTreeCatalog
    {
        // Canonical 30-node tree coordinates shared cleanly inside 1280x920 tree canvas.
        public static readonly Vector2 PosOrigin = new Vector2(0f, -86f);

        // Center Crown Branch (4 nodes climbing up the heart of the World-Tree)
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

        public static IReadOnlyList<SkillNodeDef> GetTreeForClass(HeroClassType heroClass)
        {
            if (CachedTrees.TryGetValue(heroClass, out var list))
            {
                return list;
            }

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

            return b;
        }

        private static void ApplyKnightBonuses(HashSet<string> ids, ref SkillBonusSummary b)
        {
            if (ids.Contains("knight_origin"))
            {
                b.flatMaxHp += 12f;
                b.flatMeleeDamage += 2f;
            }

            // Left: War Axe
            if (ids.Contains("knight_l1")) b.meleeDamageMult += 0.12f;
            if (ids.Contains("knight_l2"))
            {
                b.unlocksKnightWhirlwindQ = true;
                b.meleeReachMult += 0.24f;
                b.meleeLungeMult += 0.12f;
            }
            if (ids.Contains("knight_l3a"))
            {
                b.flatCritChance += 0.09f;
                b.flatCritMult += 0.22f;
            }
            if (ids.Contains("knight_l3b"))
            {
                b.meleeRecoveryReduction += 0.16f;
                b.meleeFinisherBonusMult += 0.15f;
            }
            if (ids.Contains("knight_l4a"))
            {
                b.meleeDamageMult += 0.12f;
                b.meleeStaggerBonus += 0.28f;
                b.meleeRecoveryReduction += 0.12f;
            }
            if (ids.Contains("knight_l4b"))
            {
                b.knightSunderArmor = true;
            }
            if (ids.Contains("knight_l5a"))
            {
                b.skillQDamageBonus += 0.35f;
                b.skillQCooldownReduction += 1.2f;
                b.knightWhirlwindPullStrength += 1f;
            }
            if (ids.Contains("knight_l5b"))
            {
                b.meleeDamageMult += 0.22f;
                b.flatCritChance += 0.08f;
                b.meleeHitMpRestore += 2.5f;
            }

            // Right: Heavy Guard
            if (ids.Contains("knight_r1"))
            {
                b.flatMaxHp += 18f;
                b.flatDefense += 2.5f;
            }
            if (ids.Contains("knight_r2"))
            {
                b.blockDamageTakenRatio = 0.16f;
                b.guardMoveSpeedMult += 0.18f;
            }
            if (ids.Contains("knight_r3a"))
            {
                b.parryWindowBonus += 0.16f;
                b.parryHealHp += 10f;
                b.parryRestoreMp += 6f;
            }
            if (ids.Contains("knight_r3b"))
            {
                b.dashCooldownReduction += 0.22f;
                b.moveSpeedMult += 0.10f;
            }
            if (ids.Contains("knight_r4a"))
            {
                b.guardBlockRestoreMp += 2.5f;
                b.dashCooldownReduction += 0.16f;
                b.flatMaxHp += 18f;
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
                b.flatMaxHp += 38f;
                b.flatMaxMp += 12f;
                b.hpRegenMult += 0.35f;
                b.mpRegenMult += 0.35f;
            }

            // Center Crown: Warlord
            if (ids.Contains("knight_c1"))
            {
                b.flatMaxHp += 15f;
                b.flatDefense += 1.5f;
                b.mpCostReduction += 0.15f;
            }
            if (ids.Contains("knight_c2"))
            {
                b.skillRDamageBonus += 0.35f;
                b.skillRRadiusBonus += 2.0f;
            }
            if (ids.Contains("knight_c3"))
            {
                b.knightVanguardBanner = true;
            }
            if (ids.Contains("knight_c4"))
            {
                b.flatMaxHp += 30f;
                b.allDamageMult += 0.14f;
                b.skillRCooldownReduction += 2.5f;
            }

            // Knight Dark Roots
            if (ids.Contains("knight_root_l1"))
            {
                b.lifestealPercent += 0.05f;
                b.lifestealMaxPerHit = Mathf.Max(b.lifestealMaxPerHit, 4.0f);
                b.hpRegenPenaltyMult = Mathf.Max(b.hpRegenPenaltyMult, 0.50f);
            }
            if (ids.Contains("knight_root_l2"))
            {
                b.lowHpThreshold = Mathf.Max(b.lowHpThreshold, 0.55f);
                b.lowHpDamageBonus += 0.20f;
                b.lowHpSpeedBonus += 0.12f;
                b.incomingDamageTakenMult += 0.08f;
            }
            if (ids.Contains("knight_root_l3"))
            {
                b.knightBloodlustDash = true;
                b.maxMpPenaltyMult += 0.10f;
            }
            if (ids.Contains("knight_root_r1"))
            {
                b.onKillRestoreMpPct += 0.18f;
                b.onKillRestoreHpPct += 0.08f;
            }
            if (ids.Contains("knight_root_r2"))
            {
                b.executeHpThreshold = Mathf.Max(b.executeHpThreshold, 0.30f);
                b.executeBonusDamage += 0.26f;
                b.darkOverloadStaggerBonus += 0.15f;
            }
            if (ids.Contains("knight_root_r3"))
            {
                b.onKillReduceQRCooldown += 1.5f;
                b.incomingDamageTakenMult += 0.06f;
            }
            if (ids.Contains("knight_root_c1"))
            {
                b.abyssalFinisherBonus += 0.28f;
                b.abyssalFinisherHpCost += 3.0f;
                b.darkOverloadStaggerBonus += 0.45f;
            }
            if (ids.Contains("knight_root_c2"))
            {
                b.hasShadowMeleePulse = true;
                b.maxHpPenaltyMult += 0.10f;
            }
            if (ids.Contains("knight_root_c3"))
            {
                b.hasSecondWind = true;
                b.secondWindHealPct = Mathf.Max(b.secondWindHealPct, 0.35f);
                b.executeBonusDamage += 0.14f;
            }
        }

        private static void ApplyArcherBonuses(HashSet<string> ids, ref SkillBonusSummary b)
        {
            if (ids.Contains("archer_origin"))
            {
                b.flatMaxHp += 10f;
                b.flatBowDamage += 2.5f;
            }

            // Left: Precision & Rapid Draw
            if (ids.Contains("archer_l1"))
            {
                b.bowDamageMult += 0.14f;
                b.bowVelocityMult += 0.15f;
            }
            if (ids.Contains("archer_l2"))
            {
                b.unlocksArcherArrowRainQ = true;
                b.bowChargeSpeedMult += 0.35f;
                b.bowRecoveryReduction += 0.15f;
            }
            if (ids.Contains("archer_l3a"))
            {
                b.flatCritChance += 0.11f;
                b.flatCritMult += 0.28f;
            }
            if (ids.Contains("archer_l3b"))
            {
                b.bowFullChargeBonusMult += 0.28f;
            }
            if (ids.Contains("archer_l4a"))
            {
                b.twinArrowExtraDamageRatio = 0.60f;
                b.bowDamageMult += 0.10f;
                b.arrowStaggerBonus += 0.18f;
            }
            if (ids.Contains("archer_l4b"))
            {
                b.archerPiercingCount += 2;
                b.bowVelocityMult += 0.12f;
            }
            if (ids.Contains("archer_l5a"))
            {
                b.skillQDamageBonus += 0.32f;
                b.archerArrowRainRadiusBonus += 1.2f;
                b.skillQCooldownReduction += 1.2f;
            }
            if (ids.Contains("archer_l5b"))
            {
                b.bowDamageMult += 0.24f;
                b.flatCritChance += 0.08f;
                b.bowHitMpRestore += 2.5f;
            }

            // Right: Windstride & Evasion
            if (ids.Contains("archer_r1"))
            {
                b.moveSpeedMult += 0.12f;
                b.flatMaxMp += 10f;
            }
            if (ids.Contains("archer_r2"))
            {
                b.dashCooldownReduction += 0.22f;
                b.dashSpeedMult += 0.18f;
            }
            if (ids.Contains("archer_r3a"))
            {
                b.bowAimMoveMult += 0.32f;
            }
            if (ids.Contains("archer_r3b"))
            {
                b.mpRegenMult += 0.50f;
                b.flatMaxMp += 15f;
                b.moveSpeedMult += 0.08f;
            }
            if (ids.Contains("archer_r4a"))
            {
                b.rollBuffDuration = Mathf.Max(b.rollBuffDuration, 2.5f);
                b.rollBuffMoveSpeed += 0.20f;
                b.rollBuffCrit += 0.12f;
            }
            if (ids.Contains("archer_r4b"))
            {
                b.archerRollInstantDraw = true;
            }
            if (ids.Contains("archer_r5a"))
            {
                b.archerGaleDecoyRoll = true;
            }
            if (ids.Contains("archer_r5b"))
            {
                b.moveSpeedMult += 0.14f;
                b.flatMaxHp += 25f;
                b.flatCritChance += 0.10f;
                b.evasiveSurvivalBonus += 0.18f;
            }

            // Center Crown: Horizon Hunter
            if (ids.Contains("archer_c1"))
            {
                b.flatMaxHp += 10f;
                b.flatMaxMp += 10f;
                b.mpCostReduction += 0.15f;
            }
            if (ids.Contains("archer_c2"))
            {
                b.archerLongshotMaxBonus += 0.28f;
            }
            if (ids.Contains("archer_c3"))
            {
                b.archerHawkeyeMark = true;
            }
            if (ids.Contains("archer_c4"))
            {
                b.bowDamageMult += 0.15f;
                b.flatCritMult += 0.25f;
                b.archerCelestialHoming = true;
                b.skillRCooldownReduction += 2.0f;
            }

            // Archer Dark Roots
            if (ids.Contains("archer_root_l1"))
            {
                b.lifestealPercent += 0.04f;
                b.lifestealChargedBonus += 0.02f;
                b.lifestealMaxPerHit = Mathf.Max(b.lifestealMaxPerHit, 3.5f);
                b.hpRegenPenaltyMult = Mathf.Max(b.hpRegenPenaltyMult, 0.50f);
            }
            if (ids.Contains("archer_root_l2"))
            {
                b.lowHpThreshold = Mathf.Max(b.lowHpThreshold, 0.55f);
                b.lowHpDamageBonus += 0.20f;
                b.lowHpSpeedBonus += 0.25f;
                b.maxHpPenaltyMult += 0.10f;
            }
            if (ids.Contains("archer_root_l3"))
            {
                b.archerDarkBloodLeechCrit = true;
                b.incomingDamageTakenMult += 0.08f;
            }
            if (ids.Contains("archer_root_r1"))
            {
                b.onKillRestoreMpPct += 0.20f;
                b.onKillRestoreHpPct += 0.06f;
            }
            if (ids.Contains("archer_root_r2"))
            {
                b.executeHpThreshold = Mathf.Max(b.executeHpThreshold, 0.30f);
                b.executeBonusDamage += 0.28f;
                b.onKillMoveSpeedBonus += 0.25f;
                b.onKillMoveSpeedDuration = Mathf.Max(b.onKillMoveSpeedDuration, 3.0f);
            }
            if (ids.Contains("archer_root_r3"))
            {
                b.archerShadowKillExplosionRatio += 0.55f;
                b.maxMpPenaltyMult += 0.10f;
            }
            if (ids.Contains("archer_root_c1"))
            {
                b.blightedFullChargeBonus += 0.28f;
                b.blightedFullChargeHpCost += 2.5f;
                b.darkOverloadStaggerBonus += 0.40f;
            }
            if (ids.Contains("archer_root_c2"))
            {
                b.hasShadowEchoArrows = true;
                b.maxHpPenaltyMult += 0.08f;
            }
            if (ids.Contains("archer_root_c3"))
            {
                b.hasSecondWind = true;
                b.secondWindHealPct = Mathf.Max(b.secondWindHealPct, 0.30f);
                b.arrowStaggerBonus += 0.20f;
            }
        }

        private static void ApplyNinjaBonuses(HashSet<string> ids, ref SkillBonusSummary b)
        {
            if (ids.Contains("ninja_origin"))
            {
                b.flatMaxHp += 8f;
                b.flatMaxMp += 8f;
                b.flatShurikenDamage += 1.8f;
            }

            // Left: Crimson Shuriken & Venom
            if (ids.Contains("ninja_l1"))
            {
                b.shurikenDamageMult += 0.15f;
                b.shurikenVelocityMult += 0.15f;
            }
            if (ids.Contains("ninja_l2"))
            {
                b.shurikenExtraAmmo += 3;
                b.shurikenReloadSpeedMult += 0.40f;
            }
            if (ids.Contains("ninja_l3a"))
            {
                b.flatCritChance += 0.12f;
                b.flatCritMult += 0.26f;
            }
            if (ids.Contains("ninja_l3b"))
            {
                b.shurikenFireRateReduction += 0.20f;
                b.shurikenExtraAmmo += 2;
            }
            if (ids.Contains("ninja_l4a"))
            {
                b.twinStarChance += 0.35f;
                b.shurikenDamageMult += 0.12f;
            }
            if (ids.Contains("ninja_l4b"))
            {
                b.ninjaVenomBleedRatio += 0.35f;
            }
            if (ids.Contains("ninja_l5a"))
            {
                b.ninjaFanExtraStars += 2;
                b.skillQDamageBonus += 0.25f;
                b.skillQCooldownReduction += 1.2f;
            }
            if (ids.Contains("ninja_l5b"))
            {
                b.shurikenDamageMult += 0.24f;
                b.flatCritChance += 0.08f;
                b.critRestoresShurikenAndMp = true;
            }

            // Right: Shadow Dash & Mobility
            if (ids.Contains("ninja_r1"))
            {
                b.moveSpeedMult += 0.12f;
                b.flatMaxMp += 12f;
            }
            if (ids.Contains("ninja_r2"))
            {
                b.shadowBlinkExtraDistance += 2.2f;
                b.dashCooldownReduction += 0.22f;
            }
            if (ids.Contains("ninja_r3a"))
            {
                b.ambushBuffDuration = Mathf.Max(b.ambushBuffDuration, 2.6f);
                b.ambushBonusDamageMult += 0.32f;
                b.ambushBonusCrit += 0.22f;
            }
            if (ids.Contains("ninja_r3b"))
            {
                b.mpRegenMult += 0.50f;
                b.flatMaxMp += 15f;
                b.shadowDashRestoreMp += 4f;
            }
            if (ids.Contains("ninja_r4a"))
            {
                b.dashCooldownReduction += 0.18f;
                b.flatCritMult += 0.18f;
                b.moveSpeedMult += 0.10f;
            }
            if (ids.Contains("ninja_r4b"))
            {
                b.ninjaDashReloadsAmmo = true;
            }
            if (ids.Contains("ninja_r5a"))
            {
                b.ninjaDashRazorNova = true;
            }
            if (ids.Contains("ninja_r5b"))
            {
                b.moveSpeedMult += 0.14f;
                b.flatMaxHp += 25f;
                b.flatMaxMp += 15f;
                b.allDamageMult += 0.15f;
            }

            // Center Crown: Shinobi Mastery
            if (ids.Contains("ninja_c1"))
            {
                b.flatMaxHp += 10f;
                b.flatMaxMp += 12f;
                b.mpCostReduction += 0.20f;
            }
            if (ids.Contains("ninja_c2"))
            {
                b.ninjaPointBlankBonus += 0.22f;
            }
            if (ids.Contains("ninja_c3"))
            {
                b.ninjaLastStarFinale = true;
            }
            if (ids.Contains("ninja_c4"))
            {
                b.shurikenDamageMult += 0.16f;
                b.flatCritMult += 0.25f;
                b.skillRCooldownReduction += 2.5f;
                b.skillRDamageBonus += 0.30f;
            }

            // Ninja Dark Roots
            if (ids.Contains("ninja_root_l1"))
            {
                b.lifestealPercent += 0.045f;
                b.lifestealMaxPerHit = Mathf.Max(b.lifestealMaxPerHit, 2.5f);
                b.hpRegenPenaltyMult = Mathf.Max(b.hpRegenPenaltyMult, 0.50f);
            }
            if (ids.Contains("ninja_root_l2"))
            {
                b.lowHpThreshold = Mathf.Max(b.lowHpThreshold, 0.55f);
                b.lowHpDamageBonus += 0.20f;
                b.lowHpSpeedBonus += 0.18f;
                b.incomingDamageTakenMult += 0.08f;
            }
            if (ids.Contains("ninja_root_l3"))
            {
                b.ninjaCrimsonSacrificeClip = true;
            }
            if (ids.Contains("ninja_root_r1"))
            {
                b.onKillRestoreMpPct += 0.20f;
                b.onKillRestoreAmmo += 3;
                b.onKillDashCooldownReduction += 0.65f;
            }
            if (ids.Contains("ninja_root_r2"))
            {
                b.executeHpThreshold = Mathf.Max(b.executeHpThreshold, 0.32f);
                b.executeBonusDamage += 0.30f;
            }
            if (ids.Contains("ninja_root_r3"))
            {
                b.ninjaOnKillResetQ += 1.8f;
                b.maxMpPenaltyMult += 0.10f;
            }
            if (ids.Contains("ninja_root_c1"))
            {
                b.abyssalCritBonusDamage += 0.25f;
                b.darkOverloadStaggerBonus += 0.45f;
                b.maxMpPenaltyMult += 0.15f;
            }
            if (ids.Contains("ninja_root_c2"))
            {
                b.hasShadowDashClone = true;
                b.maxHpPenaltyMult += 0.08f;
            }
            if (ids.Contains("ninja_root_c3"))
            {
                b.hasSecondWind = true;
                b.secondWindHealPct = Mathf.Max(b.secondWindHealPct, 0.30f);
                b.ninjaCloneVenomAndMp = true;
            }
        }

        private static List<SkillNodeDef> BuildTreeForClass(HeroClassType cls)
        {
            var nodes = new List<SkillNodeDef>(32);

            switch (cls)
            {
                case HeroClassType.Knight:
                    nodes.Add(Make("knight_origin", "Iron Oath", "Trunk Origin", "Bind yourself to vanguard steel.\n+12 Max HP  ·  +2 War Axe Damage.", null, 1, PosOrigin, SkillBranchSide.Origin, SkillIconType.Awaken));
                    // Left Branch: War Axe (8)
                    nodes.Add(Make("knight_l1", "Heavy Edge", "War Axe Branch", "Hone the weight and edge of every cleave.\n+12% War Axe Damage.", "knight_origin", 1, PosL1, SkillBranchSide.LeftLight, SkillIconType.Axe));
                    nodes.Add(Make("knight_l2", "Cyclone Cleave [Q]", "Active Q Skill · War Axe", "Spin with your war axe in a roaring whirlwind.\nUnlocks Skill [Q]: Whirlwind AoE  ·  +24% Melee Reach  ·  +12% Lunge.", "knight_l1", 2, PosL2, SkillBranchSide.LeftLight, SkillIconType.Cleave));
                    nodes.Add(Make("knight_l3a", "Executioner's Eye", "War Axe Branch", "Strike vulnerable seams in armor.\n+9% Crit Chance  ·  +22% Crit Multiplier.", "knight_l2", 3, PosL3a, SkillBranchSide.LeftLight, SkillIconType.Axe));
                    nodes.Add(Make("knight_l3b", "Relentless Swing", "War Axe Branch", "Chain combos faster with brutal finishers.\n-16% Melee Recovery  ·  +15% Combo Finisher Damage.", "knight_l2", 3, PosL3b, SkillBranchSide.LeftLight, SkillIconType.Cleave));
                    nodes.Add(Make("knight_l4a", "Crushing Weight", "War Axe Branch", "Put devastating momentum behind every swing.\n+12% Melee Damage  ·  +28% Stagger  ·  -12% Recovery.", "knight_l2", 4, PosL4a, SkillBranchSide.LeftLight, SkillIconType.Shockwave));
                    nodes.Add(Make("knight_l4b", "Sunder Armor", "War Axe · Debuff", "Heavy axe blows fracture enemy defenses.\nWar Axe hits apply Sunder (+16% damage taken for 4s).", "knight_l3b", 4, PosL4b, SkillBranchSide.LeftLight, SkillIconType.Axe));
                    nodes.Add(Make("knight_l5a", "Crimson Tempest", "War Axe · [Q+]", "Turn Cyclone Cleave into a relentless vortex.\n+35% [Q] Damage  ·  -1.2s [Q] Cooldown  ·  Pulls nearby foes inward.", "knight_l3a", 6, PosL5a, SkillBranchSide.LeftLight, SkillIconType.Cleave));
                    nodes.Add(Make("knight_l5b", "Monarch's Guillotine", "War Axe Capstone", "Peak mastery of the crimson axe.\n+22% Melee Damage  ·  +8% Crit  ·  Melee hits restore +2.5 MP.", "knight_l4a", 7, PosL5b, SkillBranchSide.LeftLight, SkillIconType.Crown, isCapstone: true, cost: 2));

                    // Right Branch: Heavy Guard (8)
                    nodes.Add(Make("knight_r1", "Tempered Plate", "Heavy Guard Branch", "Reinforce your vanguard breastplate.\n+18 Max HP  ·  +2.5 Flat Armor Reduction.", "knight_origin", 1, PosR1, SkillBranchSide.RightLight, SkillIconType.Shield));
                    nodes.Add(Make("knight_r2", "Bastion Stance", "Heavy Guard Branch", "Hold the line beneath crushing blows.\nBlock damage reduced (32% -> 16%)  ·  +18% Guard Walk Speed.", "knight_r1", 2, PosR2, SkillBranchSide.RightLight, SkillIconType.Shield));
                    nodes.Add(Make("knight_r3a", "Riposte Timing", "Heavy Guard Branch", "Widen Perfect Parry timing and punish.\n+0.16s Parry Window  ·  Parry restores +10 HP & +6 MP.", "knight_r2", 3, PosR3a, SkillBranchSide.RightLight, SkillIconType.Parry));
                    nodes.Add(Make("knight_r3b", "Armored Momentum", "Heavy Guard Branch", "Drive forward despite heavy plate.\n-0.22s Armored Charge CD  ·  +10% Move Speed.", "knight_r2", 3, PosR3b, SkillBranchSide.RightLight, SkillIconType.Agility));
                    nodes.Add(Make("knight_r4a", "Vanguard Resolve", "Heavy Guard Branch", "Turn enemy blows into momentum.\nBlocking hits restores +2.5 MP  ·  -0.16s Dash CD  ·  +18 Max HP.", "knight_r2", 4, PosR4a, SkillBranchSide.RightLight, SkillIconType.Shield));
                    nodes.Add(Make("knight_r4b", "Thorns Retaliation", "Heavy Guard · Counter", "Punish reckless attackers automatically.\nPerfect Parry unleashes a Counter Shockwave (135% Dmg); Blocks reflect 30%.", "knight_r3b", 5, PosR4b, SkillBranchSide.RightLight, SkillIconType.Parry));
                    nodes.Add(Make("knight_r5a", "Bulwark Charge", "Heavy Guard · Bash", "Turn Armored Charge into a battering ram.\nDash impacts deal 90% Melee Dmg & grant 15% Mitigation for 2.5s.", "knight_r3a", 6, PosR5a, SkillBranchSide.RightLight, SkillIconType.Shield));
                    nodes.Add(Make("knight_r5b", "Unbreakable Aegis", "Heavy Guard Capstone", "Stand immortal at the heart of battle.\n+38 Max HP  ·  +12 Max MP  ·  +35% HP & MP Regen.", "knight_r4a", 7, PosR5b, SkillBranchSide.RightLight, SkillIconType.Crown, isCapstone: true, cost: 2));

                    // Center Crown: Warlord (4)
                    nodes.Add(Make("knight_c1", "Battlefield Grit", "Warlord Crown", "Conserve stamina and endure longer skirmishes.\n+15 Max HP  ·  +1.5 Armor  ·  -15% Skill MP Costs.", "knight_origin", 2, PosC1, SkillBranchSide.CenterLight, SkillIconType.Shield));
                    nodes.Add(Make("knight_c2", "Earthshaker Slam", "Warlord · [R+]", "Supercharge your [R] Shockwave.\n+35% [R] Damage  ·  +2.0m Shockwave Radius.", "knight_c1", 4, PosC2, SkillBranchSide.CenterLight, SkillIconType.Shockwave));
                    nodes.Add(Make("knight_c3", "Vanguard Banner", "Warlord · Momentum", "Build unstoppable battle fervor.\nEvery 3rd melee hit grants +4% Damage (up to 4 stacks for 5s).", "knight_c2", 5, PosC3, SkillBranchSide.CenterLight, SkillIconType.Axe));
                    nodes.Add(Make("knight_c4", "Colossus Crown", "Warlord Capstone", "Become an unstoppable titan.\n+30 Max HP  ·  +14% All Damage  ·  -2.5s [R] Cooldown.", "knight_c3", 8, PosC4, SkillBranchSide.CenterLight, SkillIconType.Crown, isCapstone: true, cost: 2));

                    // Knight Dark Roots (9)
                    nodes.Add(MakeRoot("knight_root_l1", "Bloodforged Edge", "Blood Pact (West)", "War Axe hits heal 5% of damage dealt (max 4 HP/hit).\nPact: -50% out-of-combat HP regen.", "knight_origin", 1, 2, PosRootL1, SkillIconType.Blood));
                    nodes.Add(MakeRoot("knight_root_l2", "Crimson Berserker", "Blood Pact (West)", "Below 55% HP: +20% Melee Damage & +12% Attack Speed.\nPact: +8% incoming damage.", "knight_root_l1", 1, 4, PosRootL2, SkillIconType.Axe));
                    nodes.Add(MakeRoot("knight_root_l3", "Bloodlust Howl", "Blood Pact (West)", "Below 50% HP: Charge impacts heal 5 HP & move faster.\nPact: -10% Max MP.", "knight_root_l2", 1, 6, PosRootL3, SkillIconType.Blood));
                    nodes.Add(MakeRoot("knight_root_r1", "Soul Siphon", "Shadow Harvest (East)", "Slaying an enemy restores +18% Max MP and +8% Max HP.", "knight_origin", 1, 2, PosRootR1, SkillIconType.Soul));
                    nodes.Add(MakeRoot("knight_root_r2", "Guillotine Pact", "Shadow Harvest (East)", "Enemies below 30% HP take +26% Melee Damage & +15% Stagger.", "knight_root_r1", 1, 4, PosRootR2, SkillIconType.Cleave));
                    nodes.Add(MakeRoot("knight_root_r3", "Reaper's Momentum", "Shadow Harvest (East)", "Kills reduce [Q] & [R] cooldowns by 1.5s.\nPact: +6% incoming damage.", "knight_root_r2", 1, 6, PosRootR3, SkillIconType.Soul));
                    nodes.Add(MakeRoot("knight_root_c1", "Abyssal Cleave", "Abyss Core (Center)", "3rd finisher deals +28% Dmg & +45% Stagger in a dark pulse.\nPact: Drains 3 HP when HP > 10.", "knight_origin", 1, 3, PosRootC1, SkillIconType.Abyss));
                    nodes.Add(MakeRoot("knight_root_c2", "Rupture Pulse", "Abyss Core (Center)", "Every 4th melee hit emits a Shadow Pulse (48% Dmg AoE).\nPact: -10% Max HP.", "knight_root_c1", 1, 5, PosRootC2, SkillIconType.Abyss));
                    nodes.Add(MakeRoot("knight_root_c3", "Undying Monarch", "Dark Capstone (Center)", "Second Wind (60s CD): survive fatal hit at 35% HP.\n+14% Execute Damage.", "knight_root_c2", 2, 7, PosRootC3, SkillIconType.Crown, isCapstone: true));
                    break;

                case HeroClassType.Archer:
                    nodes.Add(Make("archer_origin", "Falcon Eye", "Trunk Origin", "Sharpen your sight across the battlefield winds.\n+10 Max HP  ·  +2.5 Bow Damage.", null, 1, PosOrigin, SkillBranchSide.Origin, SkillIconType.Awaken));
                    // Left Branch: Precision & Rapid Draw (8)
                    nodes.Add(Make("archer_l1", "Draw Mastery", "Precision Branch", "Pull heavier limbs with effortless poise.\n+14% Bow Damage  ·  +15% Arrow Velocity.", "archer_origin", 1, PosL1, SkillBranchSide.LeftLight, SkillIconType.Bow));
                    nodes.Add(Make("archer_l2", "Skyfall Volley [Q]", "Active Q Skill · Precision", "Raise your bow skyward and unleash a tight circular storm of arrows.\nUnlocks Skill [Q]  ·  +35% Charge Speed  ·  -15% Shot Recovery.", "archer_l1", 2, PosL2, SkillBranchSide.LeftLight, SkillIconType.MultiShot));
                    nodes.Add(Make("archer_l3a", "Eagle Heart", "Precision Branch", "Find vital openings from afar.\n+11% Crit Chance  ·  +28% Crit Multiplier.", "archer_l2", 3, PosL3a, SkillBranchSide.LeftLight, SkillIconType.Arrow));
                    nodes.Add(Make("archer_l3b", "Piercing Tension", "Precision Branch", "Overcharge the bowstring at peak draw.\n+28% Extra Full-Charge Arrow Damage.", "archer_l2", 3, PosL3b, SkillBranchSide.LeftLight, SkillIconType.Bow));
                    nodes.Add(Make("archer_l4a", "Twin-Notch", "Precision Branch", "Every 3rd Bow shot fires an extra arrow (60% Dmg).\n+10% Bow Damage  ·  +18% Stagger.", "archer_l2", 4, PosL4a, SkillBranchSide.LeftLight, SkillIconType.MultiShot));
                    nodes.Add(Make("archer_l4b", "Armor-Piercing Bodkin", "Precision · Pierce", "Heavy steel tips punch straight through formations.\nFully-charged arrows pierce up to 2 enemies  ·  +12% Arrow Speed.", "archer_l3b", 4, PosL4b, SkillBranchSide.LeftLight, SkillIconType.Arrow));
                    nodes.Add(Make("archer_l5a", "Tempest Barrage", "Precision · [Q+]", "Intensify your Skyfall Volley circle.\n+32% [Q] Damage  ·  +1.2m Circle Radius  ·  -1.2s [Q] Cooldown.", "archer_l3a", 6, PosL5a, SkillBranchSide.LeftLight, SkillIconType.MultiShot));
                    nodes.Add(Make("archer_l5b", "Sovereign Marksman", "Precision Capstone", "Never miss the mark.\n+24% Bow Damage  ·  +8% Crit  ·  Arrow hits restore +2.5 MP.", "archer_l4a", 7, PosL5b, SkillBranchSide.LeftLight, SkillIconType.Crown, isCapstone: true, cost: 2));

                    // Right Branch: Windstride & Mobility (8)
                    nodes.Add(Make("archer_r1", "Forest Stride", "Windstride Branch", "Move like dappled light through the hills.\n+12% Move Speed  ·  +10 Max MP.", "archer_origin", 1, PosR1, SkillBranchSide.RightLight, SkillIconType.Feather));
                    nodes.Add(Make("archer_r2", "Acrobatic Vault", "Windstride Branch", "Turn evasion into momentum.\n-0.22s Roll Dash Cooldown  ·  +18% Roll Speed.", "archer_r1", 2, PosR2, SkillBranchSide.RightLight, SkillIconType.Wind));
                    nodes.Add(Make("archer_r3a", "Fluid Aim", "Windstride Branch", "Keep gliding smoothly while drawing your bow.\n+32% Move Speed while Aiming.", "archer_r2", 3, PosR3a, SkillBranchSide.RightLight, SkillIconType.Feather));
                    nodes.Add(Make("archer_r3b", "Windborne Spirit", "Windstride Branch", "Channel ambient wind into spirit and pace.\n+50% MP Regen  ·  +15 Max MP  ·  +8% Move Speed.", "archer_r2", 3, PosR3b, SkillBranchSide.RightLight, SkillIconType.Wind));
                    nodes.Add(Make("archer_r4a", "Tempest Stride", "Windstride Branch", "Roll Dash surges your reflexes.\nAfter Roll: +20% Move Speed & +12% Crit for 2.5s.", "archer_r2", 4, PosR4a, SkillBranchSide.RightLight, SkillIconType.Agility));
                    nodes.Add(Make("archer_r4b", "Snap-Draw Reflex", "Windstride · Tempo", "Flow straight from dodge into a lethal shot.\nAfter Rolling, your next Bow shot charges 2x faster!", "archer_r3b", 5, PosR4b, SkillBranchSide.RightLight, SkillIconType.Bow));
                    nodes.Add(Make("archer_r5a", "Gale Decoy", "Windstride · Peel", "Punish beasts that lunge too close.\nRolling blasts nearby enemies (45% Bow Dmg) & pushes space.", "archer_r3a", 6, PosR5a, SkillBranchSide.RightLight, SkillIconType.Wind));
                    nodes.Add(Make("archer_r5b", "Phantom Wind", "Windstride Capstone", "Untouchable velocity on the battlefield.\n+14% Move Speed  ·  +25 Max HP  ·  +10% Crit  ·  18% Dmg Reduction.", "archer_r4a", 7, PosR5b, SkillBranchSide.RightLight, SkillIconType.Crown, isCapstone: true, cost: 2));

                    // Center Crown: Horizon Hunter (4)
                    nodes.Add(Make("archer_c1", "Steady Quiver", "Horizon Crown", "Endure long hunts without running dry.\n+10 Max HP  ·  +10 Max MP  ·  -15% Skill MP Costs.", "archer_origin", 2, PosC1, SkillBranchSide.CenterLight, SkillIconType.Feather));
                    nodes.Add(Make("archer_c2", "Longshot Sniper", "Horizon · Range", "Reward disciplined spacing and kiting.\nArrows hitting beyond 10m deal up to +28% bonus distance damage.", "archer_c1", 4, PosC2, SkillBranchSide.CenterLight, SkillIconType.Arrow));
                    nodes.Add(Make("archer_c3", "Hawkeye Mark", "Horizon · Debuff", "Focus fire on priority targets.\nEvery 3rd hit or Crit marks targets (+14% Bow Dmg taken for 5s).", "archer_c2", 5, PosC3, SkillBranchSide.CenterLight, SkillIconType.Bow));
                    nodes.Add(Make("archer_c4", "Celestial Bowstring", "Horizon Capstone", "Command the stormwinds above.\n+15% Bow Dmg  ·  +25% Crit Mult  ·  [Q] & [R] fire 3 homing arrows.", "archer_c3", 8, PosC4, SkillBranchSide.CenterLight, SkillIconType.Crown, isCapstone: true, cost: 2));

                    // Archer Dark Roots (9)
                    nodes.Add(MakeRoot("archer_root_l1", "Sanguine Arrows", "Blood Pact (West)", "Arrows heal 4% of damage (6% charged/dark, max 3.5 HP/hit).\nPact: -50% out-of-combat HP regen.", "archer_origin", 1, 2, PosRootL1, SkillIconType.Blood));
                    nodes.Add(MakeRoot("archer_root_l2", "Desperate Draw", "Blood Pact (West)", "Below 55% HP: +25% Bow Charge Speed & +20% Bow Damage.\nPact: -10% Max HP.", "archer_root_l1", 1, 4, PosRootL2, SkillIconType.Bow));
                    nodes.Add(MakeRoot("archer_root_l3", "Heartseeker Drain", "Blood Pact (West)", "Critical hits trigger Blood Leech (+2 HP & +3 MP, 1.5s CD).\nPact: +8% incoming damage.", "archer_root_l2", 1, 6, PosRootL3, SkillIconType.Blood));
                    nodes.Add(MakeRoot("archer_root_r1", "Soul Quiver", "Shadow Harvest (East)", "Slaying an enemy restores +20% Max MP and +6% Max HP.", "archer_origin", 1, 2, PosRootR1, SkillIconType.Soul));
                    nodes.Add(MakeRoot("archer_root_r2", "Void Piercer", "Shadow Harvest (East)", "Targets below 30% HP take +28% Bow Damage.\nKills grant +25% Move Speed for 3s.", "archer_root_r1", 1, 4, PosRootR2, SkillIconType.Arrow));
                    nodes.Add(MakeRoot("archer_root_r3", "Shadow Trap", "Shadow Harvest (East)", "Enemies slain by Bow detonate in a 3.2m Shadow Burst (55% Dmg).\nPact: -10% Max MP.", "archer_root_r2", 1, 6, PosRootR3, SkillIconType.Soul));
                    nodes.Add(MakeRoot("archer_root_c1", "Blighted Draw", "Abyss Core (Center)", "Full draws deal +28% Dmg & +40% Stagger with violet trails.\nPact: Drains 2.5 HP when HP > 10.", "archer_origin", 1, 3, PosRootC1, SkillIconType.Abyss));
                    nodes.Add(MakeRoot("archer_root_c2", "Phantom Echo", "Abyss Core (Center)", "Every 3rd Bow shot fires 2 Shadow Echo arrows (45% Dmg).\nPact: -8% Max HP.", "archer_root_c1", 1, 5, PosRootC2, SkillIconType.Abyss));
                    nodes.Add(MakeRoot("archer_root_c3", "Eclipse Sovereign", "Dark Capstone (Center)", "Second Wind (60s CD): survive fatal hit at 30% HP.\n+20% Arrow Stagger.", "archer_root_c2", 2, 7, PosRootC3, SkillIconType.Crown, isCapstone: true));
                    break;

                case HeroClassType.Ninja:
                    nodes.Add(Make("ninja_origin", "Shadow Initiate", "Trunk Origin", "Awaken silent reflexes and dark chakra.\n+8 Max HP  ·  +8 Max MP  ·  +1.8 Shuriken Damage.", null, 1, PosOrigin, SkillBranchSide.Origin, SkillIconType.Awaken));
                    // Left Branch: Crimson Shuriken & Venom (8)
                    nodes.Add(Make("ninja_l1", "Honed Stars", "Shuriken Branch", "Balance every crimson blade for lethal flight.\n+15% Shuriken Damage  ·  +15% Projectile Speed.", "ninja_origin", 1, PosL1, SkillBranchSide.LeftLight, SkillIconType.Shuriken));
                    nodes.Add(Make("ninja_l2", "Deep Pouch", "Shuriken Branch", "Carry and cycle throwing stars effortlessly.\n+3 Max Ammo (7 -> 10)  ·  +40% Faster Reload.", "ninja_l1", 2, PosL2, SkillBranchSide.LeftLight, SkillIconType.Reload));
                    nodes.Add(Make("ninja_l3a", "Lethal Edge", "Shuriken Branch", "Aim for fatal arteries.\n+12% Crit Chance  ·  +26% Crit Multiplier.", "ninja_l2", 3, PosL3a, SkillBranchSide.LeftLight, SkillIconType.Shuriken));
                    nodes.Add(Make("ninja_l3b", "Rapid Barrage", "Shuriken Branch", "Unleash a blinding stream of steel.\n-20% Throw Interval  ·  +2 Extra Max Ammo.", "ninja_l2", 3, PosL3b, SkillBranchSide.LeftLight, SkillIconType.Reload));
                    nodes.Add(Make("ninja_l4a", "Twin-Star Throw", "Shuriken Branch", "35% chance per throw to hurl an extra side star (65% Dmg).\n+12% Shuriken Damage.", "ninja_l2", 4, PosL4a, SkillBranchSide.LeftLight, SkillIconType.MultiShot));
                    nodes.Add(Make("ninja_l4b", "Venom-Coated Steel", "Shuriken · Bleed", "Coat blades in lingering crimson toxin.\nShurikens inflict Bleed/Venom (35% Dmg over 3s).", "ninja_l3b", 4, PosL4b, SkillBranchSide.LeftLight, SkillIconType.Blood));
                    nodes.Add(Make("ninja_l5a", "Phantom Fan [Q+]", "Shuriken · [Q+]", "Widen your Fan Throw volley.\n[Q] fires 7 Shurikens (+25% Q Dmg  ·  -1.2s Q Cooldown).", "ninja_l3a", 6, PosL5a, SkillBranchSide.LeftLight, SkillIconType.MultiShot));
                    nodes.Add(Make("ninja_l5b", "Bloodmoon Storm", "Shuriken Capstone", "Endless momentum through precision.\n+24% Shuriken Dmg  ·  +8% Crit  ·  Crits restore +1 Ammo & +1.5 MP.", "ninja_l4a", 7, PosL5b, SkillBranchSide.LeftLight, SkillIconType.Crown, isCapstone: true, cost: 2));

                    // Right Branch: Shadow Dash & Mobility (8)
                    nodes.Add(Make("ninja_r1", "Nightstep", "Shadow Dash Branch", "Flow silently across terrain.\n+12% Move Speed  ·  +12 Max MP.", "ninja_origin", 1, PosR1, SkillBranchSide.RightLight, SkillIconType.Agility));
                    nodes.Add(Make("ninja_r2", "Void Blink", "Shadow Dash Branch", "Tear farther through the smoke veil.\n+2.2m Shadow Teleport Distance  ·  -0.22s Dash CD.", "ninja_r1", 2, PosR2, SkillBranchSide.RightLight, SkillIconType.ShadowDash));
                    nodes.Add(Make("ninja_r3a", "Ambush Veil", "Shadow Dash Branch", "Emerge from smoke primed to assassinate.\nShadow Dash grants +32% Dmg & +22% Crit for 2.6s.", "ninja_r2", 3, PosR3a, SkillBranchSide.RightLight, SkillIconType.ShadowDash));
                    nodes.Add(Make("ninja_r3b", "Silent Flow", "Shadow Dash Branch", "Conserve inner shadow energy.\n+50% MP Regen  ·  +15 Max MP  ·  Dash restores +4 MP.", "ninja_r2", 3, PosR3b, SkillBranchSide.RightLight, SkillIconType.Wind));
                    nodes.Add(Make("ninja_r4a", "Phantom Reflex", "Shadow Dash Branch", "Sharpen shadow agility and lethal strikes.\n-0.18s Dash CD  ·  +18% Crit Multiplier  ·  +10% Move Speed.", "ninja_r2", 4, PosR4a, SkillBranchSide.RightLight, SkillIconType.Agility));
                    nodes.Add(Make("ninja_r4b", "Tactical Smoke Reload", "Shadow Dash · Utility", "Conceal a fresh hand of blades inside every blink.\nShadow Dash immediately refills +4 Shurikens & ends Reload.", "ninja_r3b", 5, PosR4b, SkillBranchSide.RightLight, SkillIconType.Reload));
                    nodes.Add(Make("ninja_r5a", "Smoke Razor", "Shadow Dash · Nova", "Strike the instant you materialize.\nEmerging from Shadow Dash fires 3 auto-aimed Shurikens (70% Dmg).", "ninja_r3a", 6, PosR5a, SkillBranchSide.RightLight, SkillIconType.Shuriken));
                    nodes.Add(Make("ninja_r5b", "Shadow Monarch", "Shadow Dash Capstone", "Ascend to sovereign agility.\n+14% Move Speed  ·  +25 HP  ·  +15 MP  ·  +15% All Damage.", "ninja_r4a", 7, PosR5b, SkillBranchSide.RightLight, SkillIconType.Crown, isCapstone: true, cost: 2));

                    // Center Crown: Shinobi Mastery (4)
                    nodes.Add(Make("ninja_c1", "Chakra Efficiency", "Shinobi Crown", "Channel shadow arts cleanly under pressure.\n+10 Max HP  ·  +12 Max MP  ·  -20% Skill MP Costs.", "ninja_origin", 2, PosC1, SkillBranchSide.CenterLight, SkillIconType.Wind));
                    nodes.Add(Make("ninja_c2", "Point-Blank Assassin", "Shinobi · Duelist", "Fight dangerously close for lethal precision.\nTargets within 7m take +22% Shuriken Damage.", "ninja_c1", 4, PosC2, SkillBranchSide.CenterLight, SkillIconType.Shuriken));
                    nodes.Add(Make("ninja_c3", "Last-Star Finale", "Shinobi · Rhythm", "Make the final star count before reloading.\nYour last Shuriken before reload is a guaranteed Crit (165% Dmg)!", "ninja_c2", 5, PosC3, SkillBranchSide.CenterLight, SkillIconType.Reload));
                    nodes.Add(Make("ninja_c4", "Asura Shuriken", "Shinobi Capstone", "Master the storm of crimson chakra.\n+16% Shuriken Dmg  ·  +25% Crit Mult  ·  [R] +30% Dmg & -2.5s CD.", "ninja_c3", 8, PosC4, SkillBranchSide.CenterLight, SkillIconType.Crown, isCapstone: true, cost: 2));

                    // Ninja Dark Roots (9)
                    nodes.Add(MakeRoot("ninja_root_l1", "Leeching Blades", "Blood Pact (West)", "Shurikens heal 4.5% of damage dealt (max 2.5 HP/hit).\nPact: -50% out-of-combat HP regen.", "ninja_origin", 1, 2, PosRootL1, SkillIconType.Blood));
                    nodes.Add(MakeRoot("ninja_root_l2", "Bloodmoon Frenzy", "Blood Pact (West)", "Below 55% HP: +20% Shuriken Dmg, +18% Throw & Reload Speed.\nPact: +8% incoming damage.", "ninja_root_l1", 1, 4, PosRootL2, SkillIconType.Shuriken));
                    nodes.Add(MakeRoot("ninja_root_l3", "Crimson Sacrifice", "Blood Pact (West)", "Reloading sacrifices 2 HP (when HP > 12) to empower your next clip (+18% Dmg).", "ninja_root_l2", 1, 6, PosRootL3, SkillIconType.Blood));
                    nodes.Add(MakeRoot("ninja_root_r1", "Chakra Harvest", "Shadow Harvest (East)", "Slaying an enemy restores +20% Max MP, +3 Shurikens & -0.65s Dash CD.", "ninja_origin", 1, 2, PosRootR1, SkillIconType.Soul));
                    nodes.Add(MakeRoot("ninja_root_r2", "Merciless Execute", "Shadow Harvest (East)", "Enemies below 32% HP take +30% Shuriken Dmg & burst on death.", "ninja_root_r1", 1, 4, PosRootR2, SkillIconType.ShadowDash));
                    nodes.Add(MakeRoot("ninja_root_r3", "Assassin's Reset", "Shadow Harvest (East)", "Kills reduce [Q] Cooldown by 1.8s & grant 1.5s Ambush Veil.\nPact: -10% Max MP.", "ninja_root_r2", 1, 6, PosRootR3, SkillIconType.Soul));
                    nodes.Add(MakeRoot("ninja_root_c1", "Abyssal Edge", "Abyss Core (Center)", "Shuriken Crits deal +25% Bonus Dmg & +45% Stagger.\nPact: -15% Max MP.", "ninja_origin", 1, 3, PosRootC1, SkillIconType.Abyss));
                    nodes.Add(MakeRoot("ninja_root_c2", "Shadow Clone", "Abyss Core (Center)", "Shadow Dash leaves a Shadow Clone that detonates (115% Dmg).\nPact: -8% Max HP.", "ninja_root_c1", 1, 5, PosRootC2, SkillIconType.Abyss));
                    nodes.Add(MakeRoot("ninja_root_c3", "Nightmare Sovereign", "Dark Capstone (Center)", "Second Wind (60s CD): survive fatal hit at 30% HP.\nShadow Clone applies Venom & restores +5 MP.", "ninja_root_c2", 2, 7, PosRootC3, SkillIconType.Crown, isCapstone: true));
                    break;
            }

            return nodes;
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
            int cost = 1)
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
            bool isCapstone = false)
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
