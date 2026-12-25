using System.Collections.Generic;
using SoloLeveling.Core;
using UnityEngine;

namespace SoloLeveling.Inventory
{
    public static class ItemDatabase
    {
        private static readonly Dictionary<string, ItemDefinition> Definitions = new Dictionary<string, ItemDefinition>();
        private static readonly List<ItemDefinition> AllList = new List<ItemDefinition>();
        private static bool _initialized;

        private static readonly string[] MagicPrefixes =
        {
            "Honed", "Tempered", "Vicious", "Gleaming", "Stormborn",
            "Stalwart", "Shadowed", "Arcane", "Swift", "Bloodied"
        };

        private static readonly string[] MagicSuffixes =
        {
            "of Precision", "of Vitality", "of the Storm", "of Ferocity",
            "of Shadows", "of Alacrity", "of the Bear", "of the Hawk"
        };

        private static readonly string[] RareFirstNames =
        {
            "Doom", "Storm", "Blood", "Grim", "Soul", "Dread", "Ash",
            "Iron", "Night", "Viper", "Wraith", "Rift", "Gale", "Crown"
        };

        private static readonly string[] RareSecondNames =
        {
            "reaver", "fang", "crest", "weaver", "ward", "song",
            "heart", "grip", "stride", "brand", "spire", "shroud", "edge"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Definitions.Clear();
            AllList.Clear();
            _initialized = false;
        }

        public static void EnsureInitialized()
        {
            if (_initialized && AllList.Count > 0 && AllList[0] != null) return;
            Definitions.Clear();
            AllList.Clear();
            _initialized = true;

            RegisterBuiltinItems();

            // Also load any custom ScriptableObject ItemDefinitions placed under Assets/SoloLeveling/Resources/Items
            ItemDefinition[] customAssets = Resources.LoadAll<ItemDefinition>("Items");
            if (customAssets != null)
            {
                for (int i = 0; i < customAssets.Length; i++)
                {
                    if (customAssets[i] != null && !string.IsNullOrEmpty(customAssets[i].id))
                    {
                        Register(customAssets[i]);
                    }
                }
            }
        }

        public static void Register(ItemDefinition def)
        {
            if (def == null || string.IsNullOrEmpty(def.id)) return;
            def.hideFlags = HideFlags.DontUnloadUnusedAsset;
            if (Definitions.ContainsKey(def.id))
            {
                Definitions[def.id] = def;
                for (int i = 0; i < AllList.Count; i++)
                {
                    if (AllList[i].id == def.id) { AllList[i] = def; return; }
                }
            }
            Definitions[def.id] = def;
            AllList.Add(def);
        }

        public static ItemDefinition GetDefinition(string id)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(id)) return null;
            Definitions.TryGetValue(id, out var def);
            return def;
        }

        public static IReadOnlyList<ItemDefinition> GetAllDefinitions()
        {
            EnsureInitialized();
            return AllList;
        }

        public static ItemInstance CreateItem(string definitionId, ItemRarity? overrideRarity = null, int itemLevel = 1, int stackCount = 1)
        {
            var def = GetDefinition(definitionId);
            if (def == null)
            {
                Debug.LogWarning($"[ItemDatabase] Unknown ItemDefinition id '{definitionId}'");
                return null;
            }

            ItemRarity rarity = def.lockRarity ? def.defaultRarity : (overrideRarity ?? def.defaultRarity);
            int lvl = Mathf.Max(def.requiredLevel, itemLevel);

            var inst = new ItemInstance
            {
                definitionId = def.id,
                rarity = rarity,
                itemLevel = lvl,
                stackCount = Mathf.Clamp(stackCount, 1, def.maxStack),
                flaskCharges = Mathf.Max(1, def.maxFlaskCharges)
            };

            // Roll base stats
            float ilvlScale = 1f + (lvl - 1) * 0.08f;
            if (def.maxBaseDamage > 0f)
            {
                float dmgRoll = Random.Range(def.minBaseDamage, Mathf.Max(def.minBaseDamage, def.maxBaseDamage));
                inst.rolledBaseDamage = Mathf.Round(dmgRoll * ilvlScale * 10f) * 0.1f;
            }
            if (def.baseDefense > 0f)
                inst.rolledBaseDefense = Mathf.Round(def.baseDefense * Random.Range(0.9f, 1.15f) * ilvlScale * 10f) * 0.1f;
            if (def.baseMaxHp > 0f)
                inst.rolledBaseHp = Mathf.Round(def.baseMaxHp * Random.Range(0.9f, 1.15f) * ilvlScale);
            if (def.baseAttackSpeedPct > 0f)
                inst.rolledBaseAttackSpeedPct = Mathf.Round(def.baseAttackSpeedPct * Random.Range(0.92f, 1.12f));
            if (def.baseCritChancePct > 0f)
                inst.rolledBaseCritPct = Mathf.Round(def.baseCritChancePct * Random.Range(0.9f, 1.15f) * 10f) * 0.1f;
            if (def.baseMoveSpeedPct > 0f)
                inst.rolledBaseMoveSpeedPct = Mathf.Round(def.baseMoveSpeedPct * Random.Range(0.92f, 1.12f));

            // Copy implicits
            if (def.implicits != null)
            {
                for (int i = 0; i < def.implicits.Count; i++)
                {
                    var imp = def.implicits[i];
                    imp.isImplicit = true;
                    inst.implicits.Add(imp);
                }
            }

            // Copy fixed unique affixes OR roll PoE2 random affixes
            if ((rarity == ItemRarity.Unique || rarity == ItemRarity.Mythic) && def.fixedUniqueAffixes != null && def.fixedUniqueAffixes.Count > 0)
            {
                for (int i = 0; i < def.fixedUniqueAffixes.Count; i++)
                {
                    var m = def.fixedUniqueAffixes[i];
                    m.value = Mathf.Round(m.value * Random.Range(0.92f, 1.08f) * 10f) * 0.1f;
                    inst.affixes.Add(m);
                }
            }
            else if (def.slotKind != EquipSlotKind.None)
            {
                int affixCount = 0;
                if (rarity == ItemRarity.Magic) affixCount = Random.Range(1, 3);
                else if (rarity == ItemRarity.Rare) affixCount = Random.Range(3, 6);
                else if (rarity == ItemRarity.Unique) affixCount = 4;
                else if (rarity == ItemRarity.Mythic) affixCount = 5;

                if (affixCount > 0)
                {
                    RollExplicitAffixes(def, inst, affixCount, lvl);
                }

                bool isFlask = def.slotKind == EquipSlotKind.HealthFlask || def.slotKind == EquipSlotKind.ManaFlask;
                if (!isFlask)
                {
                    if (rarity == ItemRarity.Magic)
                    {
                        string prefix = MagicPrefixes[Random.Range(0, MagicPrefixes.Length)];
                        string suffix = Random.value > 0.45f ? " " + MagicSuffixes[Random.Range(0, MagicSuffixes.Length)] : string.Empty;
                        inst.customName = $"{prefix} {def.displayName}{suffix}";
                    }
                    else if (rarity == ItemRarity.Rare)
                    {
                        string n1 = RareFirstNames[Random.Range(0, RareFirstNames.Length)];
                        string n2 = RareSecondNames[Random.Range(0, RareSecondNames.Length)];
                        inst.customName = $"{n1}{n2}";
                    }
                }
            }

            return inst;
        }

        private static void RollExplicitAffixes(ItemDefinition def, ItemInstance inst, int count, int itemLevel)
        {
            var pool = BuildAffixPoolForSlot(def);
            var used = new HashSet<StatModifierType>();
            float tierMult = 1f + (itemLevel - 1) * 0.16f;

            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int tries = 0;
                StatModifierType chosen = pool[Random.Range(0, pool.Count)];
                while (used.Contains(chosen) && tries < 10)
                {
                    chosen = pool[Random.Range(0, pool.Count)];
                    tries++;
                }
                if (!used.Add(chosen)) continue;

                float val = RollStatValue(chosen, tierMult);
                inst.affixes.Add(new ItemModifier(chosen, val, false));
            }
        }

        private static List<StatModifierType> BuildAffixPoolForSlot(ItemDefinition def)
        {
            var pool = new List<StatModifierType>();
            switch (def.slotKind)
            {
                case EquipSlotKind.MainHand:
                    if (def.weaponType == WeaponType.Melee)
                    {
                        pool.Add(StatModifierType.FlatMeleeDamage);
                        pool.Add(StatModifierType.Strength);
                        pool.Add(StatModifierType.LifestealPercent);
                    }
                    else if (def.weaponType == WeaponType.Bow)
                    {
                        pool.Add(StatModifierType.FlatBowDamage);
                        pool.Add(StatModifierType.Perception);
                        pool.Add(StatModifierType.Agility);
                    }
                    else
                    {
                        pool.Add(StatModifierType.FlatShurikenDamage);
                        pool.Add(StatModifierType.Agility);
                        pool.Add(StatModifierType.Dexterity);
                    }
                    pool.Add(StatModifierType.PercentAllDamage);
                    pool.Add(StatModifierType.AttackSpeedPercent);
                    pool.Add(StatModifierType.CritChancePercent);
                    pool.Add(StatModifierType.CritMultiplierPercent);
                    break;

                case EquipSlotKind.OffHand:
                    pool.Add(StatModifierType.FlatDefense);
                    pool.Add(StatModifierType.FlatMaxHP);
                    pool.Add(StatModifierType.FlatAllDamage);
                    pool.Add(StatModifierType.AttackSpeedPercent);
                    pool.Add(StatModifierType.CritChancePercent);
                    pool.Add(StatModifierType.EvasionPercent);
                    pool.Add(StatModifierType.Vitality);
                    break;

                case EquipSlotKind.BodyArmor:
                case EquipSlotKind.Helm:
                    pool.Add(StatModifierType.FlatMaxHP);
                    pool.Add(StatModifierType.FlatMaxMP);
                    pool.Add(StatModifierType.FlatDefense);
                    pool.Add(StatModifierType.Vitality);
                    pool.Add(StatModifierType.EvasionPercent);
                    pool.Add(StatModifierType.HpRegenFlat);
                    pool.Add(StatModifierType.Arcana);
                    break;

                case EquipSlotKind.Gloves:
                    pool.Add(StatModifierType.AttackSpeedPercent);
                    pool.Add(StatModifierType.FlatAllDamage);
                    pool.Add(StatModifierType.CritChancePercent);
                    pool.Add(StatModifierType.Strength);
                    pool.Add(StatModifierType.Agility);
                    pool.Add(StatModifierType.LifestealPercent);
                    break;

                case EquipSlotKind.Boots:
                    pool.Add(StatModifierType.MoveSpeedPercent);
                    pool.Add(StatModifierType.EvasionPercent);
                    pool.Add(StatModifierType.Agility);
                    pool.Add(StatModifierType.Dexterity);
                    pool.Add(StatModifierType.FlatMaxHP);
                    pool.Add(StatModifierType.FlatDefense);
                    break;

                case EquipSlotKind.Ring:
                case EquipSlotKind.Amulet:
                    pool.Add(StatModifierType.FlatAllDamage);
                    pool.Add(StatModifierType.PercentAllDamage);
                    pool.Add(StatModifierType.CritChancePercent);
                    pool.Add(StatModifierType.CritMultiplierPercent);
                    pool.Add(StatModifierType.FlatMaxHP);
                    pool.Add(StatModifierType.FlatMaxMP);
                    pool.Add(StatModifierType.MpRegenFlat);
                    pool.Add(StatModifierType.Strength);
                    pool.Add(StatModifierType.Perception);
                    pool.Add(StatModifierType.Agility);
                    pool.Add(StatModifierType.Intelligence);
                    pool.Add(StatModifierType.LifestealPercent);
                    break;

                case EquipSlotKind.HealthFlask:
                    pool.Add(StatModifierType.FlatMaxHP);
                    pool.Add(StatModifierType.HpRegenFlat);
                    pool.Add(StatModifierType.Vitality);
                    pool.Add(StatModifierType.FlatDefense);
                    break;

                case EquipSlotKind.ManaFlask:
                    pool.Add(StatModifierType.FlatMaxMP);
                    pool.Add(StatModifierType.MpRegenFlat);
                    pool.Add(StatModifierType.Arcana);
                    pool.Add(StatModifierType.Intelligence);
                    break;
            }
            return pool;
        }

        private static float RollStatValue(StatModifierType stat, float tierMult)
        {
            float gentle = Mathf.Lerp(1f, tierMult, 0.45f);
            switch (stat)
            {
                case StatModifierType.FlatMeleeDamage:
                case StatModifierType.FlatBowDamage:
                case StatModifierType.FlatShurikenDamage:
                    return Mathf.Round(Random.Range(0.8f, 2.2f) * gentle * 10f) * 0.1f;
                case StatModifierType.FlatAllDamage:
                    return Mathf.Round(Random.Range(0.5f, 1.5f) * gentle * 10f) * 0.1f;
                case StatModifierType.PercentAllDamage:
                    return Mathf.Round(Random.Range(3f, 7f) * gentle);
                case StatModifierType.AttackSpeedPercent:
                    return Mathf.Round(Random.Range(3f, 8f) * gentle);
                case StatModifierType.CritChancePercent:
                    return Mathf.Round(Random.Range(0.8f, 2.4f) * gentle * 10f) * 0.1f;
                case StatModifierType.CritMultiplierPercent:
                    return Mathf.Round(Random.Range(5f, 14f) * gentle);
                case StatModifierType.FlatMaxHP:
                    return Mathf.Round(Random.Range(4f, 11f) * gentle);
                case StatModifierType.FlatMaxMP:
                    return Mathf.Round(Random.Range(3f, 8f) * gentle);
                case StatModifierType.FlatDefense:
                    return Mathf.Round(Random.Range(0.6f, 2.0f) * gentle * 10f) * 0.1f;
                case StatModifierType.MoveSpeedPercent:
                    return Mathf.Round(Random.Range(2f, 6f) * gentle);
                case StatModifierType.EvasionPercent:
                    return Mathf.Round(Random.Range(0.8f, 2.0f) * gentle * 10f) * 0.1f;
                case StatModifierType.LifestealPercent:
                    return Mathf.Round(Random.Range(0.8f, 1.8f) * 10f) * 0.1f;
                case StatModifierType.HpRegenFlat:
                case StatModifierType.MpRegenFlat:
                    return Mathf.Round(Random.Range(0.3f, 0.9f) * gentle * 10f) * 0.1f;
                default:
                    return tierMult > 1.45f ? 2f : 1f;
            }
        }

        public static List<ItemInstance> RollMonsterLoot(string monsterKind, int monsterLevel, bool isBoss, int worldTier = 1)
        {
            EnsureInitialized();
            var drops = new List<ItemInstance>();
            int ilvl = Mathf.Max(1, monsterLevel + (worldTier - 1) * 2);

            if (isBoss)
            {
                // Boss guarantees trophy + rare/unique gear
                drops.Add(CreateItem(monsterKind == "boar" ? "mat_monarch_core" : "mat_templar_shard", ItemRarity.Mythic, ilvl, 1));
                if (Random.value < 0.70f)
                {
                    string[] bossGearPool =
                    {
                        "wpn_sovereign_bloodreaver", "wpn_tempest_viperbow", "wpn_abyssal_glaive",
                        "helm_monarch_crown", "armor_shadowborn_shroud", "off_monolith_aegis",
                        "ring_monarch_signet", "amulet_storm_heart"
                    };
                    drops.Add(CreateItem(bossGearPool[Random.Range(0, bossGearPool.Length)], null, ilvl, 1));
                }
                else
                {
                    drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Rare));
                }
                return drops;
            }

            // ONLY stage max-level mobs drop items (Zone 1 max = Lv.5; Arena max = tier >= 3), AND very rarely!
            bool isStageMaxLevel = monsterKind == "templar" ? (monsterLevel >= 3) : (monsterLevel >= 5);
            if (!isStageMaxLevel)
            {
                return drops;
            }

            // Very rare trophy / gear drop from Lv.5 max-stage enemies (~18% gear, ~22% rare trophy)
            if (Random.value < 0.22f)
            {
                if (monsterKind == "boar")
                    drops.Add(CreateItem(Random.value < 0.55f ? "mat_alpha_horn" : "mat_boar_pelt", ItemRarity.Rare, ilvl, 1));
                else if (monsterKind == "rabbit")
                    drops.Add(CreateItem("mat_rabbit_foot", ItemRarity.Magic, ilvl, 1));
                else
                    drops.Add(CreateItem("mat_templar_shard", ItemRarity.Rare, ilvl, 1));
            }

            if (Random.value < 0.16f)
            {
                ItemRarity rolledRarity = RollEquipmentRarity(monsterLevel, worldTier);
                drops.Add(CreateRandomEquipment(ilvl, rolledRarity));
            }

            return drops;
        }

        public static List<ItemInstance> RollChestLoot(int chestTier, int worldTier = 1)
        {
            EnsureInitialized();
            var drops = new List<ItemInstance>();
            int ilvl = Mathf.Clamp(chestTier * 2 - 1 + (worldTier - 1) * 2, 1, 10);

            if (chestTier <= 1)
            {
                // Iron Meadow / Village Chest: 1-2 gear pieces + 1 flask
                drops.Add(CreateRandomEquipment(ilvl, Random.value < 0.35f ? ItemRarity.Rare : ItemRarity.Magic));
                if (Random.value < 0.65f)
                    drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Magic));
                drops.Add(CreateItem(Random.value < 0.55f ? "flask_greater_life" : "flask_archmage_mana", ItemRarity.Magic, ilvl, 1));
            }
            else if (chestTier == 2)
            {
                // Runed Gold Chest: 1 guaranteed Rare + 1 Magic/Rare + small chance for Unique + Flask
                drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Rare));
                drops.Add(CreateRandomEquipment(ilvl, Random.value < 0.22f ? ItemRarity.Unique : ItemRarity.Rare));
                if (Random.value < 0.70f)
                    drops.Add(CreateItem(Random.value < 0.5f ? "flask_greater_life" : "flask_archmage_mana", ItemRarity.Rare, ilvl, 1));
            }
            else
            {
                // Sovereign Mythic Chest: guaranteed Unique or Mythic + Rare + Awakening Elixir / Sovereign Flask
                string[] highPool =
                {
                    "wpn_sovereign_bloodreaver", "wpn_tempest_viperbow", "wpn_abyssal_glaive",
                    "helm_monarch_crown", "armor_shadowborn_shroud", "off_monolith_aegis",
                    "ring_monarch_signet", "amulet_storm_heart"
                };
                drops.Add(CreateItem(highPool[Random.Range(0, highPool.Length)], null, ilvl, 1));
                drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Rare));
                drops.Add(CreateItem(Random.value < 0.5f ? "flask_sovereign_life" : "flask_abyssal_mana", ItemRarity.Unique, ilvl, 1));
            }

            return drops;
        }

        private static ItemRarity RollEquipmentRarity(int monsterLevel, int worldTier)
        {
            float roll = Random.value;
            float bonus = (monsterLevel - 1) * 0.04f + (worldTier - 1) * 0.06f;
            if (roll < 0.04f + bonus * 0.25f) return ItemRarity.Unique;
            if (roll < 0.22f + bonus * 0.70f) return ItemRarity.Rare;
            if (roll < 0.64f + bonus * 0.50f) return ItemRarity.Magic;
            return ItemRarity.Normal;
        }

        public static ItemInstance CreateRandomEquipment(int itemLevel, ItemRarity rarity)
        {
            EnsureInitialized();
            var candidates = new List<ItemDefinition>();
            bool wantUnique = rarity == ItemRarity.Unique || rarity == ItemRarity.Mythic;

            for (int i = 0; i < AllList.Count; i++)
            {
                var d = AllList[i];
                if (d.slotKind == EquipSlotKind.None) continue;
                if (wantUnique && d.defaultRarity >= ItemRarity.Unique) candidates.Add(d);
                else if (!wantUnique && d.defaultRarity < ItemRarity.Unique) candidates.Add(d);
            }

            if (candidates.Count == 0)
            {
                for (int i = 0; i < AllList.Count; i++)
                    if (AllList[i].slotKind != EquipSlotKind.None) candidates.Add(AllList[i]);
            }

            var chosen = candidates[Random.Range(0, candidates.Count)];
            return CreateItem(chosen.id, wantUnique ? chosen.defaultRarity : rarity, itemLevel, 1);
        }

        private static void RegisterBuiltinItems()
        {
            // ==================== KNIGHT WEAPONS (MELEE) ====================
            Register(MakeWeapon("wpn_iron_vanguard_axe", "Iron Vanguard Axe", "War Axe", ItemVisualArchetype.WarAxe,
                2, 3, ClassAffinity.Knight, WeaponType.Melee, 1, ItemRarity.Normal, 14, 1.5f, 2.5f, 0f, 0f,
                new ItemModifier(StatModifierType.Strength, 1f, true),
                "Forged in the castle smithy for newly awakened Knights."));

            Register(MakeWeapon("wpn_runed_broadsword", "Knight's Runed Broadsword", "Broadsword", ItemVisualArchetype.Broadsword,
                1, 3, ClassAffinity.Knight, WeaponType.Melee, 2, ItemRarity.Magic, 22, 2.5f, 4.0f, 4f, 1.0f,
                new ItemModifier(StatModifierType.CritChancePercent, 1.5f, true),
                "Etched with pale mana runes that bite cleanly through boar hide."));

            Register(MakeWeapon("wpn_exec_greataxe", "Executioner's Greataxe", "Heavy Greataxe", ItemVisualArchetype.Greataxe,
                2, 3, ClassAffinity.Knight, WeaponType.Melee, 3, ItemRarity.Rare, 36, 4.5f, 6.5f, -3f, 2.0f,
                new ItemModifier(StatModifierType.FlatMeleeDamage, 2f, true),
                "A brutal crescent blade favored by frontline templars."));

            Register(MakeUniqueWeapon("wpn_sovereign_bloodreaver", "Sovereign Bloodreaver", "Mythic War Axe", ItemVisualArchetype.Greataxe,
                2, 3, ClassAffinity.Knight, WeaponType.Melee, 4, ItemRarity.Unique, 95, 7.5f, 9.5f, 6f, 3.5f,
                new ItemModifier(StatModifierType.LifestealPercent, 2.5f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatMeleeDamage, 4f),
                    new ItemModifier(StatModifierType.PercentAllDamage, 10f),
                    new ItemModifier(StatModifierType.Strength, 2f),
                    new ItemModifier(StatModifierType.CritMultiplierPercent, 18f)
                },
                "\"Every drop spilled feeds the iron thirst of the Vanguard.\""));

            // ==================== ARCHER WEAPONS (BOW) ====================
            Register(MakeWeapon("wpn_ashwood_recurve", "Ashwood Recurve Bow", "Recurve Bow", ItemVisualArchetype.RecurveBow,
                2, 3, ClassAffinity.Archer, WeaponType.Bow, 1, ItemRarity.Normal, 14, 1.5f, 2.5f, 3f, 0.5f,
                new ItemModifier(StatModifierType.Perception, 1f, true),
                "Supple ashwood limbs tuned for quick draws on the forest trail."));

            Register(MakeWeapon("wpn_galewind_bow", "Galewind Hunter Bow", "Hunter Bow", ItemVisualArchetype.RecurveBow,
                2, 3, ClassAffinity.Archer, WeaponType.Bow, 2, ItemRarity.Magic, 22, 2.5f, 4.0f, 5f, 1.5f,
                new ItemModifier(StatModifierType.MoveSpeedPercent, 4f, true),
                "Lightened horn tips let the archer loose arrows mid-stride."));

            Register(MakeWeapon("wpn_stormstring_longbow", "Stormstring Longbow", "War Longbow", ItemVisualArchetype.Longbow,
                2, 3, ClassAffinity.Archer, WeaponType.Bow, 3, ItemRarity.Rare, 36, 4.5f, 6.5f, 4f, 2.0f,
                new ItemModifier(StatModifierType.CritMultiplierPercent, 12f, true),
                "Strung with braided storm-sinew that hums under full draw."));

            Register(MakeUniqueWeapon("wpn_tempest_viperbow", "Tempest Viperbow", "Apex Longbow", ItemVisualArchetype.Longbow,
                2, 3, ClassAffinity.Archer, WeaponType.Bow, 4, ItemRarity.Unique, 95, 7.0f, 9.0f, 10f, 4.0f,
                new ItemModifier(StatModifierType.AttackSpeedPercent, 8f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatBowDamage, 4f),
                    new ItemModifier(StatModifierType.Perception, 2f),
                    new ItemModifier(StatModifierType.CritChancePercent, 3.0f),
                    new ItemModifier(StatModifierType.MoveSpeedPercent, 7f)
                },
                "\"Lightning strikes once; her arrows strike three times before the thunder.\""));

            // ==================== NINJA WEAPONS (SHURIKEN) ====================
            Register(MakeWeapon("wpn_steel_shuriken", "Tempered Steel Shuriken", "Throwing Stars", ItemVisualArchetype.Shuriken,
                1, 2, ClassAffinity.Ninja, WeaponType.Shuriken, 1, ItemRarity.Normal, 14, 1.2f, 2.0f, 4f, 1.0f,
                new ItemModifier(StatModifierType.Agility, 1f, true),
                "Balanced four-point stars forged for rapid shadow volleys."));

            Register(MakeWeapon("wpn_crescent_stars", "Crescent Shadow Stars", "Moon Shuriken", ItemVisualArchetype.Shuriken,
                1, 2, ClassAffinity.Ninja, WeaponType.Shuriken, 2, ItemRarity.Magic, 22, 2.0f, 3.5f, 6f, 2.0f,
                new ItemModifier(StatModifierType.CritChancePercent, 1.5f, true),
                "Darkened steel edges that whistle silently through storm mist."));

            Register(MakeWeapon("wpn_crimson_lotus", "Crimson Lotus Blades", "Glaive Stars", ItemVisualArchetype.TwinBlades,
                2, 2, ClassAffinity.Ninja, WeaponType.Shuriken, 3, ItemRarity.Rare, 36, 3.5f, 5.5f, 8f, 2.5f,
                new ItemModifier(StatModifierType.EvasionPercent, 2.0f, true),
                "Six-petaled crimson edges etched for fatal close-range ambushes."));

            Register(MakeUniqueWeapon("wpn_abyssal_glaive", "Abyssal Phantom Glaive", "Void Shuriken", ItemVisualArchetype.TwinBlades,
                2, 2, ClassAffinity.Ninja, WeaponType.Shuriken, 4, ItemRarity.Unique, 95, 6.0f, 8.0f, 12f, 4.0f,
                new ItemModifier(StatModifierType.LifestealPercent, 2.0f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatShurikenDamage, 3.5f),
                    new ItemModifier(StatModifierType.Agility, 2f),
                    new ItemModifier(StatModifierType.CritMultiplierPercent, 20f),
                    new ItemModifier(StatModifierType.EvasionPercent, 3.0f)
                },
                "\"You hear the shadow vanish long after the star finds your heart.\""));

            // ==================== OFF-HANDS ====================
            Register(MakeArmor("off_oak_buckler", "Oak & Iron Buckler", "Buckler Shield", ItemCategory.OffHand, EquipSlotKind.OffHand,
                ItemVisualArchetype.Buckler, 2, 2, ClassAffinity.Any, 1, ItemRarity.Normal, 12, 3.5f, 12f, 0f, 0f,
                new ItemModifier(StatModifierType.Vitality, 1f, true),
                "Compact iron-rimmed buckler suited for deflecting wild beast charges."));

            Register(MakeArmor("off_hunter_quiver", "Fletched Hunter Quiver", "War Quiver", ItemCategory.OffHand, EquipSlotKind.OffHand,
                ItemVisualArchetype.Quiver, 1, 3, ClassAffinity.Any, 2, ItemRarity.Magic, 18, 1.5f, 6f, 8f, 0f,
                new ItemModifier(StatModifierType.FlatBowDamage, 3f, true),
                "Oil-treated leather quiver keeping broadhead arrows dry in storm rain."));

            Register(MakeArmor("off_smoke_pouch", "Shinobi Smoke Pouch", "Shadow Satchel", ItemCategory.OffHand, EquipSlotKind.OffHand,
                ItemVisualArchetype.SmokePouch, 2, 2, ClassAffinity.Any, 2, ItemRarity.Magic, 18, 1.5f, 5f, 6f, 4f,
                new ItemModifier(StatModifierType.CritChancePercent, 2.5f, true),
                "Conceals ash-powder vials and spare balanced blades."));

            Register(MakeUniqueArmor("off_monolith_aegis", "Aegis of the Monolith", "Tower Shield", ItemCategory.OffHand, EquipSlotKind.OffHand,
                ItemVisualArchetype.TowerShield, 2, 3, ClassAffinity.Any, 4, ItemRarity.Unique, 82, 9f, 42f, 0f, -2f,
                new ItemModifier(StatModifierType.FlatDefense, 3f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatMaxHP, 35f),
                    new ItemModifier(StatModifierType.Vitality, 4f),
                    new ItemModifier(StatModifierType.HpRegenFlat, 1.2f),
                    new ItemModifier(StatModifierType.PercentAllDamage, 10f)
                },
                "\"Even the Stormtusk Monarch's charge breaks against living obsidian.\""));

            // ==================== HELMS ====================
            Register(MakeArmor("helm_iron_kettle", "Iron Kettle Helm", "Iron Helm", ItemCategory.Armor, EquipSlotKind.Helm,
                ItemVisualArchetype.PlateHelm, 2, 2, ClassAffinity.Any, 1, ItemRarity.Normal, 12, 2.5f, 10f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatDefense, 1f, true),
                "Sturdy rimmed iron helm worn by village garrison guards."));

            Register(MakeArmor("helm_rangers_hood", "Ranger's Moss Hood", "Scout Hood", ItemCategory.Armor, EquipSlotKind.Helm,
                ItemVisualArchetype.RangerHood, 2, 2, ClassAffinity.Any, 2, ItemRarity.Magic, 18, 1.5f, 8f, 0f, 3f,
                new ItemModifier(StatModifierType.Perception, 2f, true),
                "Camouflaged wool cowl stitched to keep rain out of a marksman's eyes."));

            Register(MakeArmor("helm_nightveil_cowl", "Nightveil Shadow Cowl", "Assassin Cowl", ItemCategory.Armor, EquipSlotKind.Helm,
                ItemVisualArchetype.NinjaCowl, 2, 2, ClassAffinity.Any, 3, ItemRarity.Rare, 28, 2.0f, 12f, 5f, 4f,
                new ItemModifier(StatModifierType.EvasionPercent, 2.5f, true),
                "Woven from shadow-dyed silk that muffles every breath."));

            Register(MakeUniqueArmor("helm_monarch_crown", "Crown of the Fallen Monarch", "Abyssal Crown", ItemCategory.Armor, EquipSlotKind.Helm,
                ItemVisualArchetype.MonarchCrown, 2, 2, ClassAffinity.Any, 5, ItemRarity.Mythic, 140, 6f, 38f, 8f, 5f,
                new ItemModifier(StatModifierType.FlatAllDamage, 5f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.PercentAllDamage, 20f),
                    new ItemModifier(StatModifierType.FlatMaxMP, 24f),
                    new ItemModifier(StatModifierType.CritChancePercent, 5.0f),
                    new ItemModifier(StatModifierType.Intelligence, 4f),
                    new ItemModifier(StatModifierType.Arcana, 4f)
                },
                "\"Arise.\" Cold violet majesty radiates from the fractured iron circlet."));

            // ==================== BODY ARMORS ====================
            Register(MakeArmor("armor_chainmail_hauberk", "Chainmail Hauberk", "Chainmail", ItemCategory.Armor, EquipSlotKind.BodyArmor,
                ItemVisualArchetype.PlateArmor, 2, 3, ClassAffinity.Any, 1, ItemRarity.Normal, 16, 4.0f, 18f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatMaxHP, 8f, true),
                "Interlinked steel rings that turn aside claws and tusk grazes."));

            Register(MakeArmor("armor_scout_jerkin", "Studded Scout Jerkin", "Leather Coat", ItemCategory.Armor, EquipSlotKind.BodyArmor,
                ItemVisualArchetype.LeatherJerkin, 2, 3, ClassAffinity.Any, 2, ItemRarity.Magic, 24, 2.5f, 14f, 4f, 5f,
                new ItemModifier(StatModifierType.Agility, 2f, true),
                "Supple boiled leather reinforced with brass studs across the shoulders."));

            Register(MakeArmor("armor_obsidian_cuirass", "Obsidian Plate Cuirass", "Heavy Plate", ItemCategory.Armor, EquipSlotKind.BodyArmor,
                ItemVisualArchetype.PlateArmor, 2, 3, ClassAffinity.Any, 3, ItemRarity.Rare, 40, 7.5f, 34f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatDefense, 3f, true),
                "Darkened steel breastplate tempered to endure Storm Hills lightning."));

            Register(MakeUniqueArmor("armor_shadowborn_shroud", "Shadowborn Mantle", "Mythic Vestments", ItemCategory.Armor, EquipSlotKind.BodyArmor,
                ItemVisualArchetype.ShadowShroud, 2, 3, ClassAffinity.Any, 4, ItemRarity.Unique, 95, 5.5f, 40f, 10f, 8f,
                new ItemModifier(StatModifierType.EvasionPercent, 4.0f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.PercentAllDamage, 16f),
                    new ItemModifier(StatModifierType.Agility, 4f),
                    new ItemModifier(StatModifierType.Vitality, 4f),
                    new ItemModifier(StatModifierType.MpRegenFlat, 1.5f)
                },
                "\"Light bends away from those who walk between worlds.\""));

            // ==================== GLOVES & BOOTS ====================
            Register(MakeArmor("gloves_ironbound", "Ironbound Gauntlets", "Plate Gloves", ItemCategory.Armor, EquipSlotKind.Gloves,
                ItemVisualArchetype.Gauntlets, 2, 2, ClassAffinity.Any, 1, ItemRarity.Normal, 11, 2.0f, 6f, 4f, 0f,
                new ItemModifier(StatModifierType.FlatAllDamage, 1f, true),
                "Riveted steel knuckles built for heavy weapon grips."));

            Register(MakeArmor("gloves_marksman_bracers", "Marksman's Leather Bracers", "Armguards", ItemVisualArchetype.Bracers,
                2, 2, ClassAffinity.Any, 2, ItemRarity.Magic, 20, 1.2f, 5f, 9f, 0f,
                new ItemModifier(StatModifierType.CritChancePercent, 2.0f, true),
                "Smooth forearm guards protecting the archer from bowstring snap."));

            Register(MakeArmor("boots_marching_greaves", "Marching Greaves", "Iron Greaves", ItemCategory.Armor, EquipSlotKind.Boots,
                ItemVisualArchetype.Greaves, 2, 2, ClassAffinity.Any, 1, ItemRarity.Normal, 11, 2.0f, 8f, 0f, 6f,
                new ItemModifier(StatModifierType.MoveSpeedPercent, 6f, true),
                "Heavy-soled boots built for long marches over stone bridges."));

            Register(MakeArmor("boots_windrunner", "Windrunner Striders", "Scout Boots", ItemCategory.Armor, EquipSlotKind.Boots,
                ItemVisualArchetype.Boots, 2, 2, ClassAffinity.Any, 2, ItemRarity.Rare, 28, 1.5f, 10f, 0f, 14f,
                new ItemModifier(StatModifierType.EvasionPercent, 2.5f, true),
                "Feather-stitched soles that leave barely a print on wet grass."));

            // ==================== RINGS & AMULETS ====================
            Register(MakeArmor("ring_iron_signet", "Iron Signet", "Iron Ring", ItemCategory.Accessory, EquipSlotKind.Ring,
                ItemVisualArchetype.IronRing, 1, 1, ClassAffinity.Any, 1, ItemRarity.Normal, 12, 0f, 0f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatAllDamage, 2f, true),
                "A plain hunter guild band hammered from cold iron."));

            Register(MakeArmor("ring_bloodstone", "Bloodstone Ring", "Ruby Ring", ItemCategory.Accessory, EquipSlotKind.Ring,
                ItemVisualArchetype.RubyRing, 1, 1, ClassAffinity.Any, 2, ItemRarity.Magic, 24, 0f, 0f, 0f, 0f,
                new ItemModifier(StatModifierType.LifestealPercent, 1.8f, true),
                "A warm crimson cabochon pulses gently with each heartbeat."));

            Register(MakeArmor("ring_sapphire_band", "Sapphire Focus Band", "Sapphire Ring", ItemCategory.Accessory, EquipSlotKind.Ring,
                ItemVisualArchetype.SapphireRing, 1, 1, ClassAffinity.Any, 2, ItemRarity.Magic, 24, 0f, 0f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatMaxMP, 12f, true),
                "Channels arcane clarity through a faceted azure stone."));

            Register(MakeUniqueArmor("ring_monarch_signet", "Monarch's Obsidian Signet", "Void Signet", ItemCategory.Accessory, EquipSlotKind.Ring,
                ItemVisualArchetype.ObsidianRing, 1, 1, ClassAffinity.Any, 4, ItemRarity.Mythic, 120, 2f, 20f, 6f, 4f,
                new ItemModifier(StatModifierType.CritChancePercent, 4.0f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatAllDamage, 5f),
                    new ItemModifier(StatModifierType.PercentAllDamage, 14f),
                    new ItemModifier(StatModifierType.CritMultiplierPercent, 25f),
                    new ItemModifier(StatModifierType.LifestealPercent, 2.5f)
                },
                "\"A seal carved from the shadow between worlds.\""));

            Register(MakeArmor("amulet_jade_talisman", "Jade Vitality Talisman", "Jade Amulet", ItemCategory.Accessory, EquipSlotKind.Amulet,
                ItemVisualArchetype.JadeAmulet, 1, 1, ClassAffinity.Any, 1, ItemRarity.Normal, 14, 0f, 12f, 0f, 0f,
                new ItemModifier(StatModifierType.Vitality, 2f, true),
                "Cool carved jade worn close to the heart."));

            Register(MakeArmor("amulet_fang_pendant", "Dreadfang Trophy Pendant", "Fang Amulet", ItemCategory.Accessory, EquipSlotKind.Amulet,
                ItemVisualArchetype.FangPendant, 1, 1, ClassAffinity.Any, 2, ItemRarity.Rare, 32, 0f, 0f, 5f, 0f,
                new ItemModifier(StatModifierType.Strength, 2f, true),
                "A silver-bound boar tusk that sharpens battle instincts."));

            Register(MakeUniqueArmor("amulet_storm_heart", "Heart of the Storm", "Storm Amulet", ItemCategory.Accessory, EquipSlotKind.Amulet,
                ItemVisualArchetype.StormAmulet, 1, 1, ClassAffinity.Any, 4, ItemRarity.Unique, 90, 0f, 18f, 8f, 6f,
                new ItemModifier(StatModifierType.MpRegenFlat, 1.5f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.PercentAllDamage, 15f),
                    new ItemModifier(StatModifierType.AttackSpeedPercent, 10f),
                    new ItemModifier(StatModifierType.Perception, 3f),
                    new ItemModifier(StatModifierType.Agility, 3f)
                },
                "\"Captured lightning forever spirals inside its crystal core.\""));

            // ==================== EQUIPPABLE HP & MP FLASKS ====================
            Register(MakeFlask("flask_crimson_life", "Crimson Life Flask", "Life Flask", EquipSlotKind.HealthFlask,
                ItemVisualArchetype.LifeFlask, ItemRarity.Normal, false, 12, 3, 18f, 0.42f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatMaxHP, 6f, true),
                "Equip in HP Flask slot [1]. Restores 42% Life (+18) per charge. Refills on kills."));

            Register(MakeFlask("flask_greater_life", "Greater Blood Flask", "War Life Flask", EquipSlotKind.HealthFlask,
                ItemVisualArchetype.LifeFlask, ItemRarity.Magic, false, 24, 4, 28f, 0.55f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatMaxHP, 14f, true),
                "Equip in HP Flask slot [1]. Holds 4 charges and grants passive Maximum Life."));

            Register(MakeUniqueFlask("flask_sovereign_life", "Sovereign Heart Flask", "Mythic Life Flask", EquipSlotKind.HealthFlask,
                ItemVisualArchetype.AwakeningElixir, ItemRarity.Unique, 80, 5, 45f, 0.85f, 0f, 0.25f,
                new ItemModifier(StatModifierType.HpRegenFlat, 1.5f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatMaxHP, 28f),
                    new ItemModifier(StatModifierType.Vitality, 3f),
                    new ItemModifier(StatModifierType.FlatDefense, 3f)
                },
                "\"Five crimson droughts forged for the Monarch's vanguard.\""));

            Register(MakeFlask("flask_azure_mana", "Azure Mana Flask", "Mana Flask", EquipSlotKind.ManaFlask,
                ItemVisualArchetype.ManaFlask, ItemRarity.Normal, false, 12, 3, 0f, 0f, 10f, 0.50f,
                new ItemModifier(StatModifierType.FlatMaxMP, 5f, true),
                "Equip in MP Flask slot [2]. Restores 50% Mana (+10) per charge. Refills on kills."));

            Register(MakeFlask("flask_archmage_mana", "Archmage Sapphire Flask", "Arcane Flask", EquipSlotKind.ManaFlask,
                ItemVisualArchetype.ManaFlask, ItemRarity.Magic, false, 24, 4, 0f, 0f, 18f, 0.65f,
                new ItemModifier(StatModifierType.MpRegenFlat, 0.8f, true),
                "Equip in MP Flask slot [2]. Holds 4 charges and accelerates Mana regeneration."));

            Register(MakeUniqueFlask("flask_abyssal_mana", "Abyssal Void Vial", "Mythic Mana Flask", EquipSlotKind.ManaFlask,
                ItemVisualArchetype.AwakeningElixir, ItemRarity.Unique, 80, 5, 0f, 0.20f, 30f, 0.90f,
                new ItemModifier(StatModifierType.Arcana, 3f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatMaxMP, 22f),
                    new ItemModifier(StatModifierType.Intelligence, 3f),
                    new ItemModifier(StatModifierType.MpRegenFlat, 1.5f)
                },
                "\"Distilled from Storm Hills lightning into liquid mana.\""));

            Register(MakeConsumable("cons_awakening_elixir", "Elixir of Awakening", "Sacred Elixir", ItemVisualArchetype.AwakeningElixir,
                ItemRarity.Unique, 45, 3, 50f, 1.0f, 30f, 1.0f,
                "Instant one-time tonic: fully restores Life & Mana from the grid."));

            // ==================== MONSTER DROPS / MATERIALS ====================
            Register(MakeMaterial("mat_dreadfang_tusk", "Dreadfang Tusk", "Beast Trophy", ItemVisualArchetype.BoarTusk,
                1, 2, ItemRarity.Normal, 14, 10,
                "Jagged ivory tusk snapped from a Storm Hills Dreadfang Boar. Salvage for Essence."));

            Register(MakeMaterial("mat_boar_pelt", "Stormhide Boar Pelt", "Beast Hide", ItemVisualArchetype.BoarPelt,
                2, 2, ItemRarity.Magic, 24, 5,
                "Thick lightning-singed bristles prized by frontier armorers. Salvage for Essence."));

            Register(MakeMaterial("mat_alpha_horn", "Alpha Thundertusk Horn", "Alpha Trophy", ItemVisualArchetype.AlphaHorn,
                1, 2, ItemRarity.Rare, 42, 5,
                "Crackling horn from an Alpha Dreadfang Boar. High Essence yield."));

            Register(MakeMaterial("mat_rabbit_foot", "Lucky Storm Rabbit Foot", "Charm Trophy", ItemVisualArchetype.RabbitFoot,
                1, 1, ItemRarity.Magic, 18, 10,
                "Supposedly brings swift fortune to hunters in the tall grass."));

            Register(MakeMaterial("mat_hare_fur", "Tempest Hare Pelt", "Soft Fur", ItemVisualArchetype.HareFur,
                1, 1, ItemRarity.Normal, 11, 10,
                "Grass-tinted camouflage fur shed by ambush hares of Zone 1."));

            Register(MakeMaterial("mat_templar_shard", "Templar Sigil Shard", "Relic Fragment", ItemVisualArchetype.TemplarShard,
                1, 1, ItemRarity.Magic, 26, 10,
                "Shattered bronze sigil recovered from a fallen arena sentinel."));

            Register(MakeMaterial("mat_monarch_core", "Stormtusk Monarch Core", "Boss Core", ItemVisualArchetype.MonarchCore,
                2, 2, ItemRarity.Mythic, 160, 3,
                "A condensed abyssal mana heart torn from Gorgoroth, Stormtusk Monarch."));

            Register(MakeMaterial("mat_witch_emerald", "Witch's Portal Emerald", "Boss Portal Key", ItemVisualArchetype.WitchEmerald,
                1, 1, ItemRarity.Unique, 0, 1,
                "Brewed inside the Witch's Cauldron. Holds the cursed resonance needed to unseal the Boss Portal."));
        }

        private static ItemDefinition MakeWeapon(
            string id, string name, string baseType, ItemVisualArchetype visual,
            int w, int h, ClassAffinity reqClass, WeaponType wType, int reqLvl,
            ItemRarity rarity, long essenceVal, float minDmg, float maxDmg, float atkSpd, float critPct,
            ItemModifier implicitMod, string lore)
        {
            var d = ItemDefinition.CreateRuntime(id, name, baseType, ItemCategory.Weapon, EquipSlotKind.MainHand,
                visual, w, h, reqClass, wType, reqLvl, rarity, false, essenceVal, 1);
            d.minBaseDamage = minDmg;
            d.maxBaseDamage = maxDmg;
            d.baseAttackSpeedPct = atkSpd;
            d.baseCritChancePct = critPct;
            d.implicits.Add(implicitMod);
            d.loreText = lore;
            return d;
        }

        private static ItemDefinition MakeUniqueWeapon(
            string id, string name, string baseType, ItemVisualArchetype visual,
            int w, int h, ClassAffinity reqClass, WeaponType wType, int reqLvl,
            ItemRarity rarity, long essenceVal, float minDmg, float maxDmg, float atkSpd, float critPct,
            ItemModifier implicitMod, ItemModifier[] fixedMods, string lore)
        {
            var d = MakeWeapon(id, name, baseType, visual, w, h, reqClass, wType, reqLvl, rarity, essenceVal,
                minDmg, maxDmg, atkSpd, critPct, implicitMod, lore);
            d.lockRarity = true;
            if (fixedMods != null) d.fixedUniqueAffixes.AddRange(fixedMods);
            return d;
        }

        private static ItemDefinition MakeArmor(
            string id, string name, string baseType, ItemCategory cat, EquipSlotKind slot, ItemVisualArchetype visual,
            int w, int h, ClassAffinity reqClass, int reqLvl, ItemRarity rarity, long essenceVal,
            float def, float hp, float atkSpd, float moveSpd, ItemModifier implicitMod, string lore)
        {
            var d = ItemDefinition.CreateRuntime(id, name, baseType, cat, slot, visual, w, h,
                reqClass, WeaponType.Melee, reqLvl, rarity, false, essenceVal, 1);
            d.baseDefense = def;
            d.baseMaxHp = hp;
            d.baseAttackSpeedPct = atkSpd;
            d.baseMoveSpeedPct = moveSpd;
            d.implicits.Add(implicitMod);
            d.loreText = lore;
            return d;
        }

        private static ItemDefinition MakeArmor(
            string id, string name, string baseType, ItemVisualArchetype visual,
            int w, int h, ClassAffinity reqClass, int reqLvl, ItemRarity rarity, long essenceVal,
            float def, float hp, float atkSpd, float moveSpd, ItemModifier implicitMod, string lore)
        {
            return MakeArmor(id, name, baseType, ItemCategory.Armor, EquipSlotKind.Gloves, visual,
                w, h, reqClass, reqLvl, rarity, essenceVal, def, hp, atkSpd, moveSpd, implicitMod, lore);
        }

        private static ItemDefinition MakeFlask(
            string id, string name, string baseType, EquipSlotKind slot, ItemVisualArchetype visual,
            ItemRarity rarity, bool lockRarity, long essenceVal, int charges,
            float hpFlat, float hpPct, float mpFlat, float mpPct, ItemModifier implicitMod, string lore)
        {
            var d = ItemDefinition.CreateRuntime(id, name, baseType, ItemCategory.Consumable, slot, visual, 1, 2,
                ClassAffinity.Any, WeaponType.Melee, 1, rarity, lockRarity, essenceVal, 1);
            d.maxFlaskCharges = charges;
            d.healHpFlat = hpFlat;
            d.healHpPercent = hpPct;
            d.restoreMpFlat = mpFlat;
            d.restoreMpPercent = mpPct;
            d.implicits.Add(implicitMod);
            d.loreText = lore;
            return d;
        }

        private static ItemDefinition MakeUniqueFlask(
            string id, string name, string baseType, EquipSlotKind slot, ItemVisualArchetype visual,
            ItemRarity rarity, long essenceVal, int charges,
            float hpFlat, float hpPct, float mpFlat, float mpPct,
            ItemModifier implicitMod, ItemModifier[] fixedMods, string lore)
        {
            var d = MakeFlask(id, name, baseType, slot, visual, rarity, true, essenceVal, charges,
                hpFlat, hpPct, mpFlat, mpPct, implicitMod, lore);
            if (fixedMods != null) d.fixedUniqueAffixes.AddRange(fixedMods);
            return d;
        }

        private static ItemDefinition MakeUniqueArmor(
            string id, string name, string baseType, ItemCategory cat, EquipSlotKind slot, ItemVisualArchetype visual,
            int w, int h, ClassAffinity reqClass, int reqLvl, ItemRarity rarity, long essenceVal,
            float def, float hp, float atkSpd, float moveSpd, ItemModifier implicitMod, ItemModifier[] fixedMods, string lore)
        {
            var d = MakeArmor(id, name, baseType, cat, slot, visual, w, h, reqClass, reqLvl, rarity, essenceVal,
                def, hp, atkSpd, moveSpd, implicitMod, lore);
            d.lockRarity = true;
            if (fixedMods != null) d.fixedUniqueAffixes.AddRange(fixedMods);
            return d;
        }

        private static ItemDefinition MakeConsumable(
            string id, string name, string baseType, ItemVisualArchetype visual,
            ItemRarity rarity, long essenceVal, int maxStack,
            float hpFlat, float hpPct, float mpFlat, float mpPct, string lore)
        {
            var d = ItemDefinition.CreateRuntime(id, name, baseType, ItemCategory.Consumable, EquipSlotKind.None,
                visual, 1, 1, ClassAffinity.Any, WeaponType.Melee, 1, rarity, true, essenceVal, maxStack);
            d.healHpFlat = hpFlat;
            d.healHpPercent = hpPct;
            d.restoreMpFlat = mpFlat;
            d.restoreMpPercent = mpPct;
            d.loreText = lore;
            return d;
        }

        private static ItemDefinition MakeMaterial(
            string id, string name, string baseType, ItemVisualArchetype visual,
            int w, int h, ItemRarity rarity, long essenceVal, int maxStack, string lore)
        {
            var d = ItemDefinition.CreateRuntime(id, name, baseType, ItemCategory.Material, EquipSlotKind.None,
                visual, w, h, ClassAffinity.Any, WeaponType.Melee, 1, rarity, true, essenceVal, maxStack);
            d.loreText = lore;
            return d;
        }
    }
}
