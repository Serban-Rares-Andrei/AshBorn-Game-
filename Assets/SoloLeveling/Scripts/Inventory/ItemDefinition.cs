using System.Collections.Generic;
using SoloLeveling.Core;
using UnityEngine;

namespace SoloLeveling.Inventory
{
    [CreateAssetMenu(fileName = "NewItemDefinition", menuName = "Solo Leveling/Inventory/Item Definition")]
    public class ItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string id;
        public string displayName;
        public string baseTypeName;
        public ItemCategory category;
        public EquipSlotKind slotKind;
        public ItemVisualArchetype visualArchetype;

        [Header("Class & Requirements")]
        public ClassAffinity requiredClass = ClassAffinity.Any;
        public WeaponType weaponType = WeaponType.Melee;
        [Min(1)] public int requiredLevel = 1;

        [Header("Grid & Stack")]
        [Range(1, 3)] public int gridWidth = 1;
        [Range(1, 4)] public int gridHeight = 1;
        [Min(1)] public int maxStack = 1;

        [Header("Rarity & Economy")]
        public ItemRarity defaultRarity = ItemRarity.Normal;
        public bool lockRarity = false;
        public long baseEssenceValue = 8;
        public Sprite customIconOverride;

        [Header("Base Combat Stats (Rolled +/- slightly on drop)")]
        public float minBaseDamage;
        public float maxBaseDamage;
        public float baseDefense;
        public float baseMaxHp;
        public float baseAttackSpeedPct;
        public float baseCritChancePct;
        public float baseMoveSpeedPct;

        [Header("Consumable / Flask Effects")]
        public float healHpFlat;
        public float healHpPercent;
        public float restoreMpFlat;
        public float restoreMpPercent;
        [Min(1)] public int maxFlaskCharges = 3;

        [Header("Implicit & Fixed Unique Modifiers")]
        public List<ItemModifier> implicits = new List<ItemModifier>();
        public List<ItemModifier> fixedUniqueAffixes = new List<ItemModifier>();

        [TextArea(2, 4)]
        public string loreText;

        public static ItemDefinition CreateRuntime(
            string id,
            string displayName,
            string baseTypeName,
            ItemCategory category,
            EquipSlotKind slotKind,
            ItemVisualArchetype visual,
            int gridW,
            int gridH,
            ClassAffinity reqClass = ClassAffinity.Any,
            WeaponType weaponType = WeaponType.Melee,
            int reqLevel = 1,
            ItemRarity defaultRarity = ItemRarity.Normal,
            bool lockRarity = false,
            long essenceValue = 8,
            int maxStack = 1)
        {
            var def = CreateInstance<ItemDefinition>();
            def.name = id;
            def.id = id;
            def.displayName = displayName;
            def.baseTypeName = baseTypeName;
            def.category = category;
            def.slotKind = slotKind;
            def.visualArchetype = visual;
            def.gridWidth = Mathf.Clamp(gridW, 1, 3);
            def.gridHeight = Mathf.Clamp(gridH, 1, 4);
            def.requiredClass = reqClass;
            def.weaponType = weaponType;
            def.requiredLevel = Mathf.Max(1, reqLevel);
            def.defaultRarity = defaultRarity;
            def.lockRarity = lockRarity;
            def.baseEssenceValue = essenceValue;
            def.maxStack = Mathf.Max(1, maxStack);
            return def;
        }
    }
}
