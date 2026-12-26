using System.Collections;
using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using SoloLeveling.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace SoloLeveling.Inventory
{
    public class TreasureChest : MonoBehaviour
    {
        public static readonly List<TreasureChest> ActiveChests = new List<TreasureChest>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveChests.Clear();
        }

        [Range(1, 3)] public int chestTier = 1;
        public string chestLabel = "Ironbound Chest";
        public float interactRadius = 3.6f;
        public bool isInteriorChest;

        private bool _isOpened;
        private Transform _lidPivot;
        private GameObject _auraBeam;

        public bool IsOpened => _isOpened;

        private void OnEnable()
        {
            if (!ActiveChests.Contains(this))
                ActiveChests.Add(this);
        }

        private void OnDisable()
        {
            ActiveChests.Remove(this);
        }

        public static TreasureChest SpawnChest(
            Vector3 worldPos,
            float yawDeg,
            int tier,
            string label,
            Transform parent = null,
            float? overrideY = null,
            bool isInteriorChest = false)
        {
            worldPos.y = overrideY ?? WorldHeightField.GetHeight(worldPos.x, worldPos.z);

            var go = new GameObject($"TreasureChest_T{tier}_{label}");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            var chest = go.AddComponent<TreasureChest>();
            chest.chestTier = Mathf.Clamp(tier, 1, 3);
            chest.chestLabel = label;
            chest.isInteriorChest = isInteriorChest;
            chest.BuildVisuals();
            return chest;
        }

        private void BuildVisuals()
        {
            string meshRes = chestTier >= 3
                ? "LootMeshes/TreasureChest_Mythic"
                : (chestTier == 2 ? "LootMeshes/TreasureChest_Gold" : "LootMeshes/TreasureChest_Iron");

            GameObject prefab = Resources.Load<GameObject>(meshRes);
            if (prefab != null)
            {
                GameObject inst = Instantiate(prefab, transform);
                inst.name = "ChestMesh";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one * (chestTier >= 3 ? 1.25f : 1.08f);

                foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "LidPivot")
                    {
                        _lidPivot = t;
                        break;
                    }
                }
            }
            else
            {
                // Fallback procedural box if FBX hasn't imported yet
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(transform, false);
                box.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                box.transform.localScale = new Vector3(1.1f, 0.7f, 0.75f);
            }

            // Add subtle Collider so player doesn't walk straight through the chest
            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.42f, 0f);
            col.size = new Vector3(1.15f, 0.85f, 0.80f);

            // Subtle vertical PoE2 beacon above unopened chests (Gold / Mythic chests gleam brighter)
            Color beaconCol = chestTier >= 3
                ? new Color(0.76f, 0.32f, 1.0f, 0.28f)
                : (chestTier == 2 ? new Color(0.98f, 0.78f, 0.24f, 0.22f) : new Color(0.45f, 0.72f, 0.96f, 0.14f));

            _auraBeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _auraBeam.name = "ChestBeacon";
            Destroy(_auraBeam.GetComponent<Collider>());
            _auraBeam.transform.SetParent(transform, false);
            float bh = chestTier >= 3 ? 3.2f : (chestTier == 2 ? 2.4f : 1.6f);
            _auraBeam.transform.localPosition = new Vector3(0f, bh * 0.5f + 0.35f, 0f);
            _auraBeam.transform.localScale = new Vector3(0.18f, bh * 0.5f, 0.18f);

            var rend = _auraBeam.GetComponent<Renderer>();
            if (rend != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var mat = new Material(sh);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", beaconCol);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(beaconCol.r, beaconCol.g, beaconCol.b, 1f) * 1.4f);
                }
                rend.sharedMaterial = mat;
                rend.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        public void OpenChest()
        {
            if (_isOpened) return;
            _isOpened = true;

            if (_auraBeam != null) _auraBeam.SetActive(false);
            StartCoroutine(OpenAndBurstLootRoutine());
        }

        private IEnumerator OpenAndBurstLootRoutine()
        {
            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("equip", 0.04f);

            // Smoothly swing lid UPWARD and BACKWARD away from the front lockplate
            if (_lidPivot != null)
            {
                Quaternion startRot = _lidPivot.localRotation;
                // Test which sign (+102 or -102 around local X) lifts ChestLid higher in world Y
                Vector3 lidCenterLocal = Vector3.zero;
                var lidChild = _lidPivot.childCount > 0 ? _lidPivot.GetChild(0) : null;
                if (lidChild != null) lidCenterLocal = lidChild.localPosition;
                if (lidCenterLocal.sqrMagnitude < 0.001f) lidCenterLocal = new Vector3(0f, 0f, -0.36f);

                Quaternion rotPos = startRot * Quaternion.Euler(102f, 0f, 0f);
                Quaternion rotNeg = startRot * Quaternion.Euler(-102f, 0f, 0f);
                float yPos = (rotPos * lidCenterLocal).y;
                float yNeg = (rotNeg * lidCenterLocal).y;
                Quaternion targetRot = yPos >= yNeg ? rotPos : rotNeg;

                float t = 0f;
                while (t < 0.36f)
                {
                    t += Time.deltaTime;
                    _lidPivot.localRotation = Quaternion.Slerp(startRot, targetRot, Mathf.SmoothStep(0f, 1f, t / 0.36f));
                    yield return null;
                }
                _lidPivot.localRotation = targetRot;
            }
            else
            {
                yield return new WaitForSeconds(0.16f);
            }

            Color burstCol = chestTier >= 3
                ? new Color(0.76f, 0.36f, 1.0f)
                : (chestTier == 2 ? new Color(1.0f, 0.80f, 0.28f) : new Color(0.45f, 0.78f, 1.0f));
            CombatVFX.SpawnHitSparks(transform.position + Vector3.up * 0.75f, burstCol, 18);
            CombatVFX.SpawnShockwaveRing(transform.position + Vector3.up * 0.12f, burstCol, 4.2f, 0.35f);

            int worldTier = HunterStats.Instance != null ? HunterStats.Instance.worldTier : 1;
            int hunterLvl = HunterStats.Instance != null ? HunterStats.Instance.level : 1;
            List<ItemInstance> items = ItemDatabase.RollChestLoot(chestTier, worldTier, hunterLvl);

            long essenceBonus = chestTier * 10L * worldTier;
            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.AddEssence(essenceBonus);
                HunterStats.Instance.NotifySystem($"Opened {chestLabel}  (+{essenceBonus} Essence)");
            }

            Vector3 origin = transform.position + Vector3.up * 0.75f;
            for (int i = 0; i < items.Count; i++)
            {
                Vector3 target;
                if (isInteriorChest)
                {
                    float tNorm = items.Count > 1 ? (i / (float)(items.Count - 1) - 0.5f) : 0f;
                    float spreadDeg = tNorm * 72f + Random.Range(-8f, 8f);
                    Vector3 dir = Quaternion.Euler(0f, spreadDeg, 0f) * transform.forward;
                    float dist = Random.Range(0.95f, 1.50f);
                    target = transform.position + dir * dist;
                    target.y = transform.position.y;
                    WorldLootDrop.SpawnDrop(items[i], origin, target, playSound: false, useExactTargetY: true);
                }
                else
                {
                    float ang = (i / (float)Mathf.Max(1, items.Count)) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                    float dist = Random.Range(1.25f, 2.05f);
                    target = transform.position + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                    WorldLootDrop.SpawnDrop(items[i], origin, target, playSound: false);
                }
                yield return new WaitForSeconds(0.06f);
            }

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("loot_rare", 0.05f);
        }
    }

    public class TreasureChestWorldManager : MonoBehaviour
    {
        private bool _spawned;
        private TreasureChest _promptedChest;

        private void Start()
        {
            SpawnMapChestsIfNeeded();
        }

        public void SpawnMapChestsIfNeeded()
        {
            if (_spawned) return;
            _spawned = true;

            if (TreasureChest.ActiveChests.Count > 0) return;

            var root = new GameObject("Map_TreasureChests");

            if (WorldHeightField.IsStarterVillageScene())
            {
                // Zone 1 Storm Hills Chests: Tier 1 Iron Chest on East Lookout + Tier 2 Runed Chest in Alpha Summit (no free Tier 3 Mythic gear at Lv.1!)
                TreasureChest.SpawnChest(new Vector3(62.0f, 0f, -193.0f), 80f, 1, "East Lookout Iron Chest", root.transform);
                TreasureChest.SpawnChest(new Vector3(100.0f, 0f, -234.0f), 145f, 2, "Stormridge Runed Chest", root.transform);
            }
            else
            {
                // Arena Clearings Chests (Tier 1 & Tier 2; Tier 3 guarded clearing scales strictly to level)
                TreasureChest.SpawnChest(new Vector3(36.0f, 0f, 44.0f), 190f, 1, "Outskirts Relic Chest", root.transform);
                TreasureChest.SpawnChest(new Vector3(-39.0f, 0f, 38.0f), 140f, 2, "Ancient Shrine Runed Chest", root.transform);
                TreasureChest.SpawnChest(new Vector3(-42.0f, 0f, -42.0f), 45f, 3, "Monarch Grove Sovereign Chest", root.transform);
            }
        }

        private void Update()
        {
            if (SystemUI.Instance != null && (SystemUI.Instance.IsCharacterSelectOpen || SystemUI.Instance.IsBlockingCameraRotation))
                return;

            Transform player = HunterController.Instance != null ? HunterController.Instance.transform : null;
            if (player == null) return;

            TreasureChest closest = null;
            float bestDist = float.MaxValue;
            var chests = TreasureChest.ActiveChests;
            for (int i = 0; i < chests.Count; i++)
            {
                var c = chests[i];
                if (c == null || c.IsOpened) continue;
                float d = Vector3.Distance(player.position, c.transform.position);
                if (d <= c.interactRadius && d < bestDist)
                {
                    bestDist = d;
                    closest = c;
                }
            }

            if (closest != null)
            {
                _promptedChest = closest;
                SystemUI.Instance?.ShowInteractPrompt($"[E] Open {closest.chestLabel}");
                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                {
                    closest.OpenChest();
                    SystemUI.Instance?.ShowInteractPrompt(null);
                    _promptedChest = null;
                }
            }
            else if (_promptedChest != null)
            {
                _promptedChest = null;
                SystemUI.Instance?.ShowInteractPrompt(null);
            }
        }
    }
}
