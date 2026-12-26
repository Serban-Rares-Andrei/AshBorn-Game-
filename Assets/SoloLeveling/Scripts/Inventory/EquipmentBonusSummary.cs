using System;
using System.Collections.Generic;
using SoloLeveling.Core;
using UnityEngine;

namespace SoloLeveling.Inventory
{
    [Serializable]
    public struct EquipmentBonusSummary
    {
        public float flatMeleeDamage;
        public float flatBowDamage;
        public float flatShurikenDamage;
        public float flatAllDamage;
        public float allDamageMult;
        public float attackSpeedMult;

        public float flatMaxHp;
        public float flatMaxMp;
        public float flatDefense;
        public float flatCritChance;
        public float flatCritMult;
        public float moveSpeedMult;
        public float flatEvasionChance;

        public int bonusStrength;
        public int bonusDexterity;
        public int bonusVitality;
        public int bonusAgility;
        public int bonusPerception;
        public int bonusIntelligence;
        public int bonusArcana;

        public float lifestealPercent;
        public float hpRegenBonus;
        public float mpRegenBonus;

        public static EquipmentBonusSummary Identity => new EquipmentBonusSummary
        {
            allDamageMult = 1f,
            attackSpeedMult = 1f,
            moveSpeedMult = 1f
        };

        public static EquipmentBonusSummary Compute(IEnumerable<ItemInstance> equippedItems, HeroClassType currentClass)
        {
            EquipmentBonusSummary summary = Identity;
            if (equippedItems == null) return summary;

            float pctDmgSum = 0f;
            float atkSpdSum = 0f;
            float moveSpdSum = 0f;

            foreach (var item in equippedItems)
            {
                if (item == null) continue;
                var def = item.GetDefinition();
                if (def == null) continue;

                if (def.category == ItemCategory.Weapon)
                {
                    if (def.weaponType == WeaponType.Melee) summary.flatMeleeDamage += item.rolledBaseDamage;
                    else if (def.weaponType == WeaponType.Bow) summary.flatBowDamage += item.rolledBaseDamage;
                    else if (def.weaponType == WeaponType.Shuriken) summary.flatShurikenDamage += item.rolledBaseDamage;
                }
                else
                {
                    summary.flatAllDamage += item.rolledBaseDamage;
                }

                summary.flatDefense += item.rolledBaseDefense;
                summary.flatMaxHp += item.rolledBaseHp;
                atkSpdSum += item.rolledBaseAttackSpeedPct * 0.01f;
                summary.flatCritChance += item.rolledBaseCritPct * 0.01f;
                moveSpdSum += item.rolledBaseMoveSpeedPct * 0.01f;

                ApplyModList(item.implicits, ref summary, ref pctDmgSum, ref atkSpdSum, ref moveSpdSum);
                ApplyModList(item.affixes, ref summary, ref pctDmgSum, ref atkSpdSum, ref moveSpdSum);
            }

            var cfg = GameBalanceConfig.Instance;
            summary.flatDefense = Mathf.Max(0f, summary.flatDefense);
            summary.allDamageMult = Mathf.Max(0.5f, 1f + pctDmgSum);
            summary.attackSpeedMult = Mathf.Clamp(1f + atkSpdSum, 0.70f, cfg.attackSpeedHardCap);
            summary.moveSpeedMult = Mathf.Clamp(1f + moveSpdSum, 0.70f, 1f + cfg.moveSpeedBonusHardCap);
            summary.lifestealPercent = Mathf.Clamp(summary.lifestealPercent, 0f, cfg.lifestealHardCap);
            summary.flatEvasionChance = Mathf.Clamp(summary.flatEvasionChance, 0f, cfg.evasionHardCap);
            return summary;
        }

        private static void ApplyModList(
            List<ItemModifier> mods,
            ref EquipmentBonusSummary summary,
            ref float pctDmgSum,
            ref float atkSpdSum,
            ref float moveSpdSum)
        {
            if (mods == null) return;
            for (int i = 0; i < mods.Count; i++)
            {
                var m = mods[i];
                switch (m.statType)
                {
                    case StatModifierType.FlatMeleeDamage: summary.flatMeleeDamage += m.value; break;
                    case StatModifierType.FlatBowDamage: summary.flatBowDamage += m.value; break;
                    case StatModifierType.FlatShurikenDamage: summary.flatShurikenDamage += m.value; break;
                    case StatModifierType.FlatAllDamage: summary.flatAllDamage += m.value; break;
                    case StatModifierType.PercentAllDamage: pctDmgSum += m.value * 0.01f; break;
                    case StatModifierType.AttackSpeedPercent: atkSpdSum += m.value * 0.01f; break;
                    case StatModifierType.CritChancePercent: summary.flatCritChance += m.value * 0.01f; break;
                    case StatModifierType.CritMultiplierPercent: summary.flatCritMult += m.value * 0.01f; break;
                    case StatModifierType.FlatMaxHP: summary.flatMaxHp += m.value; break;
                    case StatModifierType.FlatMaxMP: summary.flatMaxMp += m.value; break;
                    case StatModifierType.FlatDefense: summary.flatDefense += m.value; break;
                    case StatModifierType.MoveSpeedPercent: moveSpdSum += m.value * 0.01f; break;
                    case StatModifierType.EvasionPercent: summary.flatEvasionChance += m.value * 0.01f; break;
                    case StatModifierType.Strength: summary.bonusStrength += Mathf.RoundToInt(m.value); break;
                    case StatModifierType.Dexterity: summary.bonusDexterity += Mathf.RoundToInt(m.value); break;
                    case StatModifierType.Vitality: summary.bonusVitality += Mathf.RoundToInt(m.value); break;
                    case StatModifierType.Agility: summary.bonusAgility += Mathf.RoundToInt(m.value); break;
                    case StatModifierType.Perception: summary.bonusPerception += Mathf.RoundToInt(m.value); break;
                    case StatModifierType.Intelligence: summary.bonusIntelligence += Mathf.RoundToInt(m.value); break;
                    case StatModifierType.Arcana: summary.bonusArcana += Mathf.RoundToInt(m.value); break;
                    case StatModifierType.LifestealPercent: summary.lifestealPercent += m.value * 0.01f; break;
                    case StatModifierType.HpRegenFlat: summary.hpRegenBonus += m.value; break;
                    case StatModifierType.MpRegenFlat: summary.mpRegenBonus += m.value; break;
                }
            }
        }
    }
}
