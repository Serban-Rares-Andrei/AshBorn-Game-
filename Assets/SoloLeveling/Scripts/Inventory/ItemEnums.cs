using System;
using UnityEngine;

namespace SoloLeveling.Inventory
{
    public enum ItemRarity
    {
        Normal = 0,
        Magic = 1,
        Rare = 2,
        Unique = 3,
        Mythic = 4
    }

    public enum ItemCategory
    {
        Weapon = 0,
        OffHand = 1,
        Armor = 2,
        Accessory = 3,
        Consumable = 4,
        Material = 5
    }

    public enum EquipSlotKind
    {
        None = 0,
        Helm = 1,
        Amulet = 2,
        BodyArmor = 3,
        MainHand = 4,
        OffHand = 5,
        Gloves = 6,
        Boots = 7,
        Ring = 8,
        HealthFlask = 9,
        ManaFlask = 10
    }

    public enum EquipmentSlot
    {
        None = 0,
        Helm = 1,
        Amulet = 2,
        BodyArmor = 3,
        MainHand = 4,
        OffHand = 5,
        Gloves = 6,
        Boots = 7,
        Ring = 8,
        HealthFlask = 9,
        ManaFlask = 10
    }

    public enum ClassAffinity
    {
        Any = 0,
        Knight = 1,
        Archer = 2,
        Ninja = 3
    }

    public enum InventoryFilter
    {
        All = 0,
        Gear = 1,
        Consumables = 2,
        Materials = 3
    }

    public enum ItemVisualArchetype
    {
        // Weapons
        WarAxe = 0,
        Broadsword = 1,
        Greataxe = 2,
        RecurveBow = 3,
        Longbow = 4,
        Shuriken = 5,
        TwinBlades = 6,
        BoarTuskAxe = 7,
        BoarTuskBow = 8,
        BoarTuskShuriken = 9,

        // Off-Hands
        Buckler = 10,
        TowerShield = 11,
        Quiver = 12,
        SmokePouch = 13,

        // Armors & Helms
        PlateHelm = 20,
        RangerHood = 21,
        NinjaCowl = 22,
        MonarchCrown = 23,
        PlateArmor = 24,
        LeatherJerkin = 25,
        ShadowShroud = 26,
        Gauntlets = 27,
        Bracers = 28,
        Greaves = 29,
        Boots = 30,
        BoarFurArmor = 31,

        // Accessories
        IronRing = 40,
        RubyRing = 41,
        SapphireRing = 42,
        ObsidianRing = 43,
        JadeAmulet = 44,
        FangPendant = 45,
        StormAmulet = 46,

        // Flasks / Consumables
        LifeFlask = 50,
        ManaFlask = 51,
        AwakeningElixir = 52,

        // Monster Drops & Materials
        BoarTusk = 60,
        BoarPelt = 61,
        AlphaHorn = 62,
        RabbitFoot = 63,
        HareFur = 64,
        TemplarShard = 65,
        MonarchCore = 66,
        WitchEmerald = 67
    }

    public enum StatModifierType
    {
        FlatMeleeDamage = 0,
        FlatBowDamage = 1,
        FlatShurikenDamage = 2,
        FlatAllDamage = 3,
        PercentAllDamage = 4,
        AttackSpeedPercent = 5,
        CritChancePercent = 6,
        CritMultiplierPercent = 7,
        FlatMaxHP = 8,
        FlatMaxMP = 9,
        FlatDefense = 10,
        MoveSpeedPercent = 11,
        EvasionPercent = 12,
        Strength = 13,
        Dexterity = 14,
        Vitality = 15,
        Agility = 16,
        Perception = 17,
        Intelligence = 18,
        Arcana = 19,
        LifestealPercent = 20,
        HpRegenFlat = 21,
        MpRegenFlat = 22
    }

    [Serializable]
    public struct ItemModifier
    {
        public StatModifierType statType;
        public float value;
        public bool isImplicit;

        public ItemModifier(StatModifierType type, float val, bool implicitMod = false)
        {
            statType = type;
            value = val;
            isImplicit = implicitMod;
        }

        public string FormatDisplay()
        {
            switch (statType)
            {
                case StatModifierType.FlatMeleeDamage:
                    return $"+{value:F0} to Melee Physical Damage";
                case StatModifierType.FlatBowDamage:
                    return $"+{value:F0} to Bow Physical Damage";
                case StatModifierType.FlatShurikenDamage:
                    return $"+{value:F0} to Shuriken Damage";
                case StatModifierType.FlatAllDamage:
                    return $"+{value:F0} to All Attack Damage";
                case StatModifierType.PercentAllDamage:
                    return $"{value:F0}% increased Global Damage";
                case StatModifierType.AttackSpeedPercent:
                    return $"{value:F0}% increased Attack Speed";
                case StatModifierType.CritChancePercent:
                    return $"+{value:F1}% to Critical Strike Chance";
                case StatModifierType.CritMultiplierPercent:
                    return $"+{value:F0}% to Critical Strike Multiplier";
                case StatModifierType.FlatMaxHP:
                    return $"+{value:F0} to Maximum Life";
                case StatModifierType.FlatMaxMP:
                    return $"+{value:F0} to Maximum Mana";
                case StatModifierType.FlatDefense:
                    return $"+{value:F0} to Physical Armor";
                case StatModifierType.MoveSpeedPercent:
                    return $"{value:F0}% increased Movement Speed";
                case StatModifierType.EvasionPercent:
                    return $"+{value:F1}% to Evasion Rating";
                case StatModifierType.Strength:
                    return $"+{value:F0} to Strength";
                case StatModifierType.Dexterity:
                    return $"+{value:F0} to Dexterity";
                case StatModifierType.Vitality:
                    return $"+{value:F0} to Vitality";
                case StatModifierType.Agility:
                    return $"+{value:F0} to Agility";
                case StatModifierType.Perception:
                    return $"+{value:F0} to Perception";
                case StatModifierType.Intelligence:
                    return $"+{value:F0} to Intelligence";
                case StatModifierType.Arcana:
                    return $"+{value:F0} to Arcana";
                case StatModifierType.LifestealPercent:
                    return $"{value:F1}% of Attack Damage Leeched as Life";
                case StatModifierType.HpRegenFlat:
                    return $"Regenerate {value:F1} Life per second";
                case StatModifierType.MpRegenFlat:
                    return $"Regenerate {value:F1} Mana per second";
                default:
                    return $"+{value:F1} Bonus";
            }
        }
    }

    public static class ItemRarityPalette
    {
        public static Color GetTextColor(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Magic: return new Color(0.50f, 0.72f, 1.00f, 1f);
                case ItemRarity.Rare: return new Color(0.99f, 0.86f, 0.42f, 1f);
                case ItemRarity.Unique: return new Color(0.94f, 0.50f, 0.22f, 1f);
                case ItemRarity.Mythic: return new Color(0.78f, 0.44f, 1.00f, 1f);
                default: return new Color(0.84f, 0.82f, 0.78f, 1f);
            }
        }

        public static Color GetBorderColor(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Magic: return new Color(0.30f, 0.56f, 0.94f, 0.95f);
                case ItemRarity.Rare: return new Color(0.90f, 0.74f, 0.26f, 0.98f);
                case ItemRarity.Unique: return new Color(0.86f, 0.38f, 0.14f, 0.98f);
                case ItemRarity.Mythic: return new Color(0.68f, 0.28f, 0.96f, 0.98f);
                default: return new Color(0.45f, 0.42f, 0.38f, 0.75f);
            }
        }

        public static Color GetGlowTint(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Magic: return new Color(0.20f, 0.46f, 0.88f, 0.30f);
                case ItemRarity.Rare: return new Color(0.82f, 0.64f, 0.18f, 0.34f);
                case ItemRarity.Unique: return new Color(0.84f, 0.34f, 0.10f, 0.38f);
                case ItemRarity.Mythic: return new Color(0.62f, 0.22f, 0.92f, 0.42f);
                default: return new Color(0.32f, 0.30f, 0.28f, 0.18f);
            }
        }

        public static Color GetGroundLabelBg(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Magic: return new Color(0.05f, 0.08f, 0.16f, 0.92f);
                case ItemRarity.Rare: return new Color(0.14f, 0.11f, 0.04f, 0.94f);
                case ItemRarity.Unique: return new Color(0.18f, 0.07f, 0.03f, 0.95f);
                case ItemRarity.Mythic: return new Color(0.14f, 0.04f, 0.20f, 0.96f);
                default: return new Color(0.05f, 0.05f, 0.06f, 0.88f);
            }
        }

        public static string GetRarityLabel(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Magic: return "MAGIC";
                case ItemRarity.Rare: return "RARE";
                case ItemRarity.Unique: return "UNIQUE";
                case ItemRarity.Mythic: return "MYTHIC";
                default: return "NORMAL";
            }
        }

        public static string GetSlotDisplayName(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Helm: return "Helm";
                case EquipmentSlot.Amulet: return "Amulet";
                case EquipmentSlot.BodyArmor: return "Body Armor";
                case EquipmentSlot.MainHand: return "Main Hand";
                case EquipmentSlot.OffHand: return "Off-Hand";
                case EquipmentSlot.Gloves: return "Gloves";
                case EquipmentSlot.Boots: return "Boots";
                case EquipmentSlot.Ring: return "Ring";
                case EquipmentSlot.HealthFlask: return "HP Flask";
                case EquipmentSlot.ManaFlask: return "MP Flask";
                default: return "Slot";
            }
        }

        public static bool CanFitSlot(EquipSlotKind kind, EquipmentSlot slot)
        {
            switch (kind)
            {
                case EquipSlotKind.Helm: return slot == EquipmentSlot.Helm;
                case EquipSlotKind.Amulet: return slot == EquipmentSlot.Amulet;
                case EquipSlotKind.BodyArmor: return slot == EquipmentSlot.BodyArmor;
                case EquipSlotKind.MainHand: return slot == EquipmentSlot.MainHand;
                case EquipSlotKind.OffHand: return slot == EquipmentSlot.OffHand;
                case EquipSlotKind.Gloves: return slot == EquipmentSlot.Gloves;
                case EquipSlotKind.Boots: return slot == EquipmentSlot.Boots;
                case EquipSlotKind.Ring: return slot == EquipmentSlot.Ring;
                case EquipSlotKind.HealthFlask: return slot == EquipmentSlot.HealthFlask;
                case EquipSlotKind.ManaFlask: return slot == EquipmentSlot.ManaFlask;
                default: return false;
            }
        }

        public static EquipmentSlot GetDefaultSlotForKind(EquipSlotKind kind)
        {
            switch (kind)
            {
                case EquipSlotKind.Helm: return EquipmentSlot.Helm;
                case EquipSlotKind.Amulet: return EquipmentSlot.Amulet;
                case EquipSlotKind.BodyArmor: return EquipmentSlot.BodyArmor;
                case EquipSlotKind.MainHand: return EquipmentSlot.MainHand;
                case EquipSlotKind.OffHand: return EquipmentSlot.OffHand;
                case EquipSlotKind.Gloves: return EquipmentSlot.Gloves;
                case EquipSlotKind.Boots: return EquipmentSlot.Boots;
                case EquipSlotKind.Ring: return EquipmentSlot.Ring;
                case EquipSlotKind.HealthFlask: return EquipmentSlot.HealthFlask;
                case EquipSlotKind.ManaFlask: return EquipmentSlot.ManaFlask;
                default: return EquipmentSlot.None;
            }
        }
    }
}
