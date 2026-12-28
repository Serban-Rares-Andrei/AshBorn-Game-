using System;
using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;

namespace SoloLeveling.Inventory
{
    public class InventoryManager : MonoBehaviour
    {
        public static InventoryManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        public const int GridWidth = 12;
        public const int GridHeight = 5;

        private readonly List<ItemInstance> _gridItems = new List<ItemInstance>();
        private readonly ItemInstance[,] _cells = new ItemInstance[GridWidth, GridHeight];
        private readonly Dictionary<EquipmentSlot, ItemInstance> _equipped = new Dictionary<EquipmentSlot, ItemInstance>();

        private bool _starterSeeded;
        private HeroClassType _starterClassSeeded = (HeroClassType)(-1);
        private float _hpFlaskCdTimer;
        private float _mpFlaskCdTimer;
        private float _consumableCdTimer;

        public float HpFlaskCooldownRemaining => Mathf.Max(0f, _hpFlaskCdTimer);
        public float MpFlaskCooldownRemaining => Mathf.Max(0f, _mpFlaskCdTimer);
        public float ConsumableCooldownRemaining => Mathf.Max(0f, _consumableCdTimer);

        public event Action OnInventoryChanged;
        public event Action<ItemInstance, EquipmentSlot> OnItemEquipped;

        public IReadOnlyList<ItemInstance> GridItems => _gridItems;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            ItemDatabase.EnsureInitialized();
        }

        private void Start()
        {
            if (!_starterSeeded && HunterStats.Instance != null)
            {
                ApplyClassStarterLoadout(HunterStats.Instance.selectedClass);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_hpFlaskCdTimer > 0f) _hpFlaskCdTimer = Mathf.Max(0f, _hpFlaskCdTimer - dt);
            if (_mpFlaskCdTimer > 0f) _mpFlaskCdTimer = Mathf.Max(0f, _mpFlaskCdTimer - dt);
            if (_consumableCdTimer > 0f) _consumableCdTimer = Mathf.Max(0f, _consumableCdTimer - dt);
        }

        public void ResetFlaskCooldownsAndFill()
        {
            _hpFlaskCdTimer = 0f;
            _mpFlaskCdTimer = 0f;
            _consumableCdTimer = 0f;
            RestoreFlaskCharges(99, fillMax: true);
        }

        public ItemInstance GetEquipped(EquipmentSlot slot)
        {
            _equipped.TryGetValue(slot, out var item);
            return item;
        }

        public IEnumerable<ItemInstance> GetAllEquipped()
        {
            return _equipped.Values;
        }

        public ItemInstance GetItemAtCell(int gx, int gy)
        {
            if (gx < 0 || gy < 0 || gx >= GridWidth || gy >= GridHeight) return null;
            return _cells[gx, gy];
        }

        public void ApplyClassStarterLoadout(HeroClassType heroClass)
        {
            if (_starterSeeded && _starterClassSeeded == heroClass)
                return;

            ItemDatabase.EnsureInitialized();

            bool wasAlreadySeeded = _starterSeeded;
            if (!_starterSeeded)
            {
                _gridItems.Clear();
                Array.Clear(_cells, 0, _cells.Length);
                _equipped.Clear();
            }
            else
            {
                var toReturn = new List<EquipmentSlot>();
                foreach (var kv in _equipped)
                {
                    if (kv.Value != null && !kv.Value.CanEquipForHunter(HunterStats.Instance, out _))
                    {
                        toReturn.Add(kv.Key);
                    }
                }
                for (int i = 0; i < toReturn.Count; i++)
                {
                    TryUnequipToGrid(toReturn[i]);
                }
            }

            _starterSeeded = true;
            _starterClassSeeded = heroClass;

            string mainWeaponId;
            switch (heroClass)
            {
                case HeroClassType.Archer:
                    mainWeaponId = "wpn_ashwood_recurve";
                    break;
                case HeroClassType.Ninja:
                    mainWeaponId = "wpn_steel_shuriken";
                    break;
                default:
                    mainWeaponId = "wpn_iron_vanguard_axe";
                    break;
            }

            // Equip basic Normal starter weapon + basic HP/MP flasks
            EquipDirectSilent(EquipmentSlot.MainHand, ItemDatabase.CreateItem(mainWeaponId, ItemRarity.Normal, 1));
            EquipDirectSilent(EquipmentSlot.HealthFlask, ItemDatabase.CreateItem("flask_crimson_life", ItemRarity.Normal, 1));
            EquipDirectSilent(EquipmentSlot.ManaFlask, ItemDatabase.CreateItem("flask_azure_mana", ItemRarity.Normal, 1));

            // Grant all 3 new Gorgoroth Boar-themed weapons at game start so every class can inspect & equip them right away
            if (!wasAlreadySeeded)
            {
                TryAddItem(ItemDatabase.CreateItem("wpn_stormtusk_waraxe", ItemRarity.Unique, 5, 1));
                TryAddItem(ItemDatabase.CreateItem("wpn_stormtusk_bow", ItemRarity.Unique, 5, 1));
                TryAddItem(ItemDatabase.CreateItem("wpn_stormtusk_shuriken", ItemRarity.Unique, 5, 1));
                // Temporary starter emerald for testing Mage's Tower Sanctum Altar + Bridge #2 gate unlock
                TryAddItem(ItemDatabase.CreateItem("emerald_boss_1", ItemRarity.Mythic, 1, 1));
            }

            RecalculateEquipmentBonuses();
            OnInventoryChanged?.Invoke();
        }

        private void EquipDirectSilent(EquipmentSlot slot, ItemInstance item)
        {
            if (item == null || slot == EquipmentSlot.None) return;
            item.gridX = -1;
            item.gridY = -1;
            _equipped[slot] = item;
        }

        public bool CanPlaceAt(ItemInstance item, int gx, int gy, out ItemInstance singleOverlap, ItemInstance ignoredItem = null)
        {
            singleOverlap = null;
            if (item == null) return false;

            int w = item.GridWidth;
            int h = item.GridHeight;
            if (gx < 0 || gy < 0 || gx + w > GridWidth || gy + h > GridHeight)
                return false;

            for (int y = gy; y < gy + h; y++)
            {
                for (int x = gx; x < gx + w; x++)
                {
                    ItemInstance occupant = _cells[x, y];
                    if (occupant == null || occupant == item || occupant == ignoredItem) continue;

                    if (singleOverlap == null)
                    {
                        singleOverlap = occupant;
                    }
                    else if (singleOverlap != occupant)
                    {
                        singleOverlap = null;
                        return false;
                    }
                }
            }
            return true;
        }

        public bool FindFirstFit(int w, int h, out int outX, out int outY)
        {
            for (int y = 0; y <= GridHeight - h; y++)
            {
                for (int x = 0; x <= GridWidth - w; x++)
                {
                    bool free = true;
                    for (int dy = 0; dy < h && free; dy++)
                    {
                        for (int dx = 0; dx < w; dx++)
                        {
                            if (_cells[x + dx, y + dy] != null)
                            {
                                free = false;
                                break;
                            }
                        }
                    }
                    if (free)
                    {
                        outX = x;
                        outY = y;
                        return true;
                    }
                }
            }
            outX = -1;
            outY = -1;
            return false;
        }

        public bool TryAddItem(ItemInstance item, bool silent = false)
        {
            if (item == null) return false;
            var def = item.GetDefinition();
            if (def == null) return false;

            if (def.maxStack > 1)
            {
                for (int i = 0; i < _gridItems.Count && item.stackCount > 0; i++)
                {
                    var existing = _gridItems[i];
                    if (existing.definitionId == item.definitionId && existing.stackCount < def.maxStack)
                    {
                        int add = Mathf.Min(def.maxStack - existing.stackCount, item.stackCount);
                        existing.stackCount += add;
                        item.stackCount -= add;
                    }
                }
                if (item.stackCount <= 0)
                {
                    if (!silent) OnInventoryChanged?.Invoke();
                    return true;
                }
            }

            if (!FindFirstFit(def.gridWidth, def.gridHeight, out int gx, out int gy))
            {
                if (!silent && HunterStats.Instance != null)
                {
                    HunterStats.Instance.NotifySystem("Inventory grid is full!");
                }
                return false;
            }

            PlaceInGridInternal(item, gx, gy);
            if (!silent) OnInventoryChanged?.Invoke();
            return true;
        }

        public bool TryPlaceOrSwapInGrid(ItemInstance item, int gx, int gy, out ItemInstance pickedUpSwap)
        {
            pickedUpSwap = null;
            if (item == null) return false;

            if (!CanPlaceAt(item, gx, gy, out ItemInstance overlap))
                return false;

            if (overlap != null && overlap != item)
            {
                var def = item.GetDefinition();
                if (def != null && def.maxStack > 1 && overlap.definitionId == item.definitionId && overlap.stackCount < def.maxStack)
                {
                    int transfer = Mathf.Min(def.maxStack - overlap.stackCount, item.stackCount);
                    overlap.stackCount += transfer;
                    item.stackCount -= transfer;
                    if (item.stackCount <= 0)
                    {
                        RemoveFromGridInternal(item);
                        OnInventoryChanged?.Invoke();
                        return true;
                    }
                    pickedUpSwap = item;
                    OnInventoryChanged?.Invoke();
                    return true;
                }
            }

            RemoveFromGridInternal(item);

            if (overlap != null)
            {
                RemoveFromGridInternal(overlap);
                pickedUpSwap = overlap;
            }

            PlaceInGridInternal(item, gx, gy);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public void RemoveFromGrid(ItemInstance item)
        {
            if (item == null) return;
            RemoveFromGridInternal(item);
            OnInventoryChanged?.Invoke();
        }

        public bool HasItemInGrid(string definitionId)
        {
            if (string.IsNullOrEmpty(definitionId)) return false;
            for (int i = 0; i < _gridItems.Count; i++)
            {
                var it = _gridItems[i];
                if (it != null && it.definitionId == definitionId && it.stackCount > 0)
                    return true;
            }
            return false;
        }

        public bool TryConsumeItemFromGrid(string definitionId, int count = 1)
        {
            if (string.IsNullOrEmpty(definitionId) || count <= 0) return false;

            int available = 0;
            for (int i = 0; i < _gridItems.Count; i++)
            {
                var it = _gridItems[i];
                if (it != null && it.definitionId == definitionId)
                    available += Mathf.Max(0, it.stackCount);
            }
            if (available < count) return false;

            int remaining = count;
            for (int i = _gridItems.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var it = _gridItems[i];
                if (it == null || it.definitionId != definitionId) continue;

                int take = Mathf.Min(remaining, it.stackCount);
                it.stackCount -= take;
                remaining -= take;
                if (it.stackCount <= 0)
                {
                    RemoveFromGridInternal(it);
                }
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        private void PlaceInGridInternal(ItemInstance item, int gx, int gy)
        {
            item.gridX = gx;
            item.gridY = gy;
            if (!_gridItems.Contains(item))
                _gridItems.Add(item);

            int w = item.GridWidth;
            int h = item.GridHeight;
            for (int y = gy; y < gy + h; y++)
            {
                for (int x = gx; x < gx + w; x++)
                {
                    if (x >= 0 && y >= 0 && x < GridWidth && y < GridHeight)
                        _cells[x, y] = item;
                }
            }
        }

        private void RemoveFromGridInternal(ItemInstance item)
        {
            _gridItems.Remove(item);
            for (int y = 0; y < GridHeight; y++)
            {
                for (int x = 0; x < GridWidth; x++)
                {
                    if (_cells[x, y] == item)
                        _cells[x, y] = null;
                }
            }
            item.gridX = -1;
            item.gridY = -1;
        }

        public EquipmentSlot ResolveTargetEquipSlot(ItemInstance item, EquipmentSlot preferredSlot = EquipmentSlot.None)
        {
            if (item == null) return EquipmentSlot.None;
            var def = item.GetDefinition();
            if (def == null || def.slotKind == EquipSlotKind.None) return EquipmentSlot.None;

            if (preferredSlot != EquipmentSlot.None && ItemRarityPalette.CanFitSlot(def.slotKind, preferredSlot))
                return preferredSlot;

            return ItemRarityPalette.GetDefaultSlotForKind(def.slotKind);
        }

        public bool TryEquipItem(ItemInstance item, EquipmentSlot preferredSlot, bool fromGrid, out ItemInstance returnedOldItem)
        {
            returnedOldItem = null;
            if (item == null) return false;

            if (!item.CanEquipForHunter(HunterStats.Instance, out string reason))
            {
                if (HunterStats.Instance != null) HunterStats.Instance.NotifySystem(reason);
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                return false;
            }

            EquipmentSlot targetSlot = ResolveTargetEquipSlot(item, preferredSlot);
            if (targetSlot == EquipmentSlot.None) return false;

            int oldX = item.gridX;
            int oldY = item.gridY;

            if (fromGrid)
            {
                RemoveFromGridInternal(item);
            }

            ItemInstance previous = GetEquipped(targetSlot);
            if (previous != null)
            {
                if (fromGrid)
                {
                    if (oldX >= 0 && oldY >= 0 && CanPlaceAt(previous, oldX, oldY, out var overlap) && overlap == null)
                    {
                        PlaceInGridInternal(previous, oldX, oldY);
                    }
                    else if (FindFirstFit(previous.GridWidth, previous.GridHeight, out int fx, out int fy))
                    {
                        PlaceInGridInternal(previous, fx, fy);
                    }
                    else
                    {
                        PlaceInGridInternal(item, oldX, oldY);
                        if (HunterStats.Instance != null)
                            HunterStats.Instance.NotifySystem("Not enough inventory space to swap gear!");
                        return false;
                    }
                }
                else
                {
                    returnedOldItem = previous;
                }
            }

            item.gridX = -1;
            item.gridY = -1;
            _equipped[targetSlot] = item;

            RecalculateEquipmentBonuses();
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("equip", 0.05f);
            OnItemEquipped?.Invoke(item, targetSlot);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool TryUnequipToGrid(EquipmentSlot slot, int preferredX = -1, int preferredY = -1)
        {
            var item = GetEquipped(slot);
            if (item == null) return false;

            if (preferredX >= 0 && preferredY >= 0 && CanPlaceAt(item, preferredX, preferredY, out var overlap) && overlap == null)
            {
                _equipped.Remove(slot);
                PlaceInGridInternal(item, preferredX, preferredY);
            }
            else if (FindFirstFit(item.GridWidth, item.GridHeight, out int gx, out int gy))
            {
                _equipped.Remove(slot);
                PlaceInGridInternal(item, gx, gy);
            }
            else
            {
                if (HunterStats.Instance != null)
                    HunterStats.Instance.NotifySystem("Inventory grid is full — cannot unequip!");
                return false;
            }

            RecalculateEquipmentBonuses();
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("pickup", 0.04f);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public ItemInstance DetachFromEquipSlot(EquipmentSlot slot)
        {
            var item = GetEquipped(slot);
            if (item == null) return null;
            _equipped.Remove(slot);
            RecalculateEquipmentBonuses();
            OnInventoryChanged?.Invoke();
            return item;
        }

        public bool TryDrinkEquippedFlask(EquipmentSlot flaskSlot)
        {
            if (flaskSlot != EquipmentSlot.HealthFlask && flaskSlot != EquipmentSlot.ManaFlask)
                return false;

            var flask = GetEquipped(flaskSlot);
            var stats = HunterStats.Instance;
            if (flask == null || stats == null)
            {
                stats?.NotifySystem($"No {(flaskSlot == EquipmentSlot.HealthFlask ? "HP" : "MP")} Flask equipped!");
                return false;
            }

            bool isHp = flaskSlot == EquipmentSlot.HealthFlask;
            float cdRem = isHp ? _hpFlaskCdTimer : _mpFlaskCdTimer;
            if (cdRem > 0.05f)
            {
                stats.NotifySystem($"{(isHp ? "HP" : "MP")} Flask on cooldown ({cdRem:F1}s)");
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                return false;
            }

            if (flask.flaskCharges <= 0)
            {
                stats.NotifySystem($"{flask.GetDisplayName()} has 0 charges! Slay monsters to refill.");
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                return false;
            }

            var def = flask.GetDefinition();
            if (def == null) return false;

            var cfg = stats.Balance;
            float sustainMult = cfg.globalPlayerSustainMultiplier;
            float hpGain = (def.healHpFlat + stats.maxHP * def.healHpPercent) * sustainMult;
            float mpGain = (def.restoreMpFlat + stats.maxMP * def.restoreMpPercent) * sustainMult;
            bool needsHp = hpGain > 0f && stats.currentHP < stats.maxHP - 0.5f;
            bool needsMp = mpGain > 0f && stats.currentMP < stats.maxMP - 0.5f;

            if (!needsHp && !needsMp)
            {
                stats.NotifySystem(isHp ? "Life is already full." : "Mana is already full.");
                return false;
            }

            flask.flaskCharges = Mathf.Max(0, flask.flaskCharges - 1);
            if (isHp) _hpFlaskCdTimer = cfg.healthFlaskCooldown;
            else _mpFlaskCdTimer = cfg.manaFlaskCooldown;

            ApplyFlaskRestoreEffects(hpGain, mpGain, stats);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public void RestoreFlaskCharges(int amount = 1, bool fillMax = false)
        {
            bool changed = false;
            EquipmentSlot[] slots = { EquipmentSlot.HealthFlask, EquipmentSlot.ManaFlask };
            for (int i = 0; i < slots.Length; i++)
            {
                var flask = GetEquipped(slots[i]);
                if (flask == null) continue;
                var def = flask.GetDefinition();
                int maxC = def != null ? Mathf.Max(1, def.maxFlaskCharges) : 3;
                int next = fillMax ? maxC : Mathf.Min(maxC, flask.flaskCharges + amount);
                if (next != flask.flaskCharges)
                {
                    flask.flaskCharges = next;
                    changed = true;
                }
            }
            if (changed) OnInventoryChanged?.Invoke();
        }

        public bool TryUseConsumable(ItemInstance item)
        {
            if (item == null || !item.IsConsumable) return false;
            var def = item.GetDefinition();
            var stats = HunterStats.Instance;
            if (def == null || stats == null) return false;

            // Equippable flasks in grid are equipped into HP/MP Flask slot on right-click
            if (def.slotKind == EquipSlotKind.HealthFlask || def.slotKind == EquipSlotKind.ManaFlask)
            {
                return TryEquipItem(item, EquipmentSlot.None, true, out _);
            }

            if (_consumableCdTimer > 0.05f)
            {
                stats.NotifySystem($"Tonic cooldown active ({_consumableCdTimer:F1}s)");
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                return false;
            }

            var cfg = stats.Balance;
            float sustainMult = cfg.globalPlayerSustainMultiplier;
            float hpGain = (def.healHpFlat + stats.maxHP * def.healHpPercent) * sustainMult;
            float mpGain = (def.restoreMpFlat + stats.maxMP * def.restoreMpPercent) * sustainMult;
            bool needsHp = hpGain > 0f && stats.currentHP < stats.maxHP - 0.5f;
            bool needsMp = mpGain > 0f && stats.currentMP < stats.maxMP - 0.5f;

            if (!needsHp && !needsMp)
            {
                stats.NotifySystem("Life and Mana are already full.");
                return false;
            }

            _consumableCdTimer = cfg.gridConsumableCooldown;
            ApplyFlaskRestoreEffects(hpGain, mpGain, stats);

            item.stackCount--;
            if (item.stackCount <= 0)
            {
                RemoveFromGridInternal(item);
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        private static void ApplyFlaskRestoreEffects(float hpGain, float mpGain, HunterStats stats)
        {
            if (hpGain > 0f) stats.currentHP = Mathf.Min(stats.maxHP, stats.currentHP + hpGain);
            if (mpGain > 0f) stats.currentMP = Mathf.Min(stats.maxMP, stats.currentMP + mpGain);
            stats.NotifyStatsChanged();

            var hc = HunterController.Instance;
            if (hc != null)
            {
                if (hpGain > 0f)
                {
                    FloatingTextManager.SpawnText(hc.transform.position + Vector3.up * 2.15f, $"+{Mathf.RoundToInt(hpGain)} HP", new Color(0.95f, 0.30f, 0.32f), 24);
                    CombatVFX.SpawnHitSparks(hc.transform.position + Vector3.up * 1.1f, new Color(0.95f, 0.25f, 0.28f), 8);
                }
                if (mpGain > 0f)
                {
                    FloatingTextManager.SpawnText(hc.transform.position + Vector3.up * 1.90f, $"+{Mathf.RoundToInt(mpGain)} MP", new Color(0.26f, 0.68f, 1.0f), 24);
                    CombatVFX.SpawnHitSparks(hc.transform.position + Vector3.up * 1.1f, new Color(0.28f, 0.68f, 1.0f), 8);
                }
            }

            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("potion", 0.06f);
        }

        public bool TrySalvageItem(ItemInstance item, EquipmentSlot equippedSlotIfAny = EquipmentSlot.None)
        {
            if (item == null) return false;
            if (!string.IsNullOrEmpty(item.definitionId) &&
                (item.definitionId == "mat_witch_emerald" || item.definitionId.StartsWith("emerald_boss_")))
            {
                if (HunterStats.Instance != null)
                    HunterStats.Instance.NotifySystem($"{item.GetDisplayName()} este un obiect cheie de sanctuar și nu poate fi distrus.");
                return false;
            }
            long essence = item.GetSalvageEssenceValue();

            if (equippedSlotIfAny != EquipmentSlot.None)
            {
                _equipped.Remove(equippedSlotIfAny);
                RecalculateEquipmentBonuses();
            }
            else
            {
                RemoveFromGridInternal(item);
            }

            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.AddEssence(essence);
                HunterStats.Instance.NotifySystem($"Salvaged {item.GetDisplayName()}  (+{essence} Essence)");
            }

            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("salvage", 0.06f);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public void DropItemToWorld(ItemInstance item, EquipmentSlot equippedSlotIfAny = EquipmentSlot.None)
        {
            if (item == null) return;
            if (equippedSlotIfAny != EquipmentSlot.None)
            {
                _equipped.Remove(equippedSlotIfAny);
                RecalculateEquipmentBonuses();
            }
            else
            {
                RemoveFromGridInternal(item);
            }

            Transform player = HunterController.Instance != null ? HunterController.Instance.transform : null;
            Vector3 dropOrigin = player != null
                ? player.position + player.forward * 1.35f + Vector3.up * 0.45f
                : Vector3.up * 0.5f;

            WorldLootDrop.SpawnDrop(item, dropOrigin);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("pickup", 0.08f);
            OnInventoryChanged?.Invoke();
        }

        public void SortGrid()
        {
            if (_gridItems.Count == 0) return;

            var backup = new List<(ItemInstance item, int x, int y)>(_gridItems.Count);
            for (int i = 0; i < _gridItems.Count; i++)
            {
                backup.Add((_gridItems[i], _gridItems[i].gridX, _gridItems[i].gridY));
            }

            for (int i = 0; i < _gridItems.Count; i++)
            {
                var a = _gridItems[i];
                var def = a.GetDefinition();
                if (def == null || def.maxStack <= 1) continue;
                for (int j = i + 1; j < _gridItems.Count; j++)
                {
                    var b = _gridItems[j];
                    if (b.definitionId == a.definitionId && a.stackCount < def.maxStack)
                    {
                        int move = Mathf.Min(def.maxStack - a.stackCount, b.stackCount);
                        a.stackCount += move;
                        b.stackCount -= move;
                    }
                }
            }
            _gridItems.RemoveAll(it => it.stackCount <= 0);

            var sorted = new List<ItemInstance>(_gridItems);
            sorted.Sort((a, b) =>
            {
                int areaA = a.GridWidth * a.GridHeight;
                int areaB = b.GridWidth * b.GridHeight;
                int cmp = areaB.CompareTo(areaA);
                if (cmp != 0) return cmp;
                var da = a.GetDefinition();
                var db = b.GetDefinition();
                cmp = (da != null ? (int)da.category : 99).CompareTo(db != null ? (int)db.category : 99);
                if (cmp != 0) return cmp;
                cmp = ((int)b.rarity).CompareTo((int)a.rarity);
                if (cmp != 0) return cmp;
                return string.CompareOrdinal(a.GetDisplayName(), b.GetDisplayName());
            });

            _gridItems.Clear();
            Array.Clear(_cells, 0, _cells.Length);

            bool ok = true;
            for (int i = 0; i < sorted.Count; i++)
            {
                var it = sorted[i];
                if (FindFirstFit(it.GridWidth, it.GridHeight, out int gx, out int gy))
                {
                    PlaceInGridInternal(it, gx, gy);
                }
                else
                {
                    ok = false;
                    break;
                }
            }

            if (!ok)
            {
                _gridItems.Clear();
                Array.Clear(_cells, 0, _cells.Length);
                for (int i = 0; i < backup.Count; i++)
                {
                    PlaceInGridInternal(backup[i].item, backup[i].x, backup[i].y);
                }
                HunterStats.Instance?.NotifySystem("Could not compact grid any further.");
                return;
            }

            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.04f);
            OnInventoryChanged?.Invoke();
        }

        public void RecalculateEquipmentBonuses()
        {
            var stats = HunterStats.Instance;
            HeroClassType cls = stats != null ? stats.selectedClass : HeroClassType.Knight;
            var summary = EquipmentBonusSummary.Compute(_equipped.Values, cls);
            if (stats != null)
            {
                stats.SetEquipmentBonuses(summary);
            }
        }
    }
}
