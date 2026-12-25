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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticSuppression()
        {
            SuppressSpawnsForWitchDuel = false;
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
            int worldTier = HunterStats.Instance != null ? HunterStats.Instance.worldTier : 1;
            float mult = Mathf.Pow(1.8f, worldTier - 1);

            if (cl.tierIndex == 0)
            {
                // Clearing 1 (Outskirts Ruins): E-Rank Dreadfang Boars + Outskirt Raider + Hidden Wild Rabbits
                SpawnBoar(idx, "Dreadfang Boar", "[E-RANK]", cl.center + new Vector3(-2.8f, 0f, 1.5f), 85f * mult, 7.0f * mult, Mathf.RoundToInt(55f * mult), (long)(22 * mult), 1.0f);
                SpawnBoar(idx, "Razorback Dreadfang", "[D-RANK]", cl.center + new Vector3(0.4f, 0f, 3.0f), 110f * mult, 8.5f * mult, Mathf.RoundToInt(75f * mult), (long)(30 * mult), 1.08f);
                SpawnEnemy(idx, "Horned Pillager", "HEAVY MAUL   5.80 kg", "[D-RANK]", cl.center + new Vector3(2.8f, 0f, -1.6f), 68f * mult, 8.5f * mult, 85f * mult, (long)(32 * mult), false, true, 1.00f);
                SpawnRabbit(idx, 1, cl.center + new Vector3(-4.5f, 0f, -2.5f));
                SpawnRabbit(idx, 1, cl.center + new Vector3(4.0f, 0f, 2.2f));
                SpawnRabbit(idx, 2, cl.center + new Vector3(-1.0f, 0f, -4.6f));
            }
            else if (cl.tierIndex == 1)
            {
                // Clearing 2 (Ancient Shrine): C-Rank Alpha Boar + C-B Rank Armored Guardians + Hidden Wild Rabbits
                SpawnBoar(idx, "Alpha Dreadfang Boar", "[C-RANK]", cl.center + new Vector3(0.2f, 0f, -3.2f), 155f * mult, 12f * mult, Mathf.RoundToInt(135f * mult), (long)(55 * mult), 1.16f);
                SpawnEnemy(idx, "Shrine Executioner", "WAR AXE   6.20 kg", "[C-RANK]", cl.center + new Vector3(-2.8f, 0f, -1.2f), 125f * mult, 13f * mult, 145f * mult, (long)(60 * mult), false, false, 1.03f);
                SpawnEnemy(idx, "Black-Iron Crusher", "HEAVY MAUL   6.80 kg", "[B-RANK]", cl.center + new Vector3(2.6f, 0f, 1.8f), 165f * mult, 16f * mult, 195f * mult, (long)(85 * mult), false, true, 1.08f);
                SpawnRabbit(idx, 3, cl.center + new Vector3(4.2f, 0f, -2.4f));
                SpawnRabbit(idx, 3, cl.center + new Vector3(-4.0f, 0f, 3.0f));
            }
            else
            {
                // Clearing 3 (North-East Monarch Grove): A-Rank Honor Guard + S-Rank Horned Sovereign Boss!
                SpawnEnemy(idx, "Grove Dreadguard", "WAR AXE   6.40 kg", "[A-RANK]", cl.center + new Vector3(-3.4f, 0f, 2.0f), 220f * mult, 19f * mult, 250f * mult, (long)(115 * mult), false, false, 1.06f);
                SpawnEnemy(idx, $"The Horned Sovereign (T{worldTier})", "DOOM MAUL   8.40 kg", "[S-RANK BOSS]", cl.center + new Vector3(0.8f, 0f, -0.6f), 580f * mult, 28f * mult, 780f * mult, (long)(380 * mult), true, true, 1.28f);
            }

            _clearings[idx] = cl;
        }

        private void SpawnBoar(
            int clearingIdx,
            string title,
            string rank,
            Vector3 pos,
            float hp,
            float dmg,
            int xp,
            long essence,
            float scaleMul)
        {
            if (dreadfangBoarPrefab == null) return;

            pos = WorldHeightField.ClampEnemyPosition(pos, _clearings[clearingIdx].center, out _);
            GameObject boarObj = Instantiate(dreadfangBoarPrefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            boarObj.name = $"{rank} {title}";
            boarObj.transform.localScale = Vector3.one * scaleMul;

            var boarHealth = boarObj.GetComponent<BoarHealthAndXP>();
            var boarAi = boarObj.GetComponent<DreadfangBoarEnemy>();
            if (boarAi != null)
            {
                boarAi.Configure(title, rank, hp, dmg, xp, essence);
            }
            else if (boarHealth != null)
            {
                boarHealth.boarDisplayName = title;
                boarHealth.rankLabel = rank;
                boarHealth.maxHealth = hp;
                boarHealth.currentHealth = hp;
                boarHealth.totalXpReward = xp;
                boarHealth.essenceReward = essence;
                boarHealth.UpdateWoundVisuals();
            }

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
            float hp,
            float dmg,
            float xp,
            long essence,
            bool isBoss,
            bool useMaul,
            float scaleMul)
        {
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
            Color rankCol = isBoss ? new Color(0.92f, 0.32f, 0.28f) : new Color(0.88f, 0.82f, 0.68f);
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
                isBoss ? 3.8f : 3.4f,
                isBoss ? 2.75f : 2.35f);
            enemy.aggroRange = 18f;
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
                StartCoroutine(RespawnClearingAfterDelay(clearingIdx, 8.0f));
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
                StartCoroutine(RespawnClearingAfterDelay(clearingIdx, 8.0f));
            }
        }

        private IEnumerator RespawnClearingAfterDelay(int clearingIdx, float delay)
        {
            ClearingState cl = _clearings[clearingIdx];
            cl.respawning = true;
            _clearings[clearingIdx] = cl;

            yield return new WaitForSeconds(delay);
            while (SuppressSpawnsForWitchDuel) yield return null;

            cl = _clearings[clearingIdx];
            cl.respawning = false;
            _clearings[clearingIdx] = cl;
            SpawnClearingCamp(clearingIdx);
        }
    }
}
