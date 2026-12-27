using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SoloLeveling.World
{
    /// <summary>
    /// Progressive monster spawner for Zone 1 ("Câmpie cu dealuri și fulgere").
    /// Spawns multiple Dreadfang Boars per level tier (1–5):
    ///   - Level 1–2 near the winding-path entrance & lower meadows,
    ///   - Level 3–4 across the central plains and side hills,
    ///   - Level 5 Alphas atop the highest hill in the back of Zone 1,
    /// with configurable respawn timer and mid-range distance check so boars never respawn
    /// right next to the player (nor unreasonably far away).
    /// </summary>
    public class ZoneEnemySpawner : MonoBehaviour
    {
        public static bool SuppressSpawnsForWitchDuel { get; set; }
        public static bool SuppressSpawnsForBossDuel { get; set; }
        public static bool IsSpawningSuppressed => SuppressSpawnsForWitchDuel || SuppressSpawnsForBossDuel;

        private static readonly HashSet<MonoBehaviour> ActiveEngagedZoneEnemies = new HashSet<MonoBehaviour>();
        public const int MaxSimultaneousPassiveAggro = 3;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticSuppression()
        {
            SuppressSpawnsForWitchDuel = false;
            SuppressSpawnsForBossDuel = false;
            ActiveEngagedZoneEnemies.Clear();
        }

        public static void SetEnemyCombatEngaged(MonoBehaviour enemy, bool engaged)
        {
            if (enemy == null) return;
            if (engaged) ActiveEngagedZoneEnemies.Add(enemy);
            else ActiveEngagedZoneEnemies.Remove(enemy);
        }

        public static bool CanPassiveAggroEngage(MonoBehaviour enemy)
        {
            if (enemy == null) return false;
            if (ActiveEngagedZoneEnemies.Contains(enemy)) return true;
            ActiveEngagedZoneEnemies.RemoveWhere(e => e == null || !e.gameObject.activeInHierarchy);
            return ActiveEngagedZoneEnemies.Count < MaxSimultaneousPassiveAggro;
        }

        [Serializable]
        public class BoarSpawnSlot
        {
            public string slotLabel = "Boar Slot";
            [Range(1, 5)] public int boarLevel = 1;
            public string customDisplayName = "";
            public Transform spawnAnchor;
            public Vector3 fallbackWorldPos;

            [NonSerialized] public BoarHealthAndXP activeBoar;
            [NonSerialized] public bool isWaitingRespawn;
        }

        [Header("Boar Prefab & Respawn Settings")]
        public GameObject boarPrefab;
        public bool spawnOnStart = true;
        public bool enableRespawn = true;
        [Min(2f)] public float respawnDelaySeconds = 36.0f;

        [Header("Respawn Distance From Player (Never Too Close, Never Too Far)")]
        [Tooltip("Minimum horizontal distance from the player before a cleared slot is allowed to respawn at its anchor.")]
        [Min(8f)] public float minRespawnDistanceFromPlayer = 34.0f;
        [Tooltip("Maximum preferred horizontal distance from the player when relocating a close respawn.")]
        [Min(14f)] public float maxRespawnDistanceFromPlayer = 56.0f;

        [Header("Level 1–5 Scaling Parameters")]
        public float level1Scale = 0.95f;
        public float level5Scale = 1.22f;
        public float baseMaxHealth = 70f;
        public float healthPerLevel = 42f;
        public float baseAttackDamage = 6.2f;
        public float damagePerLevel = 2.35f;
        public int baseXpReward = 50;
        public int xpRewardPerLevel = 38;

        [Header("Progressive Spawn Slots (Lv. 1–2 Entrance -> Lv. 3–4 Plains/Hills -> Lv. 5 Summit)")]
        public List<BoarSpawnSlot> spawnSlots = new List<BoarSpawnSlot>();

        [Header("Wild Rabbit Ambush Spawns (Alongside Boars in Zone 1)")]
        public GameObject rabbitPrefab;
        public List<BoarSpawnSlot> rabbitSpawnSlots = new List<BoarSpawnSlot>();

        [Header("Zone 1 Boss (Disabled by default — spawned via future event/trigger)")]
        public GameObject bossPrefab;
        public bool spawnBossOnStart = false;
        public Transform bossSpawnAnchor;
        public Vector3 bossFallbackWorldPos = new Vector3(136.0f, 20.4f, -252.0f);
        [Min(10f)] public float bossRespawnDelaySeconds = 45.0f;

        private Transform _spawnedBoarsContainer;
        private Transform _spawnedRabbitsContainer;
        private BoarHealthAndXP _activeBoss;
        private bool _bossWaitingRespawn;
        private Transform _player;
        private float _watchTimer;

        private void Start()
        {
            var existingContainer = transform.Find("Spawned_Zone1_Boars");
            if (existingContainer != null)
            {
                _spawnedBoarsContainer = existingContainer;
            }
            else
            {
                var go = new GameObject("Spawned_Zone1_Boars");
                go.transform.SetParent(transform, false);
                _spawnedBoarsContainer = go.transform;
            }

            var existingRabbitContainer = transform.Find("Spawned_Zone1_Rabbits");
            if (existingRabbitContainer != null)
            {
                _spawnedRabbitsContainer = existingRabbitContainer;
            }
            else
            {
                var rGo = new GameObject("Spawned_Zone1_Rabbits");
                rGo.transform.SetParent(transform, false);
                _spawnedRabbitsContainer = rGo.transform;
            }

            EnsureDefaultRabbitSlotsIfEmpty();
            RefreshPlayerRef();

            if (spawnOnStart)
            {
                SpawnAllSlots();
            }
        }

        private void Update()
        {
            if (!enableRespawn || IsSpawningSuppressed) return;

            _watchTimer += Time.deltaTime;
            if (_watchTimer < 2.5f) return;
            _watchTimer = 0f;

            // Safety net: if any boar was destroyed externally without firing OnBoarDied, queue its respawn
            for (int i = 0; i < spawnSlots.Count; i++)
            {
                BoarSpawnSlot slot = spawnSlots[i];
                if (!slot.isWaitingRespawn && (slot.activeBoar == null || slot.activeBoar.IsDead))
                {
                    if (slot.activeBoar == null)
                    {
                        slot.isWaitingRespawn = true;
                        StartCoroutine(RespawnSlotRoutine(i, respawnDelaySeconds));
                    }
                }
            }

            for (int i = 0; i < rabbitSpawnSlots.Count; i++)
            {
                BoarSpawnSlot rSlot = rabbitSpawnSlots[i];
                if (!rSlot.isWaitingRespawn && rSlot.activeBoar == null)
                {
                    rSlot.isWaitingRespawn = true;
                    StartCoroutine(RespawnRabbitSlotRoutine(i, respawnDelaySeconds));
                }
            }

            if (spawnBossOnStart && bossPrefab != null && !_bossWaitingRespawn && _activeBoss == null)
            {
                _bossWaitingRespawn = true;
                StartCoroutine(RespawnBossRoutine(bossRespawnDelaySeconds));
            }
        }

        private void RefreshPlayerRef()
        {
            if (_player != null) return;
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }

        public void SpawnAllSlots()
        {
            if (boarPrefab == null)
            {
                Debug.LogWarning("[ZoneEnemySpawner] boarPrefab is not assigned on " + name);
            }
            else
            {
                for (int i = 0; i < spawnSlots.Count; i++)
                {
                    if (spawnSlots[i].activeBoar == null && !spawnSlots[i].isWaitingRespawn)
                    {
                        SpawnSingleSlot(i, isRespawn: false);
                    }
                }
            }

            if (rabbitPrefab != null)
            {
                for (int i = 0; i < rabbitSpawnSlots.Count; i++)
                {
                    if (rabbitSpawnSlots[i].activeBoar == null && !rabbitSpawnSlots[i].isWaitingRespawn)
                    {
                        SpawnSingleRabbitSlot(i, isRespawn: false);
                    }
                }
            }

            if (spawnBossOnStart && bossPrefab != null && _activeBoss == null && !_bossWaitingRespawn)
            {
                SpawnBoss();
            }
        }

        private void SpawnSingleSlot(int slotIndex, bool isRespawn)
        {
            if (slotIndex < 0 || slotIndex >= spawnSlots.Count || boarPrefab == null) return;

            RefreshPlayerRef();
            BoarSpawnSlot slot = spawnSlots[slotIndex];
            Vector3 anchorPos = slot.spawnAnchor != null ? slot.spawnAnchor.position : slot.fallbackWorldPos;
            Vector3 spawnPos = isRespawn ? PickRespawnPosition(anchorPos, slotIndex) : anchorPos;
            spawnPos.y = SampleSpawnGroundY(spawnPos.x, spawnPos.z);

            Quaternion rot = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            if (!isRespawn && slot.spawnAnchor != null)
            {
                rot = Quaternion.Euler(0f, slot.spawnAnchor.eulerAngles.y, 0f);
            }
            else if (_player != null)
            {
                Vector3 toP = _player.position - spawnPos;
                toP.y = 0f;
                if (toP.sqrMagnitude > 0.1f)
                    rot = Quaternion.LookRotation(toP.normalized);
            }

            GameObject inst = Instantiate(boarPrefab, spawnPos, rot, _spawnedBoarsContainer);
            var cfg = SoloLeveling.Core.GameBalanceConfig.Instance;
            int worldTier = SoloLeveling.Core.HunterStats.Instance != null ? SoloLeveling.Core.HunterStats.Instance.worldTier : 1;
            int baseSlotLvl = Mathf.Clamp(slot.boarLevel, 1, 5);
            bool isAlphaElite = baseSlotLvl >= 5;
            int scaledLvl = cfg.ResolveWorldScaledEnemyLevel(baseSlotLvl, worldTier);

            var boarAi = inst.GetComponent<DreadfangBoarEnemy>();
            var boarHealth = inst.GetComponent<BoarHealthAndXP>();

            if (boarAi != null)
            {
                boarAi.ConfigureLevel(
                    scaledLvl,
                    slot.customDisplayName,
                    level1Scale,
                    level5Scale,
                    baseMaxHealth,
                    healthPerLevel,
                    baseAttackDamage,
                    damagePerLevel,
                    baseXpReward,
                    xpRewardPerLevel,
                    forceElite: isAlphaElite);
            }
            else if (boarHealth != null)
            {
                var cat = isAlphaElite ? SoloLeveling.Core.EnemyRankCategory.Elite : SoloLeveling.Core.EnemyRankCategory.Normal;
                float tScale = Mathf.Clamp01((scaledLvl - 1f) / 12f);
                inst.transform.localScale = Vector3.one * Mathf.Lerp(level1Scale, level5Scale, tScale) * (isAlphaElite ? 1.12f : 1f);
                boarHealth.enemyLevel = scaledLvl;
                boarHealth.enemyArmor = cfg.GetEnemyArmor(scaledLvl, cat);
                boarHealth.rankCategory = cat;
                boarHealth.maxHealth = cfg.GetEnemyMaxHp(scaledLvl, cat);
                boarHealth.currentHealth = boarHealth.maxHealth;
                boarHealth.totalXpReward = cfg.GetEnemyXpReward(scaledLvl, cat);
                boarHealth.essenceReward = cfg.GetEnemyEssenceReward(scaledLvl, cat);
                boarHealth.rankLabel = isAlphaElite ? $"[LV.{scaledLvl} · ELITE]" : $"[LV.{scaledLvl}]";
                if (!string.IsNullOrEmpty(slot.customDisplayName))
                    boarHealth.boarDisplayName = slot.customDisplayName;
                boarHealth.UpdateWoundVisuals();
            }

            string disp = boarHealth != null ? boarHealth.boarDisplayName : "Dreadfang Boar";
            inst.name = $"[Lv.{scaledLvl}{(isAlphaElite ? " ELITE" : "")}] {disp}";

            slot.activeBoar = boarHealth;
            slot.isWaitingRespawn = false;

            if (boarHealth != null)
            {
                int capturedIdx = slotIndex;
                boarHealth.OnBoarDied += _ => HandleSlotBoarDied(capturedIdx);
            }
        }

        private Vector3 PickRespawnPosition(Vector3 anchorPos, int selfSlotIndex)
        {
            // Keep each level tier anchored to its own territory instead of relocating enemies near the player.
            Vector3 jittered = ClampToZone1Playable(anchorPos + new Vector3(
                UnityEngine.Random.Range(-1.8f, 1.8f),
                0f,
                UnityEngine.Random.Range(-1.8f, 1.8f)));
            return IsWalkableSlope(jittered.x, jittered.z) ? jittered : ClampToZone1Playable(anchorPos);
        }

        private bool IsPlayerTooCloseToAnchor(Vector3 anchorPos)
        {
            RefreshPlayerRef();
            if (_player == null) return false;
            float minD = Mathf.Max(14f, minRespawnDistanceFromPlayer);
            float distXZ = Vector2.Distance(
                new Vector2(anchorPos.x, anchorPos.z),
                new Vector2(_player.position.x, _player.position.z));
            return distXZ < minD;
        }

        private static Vector3 ClampToZone1Playable(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, 42.0f, 196.0f);
            pos.z = Mathf.Clamp(pos.z, -298.0f, -150.0f);
            return pos;
        }

        private static bool IsWalkableSlope(float x, float z)
        {
            const float eps = 0.75f;
            float hL = WorldHeightField.GetHeight(x - eps, z);
            float hR = WorldHeightField.GetHeight(x + eps, z);
            float hD = WorldHeightField.GetHeight(x, z - eps);
            float hU = WorldHeightField.GetHeight(x, z + eps);
            Vector3 nrm = new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
            return nrm.y >= 0.80f;
        }

        private bool IsNearActiveBoar(Vector3 pos, int skipIdx, float minSeparation)
        {
            float minSq = minSeparation * minSeparation;
            for (int i = 0; i < spawnSlots.Count; i++)
            {
                if (i == skipIdx) continue;
                BoarHealthAndXP b = spawnSlots[i].activeBoar;
                if (b == null || b.IsDead) continue;
                Vector3 bp = b.transform.position;
                float dx = bp.x - pos.x;
                float dz = bp.z - pos.z;
                if (dx * dx + dz * dz < minSq) return true;
            }
            return false;
        }

        private void HandleSlotBoarDied(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= spawnSlots.Count) return;
            BoarSpawnSlot slot = spawnSlots[slotIndex];
            slot.activeBoar = null;

            if (enableRespawn && isActiveAndEnabled && !slot.isWaitingRespawn)
            {
                slot.isWaitingRespawn = true;
                StartCoroutine(RespawnSlotRoutine(slotIndex, respawnDelaySeconds));
            }
        }

        private IEnumerator RespawnSlotRoutine(int slotIndex, float delay)
        {
            yield return new WaitForSeconds(Mathf.Max(2f, delay));
            while (IsSpawningSuppressed) yield return null;
            if (slotIndex < 0 || slotIndex >= spawnSlots.Count) yield break;

            BoarSpawnSlot slot = spawnSlots[slotIndex];
            Vector3 anchorPos = slot.spawnAnchor != null ? slot.spawnAnchor.position : slot.fallbackWorldPos;
            while (enableRespawn && (IsSpawningSuppressed || IsPlayerTooCloseToAnchor(anchorPos)))
            {
                yield return new WaitForSeconds(6.0f);
            }

            if (slotIndex < 0 || slotIndex >= spawnSlots.Count) yield break;
            spawnSlots[slotIndex].isWaitingRespawn = false;
            if (enableRespawn)
            {
                SpawnSingleSlot(slotIndex, isRespawn: true);
            }
        }

        private void EnsureDefaultRabbitSlotsIfEmpty()
        {
            if (rabbitSpawnSlots.Count > 0 || spawnSlots.Count == 0) return;

            // Scatter hidden wild rabbits alongside the Zone 1 Boar slots (every 2nd boar slot)
            for (int i = 0; i < spawnSlots.Count; i += 2)
            {
                BoarSpawnSlot bSlot = spawnSlots[i];
                Vector3 basePos = bSlot.spawnAnchor != null ? bSlot.spawnAnchor.position : bSlot.fallbackWorldPos;
                float angle = (i * 1.37f) % (Mathf.PI * 2f);
                Vector3 offset = new Vector3(Mathf.Cos(angle) * 5.2f, 0f, Mathf.Sin(angle) * 5.2f);
                Vector3 pos = ClampToZone1Playable(basePos + offset);
                pos.y = SampleSpawnGroundY(pos.x, pos.z);

                rabbitSpawnSlots.Add(new BoarSpawnSlot
                {
                    slotLabel = $"Rabbit_Ambush_{rabbitSpawnSlots.Count + 1} (Lv.{bSlot.boarLevel})",
                    boarLevel = bSlot.boarLevel,
                    customDisplayName = "",
                    fallbackWorldPos = pos
                });
            }
        }

        private void SpawnSingleRabbitSlot(int slotIndex, bool isRespawn)
        {
            if (slotIndex < 0 || slotIndex >= rabbitSpawnSlots.Count || rabbitPrefab == null) return;

            RefreshPlayerRef();
            BoarSpawnSlot slot = rabbitSpawnSlots[slotIndex];
            Vector3 anchorPos = slot.spawnAnchor != null ? slot.spawnAnchor.position : slot.fallbackWorldPos;
            Vector3 spawnPos = isRespawn ? PickRespawnPosition(anchorPos, -1) : anchorPos;
            spawnPos.y = SampleSpawnGroundY(spawnPos.x, spawnPos.z);

            Quaternion rot = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            GameObject inst = Instantiate(rabbitPrefab, spawnPos, rot, _spawnedRabbitsContainer);
            var cfg = SoloLeveling.Core.GameBalanceConfig.Instance;
            int worldTier = SoloLeveling.Core.HunterStats.Instance != null ? SoloLeveling.Core.HunterStats.Instance.worldTier : 1;
            int scaledLvl = cfg.ResolveWorldScaledEnemyLevel(Mathf.Clamp(slot.boarLevel, 1, 5), worldTier);

            var rabbitAi = inst.GetComponent<WildRabbitEnemy>();
            var rabbitHealth = inst.GetComponent<BoarHealthAndXP>();

            if (rabbitAi != null)
                rabbitAi.ConfigureLevel(scaledLvl, slot.customDisplayName);

            string disp = rabbitHealth != null ? rabbitHealth.boarDisplayName : "Wild Storm Rabbit";
            inst.name = $"[Lv.{scaledLvl}] {disp}";

            slot.activeBoar = rabbitHealth;
            slot.isWaitingRespawn = false;

            if (rabbitHealth != null)
            {
                int capturedIdx = slotIndex;
                rabbitHealth.OnBoarDied += _ => HandleSlotRabbitDied(capturedIdx);
            }
        }

        private void HandleSlotRabbitDied(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= rabbitSpawnSlots.Count) return;
            BoarSpawnSlot slot = rabbitSpawnSlots[slotIndex];
            slot.activeBoar = null;

            if (enableRespawn && isActiveAndEnabled && !slot.isWaitingRespawn)
            {
                slot.isWaitingRespawn = true;
                StartCoroutine(RespawnRabbitSlotRoutine(slotIndex, respawnDelaySeconds));
            }
        }

        private IEnumerator RespawnRabbitSlotRoutine(int slotIndex, float delay)
        {
            yield return new WaitForSeconds(Mathf.Max(2f, delay));
            while (IsSpawningSuppressed) yield return null;
            if (slotIndex < 0 || slotIndex >= rabbitSpawnSlots.Count) yield break;

            BoarSpawnSlot rSlot = rabbitSpawnSlots[slotIndex];
            Vector3 anchorPos = rSlot.spawnAnchor != null ? rSlot.spawnAnchor.position : rSlot.fallbackWorldPos;
            while (enableRespawn && (IsSpawningSuppressed || IsPlayerTooCloseToAnchor(anchorPos)))
            {
                yield return new WaitForSeconds(6.0f);
            }

            if (slotIndex < 0 || slotIndex >= rabbitSpawnSlots.Count) yield break;
            rabbitSpawnSlots[slotIndex].isWaitingRespawn = false;
            if (enableRespawn)
            {
                SpawnSingleRabbitSlot(slotIndex, isRespawn: true);
            }
        }

        private void SpawnBoss()
        {
            if (bossPrefab == null) return;
            Vector3 pos = bossSpawnAnchor != null ? bossSpawnAnchor.position : bossFallbackWorldPos;
            pos.y = SampleSpawnGroundY(pos.x, pos.z);
            Quaternion rot = bossSpawnAnchor != null
                ? Quaternion.Euler(0f, bossSpawnAnchor.eulerAngles.y, 0f)
                : Quaternion.Euler(0f, 190f, 0f);

            GameObject inst = Instantiate(bossPrefab, pos, rot, _spawnedBoarsContainer);
            inst.name = "[BOSS] Gorgoroth, Stormtusk Monarch";
            _activeBoss = inst.GetComponent<BoarHealthAndXP>();
            _bossWaitingRespawn = false;

            if (_activeBoss != null)
            {
                _activeBoss.OnBoarDied += _ => HandleBossDied();
            }
        }

        private void HandleBossDied()
        {
            _activeBoss = null;
            if (enableRespawn && isActiveAndEnabled && !_bossWaitingRespawn)
            {
                _bossWaitingRespawn = true;
                StartCoroutine(RespawnBossRoutine(bossRespawnDelaySeconds));
            }
        }

        private IEnumerator RespawnBossRoutine(float delay)
        {
            yield return new WaitForSeconds(Mathf.Max(5f, delay));
            while (IsSpawningSuppressed) yield return null;
            _bossWaitingRespawn = false;
            if (enableRespawn && _activeBoss == null)
            {
                SpawnBoss();
            }
        }

        private static float SampleSpawnGroundY(float x, float z)
        {
            if (Physics.Raycast(new Vector3(x, 80f, z), Vector3.down, out RaycastHit hit, 140f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<BoarHealthAndXP>() == null)
                    return hit.point.y;
            }
            return WorldHeightField.GetHeight(x, z);
        }

        private void OnDrawGizmos()
        {
            if (spawnSlots != null)
            {
                for (int i = 0; i < spawnSlots.Count; i++)
                {
                    BoarSpawnSlot slot = spawnSlots[i];
                    if (slot == null) continue;
                    Vector3 pos = slot.spawnAnchor != null ? slot.spawnAnchor.position : slot.fallbackWorldPos;

                    Gizmos.color = slot.boarLevel >= 5 ? new Color(1f, 0.25f, 0.25f, 0.85f)
                                 : slot.boarLevel >= 3 ? new Color(1f, 0.76f, 0.22f, 0.85f)
                                 : new Color(0.35f, 0.95f, 0.45f, 0.85f);
                    Gizmos.DrawSphere(pos + Vector3.up * 0.7f, 0.55f);
                    Gizmos.DrawWireSphere(pos, 3.4f);
                }
            }

            if (rabbitSpawnSlots != null)
            {
                Gizmos.color = new Color(0.25f, 0.90f, 1.0f, 0.85f);
                for (int i = 0; i < rabbitSpawnSlots.Count; i++)
                {
                    BoarSpawnSlot rSlot = rabbitSpawnSlots[i];
                    if (rSlot == null) continue;
                    Vector3 pos = rSlot.spawnAnchor != null ? rSlot.spawnAnchor.position : rSlot.fallbackWorldPos;
                    Gizmos.DrawSphere(pos + Vector3.up * 0.35f, 0.35f);
                    Gizmos.DrawWireSphere(pos, 9.5f);
                }
            }

            if (spawnBossOnStart && bossPrefab != null)
            {
                Vector3 bPos = bossSpawnAnchor != null ? bossSpawnAnchor.position : bossFallbackWorldPos;
                Gizmos.color = new Color(0.95f, 0.12f, 0.35f, 0.92f);
                Gizmos.DrawSphere(bPos + Vector3.up * 1.8f, 1.25f);
                Gizmos.DrawWireSphere(bPos, 10.0f);
            }
        }
    }
}
