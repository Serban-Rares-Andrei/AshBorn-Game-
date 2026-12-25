using System;
using System.Collections.Generic;
using SoloLeveling.Inventory;
using UnityEngine;

namespace SoloLeveling.Core
{
    public enum WeaponType
    {
        Melee = 0,
        Bow = 1,
        Shuriken = 2
    }

    public enum HeroClassType
    {
        Knight = 0,
        Archer = 1,
        Ninja = 2
    }

    public class HunterStats : MonoBehaviour
    {
        public static HunterStats Instance { get; private set; }

        [Header("Progression (Hardcore Solo Leveling Curve)")]
        public int level = 1;
        public float currentXP = 0f;
        public float xpToNextLevel = 120f;
        public int availableStatPoints = 0;
        public int totalSkillPointsEarned = 2;
        public bool infiniteSkillPointsForTesting = false;
        public bool infiniteHealthForTesting = true;
        public long essenceStones = 0;
        public int worldTier = 1;

        [Header("Core Attributes (Start Weak at 1)")]
        public int strength = 1;     // Global Attack Damage (primary for Melee, boosts all weapons)
        public int dexterity = 1;    // Evasion / Incoming Hit Miss chance (diminishing returns, hard-capped < 25%)
        public int agility = 1;      // Move speed, crit chance, Shuriken
        public int vitality = 1;     // Max HP & physical defense
        public int perception = 1;   // Bow damage & crit multiplier
        public int intelligence = 1; // Skill / Shockwave power & MP
        public int arcana = 1;       // Max Mana capacity & Mana regeneration

        [Header("Vitals")]
        public float currentHP = 35f;
        public float maxHP = 35f;
        public float currentMP = 15f;
        public float maxMP = 15f;

        [Header("Training Mastery")]
        public int dummyHits = 0;
        public int archeryScore = 0;
        public int shurikenScore = 0;
        public int appleBestRound = 0;
        public int appleTotalHits = 0;
        public int parryBestRound = 0;
        public int parryTotalCount = 0;
        public int monstersDefeated = 0;

        public WeaponType activeWeapon = WeaponType.Melee;
        public HeroClassType selectedClass = HeroClassType.Knight;

        public event Action OnStatsChanged;
        public event Action<int, string> OnLevelUp;
        public event Action<string> OnSystemMessage;
        public event Action OnPlayerRespawned;
        public event Action<float> OnPlayerDamaged;
        public event Action<HeroClassType> OnHeroClassSelected;

        private float _outOfCombatTimer = 10f;
        private float _secondWindCdTimer;
        private float _onKillSpeedTimer;
        private float _bloodLeechCdTimer;
        private float _bulwarkMitigationTimer;
        private int _vanguardBannerStacks;
        private float _vanguardBannerTimer;
        private int _vanguardHitCounter;
        private readonly Dictionary<HeroClassType, HashSet<string>> _unlockedSkillsPerClass =
            new Dictionary<HeroClassType, HashSet<string>>();
        private SkillBonusSummary _activeSkillBonuses = SkillTreeCatalog.ComputeBonuses(HeroClassType.Knight, null);
        private EquipmentBonusSummary _equipBonuses = EquipmentBonusSummary.Identity;

        public SkillBonusSummary SkillBonuses => _activeSkillBonuses;
        public EquipmentBonusSummary EquipBonuses => _equipBonuses;
        public int EffectiveStrength => strength + _equipBonuses.bonusStrength;
        public int EffectiveDexterity => dexterity + _equipBonuses.bonusDexterity;
        public int EffectiveVitality => vitality + _equipBonuses.bonusVitality;
        public int EffectiveAgility => agility + _equipBonuses.bonusAgility;
        public int EffectivePerception => perception + _equipBonuses.bonusPerception;
        public int EffectiveIntelligence => intelligence + _equipBonuses.bonusIntelligence;
        public int EffectiveArcana => arcana + _equipBonuses.bonusArcana;

        public int AvailableSkillPoints => infiniteSkillPointsForTesting
            ? 999
            : Mathf.Max(0, totalSkillPointsEarned - GetSpentSkillPoints(selectedClass));
        public bool IsDarkSkillContext { get; set; }
        public bool IsLowHpFrenzyActive => _activeSkillBonuses.lowHpThreshold > 0f && maxHP > 0f && (currentHP / maxHP) <= _activeSkillBonuses.lowHpThreshold;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (GetComponent<InventoryManager>() == null)
            {
                gameObject.AddComponent<InventoryManager>();
            }
            RefreshSkillBonuses();
            RecalculateVitals(true);
        }

        public void SetEquipmentBonuses(EquipmentBonusSummary summary)
        {
            _equipBonuses = summary;
            RecalculateVitals(false);
        }

        public string GetRank()
        {
            if (level >= 80) return "MONARCH";
            if (level >= 55) return "NATIONAL";
            if (level >= 38) return "S-RANK";
            if (level >= 25) return "A-RANK";
            if (level >= 16) return "B-RANK";
            if (level >= 9) return "C-RANK";
            if (level >= 4) return "D-RANK";
            return "E-RANK";
        }

        public Color GetRankColor()
        {
            if (level >= 80) return new Color(0.76f, 0.52f, 0.98f);
            if (level >= 55) return new Color(0.96f, 0.80f, 0.35f);
            if (level >= 38) return new Color(0.92f, 0.34f, 0.30f);
            if (level >= 25) return new Color(0.92f, 0.58f, 0.26f);
            if (level >= 16) return new Color(0.42f, 0.78f, 0.95f);
            if (level >= 9) return new Color(0.48f, 0.84f, 0.56f);
            if (level >= 4) return new Color(0.78f, 0.82f, 0.86f);
            return new Color(0.68f, 0.66f, 0.62f);
        }

        private float GetLowHpDamageMult()
        {
            return IsLowHpFrenzyActive ? (1f + _activeSkillBonuses.lowHpDamageBonus) : 1f;
        }

        private float GetBannerDamageMult()
        {
            return (_activeSkillBonuses.knightVanguardBanner && _vanguardBannerTimer > 0f && _vanguardBannerStacks > 0)
                ? (1f + _vanguardBannerStacks * 0.04f)
                : 1f;
        }

        public void ActivateBulwarkMitigation(float duration = 2.5f)
        {
            _bulwarkMitigationTimer = Mathf.Max(_bulwarkMitigationTimer, duration);
        }

        public float GetEffectiveMpCost(float baseCost)
        {
            float red = Mathf.Clamp(_activeSkillBonuses.mpCostReduction, 0f, 0.50f);
            return Mathf.Max(1f, baseCost * (1f - red));
        }

        // Grounded, gradual damage scaling — Strength boosts all weapon damage (primary for Melee)
        public float GetMeleeDamage() =>
            (6f + EffectiveStrength * 1.40f + Mathf.Min(dummyHits * 0.04f, 3f) + _activeSkillBonuses.flatMeleeDamage + _equipBonuses.flatMeleeDamage + _equipBonuses.flatAllDamage)
            * _activeSkillBonuses.meleeDamageMult * _activeSkillBonuses.allDamageMult * _equipBonuses.allDamageMult * GetLowHpDamageMult() * GetBannerDamageMult();

        public float GetBowDamage() =>
            (7f + EffectivePerception * 1.15f + EffectiveStrength * 0.45f + EffectiveAgility * 0.35f + Mathf.Min(archeryScore * 0.12f, 4f) + _activeSkillBonuses.flatBowDamage + _equipBonuses.flatBowDamage + _equipBonuses.flatAllDamage)
            * _activeSkillBonuses.bowDamageMult * _activeSkillBonuses.allDamageMult * _equipBonuses.allDamageMult * GetLowHpDamageMult();

        public float GetShurikenDamage() =>
            (4.5f + EffectiveAgility * 0.90f + EffectiveStrength * 0.45f + EffectivePerception * 0.50f + Mathf.Min(shurikenScore * 0.10f, 3.5f) + _activeSkillBonuses.flatShurikenDamage + _equipBonuses.flatShurikenDamage + _equipBonuses.flatAllDamage)
            * _activeSkillBonuses.shurikenDamageMult * _activeSkillBonuses.allDamageMult * _equipBonuses.allDamageMult * GetLowHpDamageMult();

        public float GetDefense() =>
            (EffectiveVitality - 1) * 0.35f + _activeSkillBonuses.flatDefense + _equipBonuses.flatDefense;

        /// <summary>
        /// Asymptotic Dexterity miss chance: gradual farm-RPG scaling (~0.22% per early DEX, ~5% at 30 DEX), strictly capped below 25%.
        /// </summary>
        public float GetEvasionChance()
        {
            int bonusDex = Mathf.Max(0, EffectiveDexterity - 1);
            float raw = 0.20f * (bonusDex / (bonusDex + 90f)) + _equipBonuses.flatEvasionChance;
            return Mathf.Clamp(raw, 0f, 0.28f);
        }

        public float GetMoveSpeed()
        {
            float killMult = _onKillSpeedTimer > 0f ? (1f + _activeSkillBonuses.onKillMoveSpeedBonus) : 1f;
            return (5.6f + Mathf.Min((EffectiveAgility - 1) * 0.07f, 4.5f)) * _activeSkillBonuses.moveSpeedMult * _equipBonuses.moveSpeedMult * killMult;
        }

        public float GetCritChance() =>
            Mathf.Clamp(0.04f + (EffectiveAgility - 1) * 0.004f + (EffectivePerception - 1) * 0.004f + _activeSkillBonuses.flatCritChance + _equipBonuses.flatCritChance, 0.04f, 0.85f);

        public float GetCritMultiplier() =>
            1.45f + (EffectivePerception - 1) * 0.015f + _activeSkillBonuses.flatCritMult + _equipBonuses.flatCritMult;

        public void RecalculateVitals(bool fillToMax = false)
        {
            // Level 1 (VIT=1, ARC=1, INT=1) -> 35 HP, 16 MP! Every point genuinely matters.
            float rawHp = 30f + EffectiveVitality * 5f + (level - 1) * 4f + _activeSkillBonuses.flatMaxHp + _equipBonuses.flatMaxHp;
            float rawMp = 10f + EffectiveArcana * 4f + EffectiveIntelligence * 2f + (level - 1) * 2f + _activeSkillBonuses.flatMaxMp + _equipBonuses.flatMaxMp;
            maxHP = Mathf.Max(15f, rawHp * (1f - _activeSkillBonuses.maxHpPenaltyMult));
            maxMP = Mathf.Max(8f, rawMp * (1f - _activeSkillBonuses.maxMpPenaltyMult));
            if (fillToMax)
            {
                currentHP = maxHP;
                currentMP = maxMP;
            }
            else
            {
                currentHP = Mathf.Clamp(currentHP, 0f, maxHP);
                currentMP = Mathf.Clamp(currentMP, 0f, maxMP);
            }
            OnStatsChanged?.Invoke();
        }

        private void Update()
        {
            _outOfCombatTimer += Time.deltaTime;
            if (_secondWindCdTimer > 0f) _secondWindCdTimer -= Time.deltaTime;
            if (_onKillSpeedTimer > 0f) _onKillSpeedTimer -= Time.deltaTime;
            if (_bloodLeechCdTimer > 0f) _bloodLeechCdTimer -= Time.deltaTime;
            if (_bulwarkMitigationTimer > 0f) _bulwarkMitigationTimer -= Time.deltaTime;
            if (_vanguardBannerTimer > 0f)
            {
                _vanguardBannerTimer -= Time.deltaTime;
                if (_vanguardBannerTimer <= 0f) _vanguardBannerStacks = 0;
            }

            if (currentMP < maxMP)
            {
                currentMP = Mathf.Min(maxMP, currentMP + ((1.0f + EffectiveArcana * 0.18f + EffectiveIntelligence * 0.08f) * _activeSkillBonuses.mpRegenMult + _equipBonuses.mpRegenBonus) * Time.deltaTime);
            }

            // HP only regenerates slowly when out of combat for 5+ seconds
            float regenPenalty = Mathf.Clamp01(1f - _activeSkillBonuses.hpRegenPenaltyMult);
            if (_outOfCombatTimer >= 5f && currentHP < maxHP && regenPenalty > 0.01f)
            {
                currentHP = Mathf.Min(maxHP, currentHP + ((0.35f + EffectiveVitality * 0.06f) * _activeSkillBonuses.hpRegenMult + _equipBonuses.hpRegenBonus) * regenPenalty * Time.deltaTime);
            }
        }

        public void AddXP(float amount)
        {
            if (amount <= 0f) return;
            currentXP += amount;
            string oldRank = GetRank();

            while (currentXP >= xpToNextLevel)
            {
                currentXP -= xpToNextLevel;
                level++;
                availableStatPoints += 3;
                int bonusSp = (level % 3 == 0) ? 2 : 1;
                totalSkillPointsEarned += bonusSp;
                // Balanced RPG XP progression curve: rewarding early, demanding mid-to-late
                xpToNextLevel = Mathf.Round(120f * Mathf.Pow(1.27f, level - 1));
                RecalculateVitals(true);

                string newRank = GetRank();
                OnLevelUp?.Invoke(level, newRank);

                if (newRank != oldRank)
                {
                    NotifySystem($"RANK ASCENSION  —  {newRank} HUNTER (+{bonusSp} SKILL PT)");
                    oldRank = newRank;
                }
                else
                {
                    NotifySystem($"LEVEL {level} AWAKENED  (+3 ATTRIBUTE, +{bonusSp} SKILL POINT)");
                }
            }

            OnStatsChanged?.Invoke();
        }

        public void AddEssence(long amount)
        {
            essenceStones += amount;
            OnStatsChanged?.Invoke();
        }

        public bool AllocateStat(string statKey)
        {
            if (availableStatPoints <= 0) return false;
            availableStatPoints--;

            switch (statKey.ToUpperInvariant())
            {
                case "STR": strength++; break;
                case "DEX": dexterity++; break;
                case "VIT": vitality++; break;
                case "ARC": arcana++; break;
                case "AGI": agility++; break;
                case "PER": perception++; break;
                case "INT": intelligence++; break;
                default:
                    availableStatPoints++;
                    return false;
            }

            RecalculateVitals(false);
            return true;
        }

        public void SwitchWeapon(WeaponType type)
        {
            if (activeWeapon == type) return;
            activeWeapon = type;
            OnStatsChanged?.Invoke();
        }

        public void SelectHeroClass(HeroClassType heroClass)
        {
            selectedClass = heroClass;
            switch (heroClass)
            {
                case HeroClassType.Knight:
                    activeWeapon = WeaponType.Melee;
                    strength = 3; dexterity = 1; vitality = 3; arcana = 1; agility = 1; perception = 1; intelligence = 1;
                    break;
                case HeroClassType.Archer:
                    activeWeapon = WeaponType.Bow;
                    strength = 1; dexterity = 2; vitality = 1; arcana = 1; agility = 3; perception = 3; intelligence = 1;
                    break;
                case HeroClassType.Ninja:
                    activeWeapon = WeaponType.Shuriken;
                    strength = 1; dexterity = 3; vitality = 1; arcana = 2; agility = 3; perception = 2; intelligence = 2;
                    break;
            }
            RefreshSkillBonuses();
            if (InventoryManager.Instance != null)
                InventoryManager.Instance.ApplyClassStarterLoadout(heroClass);
            RecalculateVitals(true);
            OnHeroClassSelected?.Invoke(heroClass);
            OnStatsChanged?.Invoke();
        }

        public void AddSkillPoints(int amount)
        {
            if (amount <= 0) return;
            totalSkillPointsEarned += amount;
            OnStatsChanged?.Invoke();
        }

        private HashSet<string> GetOrCreateUnlockedSet(HeroClassType heroClass)
        {
            if (!_unlockedSkillsPerClass.TryGetValue(heroClass, out var set))
            {
                set = new HashSet<string>();
                _unlockedSkillsPerClass[heroClass] = set;
            }
            return set;
        }

        public int GetSpentSkillPoints(HeroClassType heroClass)
        {
            if (!_unlockedSkillsPerClass.TryGetValue(heroClass, out var set)) return 0;
            int spent = 0;
            foreach (string id in set)
            {
                var def = SkillTreeCatalog.FindNode(heroClass, id);
                spent += def != null ? Mathf.Max(1, def.cost) : 1;
            }
            return spent;
        }

        public bool IsSkillPurchased(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return false;
            return GetOrCreateUnlockedSet(selectedClass).Contains(nodeId);
        }

        public SkillNodeState GetSkillNodeState(SkillNodeDef node)
        {
            if (node == null) return SkillNodeState.Locked;
            if (node.isDormantRoot) return SkillNodeState.DormantRoot;

            var unlocked = GetOrCreateUnlockedSet(selectedClass);
            if (unlocked.Contains(node.id)) return SkillNodeState.Purchased;

            bool parentMet = string.IsNullOrEmpty(node.parentId) || unlocked.Contains(node.parentId);
            bool levelMet = level >= node.requiredLevel;
            bool pointsMet = AvailableSkillPoints >= node.cost;
            return (parentMet && levelMet && pointsMet) ? SkillNodeState.Available : SkillNodeState.Locked;
        }

        public bool CanPurchaseSkill(SkillNodeDef node, out string reason)
        {
            reason = string.Empty;
            if (node == null)
            {
                reason = "Invalid skill node";
                return false;
            }
            if (node.isDormantRoot)
            {
                reason = "Sealed Shadow Root — not yet awakened";
                return false;
            }

            var unlocked = GetOrCreateUnlockedSet(selectedClass);
            if (unlocked.Contains(node.id))
            {
                reason = "Already unlocked";
                return false;
            }
            if (!string.IsNullOrEmpty(node.parentId) && !unlocked.Contains(node.parentId))
            {
                var parent = SkillTreeCatalog.FindNode(selectedClass, node.parentId);
                string parentName = parent != null ? parent.displayName : node.parentId;
                reason = $"Requires {parentName}";
                return false;
            }
            if (level < node.requiredLevel)
            {
                reason = $"Requires Hunter Level {node.requiredLevel}";
                return false;
            }
            if (AvailableSkillPoints < node.cost)
            {
                reason = $"Needs {node.cost} Skill Point(s)";
                return false;
            }
            return true;
        }

        public bool TryPurchaseSkill(string nodeId)
        {
            var node = SkillTreeCatalog.FindNode(selectedClass, nodeId);
            if (!CanPurchaseSkill(node, out _)) return false;

            GetOrCreateUnlockedSet(selectedClass).Add(node.id);
            RefreshSkillBonuses();
            RecalculateVitals(false);
            currentHP = Mathf.Min(maxHP, currentHP + _activeSkillBonuses.flatMaxHp * 0.25f);
            OnStatsChanged?.Invoke();
            return true;
        }

        public void ResetSkillsForCurrentClass()
        {
            var unlocked = GetOrCreateUnlockedSet(selectedClass);
            if (unlocked.Count == 0) return;
            unlocked.Clear();
            RefreshSkillBonuses();
            RecalculateVitals(false);
            OnStatsChanged?.Invoke();
        }

        public void RefreshSkillBonuses()
        {
            _activeSkillBonuses = SkillTreeCatalog.ComputeBonuses(selectedClass, GetOrCreateUnlockedSet(selectedClass));
        }

        public void OnSkillTreeHitFeedback(WeaponType wType, bool isCrit)
        {
            if (SoloLeveling.Combat.EnemyStatusDebuff.IsStatusTickContext) return;

            if (wType == WeaponType.Melee)
            {
                if (_activeSkillBonuses.meleeHitMpRestore > 0f)
                    currentMP = Mathf.Min(maxMP, currentMP + _activeSkillBonuses.meleeHitMpRestore);

                if (_activeSkillBonuses.knightVanguardBanner)
                {
                    _vanguardHitCounter++;
                    if (_vanguardHitCounter % 3 == 0)
                    {
                        _vanguardBannerStacks = Mathf.Min(4, _vanguardBannerStacks + 1);
                    }
                    _vanguardBannerTimer = 5.0f;
                }
                OnStatsChanged?.Invoke();
            }
            else if (wType == WeaponType.Bow)
            {
                if (_activeSkillBonuses.bowHitMpRestore > 0f)
                    currentMP = Mathf.Min(maxMP, currentMP + _activeSkillBonuses.bowHitMpRestore);

                if (isCrit && _activeSkillBonuses.archerDarkBloodLeechCrit && _bloodLeechCdTimer <= 0f)
                {
                    _bloodLeechCdTimer = 1.5f;
                    currentHP = Mathf.Min(maxHP, currentHP + 2f);
                    currentMP = Mathf.Min(maxMP, currentMP + 3f);
                }
                OnStatsChanged?.Invoke();
            }
            else if (wType == WeaponType.Shuriken && isCrit && _activeSkillBonuses.critRestoresShurikenAndMp)
            {
                currentMP = Mathf.Min(maxMP, currentMP + 1.5f);
                var hc = SoloLeveling.Player.HunterController.Instance;
                if (hc != null) hc.RestoreShurikenAmmo(1);
                OnStatsChanged?.Invoke();
            }
        }

        public bool TrySpendMP(float amount)
        {
            if (currentMP < amount) return false;
            currentMP -= amount;
            OnStatsChanged?.Invoke();
            return true;
        }

        public void TakeDamage(float dmg)
        {
            _outOfCombatTimer = 0f;
            var hc = SoloLeveling.Player.HunterController.Instance;
            if (hc != null && hc.TryHandleGuardOrParry(ref dmg))
            {
                OnStatsChanged?.Invoke();
                return;
            }

            float evasionChance = GetEvasionChance();
            if (evasionChance > 0f && UnityEngine.Random.value < evasionChance)
            {
                if (hc != null)
                {
                    SoloLeveling.UI.FloatingTextManager.SpawnText(hc.transform.position + Vector3.up * 2.15f, "MISS!", new Color(0.72f, 0.94f, 1.0f), 24);
                }
                if (SoloLeveling.Audio.ProceduralSFX.Instance != null)
                    SoloLeveling.Audio.ProceduralSFX.Instance.Play("swing", 0.04f);
                return;
            }

            float defense = GetDefense();
            float dmgAfterDefense = Mathf.Max(1f, dmg - defense);
            if (_activeSkillBonuses.evasiveSurvivalBonus > 0f)
            {
                dmgAfterDefense = Mathf.Max(1f, dmgAfterDefense * (1f - _activeSkillBonuses.evasiveSurvivalBonus));
            }
            if (_bulwarkMitigationTimer > 0f)
            {
                dmgAfterDefense = Mathf.Max(1f, dmgAfterDefense * 0.85f);
            }
            if (_activeSkillBonuses.incomingDamageTakenMult > 0f)
            {
                dmgAfterDefense *= (1f + _activeSkillBonuses.incomingDamageTakenMult);
            }
            float finalDmg = dmgAfterDefense;
            if (!infiniteHealthForTesting)
            {
                currentHP -= finalDmg;
            }
            else
            {
                currentHP = maxHP;
            }

            if (hc != null)
            {
                if (hc.rigAnimator != null) hc.rigAnimator.TriggerHitRecoil(0.30f);
                SoloLeveling.Visuals.CombatVFX.SpawnBloodSplatter(hc.transform.position + Vector3.up * 1.15f, 20);
                string dmgLabel = infiniteHealthForTesting ? $"-{finalDmg:F0} (INF HP)" : $"-{finalDmg:F0} HP";
                SoloLeveling.UI.FloatingTextManager.SpawnText(hc.transform.position + Vector3.up * 2.05f, dmgLabel, new Color(1f, 0.26f, 0.22f), 25);
            }
            if (SoloLeveling.Audio.ProceduralSFX.Instance != null)
                SoloLeveling.Audio.ProceduralSFX.Instance.Play("hit", 0.04f);
            if (SoloLeveling.Player.ThirdPersonCamera.Instance != null)
                SoloLeveling.Player.ThirdPersonCamera.Instance.TriggerShake(0.11f, 0.16f);

            OnPlayerDamaged?.Invoke(finalDmg);

            if (infiniteHealthForTesting)
            {
                OnStatsChanged?.Invoke();
                return;
            }

            if (currentHP <= 0f)
            {
                if (_activeSkillBonuses.hasSecondWind && _secondWindCdTimer <= 0f)
                {
                    _secondWindCdTimer = 60f;
                    currentHP = Mathf.Max(1f, maxHP * Mathf.Clamp(_activeSkillBonuses.secondWindHealPct, 0.25f, 0.50f));
                    currentMP = Mathf.Min(maxMP, currentMP + maxMP * 0.25f);
                    if (hc != null)
                    {
                        SoloLeveling.Visuals.CombatVFX.SpawnShockwaveRing(hc.transform.position, new Color(0.58f, 0.20f, 0.90f), 7.5f, 0.36f);
                        SoloLeveling.Visuals.CombatVFX.SpawnShadowSmokeBurst(hc.transform.position, 44);
                        SoloLeveling.UI.FloatingTextManager.SpawnText(hc.transform.position + Vector3.up * 2.35f, "SECOND WIND!", new Color(0.78f, 0.42f, 1.0f), 28);
                    }
                    NotifySystem("MONARCH'S SECOND WIND TRIGGERED  (60s COOLDOWN)");
                    OnStatsChanged?.Invoke();
                    return;
                }

                // Defeat penalty: lose 20% of current level XP progress and respawn inside Castle Courtyard!
                currentXP = Mathf.Max(0f, currentXP - xpToNextLevel * 0.20f);
                currentHP = maxHP;
                currentMP = maxMP;
                InventoryManager.Instance?.RestoreFlaskCharges(99, fillMax: true);
                OnPlayerRespawned?.Invoke();
                NotifySystem("YOU WERE DEFEATED  —  RETURNED TO CASTLE COURTYARD");
            }
            OnStatsChanged?.Invoke();
        }

        public float ProcessDarkRootOutgoingHit(float incomingDmg, float targetHpRatio, bool isCrit, WeaponType weapon, out float staggerMult)
        {
            float weaponStagger = weapon == WeaponType.Melee
                ? _activeSkillBonuses.meleeStaggerBonus
                : (weapon == WeaponType.Bow ? _activeSkillBonuses.arrowStaggerBonus : 0f);
            staggerMult = 1f + weaponStagger + (IsDarkSkillContext ? _activeSkillBonuses.darkOverloadStaggerBonus : 0f);

            if (SoloLeveling.Combat.EnemyStatusDebuff.IsStatusTickContext)
            {
                return incomingDmg;
            }

            if (weapon == WeaponType.Shuriken && isCrit && _activeSkillBonuses.abyssalCritBonusDamage > 0f)
            {
                incomingDmg *= (1f + _activeSkillBonuses.abyssalCritBonusDamage);
                staggerMult += _activeSkillBonuses.darkOverloadStaggerBonus;
            }

            if (_activeSkillBonuses.executeHpThreshold > 0f && targetHpRatio > 0f && targetHpRatio <= _activeSkillBonuses.executeHpThreshold)
            {
                incomingDmg *= (1f + _activeSkillBonuses.executeBonusDamage);
            }

            float totalLifestealPct = _activeSkillBonuses.lifestealPercent + _equipBonuses.lifestealPercent;
            if (totalLifestealPct > 0f && currentHP < maxHP)
            {
                float cap = _activeSkillBonuses.lifestealMaxPerHit > 0f ? _activeSkillBonuses.lifestealMaxPerHit : 8f;
                float pct = totalLifestealPct + (IsDarkSkillContext ? _activeSkillBonuses.lifestealChargedBonus : 0f);
                float heal = Mathf.Min(cap, incomingDmg * pct);
                if (heal > 0.05f)
                {
                    currentHP = Mathf.Min(maxHP, currentHP + heal);
                    OnStatsChanged?.Invoke();
                }
            }

            return incomingDmg;
        }

        public void NotifyDarkRootKillHarvest(Vector3 deathPos)
        {
            if (_activeSkillBonuses.onKillRestoreMpPct > 0f)
            {
                currentMP = Mathf.Min(maxMP, currentMP + maxMP * _activeSkillBonuses.onKillRestoreMpPct);
            }
            if (_activeSkillBonuses.onKillRestoreHpPct > 0f)
            {
                currentHP = Mathf.Min(maxHP, currentHP + maxHP * _activeSkillBonuses.onKillRestoreHpPct);
            }
            if (_activeSkillBonuses.onKillMoveSpeedBonus > 0f && _activeSkillBonuses.onKillMoveSpeedDuration > 0f)
            {
                _onKillSpeedTimer = _activeSkillBonuses.onKillMoveSpeedDuration;
            }
            if (_activeSkillBonuses.executeBonusDamage > 0f)
            {
                SoloLeveling.Visuals.CombatVFX.SpawnShadowSmokeBurst(deathPos, 28);
            }
            if (_activeSkillBonuses.archerShadowKillExplosionRatio > 0f && selectedClass == HeroClassType.Archer)
            {
                SoloLeveling.Visuals.CombatVFX.SpawnShadowSmokeBurst(deathPos, 36);
                SoloLeveling.Visuals.CombatVFX.SpawnShockwaveRing(deathPos, new Color(0.62f, 0.22f, 0.92f), 5.6f, 0.28f);
                float trapDmg = GetBowDamage() * _activeSkillBonuses.archerShadowKillExplosionRatio;
                Collider[] trapHits = Physics.OverlapSphere(deathPos + Vector3.up * 0.8f, 3.2f);
                var seen = new HashSet<SoloLeveling.Combat.IDamageable>();
                for (int i = 0; i < trapHits.Length; i++)
                {
                    if (trapHits[i].CompareTag("Player")) continue;
                    var t = trapHits[i].GetComponentInParent<SoloLeveling.Combat.IDamageable>();
                    if (t != null && seen.Add(t))
                    {
                        t.TakeHit(trapDmg, false, deathPos + Vector3.up * 0.9f, WeaponType.Bow);
                    }
                }
            }
            var hc = SoloLeveling.Player.HunterController.Instance;
            if (hc != null)
            {
                hc.OnDarkRootKillHarvest(_activeSkillBonuses);
            }
            InventoryManager.Instance?.RestoreFlaskCharges(1);
            OnStatsChanged?.Invoke();
        }

        public void NotifySystem(string message)
        {
            OnSystemMessage?.Invoke(message);
        }

        public void NotifyStatsChanged()
        {
            OnStatsChanged?.Invoke();
        }
    }
}
