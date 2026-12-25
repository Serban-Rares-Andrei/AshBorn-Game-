using System;
using System.Collections.Generic;
using SoloLeveling.Core;
using UnityEngine;

namespace SoloLeveling.Inventory
{
    [Serializable]
    public class ItemInstance
    {
        public string instanceId;
        public string definitionId;
        public ItemRarity rarity;
        public int itemLevel = 1;
        public int stackCount = 1;
        public int flaskCharges = 3;
        public int gridX = -1;
        public int gridY = -1;

        public string customName;
        public float rolledBaseDamage;
        public float rolledBaseDefense;
        public float rolledBaseHp;
        public float rolledBaseAttackSpeedPct;
        public float rolledBaseCritPct;
        public float rolledBaseMoveSpeedPct;

        public List<ItemModifier> implicits = new List<ItemModifier>();
        public List<ItemModifier> affixes = new List<ItemModifier>();

        public ItemInstance()
        {
            instanceId = Guid.NewGuid().ToString("N");
        }

        public ItemDefinition GetDefinition()
        {
            return ItemDatabase.GetDefinition(definitionId);
        }

        public string GetDisplayName()
        {
            if (!string.IsNullOrEmpty(customName)) return customName;
            var def = GetDefinition();
            return def != null ? def.displayName : definitionId;
        }

        public string GetBaseTypeName()
        {
            var def = GetDefinition();
            return def != null ? (!string.IsNullOrEmpty(def.baseTypeName) ? def.baseTypeName : def.displayName) : string.Empty;
        }

        public int GridWidth => GetDefinition()?.gridWidth ?? 1;
        public int GridHeight => GetDefinition()?.gridHeight ?? 1;
        public bool IsEquippable
        {
            get
            {
                var def = GetDefinition();
                return def != null && def.slotKind != EquipSlotKind.None;
            }
        }

        public bool IsConsumable
        {
            get
            {
                var def = GetDefinition();
                return def != null && def.category == ItemCategory.Consumable;
            }
        }

        public bool IsStackable
        {
            get
            {
                var def = GetDefinition();
                return def != null && def.maxStack > 1;
            }
        }

        public long GetSalvageEssenceValue()
        {
            var def = GetDefinition();
            long baseVal = def != null ? def.baseEssenceValue : 5;
            float rarityMult = 1f;
            switch (rarity)
            {
                case ItemRarity.Magic: rarityMult = 1.8f; break;
                case ItemRarity.Rare: rarityMult = 3.2f; break;
                case ItemRarity.Unique: rarityMult = 7.5f; break;
                case ItemRarity.Mythic: rarityMult = 14.0f; break;
            }
            float lvlMult = 1f + (itemLevel - 1) * 0.12f;
            return Math.Max(1L, (long)Mathf.Round(baseVal * rarityMult * lvlMult) * Math.Max(1, stackCount));
        }

        public bool CanEquipForHunter(HunterStats stats, out string reason)
        {
            reason = string.Empty;
            var def = GetDefinition();
            if (def == null || def.slotKind == EquipSlotKind.None)
            {
                reason = "Cannot be equipped";
                return false;
            }

            if (stats != null)
            {
                if (stats.level < def.requiredLevel)
                {
                    reason = $"Requires Hunter Level {def.requiredLevel}";
                    return false;
                }

                if (def.requiredClass != ClassAffinity.Any)
                {
                    bool classMatches =
                        (def.requiredClass == ClassAffinity.Knight && stats.selectedClass == HeroClassType.Knight) ||
                        (def.requiredClass == ClassAffinity.Archer && stats.selectedClass == HeroClassType.Archer) ||
                        (def.requiredClass == ClassAffinity.Ninja && stats.selectedClass == HeroClassType.Ninja);
                    if (!classMatches)
                    {
                        reason = $"Requires {def.requiredClass} Class";
                        return false;
                    }
                }
            }
            return true;
        }

        public bool MatchesFilter(InventoryFilter filter)
        {
            var def = GetDefinition();
            if (def == null || filter == InventoryFilter.All) return true;
            switch (filter)
            {
                case InventoryFilter.Gear:
                    return def.category == ItemCategory.Weapon
                        || def.category == ItemCategory.OffHand
                        || def.category == ItemCategory.Armor
                        || def.category == ItemCategory.Accessory;
                case InventoryFilter.Consumables:
                    return def.category == ItemCategory.Consumable;
                case InventoryFilter.Materials:
                    return def.category == ItemCategory.Material;
                default:
                    return true;
            }
        }

        public float ComputePowerScore()
        {
            float score = rolledBaseDamage * 2.5f
                        + rolledBaseDefense * 2.0f
                        + rolledBaseHp * 0.45f
                        + rolledBaseAttackSpeedPct * 1.4f
                        + rolledBaseCritPct * 2.0f
                        + rolledBaseMoveSpeedPct * 1.2f;

            void AddMods(List<ItemModifier> list)
            {
                if (list == null) return;
                for (int i = 0; i < list.Count; i++)
                {
                    var m = list[i];
                    switch (m.statType)
                    {
                        case StatModifierType.FlatMeleeDamage:
                        case StatModifierType.FlatBowDamage:
                        case StatModifierType.FlatShurikenDamage:
                        case StatModifierType.FlatAllDamage:
                            score += m.value * 2.5f;
                            break;
                        case StatModifierType.PercentAllDamage:
                        case StatModifierType.AttackSpeedPercent:
                        case StatModifierType.CritMultiplierPercent:
                            score += m.value * 1.3f;
                            break;
                        case StatModifierType.CritChancePercent:
                        case StatModifierType.EvasionPercent:
                        case StatModifierType.LifestealPercent:
                            score += m.value * 2.6f;
                            break;
                        case StatModifierType.FlatDefense:
                            score += m.value * 2.0f;
                            break;
                        case StatModifierType.FlatMaxHP:
                            score += m.value * 0.45f;
                            break;
                        case StatModifierType.FlatMaxMP:
                            score += m.value * 0.35f;
                            break;
                        case StatModifierType.MoveSpeedPercent:
                            score += m.value * 1.2f;
                            break;
                        default:
                            score += m.value * 3.0f;
                            break;
                    }
                }
            }

            AddMods(implicits);
            AddMods(affixes);
            return score;
        }
    }
}
