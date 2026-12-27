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

            var cfg = GameBalanceConfig.Instance;
            ItemRarity rarity = def.lockRarity ? def.defaultRarity : (overrideRarity ?? def.defaultRarity);
            int lvl = Mathf.Clamp(Mathf.Max(def.requiredLevel, itemLevel), 1, cfg.maxPlayerLevel);

            var inst = new ItemInstance
            {
                definitionId = def.id,
                rarity = rarity,
                itemLevel = lvl,
                stackCount = Mathf.Clamp(stackCount, 1, def.maxStack),
                flaskCharges = Mathf.Max(1, def.maxFlaskCharges)
            };

            // Gradual base-stat scaling above item's required tier level (no runaway double-compounding)
            int levelsAboveReq = Mathf.Max(0, lvl - def.requiredLevel);
            float ilvlScale = 1f + Mathf.Min(0.65f, levelsAboveReq * cfg.itemBaseStatScalePerLevelAboveReq);

            if (def.maxBaseDamage > 0f)
            {
                float dmgRoll = Random.Range(def.minBaseDamage, Mathf.Max(def.minBaseDamage, def.maxBaseDamage));
                inst.rolledBaseDamage = Mathf.Round(dmgRoll * ilvlScale * 10f) * 0.1f;
            }
            if (def.baseDefense > 0f)
                inst.rolledBaseDefense = Mathf.Round(def.baseDefense * Random.Range(0.92f, 1.08f) * ilvlScale * 10f) * 0.1f;
            if (def.baseMaxHp > 0f)
                inst.rolledBaseHp = Mathf.Round(def.baseMaxHp * Random.Range(0.92f, 1.08f) * ilvlScale);
            if (Mathf.Abs(def.baseAttackSpeedPct) > 0.01f)
                inst.rolledBaseAttackSpeedPct = Mathf.Round(def.baseAttackSpeedPct * Random.Range(0.94f, 1.06f));
            if (def.baseCritChancePct > 0f)
                inst.rolledBaseCritPct = Mathf.Round(def.baseCritChancePct * Random.Range(0.92f, 1.08f) * 10f) * 0.1f;
            if (Mathf.Abs(def.baseMoveSpeedPct) > 0.01f)
                inst.rolledBaseMoveSpeedPct = Mathf.Round(def.baseMoveSpeedPct * Random.Range(0.94f, 1.06f));

            if (def.implicits != null)
            {
                for (int i = 0; i < def.implicits.Count; i++)
                {
                    var imp = def.implicits[i];
                    imp.isImplicit = true;
                    inst.implicits.Add(imp);
                }
            }

            if ((rarity == ItemRarity.Unique || rarity == ItemRarity.Mythic) && def.fixedUniqueAffixes != null && def.fixedUniqueAffixes.Count > 0)
            {
                for (int i = 0; i < def.fixedUniqueAffixes.Count; i++)
                {
                    var m = def.fixedUniqueAffixes[i];
                    m.value = Mathf.Round(m.value * Random.Range(0.94f, 1.06f) * 10f) * 0.1f;
                    inst.affixes.Add(m);
                }
            }
            else if (def.slotKind != EquipSlotKind.None)
            {
                int affixCount = 0;
                if (rarity == ItemRarity.Magic) affixCount = Random.Range(1, 3);
                else if (rarity == ItemRarity.Rare) affixCount = lvl >= 10 ? Random.Range(3, 5) : Random.Range(2, 4);
                else if (rarity == ItemRarity.Unique) affixCount = 3;
                else if (rarity == ItemRarity.Mythic) affixCount = 4;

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
            var cfg = GameBalanceConfig.Instance;
            var pool = BuildAffixPoolForSlot(def);
            var used = new HashSet<StatModifierType>();
            float tierMult = 1f + (itemLevel - 1) * cfg.itemAffixScalePerLevel;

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

                float val = RollStatValue(chosen, tierMult, cfg.itemAffixGlobalMultiplier);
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

        private static float RollStatValue(StatModifierType stat, float tierMult, float globalMult)
        {
            float scaled = Mathf.Lerp(1f, tierMult, 0.55f) * globalMult;
            switch (stat)
            {
                case StatModifierType.FlatMeleeDamage:
                case StatModifierType.FlatBowDamage:
                case StatModifierType.FlatShurikenDamage:
                    return Mathf.Max(0.4f, Mathf.Round(Random.Range(0.7f, 1.8f) * scaled * 10f) * 0.1f);
                case StatModifierType.FlatAllDamage:
                    return Mathf.Max(0.3f, Mathf.Round(Random.Range(0.4f, 1.2f) * scaled * 10f) * 0.1f);
                case StatModifierType.PercentAllDamage:
                    return Mathf.Max(2f, Mathf.Round(Random.Range(2.5f, 5.5f) * scaled));
                case StatModifierType.AttackSpeedPercent:
                    return Mathf.Max(2f, Mathf.Round(Random.Range(2.5f, 5.5f) * scaled));
                case StatModifierType.CritChancePercent:
                    return Mathf.Max(0.5f, Mathf.Round(Random.Range(0.7f, 1.8f) * scaled * 10f) * 0.1f);
                case StatModifierType.CritMultiplierPercent:
                    return Mathf.Max(3f, Mathf.Round(Random.Range(4f, 10f) * scaled));
                case StatModifierType.FlatMaxHP:
                    return Mathf.Max(3f, Mathf.Round(Random.Range(4f, 9f) * scaled));
                case StatModifierType.FlatMaxMP:
                    return Mathf.Max(2f, Mathf.Round(Random.Range(2.5f, 6.5f) * scaled));
                case StatModifierType.FlatDefense:
                    return Mathf.Max(0.5f, Mathf.Round(Random.Range(0.6f, 1.7f) * scaled * 10f) * 0.1f);
                case StatModifierType.MoveSpeedPercent:
                    return Mathf.Max(1f, Mathf.Round(Random.Range(2f, 4.5f) * scaled));
                case StatModifierType.EvasionPercent:
                    return Mathf.Max(0.5f, Mathf.Round(Random.Range(0.6f, 1.6f) * scaled * 10f) * 0.1f);
                case StatModifierType.LifestealPercent:
                    return Mathf.Max(0.4f, Mathf.Round(Random.Range(0.5f, 1.1f) * 10f) * 0.1f);
                case StatModifierType.HpRegenFlat:
                case StatModifierType.MpRegenFlat:
                    return Mathf.Max(0.1f, Mathf.Round(Random.Range(0.15f, 0.45f) * scaled * 10f) * 0.1f);
                default:
                    return tierMult > 2.1f ? 2f : 1f;
            }
        }

        public static List<ItemInstance> RollMonsterLoot(string monsterKind, int monsterLevel, bool isBoss, int worldTier = 1)
        {
            return RollMonsterLoot(monsterKind, monsterLevel, isBoss ? EnemyRankCategory.Boss : EnemyRankCategory.Normal, worldTier);
        }

        public static List<ItemInstance> RollMonsterLoot(string monsterKind, int monsterLevel, EnemyRankCategory rankCategory, int worldTier = 1)
        {
            EnsureInitialized();
            var cfg = GameBalanceConfig.Instance;
            var drops = new List<ItemInstance>();
            int ilvl = Mathf.Clamp(monsterLevel, 1, cfg.maxPlayerLevel);

            // Prevent low-level trivial farming from showering free loot
            if (HunterStats.Instance != null && cfg.GetLevelDifferenceXpMultiplier(HunterStats.Instance.level, monsterLevel) <= 0.01f && rankCategory < EnemyRankCategory.MiniBoss)
            {
                return drops;
            }

            if (rankCategory == EnemyRankCategory.Boss || rankCategory == EnemyRankCategory.MiniBoss)
            {
                drops.Add(CreateItem(monsterKind == "boar" ? "mat_monarch_core" : "mat_templar_shard",
                    rankCategory == EnemyRankCategory.Boss ? ItemRarity.Unique : ItemRarity.Rare, ilvl, 1));

                float uniqueChance = rankCategory == EnemyRankCategory.Boss ? cfg.bossUniqueDropChance : (cfg.bossUniqueDropChance * 0.6f);
                if (ilvl >= 11 && Random.value < uniqueChance)
                {
                    drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Unique));
                }
                else
                {
                    drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Rare));
                    if (rankCategory == EnemyRankCategory.Boss && Random.value < 0.45f)
                    {
                        drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Magic));
                    }
                }
                return drops;
            }

            float matChance = rankCategory == EnemyRankCategory.Elite ? cfg.eliteEnemyMaterialDropChance
                            : (rankCategory == EnemyRankCategory.Swarm ? cfg.swarmMaterialDropChance : cfg.normalEnemyMaterialDropChance);
            float gearChance = rankCategory == EnemyRankCategory.Elite ? cfg.eliteEnemyGearDropChance
                             : (rankCategory == EnemyRankCategory.Swarm ? cfg.swarmGearDropChance : cfg.normalEnemyGearDropChance);

            if (Random.value < matChance)
            {
                if (monsterKind == "boar")
                {
                    string matId = rankCategory == EnemyRankCategory.Elite ? "mat_alpha_horn" : (Random.value < 0.35f ? "mat_boar_pelt" : "mat_dreadfang_tusk");
                    drops.Add(CreateItem(matId, null, ilvl, 1));
                }
                else if (monsterKind == "rabbit")
                {
                    drops.Add(CreateItem(Random.value < 0.30f ? "mat_rabbit_foot" : "mat_hare_fur", null, ilvl, 1));
                }
                else
                {
                    drops.Add(CreateItem("mat_templar_shard", null, ilvl, 1));
                }
            }

            if (Random.value < gearChance)
            {
                ItemRarity rolledRarity = RollEquipmentRarity(ilvl, rankCategory == EnemyRankCategory.Elite);
                drops.Add(CreateRandomEquipment(ilvl, rolledRarity));
            }

            return drops;
        }

        public static List<ItemInstance> RollChestLoot(int chestTier, int worldTier = 1, int hunterLevel = 1)
        {
            EnsureInitialized();
            var cfg = GameBalanceConfig.Instance;
            var drops = new List<ItemInstance>();

            int baseChestLvl = chestTier <= 1 ? 2 : (chestTier == 2 ? 5 : 9);
            int tierScaledLvl = cfg.ResolveWorldScaledEnemyLevel(baseChestLvl, worldTier);
            int ilvl = Mathf.Clamp(Mathf.Min(tierScaledLvl, Mathf.Max(2, hunterLevel + 2)), 1, cfg.maxPlayerLevel);

            if (chestTier <= 1)
            {
                drops.Add(CreateRandomEquipment(ilvl, Random.value < 0.16f ? ItemRarity.Rare : ItemRarity.Magic));
                if (Random.value < 0.35f)
                    drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Normal));
            }
            else if (chestTier == 2)
            {
                drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Rare));
                if (Random.value < 0.55f)
                    drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Magic));
                if (ilvl >= 6 && Random.value < 0.35f)
                    drops.Add(CreateItem(Random.value < 0.5f ? "flask_greater_life" : "flask_archmage_mana", ItemRarity.Magic, ilvl, 1));
            }
            else
            {
                drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Rare));
                if (ilvl >= 12 && Random.value < 0.15f)
                {
                    drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Unique));
                }
                else
                {
                    drops.Add(CreateRandomEquipment(ilvl, ItemRarity.Rare));
                }
                if (ilvl >= 13 && Random.value < 0.25f)
                    drops.Add(CreateItem(Random.value < 0.5f ? "flask_sovereign_life" : "flask_abyssal_mana", ItemRarity.Unique, ilvl, 1));
            }

            return drops;
        }

        private static ItemRarity RollEquipmentRarity(int itemLevel, bool isElite)
        {
            float roll = Random.value;
            float lvlBonus = Mathf.Clamp01((itemLevel - 1) / 19f);
            float eliteBoost = isElite ? 0.10f : 0f;

            if (itemLevel >= 12 && roll < 0.005f + lvlBonus * 0.015f + (isElite ? 0.012f : 0f))
                return ItemRarity.Unique;
            if (roll < 0.06f + lvlBonus * 0.12f + eliteBoost)
                return ItemRarity.Rare;
            if (roll < 0.38f + lvlBonus * 0.20f + eliteBoost * 1.5f)
                return ItemRarity.Magic;
            return ItemRarity.Normal;
        }

        public static ItemInstance CreateRandomEquipment(int itemLevel, ItemRarity rarity)
        {
            EnsureInitialized();
            var candidates = new List<ItemDefinition>();
            bool wantUnique = rarity == ItemRarity.Unique || rarity == ItemRarity.Mythic;
            int maxReqLvl = Mathf.Max(1, itemLevel + 1);

            for (int i = 0; i < AllList.Count; i++)
            {
                var d = AllList[i];
                if (d.slotKind == EquipSlotKind.None) continue;
                if (d.slotKind == EquipSlotKind.HealthFlask || d.slotKind == EquipSlotKind.ManaFlask) continue;
                if (d.id != null && (d.id.StartsWith("wpn_stormtusk_") || d.id.StartsWith("arm_stormtusk_"))) continue;
                if (d.requiredLevel > maxReqLvl) continue;

                if (wantUnique && d.defaultRarity >= ItemRarity.Unique) candidates.Add(d);
                else if (!wantUnique && d.defaultRarity < ItemRarity.Unique) candidates.Add(d);
            }

            if (candidates.Count == 0)
            {
                // Fallback to highest eligible non-unique gear at this itemLevel
                for (int i = 0; i < AllList.Count; i++)
                {
                    var d = AllList[i];
                    if (d.slotKind != EquipSlotKind.None &&
                        d.slotKind != EquipSlotKind.HealthFlask &&
                        d.slotKind != EquipSlotKind.ManaFlask &&
                        d.defaultRarity < ItemRarity.Unique &&
                        d.requiredLevel <= maxReqLvl)
                    {
                        candidates.Add(d);
                    }
                }
                if (wantUnique) rarity = ItemRarity.Rare;
            }

            if (candidates.Count == 0)
            {
                for (int i = 0; i < AllList.Count; i++)
                    if (AllList[i].slotKind != EquipSlotKind.None) candidates.Add(AllList[i]);
            }

            var chosen = candidates[Random.Range(0, candidates.Count)];
            return CreateItem(chosen.id, wantUnique ? chosen.defaultRarity : rarity, itemLevel, 1);
        }

        public static ItemInstance CreateBossClassWeaponDrop(HeroClassType heroClass, int bossLevel)
        {
            EnsureInitialized();
            string weaponId;
            switch (heroClass)
            {
                case HeroClassType.Archer:
                    weaponId = "wpn_stormtusk_bow";
                    break;
                case HeroClassType.Ninja:
                    weaponId = "wpn_stormtusk_shuriken";
                    break;
                default:
                    weaponId = "wpn_stormtusk_waraxe";
                    break;
            }

            int ilvl = Mathf.Max(1, bossLevel);
            if (HunterStats.Instance != null)
                ilvl = Mathf.Max(ilvl, HunterStats.Instance.level);
            return CreateItem(weaponId, ItemRarity.Unique, ilvl, 1);
        }

        public static ItemInstance CreateBossBoarFurArmorDrop(int bossLevel)
        {
            EnsureInitialized();
            int ilvl = Mathf.Max(1, bossLevel);
            if (HunterStats.Instance != null)
                ilvl = Mathf.Max(ilvl, HunterStats.Instance.level);
            return CreateItem("arm_stormtusk_boar_fur", ItemRarity.Unique, ilvl, 1);
        }

        private static void RegisterBuiltinItems()
        {
            // ==================== KNIGHT WEAPONS (MELEE: Tiered Lv.1 / 4 / 8 / 12) ====================
            Register(MakeWeapon("wpn_iron_vanguard_axe", "Iron Vanguard Axe", "War Axe", ItemVisualArchetype.WarAxe,
                2, 3, ClassAffinity.Knight, WeaponType.Melee, 1, ItemRarity.Normal, 10, 1.4f, 2.2f, 0f, 0f,
                new ItemModifier(StatModifierType.Strength, 1f, true),
                "Forged in the castle smithy for newly awakened Knights."));

            Register(MakeWeapon("wpn_runed_broadsword", "Knight's Runed Broadsword", "Broadsword", ItemVisualArchetype.Broadsword,
                1, 3, ClassAffinity.Knight, WeaponType.Melee, 4, ItemRarity.Magic, 22, 2.5f, 3.6f, 3f, 0.8f,
                new ItemModifier(StatModifierType.CritChancePercent, 1.2f, true),
                "Etched with pale mana runes that bite cleanly through boar hide."));

            Register(MakeWeapon("wpn_exec_greataxe", "Executioner's Greataxe", "Heavy Greataxe", ItemVisualArchetype.Greataxe,
                2, 3, ClassAffinity.Knight, WeaponType.Melee, 8, ItemRarity.Rare, 38, 4.2f, 5.6f, -3f, 1.5f,
                new ItemModifier(StatModifierType.FlatMeleeDamage, 1.5f, true),
                "A brutal crescent blade favored by veteran frontline templars."));

            Register(MakeUniqueWeapon("wpn_sovereign_bloodreaver", "Sovereign Bloodreaver", "Sovereign War Axe", ItemVisualArchetype.Greataxe,
                2, 3, ClassAffinity.Knight, WeaponType.Melee, 12, ItemRarity.Unique, 85, 6.2f, 7.8f, 4f, 2.5f,
                new ItemModifier(StatModifierType.LifestealPercent, 1.6f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatMeleeDamage, 2.5f),
                    new ItemModifier(StatModifierType.PercentAllDamage, 8f),
                    new ItemModifier(StatModifierType.Strength, 2f),
                    new ItemModifier(StatModifierType.CritMultiplierPercent, 12f)
                },
                "\"Every drop spilled feeds the iron thirst of the Vanguard.\""));

            // ==================== ARCHER WEAPONS (BOW: Tiered Lv.1 / 4 / 8 / 12) ====================
            Register(MakeWeapon("wpn_ashwood_recurve", "Ashwood Recurve Bow", "Recurve Bow", ItemVisualArchetype.RecurveBow,
                2, 3, ClassAffinity.Archer, WeaponType.Bow, 1, ItemRarity.Normal, 10, 1.4f, 2.2f, 2f, 0.5f,
                new ItemModifier(StatModifierType.Perception, 1f, true),
                "Supple ashwood limbs tuned for disciplined draws on the forest trail."));

            Register(MakeWeapon("wpn_galewind_bow", "Galewind Hunter Bow", "Hunter Bow", ItemVisualArchetype.RecurveBow,
                2, 3, ClassAffinity.Archer, WeaponType.Bow, 4, ItemRarity.Magic, 22, 2.5f, 3.6f, 4f, 1.0f,
                new ItemModifier(StatModifierType.MoveSpeedPercent, 3f, true),
                "Lightened horn tips let the archer loose arrows mid-stride."));

            Register(MakeWeapon("wpn_stormstring_longbow", "Stormstring Longbow", "War Longbow", ItemVisualArchetype.Longbow,
                2, 3, ClassAffinity.Archer, WeaponType.Bow, 8, ItemRarity.Rare, 38, 4.2f, 5.6f, 3f, 1.5f,
                new ItemModifier(StatModifierType.CritMultiplierPercent, 9f, true),
                "Strung with braided storm-sinew that hums under full draw."));

            Register(MakeUniqueWeapon("wpn_tempest_viperbow", "Tempest Viperbow", "Apex Longbow", ItemVisualArchetype.Longbow,
                2, 3, ClassAffinity.Archer, WeaponType.Bow, 12, ItemRarity.Unique, 85, 6.0f, 7.6f, 6f, 2.5f,
                new ItemModifier(StatModifierType.AttackSpeedPercent, 5f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatBowDamage, 2.5f),
                    new ItemModifier(StatModifierType.Perception, 2f),
                    new ItemModifier(StatModifierType.CritChancePercent, 2.2f),
                    new ItemModifier(StatModifierType.MoveSpeedPercent, 5f)
                },
                "\"Lightning strikes once; her arrows strike three times before the thunder.\""));

            // ==================== NINJA WEAPONS (SHURIKEN: Tiered Lv.1 / 4 / 8 / 12) ====================
            Register(MakeWeapon("wpn_steel_shuriken", "Tempered Steel Shuriken", "Throwing Stars", ItemVisualArchetype.Shuriken,
                1, 2, ClassAffinity.Ninja, WeaponType.Shuriken, 1, ItemRarity.Normal, 10, 1.1f, 1.8f, 2f, 0.8f,
                new ItemModifier(StatModifierType.Agility, 1f, true),
                "Balanced four-point stars forged for rapid shadow volleys."));

            Register(MakeWeapon("wpn_crescent_stars", "Crescent Shadow Stars", "Moon Shuriken", ItemVisualArchetype.Shuriken,
                1, 2, ClassAffinity.Ninja, WeaponType.Shuriken, 4, ItemRarity.Magic, 22, 2.0f, 3.0f, 4f, 1.2f,
                new ItemModifier(StatModifierType.CritChancePercent, 1.2f, true),
                "Darkened steel edges that whistle silently through storm mist."));

            Register(MakeWeapon("wpn_crimson_lotus", "Crimson Lotus Blades", "Glaive Stars", ItemVisualArchetype.TwinBlades,
                2, 2, ClassAffinity.Ninja, WeaponType.Shuriken, 8, ItemRarity.Rare, 38, 3.4f, 4.6f, 5f, 1.8f,
                new ItemModifier(StatModifierType.EvasionPercent, 1.5f, true),
                "Six-petaled crimson edges etched for fatal close-range ambushes."));

            Register(MakeUniqueWeapon("wpn_abyssal_glaive", "Abyssal Phantom Glaive", "Void Shuriken", ItemVisualArchetype.TwinBlades,
                2, 2, ClassAffinity.Ninja, WeaponType.Shuriken, 12, ItemRarity.Unique, 85, 5.2f, 6.6f, 7f, 2.5f,
                new ItemModifier(StatModifierType.LifestealPercent, 1.4f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatShurikenDamage, 2.2f),
                    new ItemModifier(StatModifierType.Agility, 2f),
                    new ItemModifier(StatModifierType.CritMultiplierPercent, 14f),
                    new ItemModifier(StatModifierType.EvasionPercent, 2.0f)
                },
                "\"You hear the shadow vanish long after the star finds your heart.\""));

            Register(MakeUniqueWeapon("wpn_stormtusk_waraxe", "Gorgoroth Stormtusk Axe", "Boar-Skull War Axe", ItemVisualArchetype.BoarTuskAxe,
                2, 3, ClassAffinity.Knight, WeaponType.Melee, 1, ItemRarity.Unique, 75, 4.1f, 5.4f, 4f, 1.8f,
                new ItemModifier(StatModifierType.LifestealPercent, 1.4f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatMeleeDamage, 2.2f),
                    new ItemModifier(StatModifierType.PercentAllDamage, 7f),
                    new ItemModifier(StatModifierType.Strength, 2f),
                    new ItemModifier(StatModifierType.CritMultiplierPercent, 12f)
                },
                "\"Forged from Gorgoroth's obsidian skull, bristled hide, and twin ivory siege tusks.\""));

            Register(MakeUniqueWeapon("wpn_stormtusk_bow", "Gorgoroth Tusklimb Greatbow", "Boar-Tusk Greatbow", ItemVisualArchetype.BoarTuskBow,
                2, 3, ClassAffinity.Archer, WeaponType.Bow, 1, ItemRarity.Unique, 75, 4.0f, 5.3f, 5f, 2.0f,
                new ItemModifier(StatModifierType.AttackSpeedPercent, 5f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatBowDamage, 2.2f),
                    new ItemModifier(StatModifierType.Perception, 2f),
                    new ItemModifier(StatModifierType.CritChancePercent, 2.0f),
                    new ItemModifier(StatModifierType.MoveSpeedPercent, 4f)
                },
                "\"Two colossal curved boar tusks bound around a fur-wrapped skull riser.\""));

            Register(MakeUniqueWeapon("wpn_stormtusk_shuriken", "Gorgoroth Quad-Tusk Star", "Boar-Fang Shuriken", ItemVisualArchetype.BoarTuskShuriken,
                1, 2, ClassAffinity.Ninja, WeaponType.Shuriken, 1, ItemRarity.Unique, 75, 3.4f, 4.6f, 6f, 2.2f,
                new ItemModifier(StatModifierType.CritChancePercent, 1.8f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatShurikenDamage, 2.0f),
                    new ItemModifier(StatModifierType.Agility, 2f),
                    new ItemModifier(StatModifierType.CritMultiplierPercent, 13f),
                    new ItemModifier(StatModifierType.EvasionPercent, 2.0f)
                },
                "\"Four razor boar fangs locked into a bronze nose-ring hub that tears through armor.\""));

            Register(MakeUniqueArmor("arm_stormtusk_boar_fur", "Gorgoroth Stormhide Cuirass", "Boar-Fur Armor",
                ItemCategory.Armor, EquipSlotKind.BodyArmor, ItemVisualArchetype.BoarFurArmor,
                2, 3, ClassAffinity.Any, 1, ItemRarity.Unique, 80, 6.5f, 26f, 0f, 3f,
                new ItemModifier(StatModifierType.Vitality, 2f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatMaxHP, 18f),
                    new ItemModifier(StatModifierType.FlatDefense, 3.5f),
                    new ItemModifier(StatModifierType.PercentAllDamage, 5f),
                    new ItemModifier(StatModifierType.HpRegenFlat, 0.8f)
                },
                "\"Thick bristled pelt of the Stormtusk Monarch reinforced with obsidian ribs and shoulder tusks.\""));

            // ==================== OFF-HANDS (Lv.1 / 4 / 12) ====================
            Register(MakeArmor("off_oak_buckler", "Oak & Iron Buckler", "Buckler Shield", ItemCategory.OffHand, EquipSlotKind.OffHand,
                ItemVisualArchetype.Buckler, 2, 2, ClassAffinity.Any, 1, ItemRarity.Normal, 10, 2.2f, 8f, 0f, 0f,
                new ItemModifier(StatModifierType.Vitality, 1f, true),
                "Compact iron-rimmed buckler suited for deflecting wild beast charges."));

            Register(MakeArmor("off_hunter_quiver", "Fletched Hunter Quiver", "War Quiver", ItemCategory.OffHand, EquipSlotKind.OffHand,
                ItemVisualArchetype.Quiver, 1, 3, ClassAffinity.Any, 4, ItemRarity.Magic, 18, 1.2f, 5f, 5f, 0f,
                new ItemModifier(StatModifierType.FlatBowDamage, 1.8f, true),
                "Oil-treated leather quiver keeping broadhead arrows dry in storm rain."));

            Register(MakeArmor("off_smoke_pouch", "Shinobi Smoke Pouch", "Shadow Satchel", ItemCategory.OffHand, EquipSlotKind.OffHand,
                ItemVisualArchetype.SmokePouch, 2, 2, ClassAffinity.Any, 4, ItemRarity.Magic, 18, 1.2f, 5f, 4f, 3f,
                new ItemModifier(StatModifierType.CritChancePercent, 1.8f, true),
                "Conceals ash-powder vials and spare balanced blades."));

            Register(MakeUniqueArmor("off_monolith_aegis", "Aegis of the Monolith", "Tower Shield", ItemCategory.OffHand, EquipSlotKind.OffHand,
                ItemVisualArchetype.TowerShield, 2, 3, ClassAffinity.Any, 12, ItemRarity.Unique, 78, 7.5f, 28f, 0f, -3f,
                new ItemModifier(StatModifierType.FlatDefense, 2.5f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatMaxHP, 24f),
                    new ItemModifier(StatModifierType.Vitality, 3f),
                    new ItemModifier(StatModifierType.HpRegenFlat, 0.5f),
                    new ItemModifier(StatModifierType.PercentAllDamage, 6f)
                },
                "\"Even the Stormtusk Monarch's charge breaks against living obsidian.\""));

            // ==================== HELMS (Lv.1 / 4 / 8 / 16) ====================
            Register(MakeArmor("helm_iron_kettle", "Iron Kettle Helm", "Iron Helm", ItemCategory.Armor, EquipSlotKind.Helm,
                ItemVisualArchetype.PlateHelm, 2, 2, ClassAffinity.Any, 1, ItemRarity.Normal, 10, 1.8f, 7f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatDefense, 0.8f, true),
                "Sturdy rimmed iron helm worn by village garrison guards."));

            Register(MakeArmor("helm_rangers_hood", "Ranger's Moss Hood", "Scout Hood", ItemCategory.Armor, EquipSlotKind.Helm,
                ItemVisualArchetype.RangerHood, 2, 2, ClassAffinity.Any, 4, ItemRarity.Magic, 18, 1.4f, 7f, 0f, 2f,
                new ItemModifier(StatModifierType.Perception, 1f, true),
                "Camouflaged wool cowl stitched to keep rain out of a marksman's eyes."));

            Register(MakeArmor("helm_nightveil_cowl", "Nightveil Shadow Cowl", "Assassin Cowl", ItemCategory.Armor, EquipSlotKind.Helm,
                ItemVisualArchetype.NinjaCowl, 2, 2, ClassAffinity.Any, 8, ItemRarity.Rare, 30, 2.4f, 11f, 3f, 3f,
                new ItemModifier(StatModifierType.EvasionPercent, 1.8f, true),
                "Woven from shadow-dyed silk that muffles every breath."));

            Register(MakeUniqueArmor("helm_monarch_crown", "Crown of the Fallen Monarch", "Abyssal Crown", ItemCategory.Armor, EquipSlotKind.Helm,
                ItemVisualArchetype.MonarchCrown, 2, 2, ClassAffinity.Any, 16, ItemRarity.Mythic, 130, 5.5f, 26f, 5f, 4f,
                new ItemModifier(StatModifierType.FlatAllDamage, 3.0f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.PercentAllDamage, 12f),
                    new ItemModifier(StatModifierType.FlatMaxMP, 16f),
                    new ItemModifier(StatModifierType.CritChancePercent, 3.2f),
                    new ItemModifier(StatModifierType.Intelligence, 3f),
                    new ItemModifier(StatModifierType.Arcana, 3f)
                },
                "\"Arise.\" Cold violet majesty radiates from the fractured iron circlet."));

            // ==================== BODY ARMORS (Lv.1 / 4 / 8 / 12) ====================
            Register(MakeArmor("armor_chainmail_hauberk", "Chainmail Hauberk", "Chainmail", ItemCategory.Armor, EquipSlotKind.BodyArmor,
                ItemVisualArchetype.PlateArmor, 2, 3, ClassAffinity.Any, 1, ItemRarity.Normal, 14, 3.0f, 12f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatMaxHP, 5f, true),
                "Interlinked steel rings that turn aside claws and tusk grazes."));

            Register(MakeArmor("armor_scout_jerkin", "Studded Scout Jerkin", "Leather Coat", ItemCategory.Armor, EquipSlotKind.BodyArmor,
                ItemVisualArchetype.LeatherJerkin, 2, 3, ClassAffinity.Any, 4, ItemRarity.Magic, 22, 2.4f, 12f, 3f, 3f,
                new ItemModifier(StatModifierType.Agility, 1f, true),
                "Supple boiled leather reinforced with brass studs across the shoulders."));

            Register(MakeArmor("armor_obsidian_cuirass", "Obsidian Plate Cuirass", "Heavy Plate", ItemCategory.Armor, EquipSlotKind.BodyArmor,
                ItemVisualArchetype.PlateArmor, 2, 3, ClassAffinity.Any, 8, ItemRarity.Rare, 40, 6.2f, 24f, 0f, -2f,
                new ItemModifier(StatModifierType.FlatDefense, 2.2f, true),
                "Darkened steel breastplate tempered to endure Storm Hills lightning."));

            Register(MakeUniqueArmor("armor_shadowborn_shroud", "Shadowborn Mantle", "Sovereign Vestments", ItemCategory.Armor, EquipSlotKind.BodyArmor,
                ItemVisualArchetype.ShadowShroud, 2, 3, ClassAffinity.Any, 12, ItemRarity.Unique, 88, 5.2f, 28f, 6f, 5f,
                new ItemModifier(StatModifierType.EvasionPercent, 2.6f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.PercentAllDamage, 10f),
                    new ItemModifier(StatModifierType.Agility, 2f),
                    new ItemModifier(StatModifierType.Vitality, 3f),
                    new ItemModifier(StatModifierType.MpRegenFlat, 0.7f)
                },
                "\"Light bends away from those who walk between worlds.\""));

            // ==================== GLOVES & BOOTS (Lv.1 / 4 / 8) ====================
            Register(MakeArmor("gloves_ironbound", "Ironbound Gauntlets", "Plate Gloves", ItemCategory.Armor, EquipSlotKind.Gloves,
                ItemVisualArchetype.Gauntlets, 2, 2, ClassAffinity.Any, 1, ItemRarity.Normal, 10, 1.4f, 5f, 3f, 0f,
                new ItemModifier(StatModifierType.FlatAllDamage, 0.8f, true),
                "Riveted steel knuckles built for heavy weapon grips."));

            Register(MakeArmor("gloves_marksman_bracers", "Marksman's Leather Bracers", "Armguards", ItemVisualArchetype.Bracers,
                2, 2, ClassAffinity.Any, 4, ItemRarity.Magic, 18, 1.2f, 5f, 5f, 0f,
                new ItemModifier(StatModifierType.CritChancePercent, 1.4f, true),
                "Smooth forearm guards protecting the archer from bowstring snap."));

            Register(MakeArmor("boots_marching_greaves", "Marching Greaves", "Iron Greaves", ItemCategory.Armor, EquipSlotKind.Boots,
                ItemVisualArchetype.Greaves, 2, 2, ClassAffinity.Any, 1, ItemRarity.Normal, 10, 1.5f, 6f, 0f, 4f,
                new ItemModifier(StatModifierType.MoveSpeedPercent, 3f, true),
                "Heavy-soled boots built for long marches over stone bridges."));

            Register(MakeArmor("boots_windrunner", "Windrunner Striders", "Scout Boots", ItemCategory.Armor, EquipSlotKind.Boots,
                ItemVisualArchetype.Boots, 2, 2, ClassAffinity.Any, 7, ItemRarity.Rare, 28, 1.8f, 9f, 0f, 8f,
                new ItemModifier(StatModifierType.EvasionPercent, 1.8f, true),
                "Feather-stitched soles that leave barely a print on wet grass."));

            // ==================== RINGS & AMULETS (Lv.1 / 5 / 8 / 12 / 16) ====================
            Register(MakeArmor("ring_iron_signet", "Iron Signet", "Iron Ring", ItemCategory.Accessory, EquipSlotKind.Ring,
                ItemVisualArchetype.IronRing, 1, 1, ClassAffinity.Any, 1, ItemRarity.Normal, 10, 0f, 0f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatAllDamage, 1.0f, true),
                "A plain hunter guild band hammered from cold iron."));

            Register(MakeArmor("ring_bloodstone", "Bloodstone Ring", "Ruby Ring", ItemCategory.Accessory, EquipSlotKind.Ring,
                ItemVisualArchetype.RubyRing, 1, 1, ClassAffinity.Any, 5, ItemRarity.Magic, 22, 0f, 0f, 0f, 0f,
                new ItemModifier(StatModifierType.LifestealPercent, 1.2f, true),
                "A warm crimson cabochon pulses gently with each heartbeat."));

            Register(MakeArmor("ring_sapphire_band", "Sapphire Focus Band", "Sapphire Ring", ItemCategory.Accessory, EquipSlotKind.Ring,
                ItemVisualArchetype.SapphireRing, 1, 1, ClassAffinity.Any, 5, ItemRarity.Magic, 22, 0f, 0f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatMaxMP, 8f, true),
                "Channels arcane clarity through a faceted azure stone."));

            Register(MakeUniqueArmor("ring_monarch_signet", "Monarch's Obsidian Signet", "Void Signet", ItemCategory.Accessory, EquipSlotKind.Ring,
                ItemVisualArchetype.ObsidianRing, 1, 1, ClassAffinity.Any, 16, ItemRarity.Mythic, 120, 1.8f, 14f, 4f, 3f,
                new ItemModifier(StatModifierType.CritChancePercent, 2.5f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatAllDamage, 3.0f),
                    new ItemModifier(StatModifierType.PercentAllDamage, 9f),
                    new ItemModifier(StatModifierType.CritMultiplierPercent, 15f),
                    new ItemModifier(StatModifierType.LifestealPercent, 1.5f)
                },
                "\"A seal carved from the shadow between worlds.\""));

            Register(MakeArmor("amulet_jade_talisman", "Jade Vitality Talisman", "Jade Amulet", ItemCategory.Accessory, EquipSlotKind.Amulet,
                ItemVisualArchetype.JadeAmulet, 1, 1, ClassAffinity.Any, 1, ItemRarity.Normal, 12, 0f, 8f, 0f, 0f,
                new ItemModifier(StatModifierType.Vitality, 1f, true),
                "Cool carved jade worn close to the heart."));

            Register(MakeArmor("amulet_fang_pendant", "Dreadfang Trophy Pendant", "Fang Amulet", ItemCategory.Accessory, EquipSlotKind.Amulet,
                ItemVisualArchetype.FangPendant, 1, 1, ClassAffinity.Any, 7, ItemRarity.Rare, 30, 0f, 0f, 4f, 0f,
                new ItemModifier(StatModifierType.Strength, 2f, true),
                "A silver-bound boar tusk that sharpens battle instincts."));

            Register(MakeUniqueArmor("amulet_storm_heart", "Heart of the Storm", "Storm Amulet", ItemCategory.Accessory, EquipSlotKind.Amulet,
                ItemVisualArchetype.StormAmulet, 1, 1, ClassAffinity.Any, 12, ItemRarity.Unique, 85, 0f, 14f, 5f, 4f,
                new ItemModifier(StatModifierType.MpRegenFlat, 0.7f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.PercentAllDamage, 9f),
                    new ItemModifier(StatModifierType.AttackSpeedPercent, 6f),
                    new ItemModifier(StatModifierType.Perception, 2f),
                    new ItemModifier(StatModifierType.Agility, 2f)
                },
                "\"Captured lightning forever spirals inside its crystal core.\""));

            // ==================== EQUIPPABLE HP & MP FLASKS (Tactical Sustain + Cooldowns) ====================
            Register(MakeFlask("flask_crimson_life", "Crimson Life Flask", "Life Flask", EquipSlotKind.HealthFlask,
                ItemVisualArchetype.LifeFlask, 1, ItemRarity.Normal, false, 10, 2, 8f, 0.28f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatMaxHP, 4f, true),
                "Equip in HP Flask slot [1]. Tactical cooldown; refills 1 charge every 4 normal monster kills."));

            Register(MakeFlask("flask_greater_life", "Greater Blood Flask", "War Life Flask", EquipSlotKind.HealthFlask,
                ItemVisualArchetype.LifeFlask, 6, ItemRarity.Magic, false, 24, 3, 14f, 0.34f, 0f, 0f,
                new ItemModifier(StatModifierType.FlatMaxHP, 10f, true),
                "Equip in HP Flask slot [1]. Holds 3 charges and grants passive Maximum Life."));

            Register(MakeUniqueFlask("flask_sovereign_life", "Sovereign Heart Flask", "Sovereign Life Flask", EquipSlotKind.HealthFlask,
                ItemVisualArchetype.AwakeningElixir, 13, ItemRarity.Unique, 80, 3, 22f, 0.42f, 0f, 0.12f,
                new ItemModifier(StatModifierType.HpRegenFlat, 0.6f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatMaxHP, 18f),
                    new ItemModifier(StatModifierType.Vitality, 2f),
                    new ItemModifier(StatModifierType.FlatDefense, 2.0f)
                },
                "\"Three crimson draughts forged for the Monarch's vanguard.\""));

            Register(MakeFlask("flask_azure_mana", "Azure Mana Flask", "Mana Flask", EquipSlotKind.ManaFlask,
                ItemVisualArchetype.ManaFlask, 1, ItemRarity.Normal, false, 10, 2, 0f, 0f, 6f, 0.38f,
                new ItemModifier(StatModifierType.FlatMaxMP, 4f, true),
                "Equip in MP Flask slot [2]. Tactical cooldown; refills 1 charge every 4 normal monster kills."));

            Register(MakeFlask("flask_archmage_mana", "Archmage Sapphire Flask", "Arcane Flask", EquipSlotKind.ManaFlask,
                ItemVisualArchetype.ManaFlask, 6, ItemRarity.Magic, false, 24, 3, 0f, 0f, 10f, 0.45f,
                new ItemModifier(StatModifierType.MpRegenFlat, 0.4f, true),
                "Equip in MP Flask slot [2]. Holds 3 charges and aids Mana recovery."));

            Register(MakeUniqueFlask("flask_abyssal_mana", "Abyssal Void Vial", "Sovereign Mana Flask", EquipSlotKind.ManaFlask,
                ItemVisualArchetype.AwakeningElixir, 13, ItemRarity.Unique, 80, 3, 0f, 0.10f, 16f, 0.55f,
                new ItemModifier(StatModifierType.Arcana, 2f, true),
                new[]
                {
                    new ItemModifier(StatModifierType.FlatMaxMP, 14f),
                    new ItemModifier(StatModifierType.Intelligence, 2f),
                    new ItemModifier(StatModifierType.MpRegenFlat, 0.7f)
                },
                "\"Distilled from Storm Hills lightning into liquid mana.\""));

            Register(MakeConsumable("cons_awakening_elixir", "Elixir of Awakening", "Sacred Elixir", ItemVisualArchetype.AwakeningElixir,
                ItemRarity.Unique, 45, 2, 20f, 0.45f, 15f, 0.45f,
                "Rare field tonic: restores 45% Life & Mana from the backpack (9s tonic cooldown)."));

            // ==================== MONSTER DROPS / MATERIALS ====================
            Register(MakeMaterial("mat_dreadfang_tusk", "Dreadfang Tusk", "Beast Trophy", ItemVisualArchetype.BoarTusk,
                1, 2, ItemRarity.Normal, 10, 10,
                "Jagged ivory tusk snapped from a Storm Hills Dreadfang Boar. Salvage for Essence."));

            Register(MakeMaterial("mat_boar_pelt", "Stormhide Boar Pelt", "Beast Hide", ItemVisualArchetype.BoarPelt,
                2, 2, ItemRarity.Magic, 18, 5,
                "Thick lightning-singed bristles prized by frontier armorers. Salvage for Essence."));

            Register(MakeMaterial("mat_alpha_horn", "Alpha Thundertusk Horn", "Alpha Trophy", ItemVisualArchetype.AlphaHorn,
                1, 2, ItemRarity.Rare, 34, 5,
                "Crackling horn from an Alpha Dreadfang Boar. High Essence yield."));

            Register(MakeMaterial("mat_rabbit_foot", "Lucky Storm Rabbit Foot", "Charm Trophy", ItemVisualArchetype.RabbitFoot,
                1, 1, ItemRarity.Magic, 14, 10,
                "Supposedly brings swift fortune to hunters in the tall grass."));

            Register(MakeMaterial("mat_hare_fur", "Tempest Hare Pelt", "Soft Fur", ItemVisualArchetype.HareFur,
                1, 1, ItemRarity.Normal, 8, 10,
                "Grass-tinted camouflage fur shed by ambush hares of Zone 1."));

            Register(MakeMaterial("mat_templar_shard", "Templar Sigil Shard", "Relic Fragment", ItemVisualArchetype.TemplarShard,
                1, 1, ItemRarity.Magic, 20, 10,
                "Shattered bronze sigil recovered from a fallen arena sentinel."));

            Register(MakeMaterial("mat_monarch_core", "Stormtusk Monarch Core", "Boss Core", ItemVisualArchetype.MonarchCore,
                2, 2, ItemRarity.Mythic, 120, 3,
                "A condensed abyssal mana heart torn from Gorgoroth, Stormtusk Monarch."));

            Register(MakeMaterial("mat_witch_emerald", "Witch's Portal Emerald", "Boss Portal Key", ItemVisualArchetype.WitchEmerald,
                1, 1, ItemRarity.Unique, 0, 1,
                "Brewed inside the Witch's Cauldron. Holds the cursed resonance needed to unseal the Boss Portal."));

            // 5 Boss Emeralds socketed into the Mage's Tower Sanctum Monolith
            Register(MakeMaterial("emerald_boss_1", "Emerald of Stormtusk", "Sanctum Emerald [1/5]", ItemVisualArchetype.WitchEmerald,
                1, 1, ItemRarity.Mythic, 0, 1,
                "Crystallized from Gorgoroth, Stormtusk Monarch. Place it inside the Sanctum Monolith in the Mage's Tower (Slot 1/5)."));

            Register(MakeMaterial("emerald_boss_2", "Emerald of the Abyssal Warden", "Sanctum Emerald [2/5]", ItemVisualArchetype.WitchEmerald,
                1, 1, ItemRarity.Mythic, 0, 1,
                "A resonant emerald sealed by the Second Boss. Fits Slot 2/5 of the Mage's Tower Sanctum Monolith."));

            Register(MakeMaterial("emerald_boss_3", "Emerald of the Cinder Regent", "Sanctum Emerald [3/5]", ItemVisualArchetype.WitchEmerald,
                1, 1, ItemRarity.Mythic, 0, 1,
                "A fiery core emerald sealed by the Third Boss. Fits Slot 3/5 of the Mage's Tower Sanctum Monolith."));

            Register(MakeMaterial("emerald_boss_4", "Emerald of the Frost Sovereign", "Sanctum Emerald [4/5]", ItemVisualArchetype.WitchEmerald,
                1, 1, ItemRarity.Mythic, 0, 1,
                "A glacial emerald sealed by the Fourth Boss. Fits Slot 4/5 of the Mage's Tower Sanctum Monolith."));

            Register(MakeMaterial("emerald_boss_5", "Emerald of the Shadow Monarch", "Sanctum Emerald [5/5]", ItemVisualArchetype.WitchEmerald,
                1, 1, ItemRarity.Mythic, 0, 1,
                "The final sovereign emerald sealed by the Fifth Boss. Fits Slot 5/5 of the Mage's Tower Sanctum Monolith."));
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
            int reqLvl, ItemRarity rarity, bool lockRarity, long essenceVal, int charges,
            float hpFlat, float hpPct, float mpFlat, float mpPct, ItemModifier implicitMod, string lore)
        {
            var d = ItemDefinition.CreateRuntime(id, name, baseType, ItemCategory.Consumable, slot, visual, 1, 2,
                ClassAffinity.Any, WeaponType.Melee, reqLvl, rarity, lockRarity, essenceVal, 1);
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
            int reqLvl, ItemRarity rarity, long essenceVal, int charges,
            float hpFlat, float hpPct, float mpFlat, float mpPct,
            ItemModifier implicitMod, ItemModifier[] fixedMods, string lore)
        {
            var d = MakeFlask(id, name, baseType, slot, visual, reqLvl, rarity, true, essenceVal, charges,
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
                visual, 1, 1, ClassAffinity.Any, WeaponType.Melee, 8, rarity, true, essenceVal, maxStack);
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
