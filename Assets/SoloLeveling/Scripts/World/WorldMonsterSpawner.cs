using System.Collections;
using System.Collections.Generic;
using SoloLeveling.Core;
using SoloLeveling.Visuals;
using UnityEngine;

namespace SoloLeveling.World
{
    public class WorldMonsterSpawner : MonoBehaviour
    {
        public static bool SuppressSpawnsForWitchDuel { get; set; }
        public static bool SuppressSpawnsForBossDuel { get; set; }
        public static bool IsSpawningSuppressed => SuppressSpawnsForWitchDuel || SuppressSpawnsForBossDuel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticSuppression()
        {
            SuppressSpawnsForWitchDuel = false;
            SuppressSpawnsForBossDuel = false;
        }

        [Header("Blender FBX Knight, Boar, Rabbit & Weapon Prefabs")]
        public GameObject enemyHornedKnightPrefab;
        public GameObject dreadfangBoarPrefab;
        public GameObject wildRabbitPrefab;
        public GameObject weaponWarAxePrefab;
        public GameObject weaponHeavyMaulPrefab;

        [Header("Fallback Procedural Materials")]
        public Material silverSteelMat;
        public Material darkIronMat;
        public Material goldTrimMat;
        public Material crimsonClothMat;
        public Material darkWarCapeMat;
        public Material leatherMat;
        public Material woodMat;
        public Material redEmberMat;

        private struct ClearingState
        {
            public string id;
            public string rankLabel;
            public Vector3 center;
            public float radius;
            public int tierIndex; // 0 = E-D, 1 = C-B, 2 = A-S Boss
            public List<MonsterEnemy> alive;
            public List<BoarHealthAndXP> aliveBoars;
            public bool respawning;
        }

        private readonly List<ClearingState> _clearings = new List<ClearingState>();

        private void Start()
        {
            // Exact Unity coordinates matching world_layout.json monster_clearings
            RegisterClearing("Clearing_01_Outskirts_Ruins", "[E-D RANK]", new Vector3(35f, 0f, 46f), 9.2f, 0);
            RegisterClearing("Clearing_02_Ancient_Shrine", "[C-B RANK]", new Vector3(-39f, 0f, 39f), 9.5f, 1);
            RegisterClearing("Clearing_03_Monarch_Grove", "[A-S RANK]", new Vector3(-42f, 0f, -41f), 10.0f, 2);

            for (int i = 0; i < _clearings.Count; i++)
            {
                SpawnClearingCamp(i);
            }
        }

        private void RegisterClearing(string id, string rank, Vector3 approxPos, float radius, int tierIdx)
        {
            approxPos.y = WorldHeightField.GetHeight(approxPos.x, approxPos.z);
            _clearings.Add(new ClearingState
            {
                id = id,
                rankLabel = rank,
                center = approxPos,
                radius = radius,
                tierIndex = tierIdx,
                alive = new List<MonsterEnemy>(),
                aliveBoars = new List<BoarHealthAndXP>(),
                respawning = false,
            });
        }

        private void SpawnClearingCamp(int idx)
        {
            ClearingState cl = _clearings[idx];
            cl.alive.Clear();
            cl.aliveBoars.Clear();
            var cfg = GameBalanceConfig.Instance;
            int worldTier = HunterStats.Instance != null ? HunterStats.Instance.worldTier : 1;

            if (cl.tierIndex == 0)
            {
                // Clearing 1 (Outskirts Ruins): Base Lv.1-2 Normal mobs + Swarm Rabbits (scales +4 lvls per World Tier)
                int l1 = cfg.ResolveWorldScaledEnemyLevel(1, worldTier);
                int l2 = cfg.ResolveWorldScaledEnemyLevel(2, worldTier);
                SpawnBoar(idx, "Dreadfang Boar", l1, false, cl.center + new Vector3(-2.8f, 0f, 1.5f), 1.0f);
                SpawnBoar(idx, "Razorback Dreadfang", l2, false, cl.center + new Vector3(0.4f, 0f, 3.0f), 1.08f);
                SpawnEnemy(idx, "Horned Pillager", "HEAVY MAUL   5.80 kg", $"[LV.{l2} · RAIDER]", cl.center + new Vector3(2.8f, 0f, -1.6f), l2, EnemyRankCategory.Normal, true, 1.00f);
                SpawnRabbit(idx, l1, cl.center + new Vector3(-4.5f, 0f, -2.5f));
                SpawnRabbit(idx, l1, cl.center + new Vector3(4.0f, 0f, 2.2f));
                SpawnRabbit(idx, l2, cl.center + new Vector3(-1.0f, 0f, -4.6f));
            }
            else if (cl.tierIndex == 1)
            {
                // Clearing 2 (Ancient Shrine): Base Lv.4 Normal + Lv.5 Elites (scales +4 lvls per World Tier)
                int l4 = cfg.ResolveWorldScaledEnemyLevel(4, worldTier);
                int l5 = cfg.ResolveWorldScaledEnemyLevel(5, worldTier);
                SpawnBoar(idx, "Alpha Dreadfang Boar", l4, true, cl.center + new Vector3(0.2f, 0f, -3.2f), 1.16f);
                SpawnEnemy(idx, "Shrine Executioner", "WAR AXE   6.20 kg", $"[LV.{l4} · GUARD]", cl.center + new Vector3(-2.8f, 0f, -1.2f), l4, EnemyRankCategory.Normal, false, 1.03f);
                SpawnEnemy(idx, "Black-Iron Crusher", "HEAVY MAUL   6.80 kg", $"[LV.{l5} · ELITE]", cl.center + new Vector3(2.6f, 0f, 1.8f), l5, EnemyRankCategory.Elite, true, 1.10f);
                SpawnRabbit(idx, cfg.ResolveWorldScaledEnemyLevel(3, worldTier), cl.center + new Vector3(4.2f, 0f, -2.4f));
                SpawnRabbit(idx, l4, cl.center + new Vector3(-4.0f, 0f, 3.0f));
            }
            else
            {
                // Clearing 3 (Monarch Grove): Elite Dreadguard + Full Boss Horned Sovereign!
                int lGuard = cfg.ResolveWorldScaledEnemyLevel(6, worldTier);
                int lBoss = cfg.ResolveWorldScaledEnemyLevel(7, worldTier);
                SpawnEnemy(idx, "Grove Dreadguard", "WAR AXE   6.40 kg", $"[LV.{lGuard} · ELITE]", cl.center + new Vector3(-3.4f, 0f, 2.0f), lGuard, EnemyRankCategory.Elite, false, 1.08f);
                SpawnEnemy(idx, $"The Horned Sovereign (T{worldTier})", "DOOM MAUL   8.40 kg", $"[LV.{lBoss} · BOSS]", cl.center + new Vector3(0.8f, 0f, -0.6f), lBoss, EnemyRankCategory.Boss, true, 1.28f);
            }

            _clearings[idx] = cl;
        }

        private void SpawnBoar(
            int clearingIdx,
            string title,
            int level,
            bool isElite,
            Vector3 pos,
            float scaleMul)
        {
            if (dreadfangBoarPrefab == null) return;

            pos = WorldHeightField.ClampEnemyPosition(pos, _clearings[clearingIdx].center, out _);
            GameObject boarObj = Instantiate(dreadfangBoarPrefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

            var boarHealth = boarObj.GetComponent<BoarHealthAndXP>();
            var boarAi = boarObj.GetComponent<DreadfangBoarEnemy>();
            if (boarAi != null)
            {
                boarAi.ConfigureLevel(level, title, forceElite: isElite);
                boarObj.transform.localScale = Vector3.one * scaleMul * (isElite ? 1.08f : 1f);
            }
            else if (boarHealth != null)
            {
                var cfg = GameBalanceConfig.Instance;
                var cat = isElite ? EnemyRankCategory.Elite : EnemyRankCategory.Normal;
                boarHealth.boarDisplayName = title;
                boarHealth.rankLabel = isElite ? $"[LV.{level} · ELITE]" : $"[LV.{level}]";
                boarHealth.enemyLevel = level;
                boarHealth.enemyArmor = cfg.GetEnemyArmor(level, cat);
                boarHealth.rankCategory = cat;
                boarHealth.maxHealth = cfg.GetEnemyMaxHp(level, cat);
                boarHealth.currentHealth = boarHealth.maxHealth;
                boarHealth.totalXpReward = cfg.GetEnemyXpReward(level, cat);
                boarHealth.essenceReward = cfg.GetEnemyEssenceReward(level, cat);
                boarHealth.UpdateWoundVisuals();
            }

            boarObj.name = $"[LV.{level}{(isElite ? " ELITE" : "")}] {title}";

            if (boarHealth != null)
            {
                _clearings[clearingIdx].aliveBoars.Add(boarHealth);
                int capIdx = clearingIdx;
                boarHealth.OnBoarDied += defeatedBoar => HandleBoarDefeated(capIdx, defeatedBoar);
            }
        }

        private void SpawnRabbit(int clearingIdx, int level, Vector3 pos)
        {
            if (wildRabbitPrefab == null) return;

            pos = WorldHeightField.ClampEnemyPosition(pos, _clearings[clearingIdx].center, out _);
            GameObject rObj = Instantiate(wildRabbitPrefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

            var rAi = rObj.GetComponent<WildRabbitEnemy>();
            if (rAi != null) rAi.ConfigureLevel(level);

            var rHealth = rObj.GetComponent<BoarHealthAndXP>();
            rObj.name = rHealth != null ? $"[LV.{level}] {rHealth.boarDisplayName}" : $"[LV.{level}] Wild Storm Rabbit";

            if (rHealth != null)
            {
                _clearings[clearingIdx].aliveBoars.Add(rHealth);
                int capIdx = clearingIdx;
                rHealth.OnBoarDied += defeatedBoar => HandleBoarDefeated(capIdx, defeatedBoar);
            }
        }

        private void SpawnEnemy(
            int clearingIdx,
            string title,
            string weaponSpec,
            string rank,
            Vector3 pos,
            int enemyLevel,
            EnemyRankCategory category,
            bool useMaul,
            float scaleMul)
        {
            var cfg = GameBalanceConfig.Instance;
            bool isBoss = category == EnemyRankCategory.Boss;
            float hp = cfg.GetEnemyMaxHp(enemyLevel, category);
            float dmg = cfg.GetEnemyBaseDamage(enemyLevel, category, isHeavyAttack: false);
            float xp = cfg.GetEnemyXpReward(enemyLevel, category);
            long essence = cfg.GetEnemyEssenceReward(enemyLevel, category);

            pos = WorldHeightField.ClampEnemyPosition(pos, _clearings[clearingIdx].center, out _);
            var root = new GameObject($"{rank} {title}");
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            root.transform.localScale = Vector3.one * scaleMul;

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = isBoss ? 0.65f : 0.48f;
            col.height = isBoss ? 2.4f : 2.0f;
            col.center = new Vector3(0f, col.height * 0.5f, 0f);

            if (enemyHornedKnightPrefab != null)
            {
                GameObject modelInst = Instantiate(enemyHornedKnightPrefab);
                GameObject weaponPrefab = useMaul ? weaponHeavyMaulPrefab : weaponWarAxePrefab;
                BlenderKnightRigHelper.AttachAndBind(
                    root.transform,
                    modelInst,
                    weaponPrefab,
                    buildPlayerRangedWeapons: false,
                    silverSteelMat,
                    goldTrimMat,
                    woodMat);
            }
            else
            {
                ModelBuilder.BuildMonsterModel(
                    root.transform,
                    isBoss ? 5 : 2,
                    darkWarCapeMat,
                    darkIronMat,
                    woodMat,
                    redEmberMat,
                    silverSteelMat,
                    goldTrimMat);
            }

            var enemy = root.AddComponent<MonsterEnemy>();
            Color rankCol = isBoss ? new Color(0.92f, 0.32f, 0.28f)
                          : (category == EnemyRankCategory.Elite ? new Color(1.0f, 0.64f, 0.28f) : new Color(0.88f, 0.82f, 0.68f));
            enemy.Configure(
                title,
                weaponSpec,
                rank,
                rankCol,
                clearingIdx + 1,
                isBoss,
                hp,
                dmg,
                xp,
                essence,
                isBoss ? 3.8f : (category == EnemyRankCategory.Elite ? 3.6f : 3.4f),
                isBoss ? 2.75f : 2.35f,
                enemyLevel,
                category);
            enemy.aggroRange = category >= EnemyRankCategory.Elite ? 20f : 18f;
            enemy.attackRange = isBoss ? 2.8f : 2.35f;

            _clearings[clearingIdx].alive.Add(enemy);
            int capIdx = clearingIdx;
            enemy.onDefeated += defeated => HandleEnemyDefeated(capIdx, defeated);
        }

        private void HandleEnemyDefeated(int clearingIdx, MonsterEnemy defeated)
        {
            ClearingState cl = _clearings[clearingIdx];
            cl.alive.Remove(defeated);
            cl.alive.RemoveAll(e => e == null);
            cl.aliveBoars.RemoveAll(b => b == null || b.IsDead);
            _clearings[clearingIdx] = cl;

            if (cl.alive.Count == 0 && cl.aliveBoars.Count == 0 && !cl.respawning)
            {
                StartCoroutine(RespawnClearingAfterDelay(clearingIdx, 16.0f));
            }
        }

        private void HandleBoarDefeated(int clearingIdx, BoarHealthAndXP defeatedBoar)
        {
            ClearingState cl = _clearings[clearingIdx];
            cl.aliveBoars.Remove(defeatedBoar);
            cl.aliveBoars.RemoveAll(b => b == null || b.IsDead);
            cl.alive.RemoveAll(e => e == null);
            _clearings[clearingIdx] = cl;

            if (cl.alive.Count == 0 && cl.aliveBoars.Count == 0 && !cl.respawning)
            {
                StartCoroutine(RespawnClearingAfterDelay(clearingIdx, 16.0f));
            }
        }

        private IEnumerator RespawnClearingAfterDelay(int clearingIdx, float delay)
        {
            ClearingState cl = _clearings[clearingIdx];
            cl.respawning = true;
            _clearings[clearingIdx] = cl;

            yield return new WaitForSeconds(delay);
            while (IsSpawningSuppressed) yield return null;

            cl = _clearings[clearingIdx];
            cl.respawning = false;
            _clearings[clearingIdx] = cl;
            SpawnClearingCamp(clearingIdx);
        }
    }
}
