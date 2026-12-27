using System.Collections;
using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SoloLeveling.Inventory
{
    public class WorldLootDrop : MonoBehaviour
    {
        public static readonly List<WorldLootDrop> ActiveDrops = new List<WorldLootDrop>();

        public ItemInstance item;
        public float spawnTime;
        public float despawnSeconds = 120f;

        private Transform _visualRoot;
        private GameObject _customVisualPrefab;
        private float _customVisualScale = 0.55f;
        private bool _enableWeaponGroundShowcase;
        private float _landedTime;
        private float _nextShowcasePulseTime;
        private Transform _showcaseOuterRune;
        private Transform _showcaseInnerRune;
        private Light _showcasePointLight;
        private Vector3 _landPos;
        private bool _hasLanded;
        private float _spinPhase;

        private static readonly Dictionary<ItemRarity, Material> BeamMaterials = new Dictionary<ItemRarity, Material>();
        private static readonly Dictionary<ItemRarity, Material> OrbMaterials = new Dictionary<ItemRarity, Material>();
        private static readonly Dictionary<string, Material> BoarTrophyMaterials = new Dictionary<string, Material>();
        private static Mesh _cachedCrystalOctaMesh;
        private static Material _cachedMonarchCrystalMat;
        private static Material _cachedEmeraldCrystalMat;
        private static Mesh _cachedShowcaseRingOuterMesh;
        private static Mesh _cachedShowcaseRingInnerMesh;
        private static Material _cachedShowcaseRuneMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveDrops.Clear();
            BeamMaterials.Clear();
            OrbMaterials.Clear();
            BoarTrophyMaterials.Clear();
            _cachedCrystalOctaMesh = null;
            _cachedMonarchCrystalMat = null;
            _cachedEmeraldCrystalMat = null;
            _cachedShowcaseRingOuterMesh = null;
            _cachedShowcaseRingInnerMesh = null;
            _cachedShowcaseRuneMat = null;
        }

        public static void SpawnMonsterLoot(string monsterKind, int monsterLevel, bool isBoss, Vector3 origin)
        {
            SpawnMonsterLoot(monsterKind, monsterLevel, isBoss ? EnemyRankCategory.Boss : EnemyRankCategory.Normal, origin);
        }

        public static void SpawnMonsterLoot(string monsterKind, int monsterLevel, EnemyRankCategory rankCategory, Vector3 origin)
        {
            int worldTier = HunterStats.Instance != null ? HunterStats.Instance.worldTier : 1;
            List<ItemInstance> rolled = ItemDatabase.RollMonsterLoot(monsterKind, monsterLevel, rankCategory, worldTier);
            if (rolled == null || rolled.Count == 0) return;

            bool isBossLike = rankCategory >= EnemyRankCategory.MiniBoss;
            bool playedRare = false;
            for (int i = 0; i < rolled.Count; i++)
            {
                if (rolled[i] == null) continue;
                float angle = (i / (float)Mathf.Max(1, rolled.Count)) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f);
                float radius = Random.Range(0.75f, isBossLike ? 2.4f : 1.55f);
                Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                SpawnDrop(rolled[i], origin, origin + offset, playSound: false);
                if (rolled[i].rarity >= ItemRarity.Rare) playedRare = true;
            }

            if (ProceduralSFX.Instance != null)
            {
                ProceduralSFX.Instance.Play(playedRare ? "loot_rare" : "loot_drop", 0.06f);
            }
        }

        public static WorldLootDrop SpawnDrop(
            ItemInstance item,
            Vector3 origin,
            Vector3? targetPos = null,
            bool playSound = true,
            bool useExactTargetY = false,
            GameObject customVisualPrefab = null,
            float customVisualScale = 0.55f,
            float dropDuration = 0.36f,
            float arcHeight = 0.95f,
            bool enableWeaponGroundShowcase = false)
        {
            if (item == null) return null;

            Vector3 land = targetPos ?? (origin + new Vector3(Random.Range(-0.9f, 0.9f), 0f, Random.Range(-0.9f, 0.9f)));
            land.y = (useExactTargetY && targetPos.HasValue)
                ? (targetPos.Value.y + 0.14f)
                : (SampleTerrainY(land.x, land.z, origin.y) + 0.14f);

            var go = new GameObject($"LootDrop_{item.GetDisplayName()}");
            go.transform.position = origin;

            var drop = go.AddComponent<WorldLootDrop>();
            drop.item = item;
            drop._customVisualPrefab = customVisualPrefab;
            drop._customVisualScale = customVisualScale;
            drop._enableWeaponGroundShowcase = enableWeaponGroundShowcase;
            drop.spawnTime = Time.time;
            drop._landPos = land;
            drop._spinPhase = Random.Range(0f, 10f);
            drop.BuildVisuals();

            if (enableWeaponGroundShowcase)
                drop.StartCoroutine(drop.WeaponShowcaseDropRoutine(origin, land, Mathf.Max(0.55f, dropDuration), Mathf.Max(1.35f, arcHeight)));
            else
                drop.StartCoroutine(drop.DropBounceRoutine(origin, land, Mathf.Max(0.18f, dropDuration), Mathf.Max(0.15f, arcHeight)));

            if (playSound && ProceduralSFX.Instance != null)
            {
                ProceduralSFX.Instance.Play(item.rarity >= ItemRarity.Rare ? "loot_rare" : "loot_drop", 0.06f);
            }

            return drop;
        }

        private void OnEnable()
        {
            if (!ActiveDrops.Contains(this))
                ActiveDrops.Add(this);
        }

        private void OnDisable()
        {
            ActiveDrops.Remove(this);
        }

        private void Update()
        {
            if (Time.time - spawnTime > despawnSeconds)
            {
                Destroy(gameObject);
                return;
            }

            if (_visualRoot != null && _hasLanded)
            {
                if (_enableWeaponGroundShowcase)
                {
                    UpdateWeaponGroundShowcase();
                }
                else
                {
                    float bob = Mathf.Sin((Time.time + _spinPhase) * 2.6f) * 0.07f;
                    _visualRoot.localPosition = new Vector3(0f, 0.24f + bob, 0f);
                    _visualRoot.Rotate(0f, 65f * Time.deltaTime, 0f, Space.Self);
                }
            }
        }

        public bool TryPickUp()
        {
            if (item == null || InventoryManager.Instance == null) return false;
            if (!InventoryManager.Instance.TryAddItem(item)) return false;

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("pickup", 0.06f);

            Color col = ItemRarityPalette.GetTextColor(item.rarity);
            FloatingTextManager.SpawnText(transform.position + Vector3.up * 0.9f, $"+ {item.GetDisplayName()}", col, 22);
            Destroy(gameObject);
            return true;
        }

        private void BuildVisuals()
        {
            var root = new GameObject("Visual");
            root.transform.SetParent(transform, false);
            _visualRoot = root.transform;
            _visualRoot.localPosition = new Vector3(0f, 0.24f, 0f);

            var def = item?.GetDefinition();
            GameObject fbxMesh = _customVisualPrefab != null
                ? Instantiate(_customVisualPrefab)
                : TryInstantiateBlenderLootMesh(item);

            if (fbxMesh != null)
            {
                foreach (var col in fbxMesh.GetComponentsInChildren<Collider>(true))
                    Destroy(col);
                ApplyBoarTrophyUrpMaterials(fbxMesh);
                fbxMesh.transform.SetParent(_visualRoot, false);
                fbxMesh.transform.localPosition = new Vector3(0f, 0.16f, 0f);
                fbxMesh.transform.localRotation = Quaternion.Euler(22f, 0f, 18f);
                float baseScale = _enableWeaponGroundShowcase ? 0.92f : (_customVisualPrefab != null ? _customVisualScale : 0.58f);
                if (_enableWeaponGroundShowcase && def != null && def.visualArchetype == ItemVisualArchetype.BoarTuskShuriken)
                    baseScale = 1.28f;
                fbxMesh.transform.localScale = Vector3.one * baseScale;
            }
            else if (def != null && def.visualArchetype == ItemVisualArchetype.MonarchCore)
            {
                BuildFacetedArcaneCrystalCluster(_visualRoot);
            }
            else if (def != null && def.visualArchetype == ItemVisualArchetype.WitchEmerald)
            {
                BuildFacetedEmeraldCluster(_visualRoot);
            }
            else
            {
                // Faceted Loot Crystal / Relic Mesh
                var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
                core.name = "LootCrystal";
                Destroy(core.GetComponent<Collider>());
                core.transform.SetParent(_visualRoot, false);
                core.transform.localRotation = Quaternion.Euler(35f, 45f, 20f);
                float sz = item.rarity >= ItemRarity.Unique ? 0.30f : (item.rarity >= ItemRarity.Rare ? 0.25f : 0.20f);
                core.transform.localScale = new Vector3(sz, sz * 1.35f, sz);
                var coreRend = core.GetComponent<Renderer>();
                if (coreRend != null) coreRend.sharedMaterial = GetOrbMaterial(item.rarity);
            }

            // Ground Ring Glow
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "GroundHalo";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            ring.transform.localScale = new Vector3(0.68f, 0.01f, 0.68f);
            var ringRend = ring.GetComponent<Renderer>();
            if (ringRend != null) ringRend.sharedMaterial = GetBeamMaterial(item.rarity);

            // Vertical PoE2 Loot Light Beam (subtle for Magic, radiant for Rare/Unique/Mythic)
            if (item.rarity >= ItemRarity.Magic)
            {
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beam.name = "LootBeam";
                Destroy(beam.GetComponent<Collider>());
                beam.transform.SetParent(transform, false);
                float beamHeight = item.rarity >= ItemRarity.Unique ? 2.6f : (item.rarity == ItemRarity.Rare ? 1.85f : 1.05f);
                float beamWidth = item.rarity >= ItemRarity.Unique ? 0.14f : 0.09f;
                beam.transform.localPosition = new Vector3(0f, beamHeight * 0.5f, 0f);
                beam.transform.localScale = new Vector3(beamWidth, beamHeight * 0.5f, beamWidth);
                var beamRend = beam.GetComponent<Renderer>();
                if (beamRend != null)
                {
                    beamRend.sharedMaterial = GetBeamMaterial(item.rarity);
                    beamRend.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            if (_enableWeaponGroundShowcase)
            {
                BuildWeaponGroundShowcaseFx();
            }
        }

        private static GameObject TryInstantiateBlenderLootMesh(ItemInstance it)
        {
            var def = it?.GetDefinition();
            if (def == null) return null;

            string resPath = null;
            switch (def.visualArchetype)
            {
                case ItemVisualArchetype.WarAxe: resPath = "LootMeshes/Weapon_WarAxe_Drop"; break;
                case ItemVisualArchetype.BoarTuskAxe: resPath = "LootMeshes/Weapon_BoarTuskAxe_Drop"; break;
                case ItemVisualArchetype.Greataxe: resPath = "LootMeshes/Weapon_Greataxe_Drop"; break;
                case ItemVisualArchetype.Broadsword: resPath = "LootMeshes/Weapon_Broadsword_Drop"; break;
                case ItemVisualArchetype.RecurveBow: resPath = "LootMeshes/Weapon_RecurveBow_Drop"; break;
                case ItemVisualArchetype.Longbow: resPath = "LootMeshes/Weapon_Longbow_Drop"; break;
                case ItemVisualArchetype.BoarTuskBow: resPath = "LootMeshes/Weapon_BoarTuskBow_Drop"; break;
                case ItemVisualArchetype.Shuriken:
                case ItemVisualArchetype.TwinBlades: resPath = "LootMeshes/Weapon_Shuriken_Drop"; break;
                case ItemVisualArchetype.BoarTuskShuriken: resPath = "LootMeshes/Weapon_BoarTuskShuriken_Drop"; break;
                case ItemVisualArchetype.TowerShield: resPath = "LootMeshes/Armor_TowerShield_Drop"; break;
                case ItemVisualArchetype.BoarFurArmor: resPath = "LootMeshes/Armor_BoarFur_Drop"; break;
                case ItemVisualArchetype.PlateArmor:
                case ItemVisualArchetype.LeatherJerkin:
                case ItemVisualArchetype.ShadowShroud: resPath = "LootMeshes/Armor_Plate_Drop"; break;
                case ItemVisualArchetype.PlateHelm:
                case ItemVisualArchetype.MonarchCrown: resPath = "LootMeshes/Armor_PlateHelm_Drop"; break;
            }
            if (string.IsNullOrEmpty(resPath)) return null;
            GameObject prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) return null;
            return Instantiate(prefab);
        }

        private IEnumerator DropBounceRoutine(Vector3 start, Vector3 end, float dur = 0.36f, float arcHeight = 0.95f)
        {
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                Vector3 pos = Vector3.Lerp(start, end, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * arcHeight;
                transform.position = pos;
                if (_visualRoot != null)
                    _visualRoot.Rotate(0f, 220f * Time.deltaTime, 90f * Time.deltaTime, Space.Self);
                yield return null;
            }
            transform.position = end;
            if (_visualRoot != null)
                _visualRoot.localRotation = Quaternion.identity;
            _landedTime = Time.time;
            _hasLanded = true;
        }

        private IEnumerator WeaponShowcaseDropRoutine(Vector3 start, Vector3 end, float dur, float arcHeight)
        {
            // Hide ground runes while weapon is tumbling down from the blast, then ignite them on slam impact!
            if (_showcaseOuterRune != null) _showcaseOuterRune.gameObject.SetActive(false);
            if (_showcaseInnerRune != null) _showcaseInnerRune.gameObject.SetActive(false);
            if (_showcasePointLight != null) _showcasePointLight.enabled = false;

            GameObject trailGo = null;
            if (_visualRoot != null)
            {
                trailGo = new GameObject("FallingWeaponTrail");
                trailGo.transform.SetParent(_visualRoot, false);
                trailGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                var tr = trailGo.AddComponent<TrailRenderer>();
                tr.time = 0.28f;
                tr.startWidth = 0.26f;
                tr.endWidth = 0.0f;
                tr.shadowCastingMode = ShadowCastingMode.Off;
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                var tm = new Material(sh);
                Color tc = new Color(1.0f, 0.56f, 0.16f, 0.85f);
                if (tm.HasProperty("_BaseColor")) tm.SetColor("_BaseColor", tc * 1.8f);
                if (tm.HasProperty("_Color")) tm.SetColor("_Color", tc);
                tr.sharedMaterial = tm;
            }

            // 1. Heroic 720-degree end-over-end aerial spin into angled ground impale!
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                Vector3 pos = Vector3.Lerp(start, end, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * arcHeight;
                transform.position = pos;

                if (_visualRoot != null)
                {
                    float flipPitch = Mathf.Lerp(0f, 720f + 34f, 1f - Mathf.Pow(1f - u, 1.35f));
                    float spinYaw = Mathf.Lerp(0f, 360f, u);
                    _visualRoot.localPosition = new Vector3(0f, Mathf.Lerp(0.45f, 0.18f, u), 0f);
                    _visualRoot.localRotation = Quaternion.Euler(flipPitch, spinYaw, 16f);
                }
                yield return null;
            }

            transform.position = end;
            if (trailGo != null) Destroy(trailGo, 0.35f);

            // 2. Ground Impale Slam VFX + Runic Seal Ignition + Impact Vibration Shudder!
            Color slamAmber = new Color(1.0f, 0.54f, 0.14f);
            SoloLeveling.Visuals.CombatVFX.SpawnShockwaveRing(end + Vector3.up * 0.04f, slamAmber, 3.6f, 0.42f);
            SoloLeveling.Visuals.CombatVFX.SpawnHitSparks(end + Vector3.up * 0.25f, new Color(1.0f, 0.78f, 0.28f), 26);
            SoloLeveling.Visuals.CombatVFX.SpawnSandDustCloud(end, 0.95f);
            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("leap_slam", 0.05f);

            if (_showcaseOuterRune != null)
            {
                _showcaseOuterRune.gameObject.SetActive(true);
                _showcaseOuterRune.localScale = Vector3.one * 0.1f;
            }
            if (_showcaseInnerRune != null)
            {
                _showcaseInnerRune.gameObject.SetActive(true);
                _showcaseInnerRune.localScale = Vector3.one * 0.1f;
            }
            if (_showcasePointLight != null)
            {
                _showcasePointLight.enabled = true;
                _showcasePointLight.intensity = 2.6f;
            }

            const float shudderDur = 0.32f;
            float ts = 0f;
            while (ts < shudderDur)
            {
                ts += Time.deltaTime;
                float us = Mathf.Clamp01(ts / shudderDur);
                float damp = 1f - us;
                float vib = Mathf.Sin(ts * 68f) * 7.5f * damp;

                if (_visualRoot != null)
                {
                    _visualRoot.localPosition = new Vector3(0f, 0.18f, 0f);
                    _visualRoot.localRotation = Quaternion.Euler(34f + vib, 0f, 16f - vib * 0.6f);
                }
                float ringPop = Mathf.SmoothStep(0.1f, 1.0f, us);
                if (_showcaseOuterRune != null) _showcaseOuterRune.localScale = new Vector3(1.18f * ringPop, 1.18f * ringPop, 1f);
                if (_showcaseInnerRune != null) _showcaseInnerRune.localScale = new Vector3(0.76f * ringPop, 0.76f * ringPop, 1f);
                yield return null;
            }

            _landedTime = Time.time;
            _nextShowcasePulseTime = Time.time + 1.8f;
            _hasLanded = true;
        }

        private void BuildWeaponGroundShowcaseFx()
        {
            if (_cachedShowcaseRingOuterMesh == null)
                _cachedShowcaseRingOuterMesh = BuildDoubleSidedShowcaseRing(36, 0.78f, 1.0f);
            if (_cachedShowcaseRingInnerMesh == null)
                _cachedShowcaseRingInnerMesh = BuildDoubleSidedShowcaseRing(24, 0.62f, 0.92f);

            if (_cachedShowcaseRuneMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                _cachedShowcaseRuneMat = new Material(sh);
                Color runeHdr = new Color(1.0f, 0.52f, 0.12f, 0.88f) * 1.9f;
                if (_cachedShowcaseRuneMat.HasProperty("_BaseColor")) _cachedShowcaseRuneMat.SetColor("_BaseColor", runeHdr);
                if (_cachedShowcaseRuneMat.HasProperty("_Color")) _cachedShowcaseRuneMat.SetColor("_Color", runeHdr);
            }

            var outerGo = new GameObject("WeaponShowcaseOuterRune");
            outerGo.transform.SetParent(transform, false);
            outerGo.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            outerGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            outerGo.transform.localScale = new Vector3(1.18f, 1.18f, 1f);
            outerGo.AddComponent<MeshFilter>().sharedMesh = _cachedShowcaseRingOuterMesh;
            var omr = outerGo.AddComponent<MeshRenderer>();
            omr.sharedMaterial = _cachedShowcaseRuneMat;
            omr.shadowCastingMode = ShadowCastingMode.Off;
            _showcaseOuterRune = outerGo.transform;

            var innerGo = new GameObject("WeaponShowcaseInnerRune");
            innerGo.transform.SetParent(transform, false);
            innerGo.transform.localPosition = new Vector3(0f, 0.045f, 0f);
            innerGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            innerGo.transform.localScale = new Vector3(0.76f, 0.76f, 1f);
            innerGo.AddComponent<MeshFilter>().sharedMesh = _cachedShowcaseRingInnerMesh;
            var imr = innerGo.AddComponent<MeshRenderer>();
            imr.sharedMaterial = _cachedShowcaseRuneMat;
            imr.shadowCastingMode = ShadowCastingMode.Off;
            _showcaseInnerRune = innerGo.transform;

            var lightGo = new GameObject("WeaponShowcaseGlowLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.48f, 0f);
            _showcasePointLight = lightGo.AddComponent<Light>();
            _showcasePointLight.type = LightType.Point;
            _showcasePointLight.color = new Color(1.0f, 0.56f, 0.18f);
            _showcasePointLight.range = 4.2f;
            _showcasePointLight.intensity = 1.65f;
            _showcasePointLight.shadows = LightShadows.None;

            // Continuous rising molten-amber embers & sparks swirling exclusively around the Boss Weapon!
            var emberGo = new GameObject("WeaponShowcaseRisingEmbers");
            emberGo.transform.SetParent(transform, false);
            emberGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            var ps = emberGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.11f);
            main.gravityModifier = -0.18f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.46f, 0.10f, 0.95f),
                new Color(1.0f, 0.86f, 0.35f, 0.95f));

            var em = ps.emission;
            em.rateOverTime = 16f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.72f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var psr = emberGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = SoloLeveling.Visuals.CombatVFX.GetSmokeCloudMat(additiveGlow: true);
        }

        private void UpdateWeaponGroundShowcase()
        {
            float elapsed = Mathf.Max(0f, Time.time - _landedTime);
            // Smoothly awaken & levitate from planted ground pose (0.18m) up to heroic hover (0.62m) over 0.95s!
            float riseU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 0.25f) / 0.95f));

            float breathe = Mathf.Sin(elapsed * 2.35f) * 0.11f * riseU;
            float figure8X = Mathf.Sin(elapsed * 1.45f) * 0.045f * riseU;
            float figure8Z = Mathf.Sin(elapsed * 2.90f) * 0.035f * riseU;
            _visualRoot.localPosition = new Vector3(figure8X, Mathf.Lerp(0.18f, 0.62f, riseU) + breathe, figure8Z);

            // Heroic weighted rotation + dynamic pitch/roll sway + periodic energy surge tilt
            float yaw = elapsed * 48f * riseU;
            float pitch = Mathf.Lerp(34f, 24f, riseU) + Mathf.Sin(elapsed * 1.85f) * 10f * riseU;
            float roll = Mathf.Lerp(16f, 12f, riseU) + Mathf.Cos(elapsed * 2.15f) * 8f * riseU;
            _visualRoot.localRotation = Quaternion.Euler(pitch, yaw, roll);

            // Counter-rotating pulsing ground runic sigils beneath the weapon
            float runePulse = 1.0f + Mathf.Sin(elapsed * 3.4f) * 0.08f;
            if (_showcaseOuterRune != null)
            {
                _showcaseOuterRune.Rotate(0f, 0f, 38f * Time.deltaTime, Space.Self);
                _showcaseOuterRune.localScale = new Vector3(1.18f * runePulse, 1.18f * runePulse, 1f);
            }
            if (_showcaseInnerRune != null)
            {
                _showcaseInnerRune.Rotate(0f, 0f, -64f * Time.deltaTime, Space.Self);
                float innerPulse = 1.0f - Mathf.Sin(elapsed * 3.4f) * 0.07f;
                _showcaseInnerRune.localScale = new Vector3(0.76f * innerPulse, 0.76f * innerPulse, 1f);
            }
            if (_showcasePointLight != null)
            {
                _showcasePointLight.intensity = 1.55f + Mathf.Sin(elapsed * 3.4f) * 0.45f;
            }

            // Periodic relic heartbeat spark pulse every ~2.2s while waiting on the ground!
            if (Time.time >= _nextShowcasePulseTime && riseU > 0.85f)
            {
                _nextShowcasePulseTime = Time.time + 2.25f;
                SoloLeveling.Visuals.CombatVFX.SpawnShockwaveRing(transform.position + Vector3.up * 0.05f, new Color(1.0f, 0.56f, 0.16f), 1.95f, 0.36f);
                SoloLeveling.Visuals.CombatVFX.SpawnHitSparks(transform.position + _visualRoot.localPosition, new Color(1.0f, 0.78f, 0.28f), 8);
            }
        }

        private static Mesh BuildDoubleSidedShowcaseRing(int segments, float innerR, float outerR)
        {
            var verts = new Vector3[segments * 2];
            var uvs = new Vector2[segments * 2];
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                // Sawtooth runic notches on outer radius for arcane seal silhouette
                float notch = (i % 3 == 0) ? 1.07f : 0.97f;
                float cx = Mathf.Cos(a);
                float cy = Mathf.Sin(a);
                verts[i * 2] = new Vector3(cx * innerR, cy * innerR, 0f);
                verts[i * 2 + 1] = new Vector3(cx * outerR * notch, cy * outerR * notch, 0f);
                uvs[i * 2] = new Vector2(i / (float)segments, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)segments, 1f);
            }

            var tris = new int[segments * 12];
            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                int n = (i + 1) % segments;
                int a0 = i * 2, a1 = i * 2 + 1, b0 = n * 2, b1 = n * 2 + 1;
                tris[t++] = a0; tris[t++] = b1; tris[t++] = a1;
                tris[t++] = a0; tris[t++] = b0; tris[t++] = b1;
                tris[t++] = a0; tris[t++] = a1; tris[t++] = b1;
                tris[t++] = a0; tris[t++] = b1; tris[t++] = b0;
            }

            var m = new Mesh { name = "BossWeaponGroundRuneRing" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        public static void ApplyBoarTrophyUrpMaterials(GameObject root)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Material[] shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string clean = shared[i].name.Replace(" (Instance)", "");
                    int dot = clean.IndexOf('.');
                    if (dot > 0) clean = clean.Substring(0, dot);
                    Material upgraded = GetOrBuildBoarTrophyMaterial(clean);
                    if (upgraded != null)
                    {
                        shared[i] = upgraded;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }
        }

        private static Material GetOrBuildBoarTrophyMaterial(string matName)
        {
            if (string.IsNullOrEmpty(matName) || !matName.StartsWith("Boar_")) return null;
            if (BoarTrophyMaterials.TryGetValue(matName, out var cached) && cached != null)
                return cached;

            Color col;
            float metallic = 0f;
            float smoothness = 0.35f;
            bool emissive = false;
            Color emissionHdr = Color.black;
            bool transparent = false;

            switch (matName)
            {
                case "Boar_ObsidianIron":
                    col = new Color(0.11f, 0.11f, 0.14f); metallic = 0.88f; smoothness = 0.64f; break;
                case "Boar_ForgedSteelEdge":
                    col = new Color(0.68f, 0.71f, 0.76f); metallic = 0.94f; smoothness = 0.78f; break;
                case "Boar_SiegeIvory":
                    col = new Color(0.86f, 0.79f, 0.64f); metallic = 0.04f; smoothness = 0.56f; break;
                case "Boar_TuskRootDark":
                    col = new Color(0.42f, 0.33f, 0.22f); metallic = 0.02f; smoothness = 0.38f; break;
                case "Boar_StormFur":
                    col = new Color(0.13f, 0.085f, 0.058f); metallic = 0.0f; smoothness = 0.12f; break;
                case "Boar_GrizzledFur":
                    col = new Color(0.24f, 0.165f, 0.112f); metallic = 0.0f; smoothness = 0.15f; break;
                case "Boar_BristleMane":
                    col = new Color(0.065f, 0.045f, 0.035f); metallic = 0.0f; smoothness = 0.08f; break;
                case "Boar_DarkLeather":
                    col = new Color(0.24f, 0.125f, 0.068f); metallic = 0.02f; smoothness = 0.36f; break;
                case "Boar_BronzeGold":
                    col = new Color(0.76f, 0.54f, 0.22f); metallic = 0.90f; smoothness = 0.70f; break;
                case "Boar_StormRuneGlow":
                    col = new Color(1.0f, 0.50f, 0.14f); metallic = 0.10f; smoothness = 0.75f;
                    emissive = true; emissionHdr = new Color(1.0f, 0.44f, 0.12f) * 2.4f; break;
                case "Boar_StormSinew":
                    col = new Color(0.95f, 0.76f, 0.42f); metallic = 0.12f; smoothness = 0.65f;
                    emissive = true; emissionHdr = new Color(0.95f, 0.58f, 0.18f) * 1.4f; break;
                case "Boar_SpinBlur_Mat":
                    col = new Color(1.0f, 0.54f, 0.16f, 0.30f); metallic = 0.0f; smoothness = 0.80f;
                    emissive = true; emissionHdr = new Color(1.0f, 0.46f, 0.14f) * 2.0f;
                    transparent = true; break;
                default:
                    return null;
            }

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = matName + "_URP" };
            if (transparent)
            {
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
                if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f); // Double-sided visible from above & below
                m.renderQueue = (int)RenderQueue.Transparent;
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (emissive && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emissionHdr);
            }
            BoarTrophyMaterials[matName] = m;
            return m;
        }

        private static Material CreateCrystalMaterial(Color baseCol, Color emCol)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.25f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.78f);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emCol);
            }
            return m;
        }

        private static void EnsureCrystalOctaMesh()
        {
            if (_cachedCrystalOctaMesh != null) return;
            Vector3 top = new Vector3(0f, 1f, 0f);
            Vector3 bot = new Vector3(0f, -1f, 0f);
            Vector3[] eq = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f;
                eq[i] = new Vector3(Mathf.Cos(a) * 0.58f, 0f, Mathf.Sin(a) * 0.58f);
            }
            var verts = new List<Vector3>(36);
            var tris = new List<int>(36);
            for (int i = 0; i < 6; i++)
            {
                Vector3 a = eq[i];
                Vector3 b = eq[(i + 1) % 6];
                int bi = verts.Count;
                verts.Add(top); verts.Add(b); verts.Add(a);
                tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2);
                bi = verts.Count;
                verts.Add(bot); verts.Add(a); verts.Add(b);
                tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2);
            }
            _cachedCrystalOctaMesh = new Mesh { name = "MonarchArcaneCrystalMesh" };
            _cachedCrystalOctaMesh.SetVertices(verts);
            _cachedCrystalOctaMesh.SetTriangles(tris, 0);
            _cachedCrystalOctaMesh.RecalculateNormals();
            _cachedCrystalOctaMesh.RecalculateBounds();
        }

        private static void BuildFacetedCrystalCluster(Transform parent, Material mat, string prefix)
        {
            EnsureCrystalOctaMesh();

            Vector3[] shardOffsets =
            {
                new Vector3(0f, 0.18f, 0f),
                new Vector3(-0.12f, 0.08f, 0.06f),
                new Vector3(0.13f, 0.09f, -0.05f),
            };
            Vector3[] shardScales =
            {
                new Vector3(0.28f, 0.44f, 0.28f),
                new Vector3(0.16f, 0.27f, 0.16f),
                new Vector3(0.15f, 0.25f, 0.15f),
            };
            Vector3[] shardTilts =
            {
                new Vector3(8f, 20f, -6f),
                new Vector3(-18f, 65f, 24f),
                new Vector3(16f, -45f, -26f),
            };

            for (int i = 0; i < shardOffsets.Length; i++)
            {
                var shard = new GameObject($"{prefix}_{i}");
                shard.transform.SetParent(parent, false);
                shard.transform.localPosition = shardOffsets[i];
                shard.transform.localRotation = Quaternion.Euler(shardTilts[i]);
                shard.transform.localScale = shardScales[i];
                shard.AddComponent<MeshFilter>().sharedMesh = _cachedCrystalOctaMesh;
                var mr = shard.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void BuildFacetedArcaneCrystalCluster(Transform parent)
        {
            if (_cachedMonarchCrystalMat == null)
                _cachedMonarchCrystalMat = CreateCrystalMaterial(
                    new Color(0.24f, 0.78f, 1.0f, 1f),
                    new Color(0.18f, 0.68f, 1.0f) * 2.35f);

            BuildFacetedCrystalCluster(parent, _cachedMonarchCrystalMat, "ArcaneCrystalShard");
        }

        private static void BuildFacetedEmeraldCluster(Transform parent)
        {
            if (_cachedEmeraldCrystalMat == null)
                _cachedEmeraldCrystalMat = CreateCrystalMaterial(
                    new Color(0.14f, 0.88f, 0.42f, 1f),
                    new Color(0.10f, 0.95f, 0.40f) * 2.45f);

            BuildFacetedCrystalCluster(parent, _cachedEmeraldCrystalMat, "EmeraldCrystalShard");
        }

        private static float SampleTerrainY(float x, float z, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(x, fallbackY + 12f, z), Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.CompareTag("Player"))
                    return hit.point.y;
            }
            return WorldHeightField.GetHeight(x, z);
        }

        private static Material GetOrbMaterial(ItemRarity rarity)
        {
            if (OrbMaterials.TryGetValue(rarity, out var m) && m != null) return m;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(sh);
            Color c = ItemRarityPalette.GetTextColor(rarity);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * (rarity >= ItemRarity.Unique ? 3.2f : 1.9f));
            }
            OrbMaterials[rarity] = m;
            return m;
        }

        private static Material GetBeamMaterial(ItemRarity rarity)
        {
            if (BeamMaterials.TryGetValue(rarity, out var m) && m != null) return m;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(sh);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)RenderQueue.Transparent;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            Color c = ItemRarityPalette.GetTextColor(rarity);
            c.a = rarity >= ItemRarity.Unique ? 0.42f : (rarity == ItemRarity.Rare ? 0.32f : 0.20f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", ItemRarityPalette.GetTextColor(rarity) * 1.6f);
            }
            BeamMaterials[rarity] = m;
            return m;
        }
    }

    public class WorldLootOverlay : MonoBehaviour
    {
        private const float HiDpiScale = 0.3333333f;
        private const float PickupRange = 4.2f;
        private const float LabelVisibleRange = 36f;

        private Transform _canvasTransform;
        private Font _font;
        private Sprite _labelBgSprite;
        private RectTransform _overlayRoot;
        private readonly List<LabelWidget> _pool = new List<LabelWidget>();

        private class LabelWidget
        {
            public RectTransform root;
            public Image bgImg;
            public Image stripeImg;
            public Text labelText;
            public Button button;
            public WorldLootDrop boundDrop;
        }

        public void Initialize(Transform canvasTransform, Font font)
        {
            _canvasTransform = canvasTransform;
            _font = font;
            PoE2InventoryArt.EnsureInitialized();
            _labelBgSprite = PoE2InventoryArt.TooltipFrameSprite;

            var go = new GameObject("WorldLootLabelOverlay");
            go.transform.SetParent(_canvasTransform, false);
            go.transform.SetAsFirstSibling(); // Behind modal panels
            _overlayRoot = go.AddComponent<RectTransform>();
            _overlayRoot.anchorMin = Vector2.zero;
            _overlayRoot.anchorMax = Vector2.one;
            _overlayRoot.offsetMin = Vector2.zero;
            _overlayRoot.offsetMax = Vector2.zero;
        }

        private void Update()
        {
            if (_overlayRoot == null) return;

            var drops = WorldLootDrop.ActiveDrops;
            Camera cam = Camera.main;
            Transform player = HunterController.Instance != null ? HunterController.Instance.transform : null;

            bool hideOverlay = SystemUI.Instance != null && (SystemUI.Instance.IsCharacterSelectOpen || SystemUI.Instance.IsSkillTreeOpen);
            if (hideOverlay || cam == null || drops.Count == 0)
            {
                HideUnusedFrom(0);
                return;
            }

            // Find closest loot drop within pickup range for [E] prompt
            WorldLootDrop nearestDrop = null;
            float nearestDist = float.MaxValue;
            var visibleDrops = new List<(WorldLootDrop drop, Vector2 screenPos, float dist)>();

            for (int i = 0; i < drops.Count; i++)
            {
                WorldLootDrop d = drops[i];
                if (d == null || d.item == null) continue;

                float dist = player != null ? Vector3.Distance(player.position, d.transform.position) : 0f;
                if (dist > LabelVisibleRange) continue;

                if (dist <= PickupRange && dist < nearestDist)
                {
                    nearestDist = dist;
                    nearestDrop = d;
                }

                Vector3 sp = cam.WorldToScreenPoint(d.transform.position + Vector3.up * 0.78f);
                if (sp.z > 0.3f)
                {
                    visibleDrops.Add((d, new Vector2(sp.x, sp.y), dist));
                }
            }

            // Sort bottom-to-top so vertical de-overlap stacks cleanly upward
            visibleDrops.Sort((a, b) => a.screenPos.y.CompareTo(b.screenPos.y));
            var placedRects = new List<Rect>(visibleDrops.Count);

            float scaleY = Screen.height / 1080f;
            if (scaleY <= 0.01f) scaleY = 1f;
            float labelH = 26f * scaleY;

            for (int i = 0; i < visibleDrops.Count; i++)
            {
                var entry = visibleDrops[i];
                LabelWidget w = GetOrCreateWidget(i);
                w.boundDrop = entry.drop;
                w.root.gameObject.SetActive(true);

                ItemInstance it = entry.drop.item;
                bool isNearest = entry.drop == nearestDrop;
                string stackStr = it.stackCount > 1 ? $" x{it.stackCount}" : "";
                string prefix = isNearest ? "[E] " : "";
                string textStr = $"{prefix}{it.GetDisplayName()}{stackStr}";
                w.labelText.text = textStr;
                w.labelText.color = ItemRarityPalette.GetTextColor(it.rarity);

                float estWidth = Mathf.Clamp(textStr.Length * 7.6f + 26f, 118f, 320f);
                w.root.sizeDelta = new Vector2(estWidth, 24f);

                Color border = isNearest ? new Color(1f, 0.88f, 0.44f, 1f) : ItemRarityPalette.GetBorderColor(it.rarity);
                Color bg = ItemRarityPalette.GetGroundLabelBg(it.rarity);
                w.bgImg.color = Color.Lerp(bg, border, 0.25f);
                w.stripeImg.color = border;

                // De-overlap screen position
                Vector2 pos = entry.screenPos;
                float worldW = estWidth * scaleY;
                for (int tries = 0; tries < 8; tries++)
                {
                    Rect r = new Rect(pos.x - worldW * 0.5f, pos.y - labelH * 0.5f, worldW, labelH + 3f * scaleY);
                    bool collides = false;
                    for (int p = 0; p < placedRects.Count; p++)
                    {
                        if (r.Overlaps(placedRects[p]))
                        {
                            pos.y = placedRects[p].yMax + labelH * 0.5f + 3f * scaleY;
                            collides = true;
                            break;
                        }
                    }
                    if (!collides) break;
                }

                placedRects.Add(new Rect(pos.x - worldW * 0.5f, pos.y - labelH * 0.5f, worldW, labelH + 3f * scaleY));
                w.root.position = pos;
            }

            HideUnusedFrom(visibleDrops.Count);

            // Handle [E] pickup when near ground loot (even while walking around in 3rd person!)
            if (nearestDrop != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                if (SystemUI.Instance == null || !SystemUI.Instance.IsBlockingCameraRotation)
                {
                    nearestDrop.TryPickUp();
                }
            }
        }

        private LabelWidget GetOrCreateWidget(int idx)
        {
            while (_pool.Count <= idx)
            {
                var go = new GameObject($"LootLabel_{_pool.Count}");
                go.transform.SetParent(_overlayRoot, false);
                var rect = go.AddComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(180f, 24f);

                var bg = go.AddComponent<Image>();
                bg.sprite = _labelBgSprite;
                bg.type = Image.Type.Sliced;

                var stripeGo = new GameObject("RarityStripe");
                stripeGo.transform.SetParent(rect, false);
                var sRect = stripeGo.AddComponent<RectTransform>();
                sRect.anchorMin = new Vector2(0f, 0f);
                sRect.anchorMax = new Vector2(0f, 1f);
                sRect.pivot = new Vector2(0f, 0.5f);
                sRect.anchoredPosition = new Vector2(2f, 0f);
                sRect.sizeDelta = new Vector2(3f, -4f);
                var stripe = stripeGo.AddComponent<Image>();
                stripe.raycastTarget = false;

                var txtGo = new GameObject("Text");
                txtGo.transform.SetParent(rect, false);
                var tRect = txtGo.AddComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero;
                tRect.anchorMax = Vector2.one;
                tRect.offsetMin = Vector2.zero;
                tRect.offsetMax = Vector2.zero;
                tRect.localScale = Vector3.one * HiDpiScale;
                // Expand sizeDelta so 3x scale fits cleanly
                tRect.anchorMin = new Vector2(0.5f, 0.5f);
                tRect.anchorMax = new Vector2(0.5f, 0.5f);
                tRect.sizeDelta = new Vector2(320f * 3f, 24f * 3f);

                var txt = txtGo.AddComponent<Text>();
                txt.font = _font;
                txt.fontSize = 11 * 3;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.fontStyle = FontStyle.Bold;
                txt.raycastTarget = false;
                var ol = txtGo.AddComponent<Outline>();
                ol.effectColor = new Color(0f, 0f, 0f, 0.92f);
                ol.effectDistance = new Vector2(2f, -2f);

                var btn = go.AddComponent<Button>();
                btn.targetGraphic = bg;
                var widget = new LabelWidget
                {
                    root = rect,
                    bgImg = bg,
                    stripeImg = stripe,
                    labelText = txt,
                    button = btn
                };
                btn.onClick.AddListener(() =>
                {
                    if (widget.boundDrop == null) return;
                    Transform p = HunterController.Instance != null ? HunterController.Instance.transform : null;
                    if (p == null || Vector3.Distance(p.position, widget.boundDrop.transform.position) <= 8.5f)
                    {
                        widget.boundDrop.TryPickUp();
                    }
                    else
                    {
                        HunterStats.Instance?.NotifySystem("Move closer to pick up this item!");
                    }
                });

                _pool.Add(widget);
            }
            return _pool[idx];
        }

        private void HideUnusedFrom(int startIdx)
        {
            for (int i = startIdx; i < _pool.Count; i++)
            {
                if (_pool[i].root != null && _pool[i].root.gameObject.activeSelf)
                {
                    _pool[i].boundDrop = null;
                    _pool[i].root.gameObject.SetActive(false);
                }
            }
        }
    }
}
