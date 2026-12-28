using System.Collections;
using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Inventory;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SoloLeveling.World
{
    /// <summary>
    /// Controls the Zone 1 Boss Portal Sanctuary atop the elongated Apex Storm Barrow plateau:
    ///   1. Dormant State: Weathered Ancient Stone Arch with an empty obsidian emerald pedestal in front.
    ///   2. Emerald Insertion ([E]): Consumes "Witch's Portal Emerald" (mat_witch_emerald) from Inventory.
    ///      If the portal was previously shattered by lightning after a failed boss attempt, inserting
    ///      the emerald restores the broken stone arch back to whole before opening the vortex!
    ///   3. 4-Shot Cinematic Cutscene:
    ///      - Shot 1: Faceted 3D emerald locks into the pedestal socket (restoring any broken ruins),
    ///                shoots an energy beam into the arch, and ignites the swirling portal vortex.
    ///      - Shot 2: Gorgoroth, Stormtusk Monarch (Boar_Boss) marches heavily out through the vortex.
    ///      - Shot 3: Heroic roar — Gorgoroth rears his massive siege tusks and unleashes Boss_Roar_Enrage.
    ///      - Shot 4: Camera pulls wide to frame the stone arch & storm sky; electric static gathers at
    ///                the keystone, then a massive multi-stroke lightning bolt slams straight down into
    ///                the arch, shattering it into broken pillar stumps & falling stone chunks on the ground!
    ///   4. On player defeat/respawn: Boss despawns, shattered stone ruins stay, and the emerald is
    ///      refunded to Inventory so inserting it again restores the portal and restarts the encounter.
    /// </summary>
    public class BossPortalGate : MonoBehaviour
    {
        public const string EmeraldItemId = "mat_witch_emerald";
        private const string DefaultBossUniqueKey = "boar_monarch_gorgoroth";

        [Header("Boss & Portal References")]
        public GameObject boarBossPrefab;
        public Transform archTransform;
        public Transform pedestalSocketPoint;
        public GameObject brokenPillarPrefab;
        public Material archStoneMaterial;

        [Header("Victory Cutscene — Magician & Class Weapon Drops")]
        public GameObject wizardNpcPrefab;
        public GameObject knightBossWeaponPrefab;
        public GameObject archerBossWeaponPrefab;
        public GameObject ninjaBossWeaponPrefab;

        [Header("Arena Tuning")]
        public float interactRadius = 3.8f;
        public float clearNearbyMonstersRadius = 36.0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticMaterials()
        {
            _cachedEmeraldMat = null;
            _cachedPedestalRuneMat = null;
            _cachedObsidianPedestalMat = null;
            _cachedVortexOuterMat = null;
            _cachedVortexCoreMat = null;
            _cachedOctahedronMesh = null;
            _cachedPortalDiscMesh = null;
            _cachedPortalRingMesh = null;
            _cachedRubbleMeshes = null;
            _cachedCutsceneBeamMats.Clear();
            _cachedArcaneStrikeClip = null;
        }

        private static readonly Dictionary<int, Material> _cachedCutsceneBeamMats = new Dictionary<int, Material>();
        private static AudioClip _cachedArcaneStrikeClip;

        private static Material _cachedEmeraldMat;
        private static Material _cachedPedestalRuneMat;
        private static Material _cachedObsidianPedestalMat;
        private static Material _cachedVortexOuterMat;
        private static Material _cachedVortexCoreMat;
        private static Mesh _cachedOctahedronMesh;
        private static Mesh _cachedPortalDiscMesh;
        private static Mesh _cachedPortalRingMesh;
        private static Mesh[] _cachedRubbleMeshes;

        private class FallingStoneChunk
        {
            public Transform tf;
            public Vector3 originLocal;
            public Vector3 velocity;
            public Vector3 angularVel;
            public float halfHeight;
            public bool bounced;
            public bool settled;
        }

        private Transform _pedestalRoot;
        private Transform _socketedGemVisual;
        private Light _pedestalGlowLight;

        private Transform _portalApertureCenter;
        private Transform _vortexRoot;
        private Light _portalVortexLight;
        private ParticleSystem _portalSwirlParticles;
        private GameObject _portalEnergyBeam;

        private GameObject _destroyedRuinsRoot;
        private ParticleSystem _ruinsSmokeParticles;
        private readonly List<FallingStoneChunk> _rubbleChunks = new List<FallingStoneChunk>();
        private Coroutine _rubblePhysicsRoutine;

        private AudioSource _portalAudio;
        private AudioClip _portalHumClip;
        private AudioClip _portalShatterClip;

        private BoarBossEnemy _spawnedBoss;
        private BoarHealthAndXP _spawnedBossHealth;
        private Coroutine _cutsceneRoutine;

        private bool _emeraldSocketed;
        private bool _portalShattered;
        private bool _bossDefeated;
        private bool _specialBossRewardsClaimed;
        private bool _isCutscenePlaying;
        private bool _isDuelIsolated;
        private bool _showingPrompt;
        private bool _hookedPlayerRespawn;

        private Coroutine _restoreMonstersRoutine;
        private readonly List<GameObject> _clearedSummitMonsters = new List<GameObject>();

        private GameObject _activeCutsceneWizard;
        private GameObject _activeCutsceneFxRoot;
        private GameObject _activeDialogueCanvasGo;

        private void Awake()
        {
            if (archTransform == null)
            {
                Transform found = transform.Find("ApexBarrow_AncientThunderArch");
                if (found != null) archTransform = found;
            }
            if (archStoneMaterial == null && archTransform != null)
            {
                var r = archTransform.GetComponentInChildren<MeshRenderer>(true);
                if (r != null) archStoneMaterial = r.sharedMaterial;
            }

            EnsurePortalHierarchyBuilt();
            EnsureAudioClips();
            SetVortexActiveImmediate(false);
            UpdatePedestalSocketVisualState(socketed: false);
            if (_destroyedRuinsRoot != null) _destroyedRuinsRoot.SetActive(false);
        }

        private void Start()
        {
            TryHookPlayerRespawn();
        }

        private void OnDestroy()
        {
            UnhookBossEvents();
            CleanupDeathCutsceneProps();
            if (_isDuelIsolated)
            {
                _isDuelIsolated = false;
                ZoneEnemySpawner.SuppressSpawnsForBossDuel = false;
                WorldMonsterSpawner.SuppressSpawnsForBossDuel = false;
            }
            if (_hookedPlayerRespawn && HunterStats.Instance != null)
            {
                HunterStats.Instance.OnPlayerRespawned -= HandlePlayerRespawned;
                _hookedPlayerRespawn = false;
            }
        }

        private void TryHookPlayerRespawn()
        {
            if (_hookedPlayerRespawn || HunterStats.Instance == null) return;
            HunterStats.Instance.OnPlayerRespawned += HandlePlayerRespawned;
            _hookedPlayerRespawn = true;
            if (!_specialBossRewardsClaimed && HunterStats.Instance.HasClaimedFirstBossReward(DefaultBossUniqueKey))
                _specialBossRewardsClaimed = true;
        }

        private void Update()
        {
            TryHookPlayerRespawn();

            if (_socketedGemVisual != null && _socketedGemVisual.gameObject.activeSelf && pedestalSocketPoint != null)
            {
                _socketedGemVisual.Rotate(Vector3.up, 64f * Time.deltaTime, Space.World);
                float bob = Mathf.Sin(Time.time * 2.8f) * 0.045f;
                _socketedGemVisual.position = pedestalSocketPoint.position + Vector3.up * (0.24f + bob);
            }

            if (_isCutscenePlaying || (_spawnedBossHealth != null && !_spawnedBossHealth.IsDead))
            {
                ClearPromptIfNeeded();
                return;
            }

            if (SystemUI.Instance != null && (SystemUI.Instance.IsCharacterSelectOpen || SystemUI.Instance.IsBlockingCameraRotation))
            {
                ClearPromptIfNeeded();
                return;
            }

            var hc = HunterController.Instance;
            if (hc == null || hc.IsInCutscene)
            {
                ClearPromptIfNeeded();
                return;
            }

            Vector3 interactOrigin = pedestalSocketPoint != null
                ? pedestalSocketPoint.position
                : transform.position + transform.forward * 3.65f;

            float dist = Vector3.Distance(hc.transform.position, interactOrigin);
            if (dist <= interactRadius)
            {
                bool hasEmerald = _emeraldSocketed || (InventoryManager.Instance != null && InventoryManager.Instance.HasItemInGrid(EmeraldItemId));
                _showingPrompt = true;

                if (_emeraldSocketed)
                {
                    SystemUI.Instance?.ShowInteractPrompt("[E] Activate Emerald — Rebuild Portal & Summon Boss");
                }
                else if (hasEmerald)
                {
                    SystemUI.Instance?.ShowInteractPrompt("[E] Insert Witch's Portal Emerald");
                }
                else
                {
                    SystemUI.Instance?.ShowInteractPrompt("[Locked] Requires Witch's Portal Emerald");
                }

                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                {
                    TryActivatePortal(hc);
                }
            }
            else
            {
                ClearPromptIfNeeded();
            }
        }

        private void ClearPromptIfNeeded()
        {
            if (!_showingPrompt) return;
            _showingPrompt = false;
            SystemUI.Instance?.ShowInteractPrompt(null);
        }

        private void TryActivatePortal(HunterController hc)
        {
            if (_isCutscenePlaying || (_spawnedBossHealth != null && !_spawnedBossHealth.IsDead)) return;

            bool firstTimeInsert = !_emeraldSocketed;
            if (firstTimeInsert)
            {
                if (InventoryManager.Instance == null || !InventoryManager.Instance.TryConsumeItemFromGrid(EmeraldItemId, 1))
                {
                    if (ProceduralSFX.Instance != null)
                        ProceduralSFX.Instance.Play("block", 0.05f);

                    Vector3 msgPos = (pedestalSocketPoint != null ? pedestalSocketPoint.position : transform.position) + Vector3.up * 1.4f;
                    FloatingTextManager.SpawnText(msgPos, "MISSING WITCH'S EMERALD", new Color(0.95f, 0.46f, 0.34f), 20);
                    HunterStats.Instance?.NotifySystem("Portalul este sigilat! Ai nevoie de Witch's Portal Emerald din cabana vrăjitoarei Morwenna.");
                    return;
                }

                _emeraldSocketed = true;
            }

            _bossDefeated = false;
            ClearPromptIfNeeded();
            _cutsceneRoutine = StartCoroutine(PlayPortalAwakeningAndBossCutsceneRoutine(hc, firstTimeInsert));
        }

        private IEnumerator PlayPortalAwakeningAndBossCutsceneRoutine(HunterController hc, bool firstTimeInsert)
        {
            _isCutscenePlaying = true;
            SuppressNearbySummitMonsters();

            if (ThirdPersonCamera.Instance != null)
                ThirdPersonCamera.Instance.ClearLockOn();

            Vector3 portalOrigin = transform.position;
            portalOrigin.y = WorldHeightField.GetHeight(portalOrigin.x, portalOrigin.z);
            Vector3 portalOutDir = transform.forward;
            portalOutDir.y = 0f;
            if (portalOutDir.sqrMagnitude < 0.01f) portalOutDir = Vector3.forward;
            portalOutDir.Normalize();
            Vector3 portalRight = Vector3.Cross(Vector3.up, portalOutDir).normalized;

            Vector3 apertureWorld = _portalApertureCenter != null
                ? _portalApertureCenter.position
                : portalOrigin + Vector3.up * 2.95f;
            Vector3 archTopWorld = apertureWorld + Vector3.up * 2.05f;
            Vector3 socketWorld = pedestalSocketPoint != null
                ? pedestalSocketPoint.position
                : portalOrigin + portalOutDir * 3.65f - portalRight * 2.55f + Vector3.up * 1.24f;

            // Place player cleanly in arena stance in front of the portal facing the archway
            Vector3 playerStandPos = portalOrigin + portalOutDir * 10.6f - portalRight * 1.8f;
            playerStandPos.y = WorldHeightField.GetHeight(playerStandPos.x, playerStandPos.z);
            if (hc != null)
            {
                var cc = hc.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                hc.transform.position = playerStandPos + Vector3.up * 0.04f;
                hc.transform.rotation = Quaternion.LookRotation((portalOrigin - playerStandPos).normalized, Vector3.up);
                if (cc != null) cc.enabled = true;
                hc.SetCutsceneLock(true, apertureWorld);
            }

            // =====================================================================================
            // SHOT 1 (0.0s -> 1.85s): Emerald Sockets / Pulses -> Restores Ruined Arch -> Vortex Opens!
            // =====================================================================================
            UpdatePedestalSocketVisualState(socketed: true, lightIntensityOverride: 0.9f);
            if (_socketedGemVisual != null)
            {
                if (firstTimeInsert)
                {
                    _socketedGemVisual.position = socketWorld + Vector3.up * 0.85f;
                    _socketedGemVisual.localScale = Vector3.one * 0.05f;
                }
                else
                {
                    _socketedGemVisual.position = socketWorld + Vector3.up * 0.24f;
                    _socketedGemVisual.localScale = Vector3.one * 0.34f;
                }
            }

            Vector3 shot1Focus = Vector3.Lerp(socketWorld, apertureWorld, 0.52f);
            Vector3 shot1Pos = socketWorld + portalOutDir * 4.8f + portalRight * 2.9f + Vector3.up * 1.50f;
            ClampCameraAboveTerrain(ref shot1Pos, 0.70f);
            Quaternion shot1Rot = Quaternion.LookRotation((shot1Focus - shot1Pos).normalized, Vector3.up);
            ThirdPersonCamera.Instance?.SetCutsceneCamera(shot1Pos, shot1Rot, fov: 48f, blendSpeed: 3.4f);

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("loot_rare", 0.04f);

            Color emeraldHdr = new Color(0.18f, 1.0f, 0.48f);

            float tSocket = 0f;
            while (tSocket < 0.55f)
            {
                tSocket += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tSocket / 0.55f));
                if (_socketedGemVisual != null)
                {
                    if (firstTimeInsert)
                    {
                        _socketedGemVisual.position = Vector3.Lerp(socketWorld + Vector3.up * 0.85f, socketWorld + Vector3.up * 0.24f, u);
                        _socketedGemVisual.localScale = Vector3.one * Mathf.Lerp(0.12f, 0.34f, u);
                    }
                    else
                    {
                        float pulse = 1.0f + Mathf.Sin(u * Mathf.PI) * 0.34f;
                        _socketedGemVisual.localScale = Vector3.one * (0.34f * pulse);
                    }
                }
                if (_pedestalGlowLight != null)
                    _pedestalGlowLight.intensity = Mathf.Lerp(0.9f, 2.4f, u);
                yield return null;
            }

            CombatVFX.SpawnHitSparks(socketWorld + Vector3.up * 0.24f, emeraldHdr, 24);
            CombatVFX.SpawnShockwaveRing(socketWorld + Vector3.up * 0.1f, emeraldHdr, 3.2f, 0.35f);
            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("equip", 0.03f);
            ThirdPersonCamera.Instance?.TriggerShake(0.08f, 0.20f);

            SetEnergyBeamActive(true, socketWorld + Vector3.up * 0.26f, apertureWorld);

            // If the portal had been shattered on a previous failed attempt, restore the intact stone arch now!
            if (_portalShattered || (archTransform != null && !archTransform.gameObject.activeSelf))
            {
                RestoreIntactArchFromRuins(apertureWorld, emeraldHdr);
                yield return new WaitForSeconds(0.28f);
            }

            SetVortexActiveImmediate(true);
            if (_portalAudio != null && _portalHumClip != null)
            {
                _portalAudio.clip = _portalHumClip;
                _portalAudio.loop = true;
                _portalAudio.volume = 0.45f;
                _portalAudio.pitch = 0.95f;
                _portalAudio.Play();
            }

            float tOpen = 0f;
            while (tOpen < 1.00f)
            {
                tOpen += Time.deltaTime;
                float u = Mathf.Clamp01(tOpen / 1.00f);
                float scaleCurve = u < 0.8f
                    ? Mathf.SmoothStep(0.02f, 1.08f, u / 0.8f)
                    : Mathf.Lerp(1.08f, 1.0f, (u - 0.8f) / 0.2f);
                if (_vortexRoot != null)
                    _vortexRoot.localScale = Vector3.one * scaleCurve;
                if (_portalVortexLight != null)
                    _portalVortexLight.intensity = Mathf.Lerp(0.5f, 8.5f, u);
                yield return null;
            }

            SetEnergyBeamActive(false, Vector3.zero, Vector3.zero);
            CombatVFX.SpawnShockwaveRing(apertureWorld, emeraldHdr, 5.4f, 0.42f);
            CombatVFX.SpawnHitSparks(apertureWorld, new Color(0.52f, 0.24f, 1.0f), 26);

            // =====================================================================================
            // SHOT 2 (1.85s -> 3.80s): Gorgoroth Marches Heavily Through the Portal Vortex!
            // =====================================================================================
            Vector3 bossStartPos = portalOrigin - portalOutDir * 2.35f;
            bossStartPos.y = WorldHeightField.GetHeight(portalOrigin.x, portalOrigin.z);
            Vector3 bossStopPos = portalOrigin + portalOutDir * 5.25f;
            bossStopPos.y = WorldHeightField.GetHeight(bossStopPos.x, bossStopPos.z);

            SpawnBoarBossForIntro(bossStartPos, portalOutDir);

            Vector3 shot2Focus = portalOrigin + portalOutDir * 2.4f + Vector3.up * 2.05f;
            Vector3 shot2Pos = portalOrigin + portalOutDir * 8.8f - portalRight * 3.7f + Vector3.up * 1.55f;
            ClampCameraAboveTerrain(ref shot2Pos, 0.65f);
            Quaternion shot2Rot = Quaternion.LookRotation((shot2Focus - shot2Pos).normalized, Vector3.up);
            ThirdPersonCamera.Instance?.SetCutsceneCamera(shot2Pos, shot2Rot, fov: 44f, blendSpeed: 2.6f);

            CombatVFX.SpawnHitSparks(apertureWorld, emeraldHdr, 30);
            CombatVFX.SpawnSandDustCloud(portalOrigin + portalOutDir * 0.6f, 1.4f);
            ThirdPersonCamera.Instance?.TriggerShake(0.11f, 0.28f);

            if (_spawnedBoss != null)
                _spawnedBoss.SetCutsceneWalking(true);

            const float walkDuration = 1.90f;
            float walkElapsed = 0f;
            int stompStep = 0;
            float[] stompTimes = { 0.35f, 0.85f, 1.35f, 1.78f };

            while (walkElapsed < walkDuration)
            {
                walkElapsed += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(walkElapsed / walkDuration));

                if (_spawnedBoss != null)
                {
                    Vector3 cur = Vector3.Lerp(bossStartPos, bossStopPos, u);
                    cur.y = WorldHeightField.GetHeight(cur.x, cur.z);
                    _spawnedBoss.transform.position = cur;
                    _spawnedBoss.transform.rotation = Quaternion.LookRotation(portalOutDir, Vector3.up);
                    _spawnedBoss.transform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1.0f, Mathf.Clamp01(u * 1.6f));
                }

                if (stompStep < stompTimes.Length && walkElapsed >= stompTimes[stompStep])
                {
                    stompStep++;
                    Vector3 hoofPos = _spawnedBoss != null ? _spawnedBoss.transform.position : portalOrigin;
                    CombatVFX.SpawnSandDustCloud(hoofPos, 0.95f);
                    if (ProceduralSFX.Instance != null)
                        ProceduralSFX.Instance.Play("leap_slam", 0.08f);
                    ThirdPersonCamera.Instance?.TriggerShake(0.08f, 0.16f);
                }

                Vector3 liveFocus = (_spawnedBoss != null ? _spawnedBoss.transform.position : bossStopPos) + Vector3.up * 1.95f;
                Quaternion trackRot = Quaternion.LookRotation((liveFocus - shot2Pos).normalized, Vector3.up);
                ThirdPersonCamera.Instance?.SetCutsceneCamera(shot2Pos, trackRot, fov: 44f, blendSpeed: 3.2f);

                yield return null;
            }

            if (_spawnedBoss != null)
                _spawnedBoss.SetCutsceneWalking(false);

            // =====================================================================================
            // SHOT 3 (3.80s -> 4.90s): Close Hero Angle — Gorgoroth Unleashes Monstrous Roar!
            // =====================================================================================
            Vector3 bossHeadFocus = bossStopPos + Vector3.up * 2.25f;
            Vector3 shot3Pos = bossStopPos + portalOutDir * 5.8f + portalRight * 2.0f + Vector3.up * 1.28f;
            ClampCameraAboveTerrain(ref shot3Pos, 0.55f);
            Quaternion shot3Rot = Quaternion.LookRotation((bossHeadFocus - shot3Pos).normalized, Vector3.up);
            ThirdPersonCamera.Instance?.SetCutsceneCamera(shot3Pos, shot3Rot, fov: 46f, blendSpeed: 3.2f);

            if (hc != null)
                hc.SetCutsceneLock(true, bossStopPos + Vector3.up * 1.6f);

            yield return new WaitForSeconds(0.18f);

            if (_spawnedBoss != null)
                _spawnedBoss.TriggerCutsceneRoar();

            CombatVFX.SpawnShockwaveRing(bossStopPos + Vector3.up * 0.22f, new Color(1.0f, 0.26f, 0.36f), 7.5f, 0.48f);
            CombatVFX.SpawnSandDustCloud(bossStopPos, 1.65f);
            ThirdPersonCamera.Instance?.TriggerShake(0.18f, 0.55f);

            FloatingTextManager.SpawnText(
                bossStopPos + Vector3.up * 4.25f,
                "GORGOROTH, STORMTUSK MONARCH",
                new Color(1.0f, 0.36f, 0.24f),
                26);

            yield return new WaitForSeconds(0.92f);

            // =====================================================================================
            // SHOT 4A (4.90s -> 5.50s): Pull Camera Wide & Tilt Up Toward the Stone Arch + Storm Sky!
            //                           Static Lightning Crackles at the Arch Keystone Before Impact!
            // =====================================================================================
            Vector3 shot4Pos = portalOrigin + portalOutDir * 13.8f + portalRight * 4.2f + Vector3.up * 1.50f;
            ClampCameraAboveTerrain(ref shot4Pos, 0.70f);
            // Frame the entire portal arch + sky above it clearly, with Gorgoroth in the lower foreground
            Vector3 shot4SkyFocus = apertureWorld + Vector3.up * 2.45f;
            Quaternion shot4Rot = Quaternion.LookRotation((shot4SkyFocus - shot4Pos).normalized, Vector3.up);
            ThirdPersonCamera.Instance?.SetCutsceneCamera(shot4Pos, shot4Rot, fov: 58f, blendSpeed: 4.8f);

            Color lightningCyan = new Color(0.55f, 0.94f, 1.0f);
            // Let the camera finish framing the sky & arch while storm electricity visibly gathers at the keystone (0.58s)!
            float tCharge = 0f;
            while (tCharge < 0.58f)
            {
                tCharge += Time.deltaTime;
                if (Mathf.FloorToInt(tCharge * 12f) != Mathf.FloorToInt((tCharge - Time.deltaTime) * 12f))
                {
                    CombatVFX.SpawnHitSparks(archTopWorld + Random.insideUnitSphere * 0.65f, lightningCyan, 10);
                }
                if (_portalVortexLight != null)
                    _portalVortexLight.intensity = 12f + Mathf.Sin(tCharge * 38f) * 4f;
                yield return null;
            }
            CombatVFX.SpawnShockwaveRing(archTopWorld, lightningCyan, 4.2f, 0.32f);

            // =====================================================================================
            // SHOT 4B (5.50s -> 7.25s): BLINDING MULTI-BOLT LIGHTNING STRIKE SHATTERS THE PORTAL!
            //                           Stone Arch Collapses into Broken Stumps & Falling Rubble!
            // =====================================================================================
            var lightningMgr = FindFirstObjectByType<StormLightningManager>();
            if (lightningMgr != null)
            {
                lightningMgr.TriggerScriptedStrike(
                    archTopWorld,
                    widthMultiplier: 2.35f,
                    flashIntensityMultiplier: 3.2f,
                    cameraShake: 0.30f,
                    thunderVolumeBoost: 2.0f,
                    durationMultiplier: 3.2f);

                // Second heavy bolt slams into the portal center 0.16s later so the lightning is 100% unmistakable!
                StartCoroutine(DelayedSecondaryPortalBoltRoutine(lightningMgr, apertureWorld + Vector3.up * 0.6f, 0.16f));
            }
            else
            {
                ThirdPersonCamera.Instance?.TriggerShake(0.30f, 0.55f);
            }

            if (_portalAudio != null)
            {
                _portalAudio.Stop();
                _portalAudio.loop = false;
                if (_portalShatterClip != null)
                    _portalAudio.PlayOneShot(_portalShatterClip, 0.95f);
            }

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("leap_slam", 0.05f);

            CombatVFX.SpawnShockwaveRing(archTopWorld, lightningCyan, 9.2f, 0.52f);
            CombatVFX.SpawnShockwaveRing(portalOrigin + Vector3.up * 0.25f, new Color(0.85f, 0.95f, 1.0f), 7.6f, 0.48f);
            CombatVFX.SpawnHitSparks(archTopWorld, lightningCyan, 48);
            CombatVFX.SpawnHitSparks(apertureWorld, emeraldHdr, 32);
            CombatVFX.SpawnSandDustCloud(portalOrigin, 2.2f);

            // Physically shatter the stone arch into broken stumps & falling stone chunks right as lightning hits!
            ShatterArchIntoFallingRubble(portalOrigin, portalOutDir, portalRight);

            // Collapse the vortex flash rapidly as the arch breaks apart
            float tCollapse = 0f;
            while (tCollapse < 0.24f)
            {
                tCollapse += Time.deltaTime;
                float u = Mathf.Clamp01(tCollapse / 0.24f);
                if (_vortexRoot != null)
                {
                    float sx = Mathf.Lerp(1.15f, 0.01f, u * u);
                    float sy = Mathf.Lerp(1.22f, 0.02f, u);
                    _vortexRoot.localScale = new Vector3(sx, sy, sx);
                }
                if (_portalVortexLight != null)
                {
                    _portalVortexLight.color = lightningCyan;
                    _portalVortexLight.intensity = Mathf.Lerp(26f, 0f, u);
                }
                yield return null;
            }

            SetVortexActiveImmediate(false);
            UpdatePedestalSocketVisualState(socketed: _emeraldSocketed, lightIntensityOverride: 0.65f);

            // Hold camera clearly on the lightning crackling & stone chunks crashing onto the ground (~1.45s)!
            yield return new WaitForSeconds(1.45f);

            // =====================================================================================
            // STEP 5: Smoothly Blend Camera Back Behind Player & Begin the Hilltop Boss Fight!
            // =====================================================================================
            Vector3 arenaCenter = new Vector3(
                StormHillsHeightField.BossArenaCenterXZ.x,
                WorldHeightField.GetHeight(StormHillsHeightField.BossArenaCenterXZ.x, StormHillsHeightField.BossArenaCenterXZ.y),
                StormHillsHeightField.BossArenaCenterXZ.y);

            if (_spawnedBoss != null)
                _spawnedBoss.SetArenaHomeAnchor(arenaCenter, arenaLeashRange: 42f);

            Vector3 finalLookTarget = _spawnedBoss != null
                ? _spawnedBoss.transform.position + Vector3.up * 1.85f
                : bossHeadFocus;

            ThirdPersonCamera.Instance?.ReleaseCutsceneCamera(blendSpeed: 2.0f, lookAtFromPlayer: finalLookTarget);
            yield return new WaitForSeconds(0.80f);

            if (hc != null)
                hc.SetCutsceneLock(false);

            if (_spawnedBoss != null)
                _spawnedBoss.SetIntroCutsceneActive(false);

            _isCutscenePlaying = false;
            _cutsceneRoutine = null;

            HunterStats.Instance?.NotifySystem("Un fulger a spulberat portalul în urma lui Gorgoroth! Învinge-l!");
        }

        private static IEnumerator DelayedSecondaryPortalBoltRoutine(StormLightningManager mgr, Vector3 targetPos, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (mgr != null)
            {
                mgr.TriggerScriptedStrike(
                    targetPos,
                    widthMultiplier: 1.85f,
                    flashIntensityMultiplier: 2.2f,
                    cameraShake: 0.22f,
                    thunderVolumeBoost: 1.4f,
                    durationMultiplier: 2.6f);
            }
        }

        // =========================================================================================
        // PHYSICAL STONE ARCH SHATTERING & FALLING RUBBLE + EMERALD RESTORATION
        // =========================================================================================
        private void ShatterArchIntoFallingRubble(Vector3 portalOrigin, Vector3 portalOutDir, Vector3 portalRight)
        {
            _portalShattered = true;

            if (archTransform != null)
                archTransform.gameObject.SetActive(false);

            if (_destroyedRuinsRoot != null)
                _destroyedRuinsRoot.SetActive(true);

            if (_ruinsSmokeParticles != null)
                _ruinsSmokeParticles.Play();

            if (_rubblePhysicsRoutine != null)
            {
                StopCoroutine(_rubblePhysicsRoutine);
                _rubblePhysicsRoutine = null;
            }

            // Reset each stone chunk up into the arch curve and blast them outward & downward onto the terrain!
            for (int i = 0; i < _rubbleChunks.Count; i++)
            {
                FallingStoneChunk c = _rubbleChunks[i];
                if (c.tf == null) continue;

                c.tf.localPosition = c.originLocal;
                c.tf.localRotation = Quaternion.Euler((i * 47) % 360, (i * 83) % 360, (i * 29) % 360);

                // Radial burst outward from keystone center + slight forward scatter into the arena
                float sideSign = (c.originLocal.x >= 0f) ? 1f : -1f;
                if (Mathf.Abs(c.originLocal.x) < 0.35f) sideSign = (i % 2 == 0) ? 1f : -1f;

                float fwdBias = (i % 3 == 0) ? 1.0f : (i % 3 == 1 ? -0.65f : 0.45f);
                Vector3 burstWorld = portalRight * (sideSign * Random.Range(1.4f, 4.4f))
                                   + portalOutDir * (fwdBias * Random.Range(1.2f, 4.6f))
                                   + Vector3.up * Random.Range(1.8f, 4.8f);

                c.velocity = burstWorld;
                c.angularVel = new Vector3(
                    Random.Range(-280f, 280f),
                    Random.Range(-240f, 240f),
                    Random.Range(-280f, 280f));
                c.bounced = false;
                c.settled = false;
            }

            _rubblePhysicsRoutine = StartCoroutine(SimulateFallingStoneChunksRoutine());
        }

        private IEnumerator SimulateFallingStoneChunksRoutine()
        {
            const float gravity = -24.0f;
            float elapsed = 0f;
            bool anyMoving = true;

            while (anyMoving && elapsed < 3.5f)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                anyMoving = false;

                for (int i = 0; i < _rubbleChunks.Count; i++)
                {
                    FallingStoneChunk c = _rubbleChunks[i];
                    if (c.tf == null || c.settled) continue;

                    anyMoving = true;
                    c.velocity.y += gravity * dt;
                    Vector3 worldPos = c.tf.position + c.velocity * dt;
                    c.tf.Rotate(c.angularVel * dt, Space.Self);

                    float groundY = WorldHeightField.GetHeight(worldPos.x, worldPos.z) + c.halfHeight * 0.55f;
                    if (worldPos.y <= groundY)
                    {
                        worldPos.y = groundY;
                        if (!c.bounced && Mathf.Abs(c.velocity.y) > 3.2f)
                        {
                            c.bounced = true;
                            c.velocity.y = Mathf.Abs(c.velocity.y) * 0.28f;
                            c.velocity.x *= 0.52f;
                            c.velocity.z *= 0.52f;
                            c.angularVel *= 0.45f;
                            CombatVFX.SpawnSandDustCloud(new Vector3(worldPos.x, groundY, worldPos.z), 0.52f);
                            if (i % 3 == 0 && ProceduralSFX.Instance != null)
                                ProceduralSFX.Instance.Play("hit", 0.14f);
                        }
                        else
                        {
                            c.velocity = Vector3.zero;
                            c.angularVel = Vector3.zero;
                            c.settled = true;
                        }
                    }

                    c.tf.position = worldPos;
                }

                yield return null;
            }

            _rubblePhysicsRoutine = null;
        }

        private void RestoreIntactArchFromRuins(Vector3 apertureWorld, Color emeraldHdr)
        {
            if (_rubblePhysicsRoutine != null)
            {
                StopCoroutine(_rubblePhysicsRoutine);
                _rubblePhysicsRoutine = null;
            }

            if (_ruinsSmokeParticles != null)
                _ruinsSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            if (_destroyedRuinsRoot != null)
                _destroyedRuinsRoot.SetActive(false);

            if (archTransform != null)
                archTransform.gameObject.SetActive(true);

            _portalShattered = false;

            CombatVFX.SpawnShockwaveRing(apertureWorld, emeraldHdr, 6.2f, 0.45f);
            CombatVFX.SpawnHitSparks(apertureWorld, emeraldHdr, 36);
            CombatVFX.SpawnHitSparks(transform.position + Vector3.up * 0.5f, emeraldHdr, 24);
            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("levelup", 0.05f);
            ThirdPersonCamera.Instance?.TriggerShake(0.10f, 0.24f);
        }

        private static void ClampCameraAboveTerrain(ref Vector3 camPos, float minClearance)
        {
            float groundY = WorldHeightField.GetHeight(camPos.x, camPos.z) + minClearance;
            if (camPos.y < groundY) camPos.y = groundY;
        }

        private void SpawnBoarBossForIntro(Vector3 startPos, Vector3 forwardDir)
        {
            UnhookBossEvents();
            if (_spawnedBoss != null)
            {
                Destroy(_spawnedBoss.gameObject);
                _spawnedBoss = null;
                _spawnedBossHealth = null;
            }

            GameObject prefab = boarBossPrefab;
            if (prefab == null)
                prefab = Resources.Load<GameObject>("Prefabs/Boar_Boss");

            if (prefab == null)
            {
                Debug.LogError("[BossPortalGate] Boar_Boss prefab reference is missing! Rebuild Zone 1 or assign boarBossPrefab.");
                return;
            }

            Quaternion rot = Quaternion.LookRotation(forwardDir, Vector3.up);
            GameObject inst = Instantiate(prefab, startPos, rot);
            inst.name = "[ZONE 1 BOSS] Gorgoroth, Stormtusk Monarch";

            _spawnedBoss = inst.GetComponent<BoarBossEnemy>();
            _spawnedBossHealth = inst.GetComponent<BoarHealthAndXP>();

            Vector3 arenaCenter = new Vector3(
                StormHillsHeightField.BossArenaCenterXZ.x,
                WorldHeightField.GetHeight(StormHillsHeightField.BossArenaCenterXZ.x, StormHillsHeightField.BossArenaCenterXZ.y),
                StormHillsHeightField.BossArenaCenterXZ.y);

            if (_spawnedBoss != null)
            {
                _spawnedBoss.SetArenaHomeAnchor(arenaCenter, arenaLeashRange: 42f);
                _spawnedBoss.SetIntroCutsceneActive(true);
            }

            if (_spawnedBossHealth != null)
            {
                _spawnedBossHealth.deferDeathDissolveForCutscene = !HasSeenVictoryCutscene(_spawnedBossHealth);
                _spawnedBossHealth.OnBoarDied += HandleBossDefeated;
            }
        }

        private static string ResolveBossUniqueKey(BoarHealthAndXP bossHealth)
        {
            return bossHealth != null && !string.IsNullOrEmpty(bossHealth.bossUniqueKey)
                ? bossHealth.bossUniqueKey
                : DefaultBossUniqueKey;
        }

        private bool HasSeenVictoryCutscene(BoarHealthAndXP bossHealth = null)
        {
            string bossKey = ResolveBossUniqueKey(bossHealth);
            return _specialBossRewardsClaimed
                || (HunterStats.Instance != null && HunterStats.Instance.HasClaimedFirstBossReward(bossKey));
        }

        private void UnhookBossEvents()
        {
            if (_spawnedBossHealth != null)
                _spawnedBossHealth.OnBoarDied -= HandleBossDefeated;
        }

        private void HandleBossDefeated(BoarHealthAndXP deadBoss)
        {
            UnhookBossEvents();
            _bossDefeated = true;
            _spawnedBoss = null;
            _spawnedBossHealth = null;

            if (_cutsceneRoutine != null)
            {
                StopCoroutine(_cutsceneRoutine);
                _cutsceneRoutine = null;
            }
            CleanupDeathCutsceneProps();

            string bossKey = ResolveBossUniqueKey(deadBoss);
            bool alreadySeenVictoryCutscene = HasSeenVictoryCutscene(deadBoss);

            if (alreadySeenVictoryCutscene)
            {
                // From the 2nd defeat onward, skip the Magician cutscene and let the boss die,
                // dissolve into XP orbs, and drop normal boss loot directly.
                if (deadBoss != null)
                    deadBoss.deferDeathDissolveForCutscene = false;

                if (_isCutscenePlaying)
                {
                    _isCutscenePlaying = false;
                    if (HunterController.Instance != null)
                        HunterController.Instance.SetCutsceneLock(false);
                    if (ThirdPersonCamera.Instance != null)
                        ThirdPersonCamera.Instance.ReleaseCutsceneImmediate();
                }

                ClearPromptIfNeeded();
                RestoreSummitMonsters(isVictory: true);
                HunterStats.Instance?.NotifySystem("VICTORIE! L-ai învins din nou pe Gorgoroth! (Itemele speciale ale boss-ului se obțin doar la prima înfrângere.)");
                return;
            }

            _specialBossRewardsClaimed = true;
            HunterStats.Instance?.MarkFirstBossRewardClaimed(bossKey);
            _cutsceneRoutine = StartCoroutine(PlayBossDeathAndMagicianCutsceneRoutine(deadBoss, grantSpecialFirstKillLoot: true));
        }

        private void CleanupDeathCutsceneProps()
        {
            if (_activeCutsceneWizard != null)
            {
                Destroy(_activeCutsceneWizard);
                _activeCutsceneWizard = null;
            }
            if (_activeCutsceneFxRoot != null)
            {
                Destroy(_activeCutsceneFxRoot);
                _activeCutsceneFxRoot = null;
            }
            if (_activeDialogueCanvasGo != null)
            {
                Destroy(_activeDialogueCanvasGo);
                _activeDialogueCanvasGo = null;
            }
        }

        // =========================================================================================
        // BOSS DEATH FINALE CUTSCENE:
        //   1. Seamless zoom-in from live gameplay camera onto UPRIGHT wounded Gorgoroth (character exits frame)
        //   2. Upright boss transforms clearly into a crackling Cyan-Blue lightning beam & coils toward YOU
        //   3. Boss lightning beam rockets straight at YOUR character's chest (with last-second slow-mo tension
        //      so it looks like you have no escape and are about to die!)
        //   4. Right at the last split-second, Grand Magician intercepts & crushes it with blazing CRIMSON-GOLD
        //      arcane power (non-blue!), dropping your class Boar Weapon (with special ground animation!) + Boar-Fur Armor
        //   5. Magician walks up and says: "Încă mai am nevoie de tine."
        //   6. Seamless curved zoom-out back behind character + Boss XP awarded AFTER cutscene ends!
        // =========================================================================================
        private IEnumerator PlayBossDeathAndMagicianCutsceneRoutine(BoarHealthAndXP deadBoss, bool grantSpecialFirstKillLoot = true)
        {
            _isCutscenePlaying = true;
            ClearPromptIfNeeded();

            var hc = HunterController.Instance;
            var camCtrl = ThirdPersonCamera.Instance;
            Camera mainCam = Camera.main;

            // Capture exact live gameplay camera pose at the moment of the killing blow (0 cut!)
            Vector3 startCamPos = mainCam != null ? mainCam.transform.position : transform.position + Vector3.up * 4f;
            Quaternion startCamRot = mainCam != null ? mainCam.transform.rotation : Quaternion.identity;
            float startCamFov = mainCam != null ? mainCam.fieldOfView : 60f;

            if (camCtrl != null)
            {
                camCtrl.ClearLockOn();
                camCtrl.SetCutsceneCameraImmediate(startCamPos, startCamRot, startCamFov);
            }

            Vector3 arenaCenter = new Vector3(
                StormHillsHeightField.BossArenaCenterXZ.x,
                WorldHeightField.GetHeight(StormHillsHeightField.BossArenaCenterXZ.x, StormHillsHeightField.BossArenaCenterXZ.y),
                StormHillsHeightField.BossArenaCenterXZ.y);

            Vector3 bossOrigin = deadBoss != null ? deadBoss.transform.position : arenaCenter;
            bossOrigin.y = WorldHeightField.GetHeight(bossOrigin.x, bossOrigin.z);
            Vector3 bossInitialScale = deadBoss != null ? deadBoss.transform.localScale : Vector3.one;
            int bossLvl = deadBoss != null ? Mathf.Max(1, deadBoss.enemyLevel) : 6;

            Vector3 playerInitialPos = hc != null ? hc.transform.position : (bossOrigin - transform.forward * 6.5f);
            Vector3 dirToBoss = bossOrigin - playerInitialPos;
            dirToBoss.y = 0f;
            if (dirToBoss.sqrMagnitude < 0.04f)
            {
                dirToBoss = mainCam != null ? Vector3.ProjectOnPlane(mainCam.transform.forward, Vector3.up) : transform.forward;
            }
            if (dirToBoss.sqrMagnitude < 0.01f) dirToBoss = Vector3.forward;
            dirToBoss.Normalize();
            Vector3 rightAxis = Vector3.Cross(Vector3.up, dirToBoss).normalized;

            // Position player at ~7.2m across the arena so they smoothly exit frame on zoom-in AND give a clear runway for the boss beam charge!
            Vector3 playerFinalPos = bossOrigin - dirToBoss * 7.2f - rightAxis * 0.85f;
            playerFinalPos = WorldHeightField.ClampEnemyPosition(playerFinalPos, playerInitialPos, out _);
            playerFinalPos.y = WorldHeightField.GetHeight(playerFinalPos.x, playerFinalPos.z);

            if (hc != null)
                hc.SetCutsceneLock(true, bossOrigin + Vector3.up * 1.45f);

            // Cold Cyan-Blue Boss Storm Lightning vs Warm Blazing Crimson-Gold Magician Power (100% distinct!)
            Color stormLightningCol = new Color(0.24f, 0.86f, 1.00f);
            Color stormCoreCol = new Color(0.88f, 0.98f, 1.00f);
            Color mageCrimsonCol = new Color(0.98f, 0.16f, 0.20f);
            Color mageGoldCoreCol = new Color(1.00f, 0.84f, 0.24f);
            Color mageAmberHelixCol = new Color(1.00f, 0.50f, 0.10f);

            // -------------------------------------------------------------------------------------
            // PHASE 1 (0.00s -> 1.65s): Seamless Zoom-In onto UPRIGHT Wounded Boss
            //                           (No falling-on-side animation; character smoothly exits frame!)
            // -------------------------------------------------------------------------------------
            Vector3 bossCloseupFocus = bossOrigin + Vector3.up * 1.75f;
            Vector3 bossCloseupPos = bossOrigin - dirToBoss * 4.35f + rightAxis * 1.75f + Vector3.up * 1.62f;
            ClampCameraAboveTerrain(ref bossCloseupPos, 0.58f);
            Quaternion bossCloseupRot = Quaternion.LookRotation((bossCloseupFocus - bossCloseupPos).normalized, Vector3.up);
            const float bossCloseupFov = 39f;

            const float zoomInDur = 1.65f;
            float tPhase1 = 0f;
            float sparkTick = 0f;
            CharacterController playerCc = hc != null ? hc.GetComponent<CharacterController>() : null;

            while (tPhase1 < zoomInDur)
            {
                float dt = Time.deltaTime;
                tPhase1 += dt;
                sparkTick += dt;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tPhase1 / zoomInDur));

                if (hc != null)
                {
                    float pu = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tPhase1 / 0.95f));
                    Vector3 pCur = Vector3.Lerp(playerInitialPos, playerFinalPos, pu);
                    pCur.y = WorldHeightField.GetHeight(pCur.x, pCur.z) + 0.04f;
                    if (playerCc != null) playerCc.enabled = false;
                    hc.transform.position = pCur;
                    Vector3 lookBoss = bossOrigin - pCur;
                    lookBoss.y = 0f;
                    if (lookBoss.sqrMagnitude > 0.01f)
                        hc.transform.rotation = Quaternion.Slerp(hc.transform.rotation, Quaternion.LookRotation(lookBoss.normalized, Vector3.up), dt * 8f);
                    if (playerCc != null) playerCc.enabled = true;
                }

                // Upright wounded boss trembles violently with unstable storm lightning
                if (deadBoss != null)
                {
                    Vector3 jitter = new Vector3(
                        Mathf.Sin(tPhase1 * 48f) * 0.055f,
                        0f,
                        Mathf.Cos(tPhase1 * 55f) * 0.055f) * u;
                    deadBoss.transform.position = bossOrigin + jitter;
                }

                if (sparkTick >= 0.12f)
                {
                    sparkTick = 0f;
                    Vector3 woundSpot = bossOrigin + Vector3.up * Random.Range(0.95f, 2.35f) + Random.insideUnitSphere * 0.95f;
                    CombatVFX.SpawnHitSparks(woundSpot, stormLightningCol, 12);
                }

                Vector3 camPos = Vector3.Lerp(startCamPos, bossCloseupPos, u);
                ClampCameraAboveTerrain(ref camPos, 0.48f);
                Quaternion camRot = Quaternion.Slerp(startCamRot, bossCloseupRot, u);
                float camFov = Mathf.Lerp(startCamFov, bossCloseupFov, u);
                camCtrl?.SetCutsceneCameraImmediate(camPos, camRot, camFov);

                yield return null;
            }

            // -------------------------------------------------------------------------------------
            // PHASE 2 (1.65s -> 3.95s, 2.30s): Upright Boss Dissolves Clearly into a Hovering
            //                                  Lightning Beam & Locks Aim Directly Onto YOU!
            // -------------------------------------------------------------------------------------
            _activeCutsceneFxRoot = new GameObject("BossDeathCutscene_FXRoot");

            LineRenderer bossBoltOuter = CreateCutsceneBeamLine(_activeCutsceneFxRoot.transform, "BossLightning_Outer", 20, 0.62f, 0.28f, stormLightningCol, 2.3f, 101);
            LineRenderer bossBoltCore = CreateCutsceneBeamLine(_activeCutsceneFxRoot.transform, "BossLightning_Core", 20, 0.24f, 0.11f, stormCoreCol, 2.9f, 102);

            GameObject bossEnergyHead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bossEnergyHead.name = "BossLightningSpearHead";
            Destroy(bossEnergyHead.GetComponent<Collider>());
            bossEnergyHead.transform.SetParent(_activeCutsceneFxRoot.transform, false);
            bossEnergyHead.transform.localScale = Vector3.one * 0.35f;
            var headMr = bossEnergyHead.GetComponent<MeshRenderer>();
            if (headMr != null)
            {
                headMr.sharedMaterial = GetCutsceneUnlitBeamMaterial(103, stormCoreCol, 2.6f);
                headMr.shadowCastingMode = ShadowCastingMode.Off;
            }

            var bossBoltLightGo = new GameObject("BossLightningLight");
            bossBoltLightGo.transform.SetParent(bossEnergyHead.transform, false);
            var bossBoltLight = bossBoltLightGo.AddComponent<Light>();
            bossBoltLight.type = LightType.Point;
            bossBoltLight.color = stormLightningCol;
            bossBoltLight.range = 9.5f;
            bossBoltLight.intensity = 2.6f;
            bossBoltLight.shadows = LightShadows.None;

            CombatVFX.SpawnShockwaveRing(bossOrigin + Vector3.up * 1.35f, stormLightningCol, 6.8f, 0.44f);
            CombatVFX.SpawnHitSparks(bossOrigin + Vector3.up * 1.65f, stormCoreCol, 38);
            PlayCutsceneArcaneClip(pitch: 1.24f, volume: 0.78f);
            camCtrl?.TriggerShake(0.15f, 0.38f);

            Vector3 playerChestPos = playerFinalPos + Vector3.up * 1.32f;
            Vector3 bossHoverAnchor = bossOrigin + Vector3.up * 3.15f;
            Vector3 aimDirToPlayer = (playerChestPos - bossHoverAnchor).normalized;

            Vector3 coilCamPos = bossOrigin - dirToBoss * 5.65f + rightAxis * 2.45f + Vector3.up * 1.75f;
            ClampCameraAboveTerrain(ref coilCamPos, 0.62f);

            bool bossBodyHidden = false;
            bool coilPulsePlayed = false;
            const float morphAndCoilDur = 2.30f;
            float tPhase2 = 0f;
            float coilSparkTick = 0f;

            while (tPhase2 < morphAndCoilDur)
            {
                float dt = Time.deltaTime;
                tPhase2 += dt;
                coilSparkTick += dt;
                float u = Mathf.Clamp01(tPhase2 / morphAndCoilDur);

                // Gradually stretch & dissolve upright boss body into pure lightning over a full 1.05s (clearly readable!)
                if (!bossBodyHidden)
                {
                    float morphU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tPhase2 / 1.05f));
                    if (deadBoss != null)
                    {
                        deadBoss.transform.position = bossOrigin + Vector3.up * (morphU * 1.15f);
                        deadBoss.transform.localScale = new Vector3(
                            bossInitialScale.x * Mathf.Lerp(1f, 0.06f, morphU),
                            bossInitialScale.y * Mathf.Lerp(1f, 1.95f, morphU),
                            bossInitialScale.z * Mathf.Lerp(1f, 0.06f, morphU));

                        if (morphU >= 0.995f)
                        {
                            deadBoss.HideRenderersForCutsceneBeamTransform();
                            bossBodyHidden = true;
                        }
                    }
                    else
                    {
                        bossBodyHidden = true;
                    }
                }

                // Rise from boss heart up to hover height, then point jagged lightning spear menacingly toward player!
                float riseU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tPhase2 / 1.15f));
                float aimU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((tPhase2 - 0.95f) / 1.20f));

                Vector3 tailPos = Vector3.Lerp(bossOrigin + Vector3.up * 0.45f, bossHoverAnchor - aimDirToPlayer * 1.35f, aimU);
                Vector3 headPos = Vector3.Lerp(bossOrigin + Vector3.up * 1.45f, bossHoverAnchor, riseU)
                                + aimDirToPlayer * (aimU * 1.15f);

                if (!coilPulsePlayed && tPhase2 >= 1.25f)
                {
                    coilPulsePlayed = true;
                    CombatVFX.SpawnShockwaveRing(headPos, stormLightningCol, 4.8f, 0.36f);
                    PlayCutsceneArcaneClip(pitch: 1.42f, volume: 0.72f);
                    camCtrl?.TriggerShake(0.10f, 0.25f);
                }

                bossEnergyHead.transform.position = headPos;
                float headScale = Mathf.Lerp(0.45f, 0.92f, riseU) + Mathf.Sin(tPhase2 * 34f) * 0.14f;
                bossEnergyHead.transform.localScale = Vector3.one * headScale;

                UpdateJaggedLightningLine(bossBoltOuter, tailPos, headPos, amplitude: Mathf.Lerp(0.35f, 0.52f, aimU), seedOffset: Time.time * 42f);
                UpdateJaggedLightningLine(bossBoltCore, tailPos, headPos, amplitude: Mathf.Lerp(0.18f, 0.26f, aimU), seedOffset: Time.time * 58f + 9.4f);

                if (coilSparkTick >= 0.10f)
                {
                    coilSparkTick = 0f;
                    CombatVFX.SpawnHitSparks(headPos, stormLightningCol, 10);
                }

                float camU = Mathf.SmoothStep(0f, 1f, u);
                Vector3 cPos = Vector3.Lerp(bossCloseupPos, coilCamPos, camU);
                ClampCameraAboveTerrain(ref cPos, 0.55f);
                Quaternion targetRot = Quaternion.LookRotation((headPos - cPos).normalized, Vector3.up);
                Quaternion cRot = Quaternion.Slerp(bossCloseupRot, targetRot, Mathf.Clamp01(camU * 1.15f));
                float cFov = Mathf.Lerp(bossCloseupFov, 47f, camU);
                camCtrl?.SetCutsceneCameraImmediate(cPos, cRot, cFov);

                yield return null;
            }

            // -------------------------------------------------------------------------------------
            // PHASE 3 (3.95s -> 6.80s, 2.85s): Boss Lightning Beam Rockets Straight at YOUR Chest!
            //                                  Last-Second Slow-Crawl Tension — Looks Inescapable & Fatal!
            // -------------------------------------------------------------------------------------
            Vector3 chargeStartHead = bossHoverAnchor + aimDirToPlayer * 1.15f;
            Vector3 criticalPointBeforeChest = playerChestPos + (bossOrigin - playerFinalPos).normalized * 0.58f;
            Vector3 midSlowdownHead = Vector3.Lerp(chargeStartHead, criticalPointBeforeChest, 0.74f);

            // Over-the-shoulder / side-back danger angle framing YOUR cornered character AND the incoming lightning!
            Vector3 dangerCamStart = playerFinalPos - dirToBoss * 2.85f + rightAxis * 1.65f + Vector3.up * 1.68f;
            Vector3 dangerCamTight = playerFinalPos - dirToBoss * 2.10f + rightAxis * 1.38f + Vector3.up * 1.46f;
            ClampCameraAboveTerrain(ref dangerCamStart, 0.52f);
            ClampCameraAboveTerrain(ref dangerCamTight, 0.48f);

            CombatVFX.SpawnShockwaveRing(chargeStartHead, stormCoreCol, 6.2f, 0.34f);
            CombatVFX.SpawnHitSparks(chargeStartHead, stormCoreCol, 32);
            PlayCutsceneArcaneClip(pitch: 1.08f, volume: 0.90f);
            camCtrl?.TriggerShake(0.16f, 0.35f);

            if (hc != null)
                hc.SetCutsceneLock(true, chargeStartHead);

            const float fastRushEnd = 1.45f;
            const float phase3Dur = 2.85f;
            float tPhase3 = 0f;
            float rushSparkTick = 0f;
            bool slowTensionCuePlayed = false;

            Vector3 p2EndCamPos = mainCam != null ? mainCam.transform.position : coilCamPos;
            Quaternion p2EndCamRot = mainCam != null ? mainCam.transform.rotation : Quaternion.identity;
            float p2EndCamFov = mainCam != null ? mainCam.fieldOfView : 47f;

            while (tPhase3 < phase3Dur)
            {
                float dt = Time.deltaTime;
                tPhase3 += dt;
                rushSparkTick += dt;

                Vector3 curBoltHead;
                Vector3 curBoltTail;

                if (tPhase3 <= fastRushEnd)
                {
                    // Ferocious high-speed lunge across the arena straight toward the character!
                    float fastU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tPhase3 / fastRushEnd));
                    curBoltHead = Vector3.Lerp(chargeStartHead, midSlowdownHead, fastU);
                    curBoltTail = Vector3.Lerp(bossHoverAnchor - aimDirToPlayer * 0.8f, Vector3.Lerp(chargeStartHead, midSlowdownHead, 0.25f), fastU);
                }
                else
                {
                    // Gripping final-second slow-motion crawl from 2.1m -> 0.58m right in front of your chest!
                    if (!slowTensionCuePlayed)
                    {
                        slowTensionCuePlayed = true;
                        PlayCutsceneArcaneClip(pitch: 0.68f, volume: 0.82f);
                    }
                    float slowRaw = Mathf.Clamp01((tPhase3 - fastRushEnd) / (phase3Dur - fastRushEnd));
                    // Decelerating ease-out so it inches closer and closer to piercing your heart!
                    float slowU = 1f - Mathf.Pow(1f - slowRaw, 2.3f);
                    curBoltHead = Vector3.Lerp(midSlowdownHead, criticalPointBeforeChest, slowU);
                    curBoltTail = Vector3.Lerp(Vector3.Lerp(chargeStartHead, midSlowdownHead, 0.25f), Vector3.Lerp(chargeStartHead, midSlowdownHead, 0.62f), slowU);

                    camCtrl?.TriggerShake(0.055f + slowU * 0.075f, 0.12f);
                }

                bossEnergyHead.transform.position = curBoltHead;
                float menacePulse = 0.88f + Mathf.Sin(tPhase3 * 46f) * 0.16f;
                bossEnergyHead.transform.localScale = Vector3.one * menacePulse;
                bossBoltLight.intensity = Mathf.Lerp(2.8f, 5.2f, Mathf.Clamp01(tPhase3 / phase3Dur));

                UpdateJaggedLightningLine(bossBoltOuter, curBoltTail, curBoltHead, amplitude: 0.44f, seedOffset: Time.time * 48f);
                UpdateJaggedLightningLine(bossBoltCore, curBoltTail, curBoltHead, amplitude: 0.22f, seedOffset: Time.time * 64f + 4.1f);

                if (rushSparkTick >= 0.085f)
                {
                    rushSparkTick = 0f;
                    CombatVFX.SpawnHitSparks(curBoltHead, stormLightningCol, 10);
                    float groundUnderBolt = WorldHeightField.GetHeight(curBoltHead.x, curBoltHead.z);
                    if (curBoltHead.y - groundUnderBolt < 2.8f)
                        CombatVFX.SpawnSandDustCloud(new Vector3(curBoltHead.x, groundUnderBolt, curBoltHead.z), 0.55f);
                }

                // Smoothly swing into the danger shoulder shot over first 0.50s, then tighten FOV as death closes in!
                float cutBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tPhase3 / 0.52f));
                float tightenU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((tPhase3 - 0.52f) / (phase3Dur - 0.52f)));
                Vector3 dangerPos = Vector3.Lerp(dangerCamStart, dangerCamTight, tightenU);
                Vector3 cPos = Vector3.Lerp(p2EndCamPos, dangerPos, cutBlend);
                ClampCameraAboveTerrain(ref cPos, 0.45f);

                // Keep both player chest (lower-left foreground) and incoming lightning head clearly framed!
                Vector3 dangerFocus = Vector3.Lerp(curBoltHead, playerChestPos, Mathf.Lerp(0.32f, 0.48f, tightenU));
                Quaternion targetDangerRot = Quaternion.LookRotation((dangerFocus - cPos).normalized, Vector3.up);
                Quaternion cRot = Quaternion.Slerp(p2EndCamRot, targetDangerRot, cutBlend);
                float cFov = Mathf.Lerp(p2EndCamFov, Mathf.Lerp(49f, 38f, tightenU), cutBlend);
                camCtrl?.SetCutsceneCameraImmediate(cPos, cRot, cFov);

                yield return null;
            }

            // -------------------------------------------------------------------------------------
            // PHASE 4 (6.80s -> 9.95s, 3.15s): LAST-SECOND INTERCEPTION!
            //   Grand Magician Appears & Strikes with Blazing CRIMSON-GOLD Arcane Power (NON-BLUE!),
            //   Deflecting & Evaporating the Boss -> Dropping Boar Class Weapon (Animated!) + Boar-Fur Armor!
            // -------------------------------------------------------------------------------------
            Vector3 wizardAppearPos = playerFinalPos + dirToBoss * 2.95f + rightAxis * 4.35f;
            wizardAppearPos = WorldHeightField.ClampEnemyPosition(wizardAppearPos, playerFinalPos, out _);
            wizardAppearPos.y = WorldHeightField.GetHeight(wizardAppearPos.x, wizardAppearPos.z);

            Animator wizardAnim;
            Transform wizardStaffOrb;
            _activeCutsceneWizard = SpawnCutsceneMagician(wizardAppearPos, criticalPointBeforeChest, out wizardAnim, out wizardStaffOrb);
            if (wizardAnim != null)
            {
                wizardAnim.SetBool("IsTalking", false);
                wizardAnim.SetTrigger("RevealVillain");
            }

            // Warm Blazing Crimson-Ruby Outer Beam + Incandescent Solar-Gold Core + Amber Helix (0% Blue!)
            LineRenderer mageBeamOuter = CreateCutsceneBeamLine(_activeCutsceneFxRoot.transform, "MagicianCrimsonBeam_Outer", 16, 0.50f, 0.62f, mageCrimsonCol, 2.3f, 301);
            LineRenderer mageBeamCore = CreateCutsceneBeamLine(_activeCutsceneFxRoot.transform, "MagicianGoldBeam_Core", 16, 0.19f, 0.25f, mageGoldCoreCol, 2.9f, 302);
            LineRenderer mageBeamHelix = CreateCutsceneBeamLine(_activeCutsceneFxRoot.transform, "MagicianAmberBeam_Helix", 28, 0.11f, 0.09f, mageAmberHelixCol, 2.5f, 303);

            GameObject staffChargeOrb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            staffChargeOrb.name = "MagicianCrimsonGoldStaffOrb";
            Destroy(staffChargeOrb.GetComponent<Collider>());
            staffChargeOrb.transform.SetParent(_activeCutsceneFxRoot.transform, false);
            staffChargeOrb.transform.localScale = Vector3.one * 0.46f;
            var orbMr = staffChargeOrb.GetComponent<MeshRenderer>();
            if (orbMr != null)
            {
                orbMr.sharedMaterial = GetCutsceneUnlitBeamMaterial(304, mageGoldCoreCol, 2.8f);
                orbMr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Instant last-second save impact right at criticalPointBeforeChest!
            CombatVFX.SpawnShockwaveRing(wizardAppearPos + Vector3.up * 0.15f, mageGoldCoreCol, 4.4f, 0.34f);
            CombatVFX.SpawnShockwaveRing(criticalPointBeforeChest, mageCrimsonCol, 5.2f, 0.36f);
            CombatVFX.SpawnShockwaveRing(criticalPointBeforeChest, mageGoldCoreCol, 3.2f, 0.26f);
            CombatVFX.SpawnHitSparks(criticalPointBeforeChest, mageGoldCoreCol, 38);
            CombatVFX.SpawnHitSparks(criticalPointBeforeChest, mageCrimsonCol, 28);
            PlayCutsceneArcaneClip(pitch: 0.94f, volume: 0.95f);
            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("parry", 0.04f);
            camCtrl?.TriggerShake(0.22f, 0.42f);

            // Magician's Crimson-Gold beam forces the Boss's Cyan lightning BACK away from you and slams it down!
            Vector3 evaporatePos = playerFinalPos + dirToBoss * 4.25f - rightAxis * 0.35f + Vector3.up * 1.95f;
            evaporatePos.y = Mathf.Max(evaporatePos.y, WorldHeightField.GetHeight(evaporatePos.x, evaporatePos.z) + 1.85f);

            string bossKey = ResolveBossUniqueKey(deadBoss);
            if (grantSpecialFirstKillLoot)
            {
                _specialBossRewardsClaimed = true;
                HunterStats.Instance?.MarkFirstBossRewardClaimed(bossKey);
            }

            Vector3 dropCenter = new Vector3(evaporatePos.x, WorldHeightField.GetHeight(evaporatePos.x, evaporatePos.z), evaporatePos.z);
            Vector3 weaponLandPos = dropCenter - rightAxis * 0.55f - dirToBoss * 0.35f;
            Vector3 armorLandPos = dropCenter + rightAxis * 0.95f + dirToBoss * 0.25f;
            Vector3 crystalLandPos = dropCenter - rightAxis * 1.55f + dirToBoss * 0.40f;

            // Wide heroic angle revealing the Magician on the right, your saved character on the left, and the beam clash in front!
            Vector3 saveShotPos = playerFinalPos - dirToBoss * 3.55f + rightAxis * 3.25f + Vector3.up * 1.95f;
            ClampCameraAboveTerrain(ref saveShotPos, 0.62f);

            Vector3 p3EndCamPos = mainCam != null ? mainCam.transform.position : dangerCamTight;
            Quaternion p3EndCamRot = mainCam != null ? mainCam.transform.rotation : Quaternion.identity;
            float p3EndCamFov = mainCam != null ? mainCam.fieldOfView : 38f;

            const float evaporateMoment = 1.48f;
            const float phase4Dur = 3.15f;
            float tPhase4 = 0f;
            float clashSparkTick = 0f;
            bool bossEvaporated = false;

            while (tPhase4 < phase4Dur)
            {
                float dt = Time.deltaTime;
                tPhase4 += dt;
                clashSparkTick += dt;

                Vector3 staffTip = GetWizardStaffOrbPosition(_activeCutsceneWizard, wizardStaffOrb);
                staffChargeOrb.transform.position = staffTip;

                if (!bossEvaporated)
                {
                    float pushBackU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tPhase4 / evaporateMoment));
                    Vector3 curBoltHead = Vector3.Lerp(criticalPointBeforeChest, evaporatePos, pushBackU);
                    Vector3 curBoltTail = Vector3.Lerp(
                        Vector3.Lerp(chargeStartHead, midSlowdownHead, 0.62f),
                        evaporatePos + dirToBoss * 1.35f + Vector3.up * 0.85f,
                        pushBackU);

                    bossEnergyHead.transform.position = curBoltHead;
                    float crushScale = Mathf.Lerp(0.95f, 0.28f, pushBackU) + Mathf.Sin(tPhase4 * 52f) * 0.12f;
                    bossEnergyHead.transform.localScale = Vector3.one * Mathf.Max(0.14f, crushScale);

                    UpdateJaggedLightningLine(bossBoltOuter, curBoltTail, curBoltHead, Mathf.Lerp(0.46f, 0.20f, pushBackU), Time.time * 51f);
                    UpdateJaggedLightningLine(bossBoltCore, curBoltTail, curBoltHead, Mathf.Lerp(0.22f, 0.09f, pushBackU), Time.time * 66f + 6.3f);

                    if (_activeCutsceneWizard != null)
                        FaceHorizontal(_activeCutsceneWizard.transform, curBoltHead, dt * 14f);
                    if (hc != null)
                        hc.SetCutsceneLock(true, curBoltHead);

                    float orbPulse = 0.44f + Mathf.Sin(tPhase4 * 44f) * 0.09f;
                    staffChargeOrb.transform.localScale = Vector3.one * orbPulse;

                    UpdateStraightArcaneBeam(mageBeamOuter, staffTip, curBoltHead, wobbleAmp: 0.055f, Time.time * 28f);
                    UpdateStraightArcaneBeam(mageBeamCore, staffTip, curBoltHead, wobbleAmp: 0.022f, Time.time * 36f);
                    UpdateHelixArcaneBeam(mageBeamHelix, staffTip, curBoltHead, radius: 0.32f, turns: 3.5f, phase: -Time.time * 20f);

                    if (clashSparkTick >= 0.075f)
                    {
                        clashSparkTick = 0f;
                        // Both Crimson-Gold Magician sparks and Cyan Boss sparks clash visibly at the impact point!
                        CombatVFX.SpawnHitSparks(curBoltHead, mageGoldCoreCol, 10);
                        CombatVFX.SpawnHitSparks(curBoltHead, mageCrimsonCol, 8);
                        CombatVFX.SpawnHitSparks(curBoltHead, stormLightningCol, 6);
                    }

                    if (tPhase4 >= evaporateMoment)
                    {
                        bossEvaporated = true;
                        bossBoltOuter.enabled = false;
                        bossBoltCore.enabled = false;
                        bossEnergyHead.SetActive(false);

                        // Evaporate Boss in a blazing Crimson-Gold arcane burst (XP deferred until AFTER cutscene!)
                        SpawnEvaporationMistBurst(_activeCutsceneFxRoot.transform, evaporatePos, mageCrimsonCol, mageGoldCoreCol);
                        CombatVFX.SpawnShockwaveRing(evaporatePos, mageCrimsonCol, 7.8f, 0.50f);
                        CombatVFX.SpawnShockwaveRing(evaporatePos, mageGoldCoreCol, 4.8f, 0.36f);
                        CombatVFX.SpawnHitSparks(evaporatePos, mageGoldCoreCol, 48);
                        CombatVFX.SpawnHitSparks(evaporatePos, mageCrimsonCol, 36);
                        PlayCutsceneArcaneClip(pitch: 0.76f, volume: 0.96f);
                        if (ProceduralSFX.Instance != null)
                            ProceduralSFX.Instance.Play("leap_slam", 0.04f);
                        camCtrl?.TriggerShake(0.24f, 0.48f);

                        if (deadBoss != null)
                            deadBoss.HideRenderersForCutsceneBeamTransform();

                        // On 1st kill: drop Boar Class Weapon (animated) + Boar-Fur Armor + Monarch Core.
                        // On respawn kills: drop standard repeat-kill loot instead (never duplicate special items!).
                        if (grantSpecialFirstKillLoot)
                            SpawnEvaporatedBossBoarGearDrops(hc, bossLvl, evaporatePos, weaponLandPos, armorLandPos, crystalLandPos);
                        else
                            SpawnRepeatBossKillLoot(bossLvl, evaporatePos, weaponLandPos, armorLandPos);
                    }
                }
                else
                {
                    float fadeU = Mathf.Clamp01((tPhase4 - evaporateMoment) / 0.38f);
                    float wScale = 1f - fadeU;
                    staffChargeOrb.transform.localScale = Vector3.one * (0.42f * wScale);
                    mageBeamOuter.widthMultiplier = wScale;
                    mageBeamCore.widthMultiplier = wScale;
                    mageBeamHelix.widthMultiplier = wScale;

                    UpdateStraightArcaneBeam(mageBeamOuter, staffTip, evaporatePos, 0.03f, Time.time * 22f);
                    UpdateStraightArcaneBeam(mageBeamCore, staffTip, evaporatePos, 0.01f, Time.time * 30f);
                    UpdateHelixArcaneBeam(mageBeamHelix, staffTip, evaporatePos, 0.25f * wScale, 3.5f, -Time.time * 16f);

                    if (fadeU >= 1f)
                    {
                        mageBeamOuter.enabled = false;
                        mageBeamCore.enabled = false;
                        mageBeamHelix.enabled = false;
                        staffChargeOrb.SetActive(false);
                    }
                }

                // Pull camera smoothly into the save angle, then watch the Boar Weapon slam & ignite its ground rune seal!
                float camMoveU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tPhase4 / 0.52f));
                Vector3 cPos = Vector3.Lerp(p3EndCamPos, saveShotPos, camMoveU);
                ClampCameraAboveTerrain(ref cPos, 0.56f);

                Vector3 lookFocus;
                if (!bossEvaporated)
                {
                    lookFocus = Vector3.Lerp(bossEnergyHead.transform.position, staffTip, 0.28f);
                }
                else
                {
                    float dropWatchU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((tPhase4 - evaporateMoment) / (phase4Dur - evaporateMoment)));
                    lookFocus = Vector3.Lerp(evaporatePos, weaponLandPos + Vector3.up * 0.48f, dropWatchU);
                }

                Quaternion targetSaveRot = Quaternion.LookRotation((lookFocus - cPos).normalized, Vector3.up);
                Quaternion cRot = Quaternion.Slerp(p3EndCamRot, targetSaveRot, Mathf.Clamp01(tPhase4 / 0.36f));
                float cFov = Mathf.Lerp(p3EndCamFov, 49f, camMoveU);
                camCtrl?.SetCutsceneCameraImmediate(cPos, cRot, cFov);

                yield return null;
            }

            // -------------------------------------------------------------------------------------
            // PHASE 5 (9.95s -> 13.45s, 3.50s): Magician Approaches Player & Speaks:
            //                                   "Încă mai am nevoie de tine."
            // -------------------------------------------------------------------------------------
            Vector3 wizardTalkPos = playerFinalPos + dirToBoss * 3.45f + rightAxis * 0.85f;
            wizardTalkPos = WorldHeightField.ClampEnemyPosition(wizardTalkPos, wizardAppearPos, out _);
            wizardTalkPos.y = WorldHeightField.GetHeight(wizardTalkPos.x, wizardTalkPos.z);

            Vector3 wizardToPlayer = playerFinalPos - wizardTalkPos;
            wizardToPlayer.y = 0f;
            if (wizardToPlayer.sqrMagnitude < 0.01f) wizardToPlayer = -dirToBoss;
            wizardToPlayer.Normalize();
            Vector3 wizardRight = Vector3.Cross(Vector3.up, wizardToPlayer).normalized;

            Vector3 talkCamPos = wizardTalkPos + wizardToPlayer * 2.75f - wizardRight * 0.68f + Vector3.up * 1.54f;
            ClampCameraAboveTerrain(ref talkCamPos, 0.52f);
            Vector3 talkFocus = wizardTalkPos + Vector3.up * 1.52f;
            Quaternion talkCamRot = Quaternion.LookRotation((talkFocus - talkCamPos).normalized, Vector3.up);
            const float talkCamFov = 40f;

            Vector3 phase5StartCamPos = mainCam != null ? mainCam.transform.position : saveShotPos;
            Quaternion phase5StartCamRot = mainCam != null ? mainCam.transform.rotation : Quaternion.identity;
            float phase5StartCamFov = mainCam != null ? mainCam.fieldOfView : 49f;

            if (hc != null)
            {
                Vector3 pFaceWiz = wizardTalkPos - playerFinalPos;
                pFaceWiz.y = 0f;
                if (pFaceWiz.sqrMagnitude > 0.01f)
                    hc.transform.rotation = Quaternion.LookRotation(pFaceWiz.normalized, Vector3.up);
                hc.SetCutsceneLock(true, wizardTalkPos + Vector3.up * 1.45f);
            }

            const float walkApproachDur = 1.05f;
            float tWalk = 0f;
            while (tWalk < walkApproachDur)
            {
                float dt = Time.deltaTime;
                tWalk += dt;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tWalk / walkApproachDur));

                if (_activeCutsceneWizard != null)
                {
                    Vector3 wPos = Vector3.Lerp(wizardAppearPos, wizardTalkPos, u);
                    wPos.y = WorldHeightField.GetHeight(wPos.x, wPos.z) + Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)) * 0.045f;
                    _activeCutsceneWizard.transform.position = wPos;

                    Vector3 faceDir = (u < 0.82f) ? (wizardTalkPos - wizardAppearPos) : (playerFinalPos - wPos);
                    faceDir.y = 0f;
                    if (faceDir.sqrMagnitude > 0.01f)
                    {
                        _activeCutsceneWizard.transform.rotation = Quaternion.Slerp(
                            _activeCutsceneWizard.transform.rotation,
                            Quaternion.LookRotation(faceDir.normalized, Vector3.up),
                            dt * 9f);
                    }
                }

                Vector3 liveWizFocus = (_activeCutsceneWizard != null ? _activeCutsceneWizard.transform.position : wizardTalkPos) + Vector3.up * 1.52f;
                Vector3 cPos = Vector3.Lerp(phase5StartCamPos, talkCamPos, u);
                ClampCameraAboveTerrain(ref cPos, 0.50f);
                Quaternion dynRot = Quaternion.LookRotation((liveWizFocus - cPos).normalized, Vector3.up);
                Quaternion cRot = Quaternion.Slerp(phase5StartCamRot, dynRot, u);
                float cFov = Mathf.Lerp(phase5StartCamFov, talkCamFov, u);
                camCtrl?.SetCutsceneCameraImmediate(cPos, cRot, cFov);

                yield return null;
            }

            if (_activeCutsceneWizard != null)
            {
                _activeCutsceneWizard.transform.position = wizardTalkPos;
                _activeCutsceneWizard.transform.rotation = Quaternion.LookRotation(wizardToPlayer, Vector3.up);
            }

            if (wizardAnim != null)
                wizardAnim.SetBool("IsTalking", true);

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("system", 0.05f);

            CanvasGroup dialogueGroup = CreateMagicianDialogueBanner("MARELE MAGICIAN", "Încă mai am nevoie de tine.");

            const float talkHoldDur = 2.45f;
            float tSpeak = 0f;
            while (tSpeak < talkHoldDur)
            {
                tSpeak += Time.deltaTime;
                if (dialogueGroup != null)
                {
                    float fadeIn = Mathf.Clamp01(tSpeak / 0.24f);
                    float fadeOut = Mathf.Clamp01((talkHoldDur - tSpeak) / 0.26f);
                    dialogueGroup.alpha = Mathf.Min(fadeIn, fadeOut);
                }

                Vector3 subtlePos = talkCamPos + wizardRight * (Mathf.Sin(tSpeak * 0.9f) * 0.06f);
                ClampCameraAboveTerrain(ref subtlePos, 0.50f);
                Quaternion subtleRot = Quaternion.LookRotation((talkFocus - subtlePos).normalized, Vector3.up);
                camCtrl?.SetCutsceneCameraImmediate(subtlePos, subtleRot, talkCamFov);

                yield return null;
            }

            if (wizardAnim != null)
                wizardAnim.SetBool("IsTalking", false);

            if (_activeDialogueCanvasGo != null)
            {
                Destroy(_activeDialogueCanvasGo);
                _activeDialogueCanvasGo = null;
            }

            // -------------------------------------------------------------------------------------
            // PHASE 6 (13.45s -> 15.30s, 1.85s): Smooth Curved Zoom-Out from Magician Back Behind
            //                                    Character + Award Boss XP AFTER Cutscene Ends!
            // -------------------------------------------------------------------------------------
            Vector3 finalPlayerPos = hc != null ? hc.transform.position : playerFinalPos;
            Vector3 playerLookDir = (weaponLandPos - finalPlayerPos);
            playerLookDir.y = 0f;
            if (playerLookDir.sqrMagnitude < 0.04f) playerLookDir = wizardTalkPos - finalPlayerPos;
            playerLookDir.y = 0f;
            if (playerLookDir.sqrMagnitude < 0.01f) playerLookDir = dirToBoss;
            playerLookDir.Normalize();

            if (hc != null)
                hc.transform.rotation = Quaternion.LookRotation(playerLookDir, Vector3.up);

            Vector3 gameplayEndPos = finalPlayerPos - playerLookDir * 5.8f + Vector3.up * 2.4f;
            Quaternion gameplayEndRot = Quaternion.LookRotation(playerLookDir, Vector3.up);
            float gameplayEndFov = 60f;

            if (camCtrl != null)
            {
                camCtrl.AlignAndComputeGameplayPose(playerLookDir, pitchDeg: 18f, out gameplayEndPos, out gameplayEndRot, out gameplayEndFov);
            }

            Vector3 zoomOutStartPos = mainCam != null ? mainCam.transform.position : talkCamPos;
            Quaternion zoomOutStartRot = mainCam != null ? mainCam.transform.rotation : talkCamRot;
            float zoomOutStartFov = mainCam != null ? mainCam.fieldOfView : talkCamFov;

            bool magicianTeleportedOut = false;
            const float zoomOutDur = 1.85f;
            float tZoomOut = 0f;

            while (tZoomOut < zoomOutDur)
            {
                tZoomOut += Time.deltaTime;
                float rawU = Mathf.Clamp01(tZoomOut / zoomOutDur);
                float u = rawU * rawU * rawU * (rawU * (rawU * 6f - 15f) + 10f);

                float arcBell = Mathf.Sin(u * Mathf.PI);
                Vector3 arcOffset = (-wizardRight * 1.15f + Vector3.up * 0.48f) * arcBell;
                Vector3 cPos = Vector3.Lerp(zoomOutStartPos, gameplayEndPos, u) + arcOffset;
                ClampCameraAboveTerrain(ref cPos, 0.24f);

                Vector3 gazePoint = Vector3.Lerp(
                    talkFocus,
                    finalPlayerPos + Vector3.up * 1.32f + playerLookDir * 7.5f,
                    u);
                Quaternion arcLookRot = Quaternion.LookRotation((gazePoint - cPos).normalized, Vector3.up);
                Quaternion cRot = Quaternion.Slerp(arcLookRot, gameplayEndRot, u * u);
                float cFov = Mathf.Lerp(zoomOutStartFov, gameplayEndFov, u);

                camCtrl?.SetCutsceneCameraImmediate(cPos, cRot, cFov);

                if (!magicianTeleportedOut && rawU >= 0.76f)
                {
                    magicianTeleportedOut = true;
                    if (_activeCutsceneWizard != null)
                    {
                        Vector3 vanishPos = _activeCutsceneWizard.transform.position;
                        CombatVFX.SpawnShockwaveRing(vanishPos + Vector3.up * 0.15f, mageCrimsonCol, 3.2f, 0.30f);
                        CombatVFX.SpawnHitSparks(vanishPos + Vector3.up * 1.25f, mageGoldCoreCol, 26);
                        Destroy(_activeCutsceneWizard);
                        _activeCutsceneWizard = null;
                    }
                }

                yield return null;
            }

            // Cutscene complete: unlock player seamlessly, THEN burst and award Boss XP orbs in live gameplay!
            CleanupDeathCutsceneProps();
            camCtrl?.ReleaseCutsceneImmediate();
            if (hc != null)
                hc.SetCutsceneLock(false);

            _isCutscenePlaying = false;
            _cutsceneRoutine = null;

            if (deadBoss != null)
                deadBoss.AwardCutsceneRewardsAfterFinale(weaponLandPos + Vector3.up * 0.85f);

            RestoreSummitMonsters(isVictory: true);
            if (grantSpecialFirstKillLoot)
                HunterStats.Instance?.NotifySystem("VICTORIE! Culege arma, armura și Emeraldul lui Gorgoroth (1/5) — du emeraldu în Turnul Magicianului!");
            else
                HunterStats.Instance?.NotifySystem("VICTORIE! L-ai învins din nou pe Gorgoroth! (Itemele speciale ale boss-ului se obțin doar la prima înfrângere.)");
        }

        private GameObject SpawnCutsceneMagician(Vector3 worldPos, Vector3 lookAtWorld, out Animator outAnimator, out Transform outStaffOrb)
        {
            outAnimator = null;
            outStaffOrb = null;

            GameObject source = wizardNpcPrefab;
            if (source == null)
            {
                GameObject sceneNpc = GameObject.Find("NPC_GrandMagician");
                if (sceneNpc != null) source = sceneNpc;
            }

            GameObject inst;
            if (source != null)
            {
                inst = Instantiate(source, worldPos, Quaternion.identity);
                inst.name = "Cutscene_GrandMagician";
                inst.SetActive(true);

                // Disable any colliders or interactive scripts on the temporary cutscene actor
                foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                    col.enabled = false;
                foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb != null) mb.enabled = false;
                }

                // Hide the secret villain dark aura mesh if present so only heroic blue arcane magic shows
                foreach (var tf in inst.GetComponentsInChildren<Transform>(true))
                {
                    if (tf != null && tf.name.Contains("Villain_Aura"))
                    {
                        var r = tf.GetComponent<Renderer>();
                        if (r != null) r.enabled = false;
                    }
                    if (tf != null && tf.name == "Staff_Orb")
                        outStaffOrb = tf;
                }
                if (outStaffOrb == null)
                {
                    foreach (var tf in inst.GetComponentsInChildren<Transform>(true))
                    {
                        if (tf != null && (tf.name == "Staff" || tf.name == "Wizard_Staff" || tf.name == "Hand_R"))
                        {
                            outStaffOrb = tf;
                            break;
                        }
                    }
                }

                outAnimator = inst.GetComponentInChildren<Animator>(true);
                if (outAnimator != null)
                    outAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            else
            {
                inst = new GameObject("Cutscene_GrandMagician_Fallback");
                inst.transform.position = worldPos;
            }

            Vector3 dir = lookAtWorld - worldPos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                inst.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            return inst;
        }

        private static Vector3 GetWizardStaffOrbPosition(GameObject wizardGo, Transform staffOrbTf)
        {
            if (staffOrbTf != null)
                return staffOrbTf.position;
            if (wizardGo != null)
                return wizardGo.transform.position + wizardGo.transform.forward * 0.65f + Vector3.up * 1.95f;
            return Vector3.zero;
        }

        private static void FaceHorizontal(Transform actor, Vector3 targetWorld, float slerpFactor)
        {
            if (actor == null) return;
            Vector3 d = targetWorld - actor.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.005f)
            {
                actor.rotation = Quaternion.Slerp(actor.rotation, Quaternion.LookRotation(d.normalized, Vector3.up), Mathf.Clamp01(slerpFactor));
            }
        }

        private void SpawnEvaporatedBossBoarGearDrops(
            HunterController hc,
            int bossLvl,
            Vector3 evaporateOrigin,
            Vector3 weaponLandPos,
            Vector3 armorLandPos,
            Vector3 crystalLandPos)
        {
            HeroClassType heroClass = HeroClassType.Knight;
            if (HunterStats.Instance != null)
            {
                heroClass = HunterStats.Instance.selectedClass;
                if (HunterStats.Instance.activeWeapon == WeaponType.Bow)
                    heroClass = HeroClassType.Archer;
                else if (HunterStats.Instance.activeWeapon == WeaponType.Shuriken)
                    heroClass = HeroClassType.Ninja;
            }
            else if (hc != null && hc.IsNinjaActive)
            {
                heroClass = HeroClassType.Ninja;
            }

            // 1. Custom Boar-Themed Class Weapon — ONLY item with the special ground showcase animation!
            ItemInstance weaponItem = ItemDatabase.CreateBossClassWeaponDrop(heroClass, bossLvl);
            if (weaponItem != null)
            {
                WorldLootDrop.SpawnDrop(
                    weaponItem,
                    evaporateOrigin,
                    weaponLandPos,
                    playSound: true,
                    useExactTargetY: false,
                    customVisualPrefab: null,
                    customVisualScale: 0.92f,
                    dropDuration: 0.88f,
                    arcHeight: 1.85f,
                    enableWeaponGroundShowcase: true);
            }

            // 2. Custom Boar-Fur Armor (Gorgoroth Stormhide Cuirass) — normal ground drop (no weapon ground animation)
            ItemInstance boarArmorItem = ItemDatabase.CreateBossBoarFurArmorDrop(bossLvl);
            if (boarArmorItem != null)
            {
                WorldLootDrop.SpawnDrop(
                    boarArmorItem,
                    evaporateOrigin,
                    armorLandPos,
                    playSound: false,
                    useExactTargetY: false,
                    customVisualPrefab: null,
                    customVisualScale: 0.65f,
                    dropDuration: 0.72f,
                    arcHeight: 1.25f,
                    enableWeaponGroundShowcase: false);
            }

            // 3. Stormtusk Monarch Core Crystal — normal ground drop
            ItemInstance crystalItem = ItemDatabase.CreateItem("mat_monarch_core", ItemRarity.Mythic, bossLvl, 1);
            if (crystalItem != null)
            {
                WorldLootDrop.SpawnDrop(
                    crystalItem,
                    evaporateOrigin,
                    crystalLandPos,
                    playSound: false,
                    useExactTargetY: false,
                    customVisualPrefab: null,
                    customVisualScale: 0.62f,
                    dropDuration: 0.76f,
                    arcHeight: 1.30f,
                    enableWeaponGroundShowcase: false);
            }

            // 4. First Boss Sanctum Emerald (1/5) — taken inside Mage's Tower to the 5-slot Sanctuary Stone
            ItemInstance sanctumEmerald = ItemDatabase.CreateItem("emerald_boss_1", ItemRarity.Mythic, bossLvl, 1);
            if (sanctumEmerald != null)
            {
                Vector3 dirOut = crystalLandPos - evaporateOrigin;
                dirOut.y = 0f;
                if (dirOut.sqrMagnitude < 0.01f) dirOut = Vector3.forward;
                dirOut.Normalize();
                Vector3 sideOut = Vector3.Cross(Vector3.up, dirOut);
                Vector3 emeraldLandPos = WorldHeightField.ClampEnemyPosition(
                    crystalLandPos - dirOut * 0.45f + sideOut * 1.15f,
                    crystalLandPos,
                    out _);
                emeraldLandPos.y = WorldHeightField.GetHeight(emeraldLandPos.x, emeraldLandPos.z);

                WorldLootDrop.SpawnDrop(
                    sanctumEmerald,
                    evaporateOrigin,
                    emeraldLandPos,
                    playSound: false,
                    useExactTargetY: false,
                    customVisualPrefab: null,
                    customVisualScale: 0.68f,
                    dropDuration: 0.80f,
                    arcHeight: 1.45f,
                    enableWeaponGroundShowcase: false);
            }
        }

        private static void SpawnRepeatBossKillLoot(
            int bossLvl,
            Vector3 evaporateOrigin,
            Vector3 gearLandPos,
            Vector3 matLandPos)
        {
            ItemInstance repeatGear = ItemDatabase.CreateRandomEquipment(bossLvl, ItemRarity.Rare);
            if (repeatGear != null)
            {
                WorldLootDrop.SpawnDrop(
                    repeatGear,
                    evaporateOrigin,
                    gearLandPos,
                    playSound: true,
                    useExactTargetY: false,
                    customVisualPrefab: null,
                    customVisualScale: 0.58f,
                    dropDuration: 0.72f,
                    arcHeight: 1.15f,
                    enableWeaponGroundShowcase: false);
            }

            ItemInstance repeatTrophy = ItemDatabase.CreateItem("mat_alpha_horn", ItemRarity.Rare, bossLvl, 1);
            if (repeatTrophy != null)
            {
                WorldLootDrop.SpawnDrop(
                    repeatTrophy,
                    evaporateOrigin,
                    matLandPos,
                    playSound: false,
                    useExactTargetY: false,
                    customVisualPrefab: null,
                    customVisualScale: 0.55f,
                    dropDuration: 0.76f,
                    arcHeight: 1.25f,
                    enableWeaponGroundShowcase: false);
            }
        }

        private CanvasGroup CreateMagicianDialogueBanner(string speakerName, string spokenLine)
        {
            if (_activeDialogueCanvasGo != null)
                Destroy(_activeDialogueCanvasGo);

            var canvasGo = new GameObject("MagicianCutsceneDialogueCanvas");
            _activeDialogueCanvasGo = canvasGo;
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 250;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var cg = canvasGo.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            var panelGo = new GameObject("DialoguePlate");
            panelGo.transform.SetParent(canvasGo.transform, false);
            var panelRt = panelGo.AddComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.08f);
            panelRt.anchorMax = new Vector2(0.5f, 0.08f);
            panelRt.pivot = new Vector2(0.5f, 0f);
            panelRt.sizeDelta = new Vector2(820f, 128f);
            var panelImg = panelGo.AddComponent<Image>();
            panelImg.color = new Color(0.03f, 0.05f, 0.10f, 0.88f);

            var borderTopGo = new GameObject("TopAccentLine");
            borderTopGo.transform.SetParent(panelGo.transform, false);
            var btRt = borderTopGo.AddComponent<RectTransform>();
            btRt.anchorMin = new Vector2(0.04f, 1f);
            btRt.anchorMax = new Vector2(0.96f, 1f);
            btRt.pivot = new Vector2(0.5f, 1f);
            btRt.sizeDelta = new Vector2(0f, 3f);
            var btImg = borderTopGo.AddComponent<Image>();
            btImg.color = new Color(0.98f, 0.64f, 0.18f, 0.94f);

            var speakerGo = new GameObject("SpeakerLabel");
            speakerGo.transform.SetParent(panelGo.transform, false);
            var spRt = speakerGo.AddComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0f, 0.60f);
            spRt.anchorMax = new Vector2(1f, 0.94f);
            spRt.offsetMin = new Vector2(28f, 0f);
            spRt.offsetMax = new Vector2(-28f, 0f);
            var spTxt = speakerGo.AddComponent<Text>();
            spTxt.font = uiFont;
            spTxt.fontSize = 21;
            spTxt.fontStyle = FontStyle.Bold;
            spTxt.alignment = TextAnchor.MiddleCenter;
            spTxt.color = new Color(1.00f, 0.76f, 0.28f, 1f);
            spTxt.text = speakerName;

            var lineGo = new GameObject("DialogueLine");
            lineGo.transform.SetParent(panelGo.transform, false);
            var lnRt = lineGo.AddComponent<RectTransform>();
            lnRt.anchorMin = new Vector2(0f, 0.10f);
            lnRt.anchorMax = new Vector2(1f, 0.62f);
            lnRt.offsetMin = new Vector2(28f, 0f);
            lnRt.offsetMax = new Vector2(-28f, 0f);
            var lnTxt = lineGo.AddComponent<Text>();
            lnTxt.font = uiFont;
            lnTxt.fontSize = 30;
            lnTxt.fontStyle = FontStyle.Italic;
            lnTxt.alignment = TextAnchor.MiddleCenter;
            lnTxt.color = new Color(0.95f, 0.97f, 1.0f, 1f);
            lnTxt.text = $"„{spokenLine}”";

            return cg;
        }

        private static Material GetCutsceneUnlitBeamMaterial(int key, Color baseCol, float hdrBoost)
        {
            if (_cachedCutsceneBeamMats.TryGetValue(key, out var mat) && mat != null)
                return mat;

            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            mat = new Material(sh);
            Color hdr = new Color(baseCol.r * hdrBoost, baseCol.g * hdrBoost, baseCol.b * hdrBoost, 0.95f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdr);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdr);
            _cachedCutsceneBeamMats[key] = mat;
            return mat;
        }

        private static LineRenderer CreateCutsceneBeamLine(
            Transform parent,
            string name,
            int pointCount,
            float startWidth,
            float endWidth,
            Color color,
            float hdrBoost,
            int matKey)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = Mathf.Max(2, pointCount);
            lr.startWidth = startWidth;
            lr.endWidth = endWidth;
            lr.useWorldSpace = true;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = GetCutsceneUnlitBeamMaterial(matKey, color, hdrBoost);
            return lr;
        }

        private static void UpdateJaggedLightningLine(LineRenderer lr, Vector3 from, Vector3 to, float amplitude, float seedOffset)
        {
            if (lr == null) return;
            int n = lr.positionCount;
            Vector3 seg = to - from;
            float len = seg.magnitude;
            Vector3 fwd = len > 0.001f ? seg / len : Vector3.up;
            Vector3 sideA = Vector3.Cross(fwd, Vector3.up);
            if (sideA.sqrMagnitude < 0.001f) sideA = Vector3.Cross(fwd, Vector3.right);
            sideA.Normalize();
            Vector3 sideB = Vector3.Cross(fwd, sideA).normalized;

            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                Vector3 p = Vector3.Lerp(from, to, u);
                if (i > 0 && i < n - 1)
                {
                    float envelope = Mathf.Sin(u * Mathf.PI);
                    float n1 = Mathf.Sin(seedOffset + i * 3.71f) + Mathf.Cos(seedOffset * 1.37f - i * 5.13f) * 0.5f;
                    float n2 = Mathf.Cos(seedOffset * 0.91f + i * 4.29f) + Mathf.Sin(seedOffset * 1.61f + i * 2.83f) * 0.5f;
                    p += (sideA * n1 + sideB * n2) * (amplitude * 0.65f * envelope);
                }
                lr.SetPosition(i, p);
            }
        }

        private static void UpdateStraightArcaneBeam(LineRenderer lr, Vector3 from, Vector3 to, float wobbleAmp, float phase)
        {
            if (lr == null) return;
            int n = lr.positionCount;
            Vector3 fwd = (to - from).normalized;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            Vector3 side = Vector3.Cross(fwd, Vector3.up);
            if (side.sqrMagnitude < 0.001f) side = Vector3.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(side, fwd).normalized;

            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                Vector3 p = Vector3.Lerp(from, to, u);
                float env = Mathf.Sin(u * Mathf.PI);
                p += (side * Mathf.Sin(phase + u * 14f) + up * Mathf.Cos(phase * 1.2f + u * 11f)) * (wobbleAmp * env);
                lr.SetPosition(i, p);
            }
        }

        private static void UpdateHelixArcaneBeam(LineRenderer lr, Vector3 from, Vector3 to, float radius, float turns, float phase)
        {
            if (lr == null) return;
            int n = lr.positionCount;
            Vector3 fwd = (to - from).normalized;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            Vector3 side = Vector3.Cross(fwd, Vector3.up);
            if (side.sqrMagnitude < 0.001f) side = Vector3.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(side, fwd).normalized;

            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                Vector3 p = Vector3.Lerp(from, to, u);
                float env = Mathf.Sin(u * Mathf.PI);
                float ang = phase + u * turns * Mathf.PI * 2f;
                p += (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * (radius * env);
                lr.SetPosition(i, p);
            }
        }

        private static void SpawnEvaporationMistBurst(Transform parent, Vector3 origin, Color outerBlue, Color innerCyan)
        {
            var mistGo = new GameObject("EvaporatedBossArcaneMist");
            mistGo.transform.SetParent(parent, false);
            mistGo.transform.position = origin;

            var ps = mistGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.25f);
            main.gravityModifier = -0.35f; // Rises upward like evaporating energy vapor!
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(outerBlue.r, outerBlue.g, outerBlue.b, 0.72f),
                new Color(innerCyan.r, innerCyan.g, innerCyan.b, 0.85f));

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 38) });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.75f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(innerCyan, 0f), new GradientColorKey(outerBlue, 0.55f), new GradientColorKey(outerBlue, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.45f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = mistGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = CombatVFX.GetSmokeCloudMat(additiveGlow: true);
            ps.Play();
        }

        private void PlayCutsceneArcaneClip(float pitch, float volume)
        {
            if (_portalAudio == null) return;
            if (_cachedArcaneStrikeClip == null)
            {
                const int sr = 22050;
                const float dur = 0.95f;
                int len = Mathf.CeilToInt(sr * dur);
                float[] data = new float[len];
                uint rng = 0xA4C29E17u;
                float lp = 0f;
                for (int i = 0; i < len; i++)
                {
                    float t = (float)i / sr;
                    rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                    float noise = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                    lp += (noise - lp) * 0.22f;
                    float env = Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 3.4f);
                    float sweep = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(640f, 128f, Mathf.Clamp01(t / 0.65f)) * t) * 0.48f;
                    float chime = Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 6.5f) * 0.28f;
                    float crackle = lp * 0.42f;
                    data[i] = Mathf.Clamp((sweep + chime + crackle) * env, -1f, 1f);
                }
                _cachedArcaneStrikeClip = AudioClip.Create("MagicianArcaneBeamStrike", len, 1, sr, false);
                _cachedArcaneStrikeClip.SetData(data, 0);
            }

            _portalAudio.pitch = pitch;
            _portalAudio.PlayOneShot(_cachedArcaneStrikeClip, volume);
        }

        private void HandlePlayerRespawned()
        {
            if (!_isCutscenePlaying && _spawnedBoss == null) return;

            if (_cutsceneRoutine != null)
            {
                StopCoroutine(_cutsceneRoutine);
                _cutsceneRoutine = null;
            }

            _isCutscenePlaying = false;
            CleanupDeathCutsceneProps();
            SetVortexActiveImmediate(false);
            SetEnergyBeamActive(false, Vector3.zero, Vector3.zero);
            if (_portalAudio != null) _portalAudio.Stop();

            if (HunterController.Instance != null)
                HunterController.Instance.SetCutsceneLock(false);

            if (ThirdPersonCamera.Instance != null)
            {
                ThirdPersonCamera.Instance.ClearLockOn();
                ThirdPersonCamera.Instance.ReleaseCutsceneImmediate();
            }

            UnhookBossEvents();
            if (_spawnedBoss != null)
            {
                Destroy(_spawnedBoss.gameObject);
                _spawnedBoss = null;
                _spawnedBossHealth = null;
            }

            // Keep the emerald visibly placed in the pedestal (_emeraldSocketed = true) so the player
            // can walk straight up to it and press [E] to rebuild the portal and re-summon Gorgoroth!
            UpdatePedestalSocketVisualState(socketed: _emeraldSocketed, lightIntensityOverride: 0.85f);

            RestoreSummitMonsters(isVictory: false);
            HunterStats.Instance?.NotifySystem("Ai pierdut lupta cu Gorgoroth! Apasă [E] pe Emeraldul de pe altar ca să refaci portalul și să încerci din nou.");
        }

        private void SuppressNearbySummitMonsters()
        {
            if (_restoreMonstersRoutine != null)
            {
                StopCoroutine(_restoreMonstersRoutine);
                _restoreMonstersRoutine = null;
            }

            _isDuelIsolated = true;
            ZoneEnemySpawner.SuppressSpawnsForBossDuel = true;
            WorldMonsterSpawner.SuppressSpawnsForBossDuel = true;

            if (ThirdPersonCamera.Instance != null)
                ThirdPersonCamera.Instance.ClearLockOn();

            void TrySuppress(Component c)
            {
                if (c == null || c.gameObject == null) return;
                if (c.GetComponentInParent<BoarBossEnemy>() != null) return;
                GameObject rootGo = c.gameObject;
                if (rootGo.activeSelf && !_clearedSummitMonsters.Contains(rootGo))
                {
                    _clearedSummitMonsters.Add(rootGo);
                    rootGo.SetActive(false);
                }
            }

            foreach (var b in FindObjectsByType<DreadfangBoarEnemy>(FindObjectsSortMode.None)) TrySuppress(b);
            foreach (var r in FindObjectsByType<WildRabbitEnemy>(FindObjectsSortMode.None)) TrySuppress(r);
            foreach (var m in FindObjectsByType<MonsterEnemy>(FindObjectsSortMode.None)) TrySuppress(m);
            foreach (var w in FindObjectsByType<WitchMiniBossEnemy>(FindObjectsSortMode.None)) TrySuppress(w);
            foreach (var h in FindObjectsByType<WitchFlyingHatMinion>(FindObjectsSortMode.None)) TrySuppress(h);
        }

        private void RestoreSummitMonsters(bool isVictory)
        {
            if (_restoreMonstersRoutine != null)
            {
                StopCoroutine(_restoreMonstersRoutine);
                _restoreMonstersRoutine = null;
            }

            if (isVictory)
            {
                _restoreMonstersRoutine = StartCoroutine(RestoreMonstersAfterBossVictoryRoutine());
                return;
            }

            _isDuelIsolated = false;
            ZoneEnemySpawner.SuppressSpawnsForBossDuel = false;
            WorldMonsterSpawner.SuppressSpawnsForBossDuel = false;

            for (int i = 0; i < _clearedSummitMonsters.Count; i++)
            {
                GameObject go = _clearedSummitMonsters[i];
                if (go == null) continue;
                var hp = go.GetComponent<BoarHealthAndXP>();
                if (hp == null || !hp.IsDead)
                    go.SetActive(true);
            }
            _clearedSummitMonsters.Clear();
        }

        private IEnumerator RestoreMonstersAfterBossVictoryRoutine()
        {
            // Give the player a few peaceful seconds after defeating the Boss before enemies return.
            yield return new WaitForSeconds(3.5f);

            Transform playerTf = HunterController.Instance != null ? HunterController.Instance.transform : null;
            const float minSafeReturnDist = 18.0f;

            for (int i = 0; i < _clearedSummitMonsters.Count; i++)
            {
                GameObject go = _clearedSummitMonsters[i];
                if (go == null) continue;

                var hp = go.GetComponent<BoarHealthAndXP>();
                if (hp != null && hp.IsDead) continue;

                if (playerTf != null)
                {
                    Vector2 enemyXZ = new Vector2(go.transform.position.x, go.transform.position.z);
                    Vector2 playerXZ = new Vector2(playerTf.position.x, playerTf.position.z);
                    float dist = Vector2.Distance(enemyXZ, playerXZ);
                    if (dist < minSafeReturnDist)
                    {
                        Vector2 away = (enemyXZ - playerXZ).sqrMagnitude > 0.01f
                            ? (enemyXZ - playerXZ).normalized
                            : Vector2.up;
                        Vector3 shifted = go.transform.position + new Vector3(away.x, 0f, away.y) * (minSafeReturnDist - dist + 4f);
                        shifted = WorldHeightField.ClampEnemyPosition(shifted, go.transform.position, out _);
                        shifted.y = WorldHeightField.GetHeight(shifted.x, shifted.z);
                        go.transform.position = shifted;
                    }
                }

                go.SetActive(true);
            }

            _clearedSummitMonsters.Clear();
            _isDuelIsolated = false;
            ZoneEnemySpawner.SuppressSpawnsForBossDuel = false;
            WorldMonsterSpawner.SuppressSpawnsForBossDuel = false;
            _restoreMonstersRoutine = null;
        }

        // =========================================================================================
        // PORTAL PEDESTAL, VORTEX RIFT, SHATTERED RUINS & FALLING STONE CHUNKS
        // =========================================================================================
        private void EnsurePortalHierarchyBuilt()
        {
            EnsureSharedMaterialsAndMeshes();

            Material stoneMat = archStoneMaterial != null ? archStoneMaterial : _cachedObsidianPedestalMat;

            // 1. Portal Aperture Center inside the Stone Archway
            Transform existingAperture = transform.Find("PortalApertureCenter");
            if (existingAperture != null)
            {
                _portalApertureCenter = existingAperture;
            }
            else
            {
                var apGo = new GameObject("PortalApertureCenter");
                apGo.transform.SetParent(transform, false);
                apGo.transform.localPosition = new Vector3(0f, 2.95f, 0f);
                _portalApertureCenter = apGo.transform;
            }

            // 2. Obsidian Emerald Socket Pedestal placed in front-left of the archway
            Transform existingPed = transform.Find("PortalEmeraldPedestal");
            if (existingPed != null)
            {
                _pedestalRoot = existingPed;
                pedestalSocketPoint = _pedestalRoot.Find("EmeraldSocketPoint") ?? _pedestalRoot;
            }
            else
            {
                var pedGo = new GameObject("PortalEmeraldPedestal");
                pedGo.transform.SetParent(transform, false);
                Vector3 pedWorld = transform.TransformPoint(new Vector3(-2.55f, 0f, 3.65f));
                pedWorld.y = WorldHeightField.GetHeight(pedWorld.x, pedWorld.z);
                pedGo.transform.position = pedWorld;
                pedGo.transform.rotation = transform.rotation;
                _pedestalRoot = pedGo.transform;

                CreatePrimitivePart(_pedestalRoot, "AltarBaseStep", PrimitiveType.Cylinder, new Vector3(0f, 0.12f, 0f), new Vector3(1.45f, 0.12f, 1.45f), _cachedObsidianPedestalMat, withCollider: true);
                CreatePrimitivePart(_pedestalRoot, "AltarPillar", PrimitiveType.Cylinder, new Vector3(0f, 0.62f, 0f), new Vector3(0.72f, 0.48f, 0.72f), _cachedObsidianPedestalMat, withCollider: true);
                CreatePrimitivePart(_pedestalRoot, "AltarCrownBowl", PrimitiveType.Cylinder, new Vector3(0f, 1.10f, 0f), new Vector3(0.96f, 0.10f, 0.96f), _cachedObsidianPedestalMat, withCollider: false);

                var runeRing = new GameObject("PedestalRuneInlay");
                runeRing.transform.SetParent(_pedestalRoot, false);
                runeRing.transform.localPosition = new Vector3(0f, 1.21f, 0f);
                runeRing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                runeRing.transform.localScale = new Vector3(0.42f, 0.42f, 1f);
                runeRing.AddComponent<MeshFilter>().sharedMesh = _cachedPortalRingMesh;
                var rrMr = runeRing.AddComponent<MeshRenderer>();
                rrMr.sharedMaterial = _cachedPedestalRuneMat;
                rrMr.shadowCastingMode = ShadowCastingMode.Off;

                for (int p = 0; p < 4; p++)
                {
                    float ang = (p * 90f + 45f) * Mathf.Deg2Rad;
                    var prong = CreatePrimitivePart(
                        _pedestalRoot, $"CradleProng_{p}", PrimitiveType.Cube,
                        new Vector3(Mathf.Cos(ang) * 0.32f, 1.26f, Mathf.Sin(ang) * 0.32f),
                        new Vector3(0.10f, 0.28f, 0.10f), _cachedObsidianPedestalMat, withCollider: false);
                    prong.transform.localRotation = Quaternion.Euler(0f, -p * 90f - 45f, 18f);
                }

                var sockGo = new GameObject("EmeraldSocketPoint");
                sockGo.transform.SetParent(_pedestalRoot, false);
                sockGo.transform.localPosition = new Vector3(0f, 1.24f, 0f);
                pedestalSocketPoint = sockGo.transform;
            }

            Transform existingGem = _pedestalRoot.Find("SocketedWitchEmerald");
            if (existingGem != null)
            {
                _socketedGemVisual = existingGem;
            }
            else
            {
                var gemGo = new GameObject("SocketedWitchEmerald");
                gemGo.transform.SetParent(_pedestalRoot, false);
                gemGo.transform.position = pedestalSocketPoint.position + Vector3.up * 0.24f;
                gemGo.transform.localScale = new Vector3(0.32f, 0.46f, 0.32f);
                gemGo.AddComponent<MeshFilter>().sharedMesh = _cachedOctahedronMesh;
                var gemMr = gemGo.AddComponent<MeshRenderer>();
                gemMr.sharedMaterial = _cachedEmeraldMat;
                gemMr.shadowCastingMode = ShadowCastingMode.Off;
                _socketedGemVisual = gemGo.transform;
            }

            var pedLightTf = _pedestalRoot.Find("PedestalEmeraldLight");
            if (pedLightTf != null)
            {
                _pedestalGlowLight = pedLightTf.GetComponent<Light>();
            }
            else
            {
                var lGo = new GameObject("PedestalEmeraldLight");
                lGo.transform.SetParent(_pedestalRoot, false);
                lGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
                _pedestalGlowLight = lGo.AddComponent<Light>();
                _pedestalGlowLight.type = LightType.Point;
                _pedestalGlowLight.color = new Color(0.22f, 0.88f, 0.48f);
                _pedestalGlowLight.range = 4.2f;
                _pedestalGlowLight.intensity = 0f;
                _pedestalGlowLight.shadows = LightShadows.None;
                _pedestalGlowLight.enabled = false;
            }

            // 3. Swirling Multi-Layered Portal Vortex inside the Stone Arch
            Transform existingVortex = _portalApertureCenter.Find("PortalVortexRoot");
            if (existingVortex != null)
            {
                _vortexRoot = existingVortex;
                _portalVortexLight = _portalApertureCenter.GetComponentInChildren<Light>(true);
                _portalSwirlParticles = _portalApertureCenter.GetComponentInChildren<ParticleSystem>(true);
            }
            else
            {
                var vRoot = new GameObject("PortalVortexRoot");
                vRoot.transform.SetParent(_portalApertureCenter, false);
                vRoot.transform.localPosition = Vector3.zero;
                _vortexRoot = vRoot.transform;

                var coreGo = new GameObject("VortexCoreMembrane");
                coreGo.transform.SetParent(_vortexRoot, false);
                coreGo.transform.localScale = new Vector3(2.15f, 2.75f, 1f);
                coreGo.AddComponent<MeshFilter>().sharedMesh = _cachedPortalDiscMesh;
                var coreMr = coreGo.AddComponent<MeshRenderer>();
                coreMr.sharedMaterial = _cachedVortexCoreMat;
                coreMr.shadowCastingMode = ShadowCastingMode.Off;
                var coreSpin = coreGo.AddComponent<SpinningPortalVortex>();
                coreSpin.spinAxis = Vector3.forward;
                coreSpin.spinSpeed = -48f;

                var outerGo = new GameObject("VortexOuterRing");
                outerGo.transform.SetParent(_vortexRoot, false);
                outerGo.transform.localPosition = new Vector3(0f, 0f, 0.06f);
                outerGo.transform.localScale = new Vector3(2.32f, 2.92f, 1f);
                outerGo.AddComponent<MeshFilter>().sharedMesh = _cachedPortalRingMesh;
                var outerMr = outerGo.AddComponent<MeshRenderer>();
                outerMr.sharedMaterial = _cachedVortexOuterMat;
                outerMr.shadowCastingMode = ShadowCastingMode.Off;
                var outerSpin = outerGo.AddComponent<SpinningPortalVortex>();
                outerSpin.spinAxis = Vector3.forward;
                outerSpin.spinSpeed = 92f;

                var innerGo = new GameObject("VortexInnerCorona");
                innerGo.transform.SetParent(_vortexRoot, false);
                innerGo.transform.localPosition = new Vector3(0f, 0f, -0.06f);
                innerGo.transform.localScale = new Vector3(1.58f, 2.02f, 1f);
                innerGo.AddComponent<MeshFilter>().sharedMesh = _cachedPortalRingMesh;
                var innerMr = innerGo.AddComponent<MeshRenderer>();
                innerMr.sharedMaterial = _cachedEmeraldMat;
                innerMr.shadowCastingMode = ShadowCastingMode.Off;
                var innerSpin = innerGo.AddComponent<SpinningPortalVortex>();
                innerSpin.spinAxis = Vector3.forward;
                innerSpin.spinSpeed = -135f;

                var vLightGo = new GameObject("PortalVortexLight");
                vLightGo.transform.SetParent(_portalApertureCenter, false);
                vLightGo.transform.localPosition = new Vector3(0f, 0f, 0.65f);
                _portalVortexLight = vLightGo.AddComponent<Light>();
                _portalVortexLight.type = LightType.Point;
                _portalVortexLight.color = new Color(0.20f, 1.0f, 0.54f);
                _portalVortexLight.range = 18f;
                _portalVortexLight.intensity = 10f;
                _portalVortexLight.shadows = LightShadows.None;

                var psGo = new GameObject("PortalSwirlSparks");
                psGo.transform.SetParent(_vortexRoot, false);
                _portalSwirlParticles = psGo.AddComponent<ParticleSystem>();
                var main = _portalSwirlParticles.main;
                main.loop = true;
                main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.18f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.18f, 1.0f, 0.52f, 0.95f),
                    new Color(0.58f, 0.25f, 1.0f, 0.95f));
                var em = _portalSwirlParticles.emission;
                em.rateOverTime = 42f;
                var shape = _portalSwirlParticles.shape;
                shape.shapeType = ParticleSystemShapeType.Donut;
                shape.radius = 2.0f;
                shape.donutRadius = 0.22f;
                psGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = CombatVFX.GetParticleMat(additiveGlow: true);
            }

            // 4. Destroyed Portal Ruins (Left & Right Broken Pillar Stumps + 14 Falling Stone Chunks + Rising Smoke)
            BuildDestroyedPortalRuins(stoneMat);

            // 5. Energy Beam connecting Socketed Emerald -> Archway during activation
            Transform existingBeam = transform.Find("EmeraldActivationBeam");
            if (existingBeam != null)
            {
                _portalEnergyBeam = existingBeam.gameObject;
            }
            else
            {
                _portalEnergyBeam = new GameObject("EmeraldActivationBeam");
                _portalEnergyBeam.transform.SetParent(transform, false);
                var lr = _portalEnergyBeam.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 2;
                lr.startWidth = 0.16f;
                lr.endWidth = 0.34f;
                lr.sharedMaterial = _cachedEmeraldMat;
                lr.numCapVertices = 4;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                _portalEnergyBeam.SetActive(false);
            }

            _portalAudio = gameObject.GetComponent<AudioSource>();
            if (_portalAudio == null)
            {
                _portalAudio = gameObject.AddComponent<AudioSource>();
                _portalAudio.playOnAwake = false;
                _portalAudio.spatialBlend = 0.55f;
                _portalAudio.minDistance = 10f;
                _portalAudio.maxDistance = 85f;
            }
        }

        private void BuildDestroyedPortalRuins(Material stoneMat)
        {
            Transform existingRuins = transform.Find("ShatteredPortalRuins");
            if (existingRuins != null)
            {
                _destroyedRuinsRoot = existingRuins.gameObject;
                _ruinsSmokeParticles = _destroyedRuinsRoot.GetComponentInChildren<ParticleSystem>(true);
                return;
            }

            _destroyedRuinsRoot = new GameObject("ShatteredPortalRuins");
            _destroyedRuinsRoot.transform.SetParent(transform, false);

            // Left & Right shattered stone pillar stumps standing where the arch columns were!
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * 2.81f;
                if (brokenPillarPrefab != null)
                {
                    GameObject stump = Instantiate(brokenPillarPrefab, _destroyedRuinsRoot.transform);
                    stump.name = side < 0 ? "ShatteredPillarStump_L" : "ShatteredPillarStump_R";
                    stump.transform.localPosition = new Vector3(px, -0.18f, 0f);
                    stump.transform.localRotation = Quaternion.Euler(side * 4f, side < 0 ? 18f : 196f, side * -6f);
                    stump.transform.localScale = Vector3.one * 1.38f;
                    foreach (Renderer r in stump.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++) mats[m] = stoneMat;
                        r.sharedMaterials = mats;
                    }
                }
                else
                {
                    var stump = new GameObject(side < 0 ? "ShatteredPillarStump_L" : "ShatteredPillarStump_R");
                    stump.transform.SetParent(_destroyedRuinsRoot.transform, false);
                    stump.transform.localPosition = new Vector3(px, 0.95f, 0f);
                    stump.transform.localRotation = Quaternion.Euler(side * 4f, side * 25f, side * -5f);
                    stump.transform.localScale = new Vector3(1.15f, 1.85f, 1.15f);
                    stump.AddComponent<MeshFilter>().sharedMesh = _cachedRubbleMeshes[0];
                    stump.AddComponent<MeshRenderer>().sharedMaterial = stoneMat;
                    var col = stump.AddComponent<BoxCollider>();
                    col.size = new Vector3(1.0f, 1.8f, 1.0f);
                }
            }

            // 14 Real 3D Fractured Stone Chunks (from the shattered upper arch & keystone) that fall onto the ground!
            _rubbleChunks.Clear();
            Vector3[] archOrigins =
            {
                new Vector3(0.00f, 5.45f,  0.00f), // Keystone crown
                new Vector3(-0.75f, 5.25f,  0.10f),
                new Vector3(0.75f, 5.25f, -0.10f),
                new Vector3(-1.45f, 4.85f, -0.08f),
                new Vector3(1.45f, 4.85f,  0.08f),
                new Vector3(-2.10f, 4.25f,  0.12f),
                new Vector3(2.10f, 4.25f, -0.12f),
                new Vector3(-2.55f, 3.45f, -0.10f),
                new Vector3(2.55f, 3.45f,  0.10f),
                new Vector3(-2.75f, 2.55f,  0.06f),
                new Vector3(2.75f, 2.55f, -0.06f),
                new Vector3(-0.35f, 4.95f,  0.22f),
                new Vector3(0.35f, 4.95f, -0.22f),
                new Vector3(0.00f, 4.40f,  0.15f),
            };

            for (int i = 0; i < archOrigins.Length; i++)
            {
                var chunkGo = new GameObject($"FallenPortalStoneChunk_{i:D2}");
                chunkGo.transform.SetParent(_destroyedRuinsRoot.transform, false);
                chunkGo.transform.localPosition = archOrigins[i];

                float sx = (i == 0 ? 1.15f : 0.65f + (i % 3) * 0.18f);
                float sy = (i == 0 ? 0.92f : 0.48f + ((i + 1) % 3) * 0.16f);
                float sz = 0.68f + ((i + 2) % 3) * 0.15f;
                chunkGo.transform.localScale = new Vector3(sx, sy, sz);

                chunkGo.AddComponent<MeshFilter>().sharedMesh = _cachedRubbleMeshes[i % _cachedRubbleMeshes.Length];
                var mr = chunkGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = stoneMat;

                _rubbleChunks.Add(new FallingStoneChunk
                {
                    tf = chunkGo.transform,
                    originLocal = archOrigins[i],
                    halfHeight = sy * 0.45f
                });
            }

            // Subtle dark storm-scorch smoke rising from the ruined arch base
            var smokeGo = new GameObject("ShatteredPortalSmoke");
            smokeGo.transform.SetParent(_destroyedRuinsRoot.transform, false);
            smokeGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            _ruinsSmokeParticles = smokeGo.AddComponent<ParticleSystem>();
            var sm = _ruinsSmokeParticles.main;
            sm.loop = true;
            sm.playOnAwake = false;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.5f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startColor = new Color(0.18f, 0.22f, 0.28f, 0.42f);
            var sem = _ruinsSmokeParticles.emission;
            sem.rateOverTime = 14f;
            var ssh = _ruinsSmokeParticles.shape;
            ssh.shapeType = ParticleSystemShapeType.Box;
            ssh.scale = new Vector3(5.2f, 0.4f, 1.4f);
            var spsr = smokeGo.GetComponent<ParticleSystemRenderer>();
            spsr.sharedMaterial = CombatVFX.GetSmokeCloudMat(additiveGlow: false);

            _destroyedRuinsRoot.SetActive(false);
        }

        private void SetEnergyBeamActive(bool active, Vector3 fromWorld, Vector3 toWorld)
        {
            if (_portalEnergyBeam == null) return;
            _portalEnergyBeam.SetActive(active);
            if (!active) return;
            var lr = _portalEnergyBeam.GetComponent<LineRenderer>();
            if (lr != null)
            {
                lr.SetPosition(0, fromWorld);
                lr.SetPosition(1, toWorld);
            }
        }

        private void UpdatePedestalSocketVisualState(bool socketed, float lightIntensityOverride = 0.65f)
        {
            if (_socketedGemVisual != null)
                _socketedGemVisual.gameObject.SetActive(socketed);

            if (_pedestalGlowLight != null)
            {
                _pedestalGlowLight.enabled = socketed;
                _pedestalGlowLight.intensity = socketed ? lightIntensityOverride : 0f;
            }

            if (_cachedPedestalRuneMat != null && _cachedPedestalRuneMat.HasProperty("_EmissionColor"))
            {
                Color runeEm = socketed
                    ? new Color(0.14f, 0.65f, 0.34f, 1f)
                    : new Color(0.04f, 0.14f, 0.08f, 1f);
                _cachedPedestalRuneMat.SetColor("_EmissionColor", runeEm);
            }
        }

        private void SetVortexActiveImmediate(bool active)
        {
            if (_vortexRoot != null)
            {
                _vortexRoot.gameObject.SetActive(active);
                if (active) _vortexRoot.localScale = Vector3.one;
            }
            if (_portalVortexLight != null)
            {
                _portalVortexLight.enabled = active;
                if (active)
                {
                    _portalVortexLight.color = new Color(0.20f, 1.0f, 0.54f);
                    _portalVortexLight.intensity = 5.5f;
                }
            }
            if (_portalSwirlParticles != null)
            {
                if (active) _portalSwirlParticles.Play();
                else _portalSwirlParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private static GameObject CreatePrimitivePart(
            Transform parent,
            string name,
            PrimitiveType type,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            bool withCollider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!withCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);
            }
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;
            return go;
        }

        private static void EnsureSharedMaterialsAndMeshes()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? urpLit;

            if (_cachedObsidianPedestalMat == null)
            {
                _cachedObsidianPedestalMat = new Material(urpLit) { name = "PortalObsidianAltarMat" };
                Color baseCol = new Color(0.16f, 0.17f, 0.20f, 1f);
                if (_cachedObsidianPedestalMat.HasProperty("_BaseColor")) _cachedObsidianPedestalMat.SetColor("_BaseColor", baseCol);
                if (_cachedObsidianPedestalMat.HasProperty("_Color")) _cachedObsidianPedestalMat.SetColor("_Color", baseCol);
                if (_cachedObsidianPedestalMat.HasProperty("_Metallic")) _cachedObsidianPedestalMat.SetFloat("_Metallic", 0.18f);
                if (_cachedObsidianPedestalMat.HasProperty("_Smoothness")) _cachedObsidianPedestalMat.SetFloat("_Smoothness", 0.26f);
            }

            if (_cachedPedestalRuneMat == null)
            {
                _cachedPedestalRuneMat = new Material(urpLit) { name = "PortalPedestalRuneInlayMat" };
                Color baseCol = new Color(0.12f, 0.24f, 0.18f, 1f);
                Color dormantEm = new Color(0.04f, 0.14f, 0.08f, 1f);
                if (_cachedPedestalRuneMat.HasProperty("_BaseColor")) _cachedPedestalRuneMat.SetColor("_BaseColor", baseCol);
                if (_cachedPedestalRuneMat.HasProperty("_Color")) _cachedPedestalRuneMat.SetColor("_Color", baseCol);
                if (_cachedPedestalRuneMat.HasProperty("_Smoothness")) _cachedPedestalRuneMat.SetFloat("_Smoothness", 0.35f);
                _cachedPedestalRuneMat.EnableKeyword("_EMISSION");
                if (_cachedPedestalRuneMat.HasProperty("_EmissionColor")) _cachedPedestalRuneMat.SetColor("_EmissionColor", dormantEm);
            }

            if (_cachedEmeraldMat == null)
            {
                _cachedEmeraldMat = new Material(urpLit) { name = "PortalWitchEmeraldHdrMat" };
                Color baseCol = new Color(0.12f, 0.88f, 0.44f, 1f);
                Color hdr = new Color(0.14f, 0.88f, 0.42f, 1f) * 1.15f;
                if (_cachedEmeraldMat.HasProperty("_BaseColor")) _cachedEmeraldMat.SetColor("_BaseColor", baseCol);
                if (_cachedEmeraldMat.HasProperty("_Color")) _cachedEmeraldMat.SetColor("_Color", baseCol);
                if (_cachedEmeraldMat.HasProperty("_Smoothness")) _cachedEmeraldMat.SetFloat("_Smoothness", 0.65f);
                _cachedEmeraldMat.EnableKeyword("_EMISSION");
                if (_cachedEmeraldMat.HasProperty("_EmissionColor")) _cachedEmeraldMat.SetColor("_EmissionColor", hdr);
            }

            if (_cachedVortexOuterMat == null)
            {
                _cachedVortexOuterMat = new Material(urpUnlit) { name = "PortalVortexOuterRingMat" };
                Color hdr = new Color(0.18f, 0.95f, 0.52f, 0.92f) * 1.55f;
                if (_cachedVortexOuterMat.HasProperty("_BaseColor")) _cachedVortexOuterMat.SetColor("_BaseColor", hdr);
                if (_cachedVortexOuterMat.HasProperty("_Color")) _cachedVortexOuterMat.SetColor("_Color", hdr);
                if (_cachedVortexOuterMat.HasProperty("_Cull")) _cachedVortexOuterMat.SetFloat("_Cull", 0f);
            }

            if (_cachedVortexCoreMat == null)
            {
                _cachedVortexCoreMat = new Material(urpUnlit) { name = "PortalVortexCoreMembraneMat" };
                Texture2D vortexTex = BuildSwirlingVortexTexture(128);
                Color tint = new Color(1.35f, 1.45f, 1.35f, 0.96f);
                if (_cachedVortexCoreMat.HasProperty("_BaseMap")) _cachedVortexCoreMat.SetTexture("_BaseMap", vortexTex);
                if (_cachedVortexCoreMat.HasProperty("_MainTex")) _cachedVortexCoreMat.SetTexture("_MainTex", vortexTex);
                if (_cachedVortexCoreMat.HasProperty("_BaseColor")) _cachedVortexCoreMat.SetColor("_BaseColor", tint);
                if (_cachedVortexCoreMat.HasProperty("_Color")) _cachedVortexCoreMat.SetColor("_Color", tint);
                if (_cachedVortexCoreMat.HasProperty("_Cull")) _cachedVortexCoreMat.SetFloat("_Cull", 0f);
            }

            if (_cachedOctahedronMesh == null)
                _cachedOctahedronMesh = BuildFacetedEmeraldMesh();
            if (_cachedPortalDiscMesh == null)
                _cachedPortalDiscMesh = BuildDoubleSidedDiscMesh(28);
            if (_cachedPortalRingMesh == null)
                _cachedPortalRingMesh = BuildDoubleSidedRingMesh(32, 0.72f, 1.0f);
            if (_cachedRubbleMeshes == null)
            {
                _cachedRubbleMeshes = new[]
                {
                    BuildFracturedStoneChunkMesh(17),
                    BuildFracturedStoneChunkMesh(53),
                    BuildFracturedStoneChunkMesh(97)
                };
            }
        }

        private static Mesh BuildFracturedStoneChunkMesh(int seed)
        {
            // Sculpted irregular chiseled stone masonry block from a subdivided icosphere-like prism
            var baseVerts = new Vector3[]
            {
                new Vector3(-0.55f, -0.45f, -0.48f),
                new Vector3( 0.52f, -0.48f, -0.42f),
                new Vector3( 0.58f, -0.42f,  0.50f),
                new Vector3(-0.48f, -0.50f,  0.54f),
                new Vector3(-0.44f,  0.48f, -0.52f),
                new Vector3( 0.56f,  0.42f, -0.36f),
                new Vector3( 0.46f,  0.52f,  0.48f),
                new Vector3(-0.54f,  0.44f,  0.44f),
                new Vector3( 0.02f,  0.64f,  0.04f),
                new Vector3(-0.04f, -0.60f, -0.02f),
                new Vector3( 0.66f,  0.04f,  0.02f),
                new Vector3(-0.64f, -0.02f, -0.04f),
            };

            System.Random rng = new System.Random(seed);
            for (int i = 0; i < baseVerts.Length; i++)
            {
                baseVerts[i] += new Vector3(
                    ((float)rng.NextDouble() - 0.5f) * 0.22f,
                    ((float)rng.NextDouble() - 0.5f) * 0.18f,
                    ((float)rng.NextDouble() - 0.5f) * 0.22f);
            }

            int[] faceIndices =
            {
                // Top cap
                8, 4, 5,   8, 5, 6,   8, 6, 7,   8, 7, 4,
                // Bottom cap
                9, 1, 0,   9, 2, 1,   9, 3, 2,   9, 0, 3,
                // Right face
                10, 5, 1,  10, 6, 5,  10, 2, 6,  10, 1, 2,
                // Left face
                11, 0, 4,  11, 4, 7,  11, 7, 3,  11, 3, 0,
                // Front & back
                3, 7, 6,   3, 6, 2,
                1, 5, 4,   1, 4, 0
            };

            var verts = new Vector3[faceIndices.Length];
            var uvs = new Vector2[faceIndices.Length];
            var tris = new int[faceIndices.Length];
            for (int i = 0; i < faceIndices.Length; i++)
            {
                Vector3 v = baseVerts[faceIndices[i]];
                verts[i] = v;
                uvs[i] = new Vector2(v.x + 0.5f, v.y + v.z + 0.5f);
                tris[i] = i;
            }

            var m = new Mesh { name = $"FracturedStoneBlock_{seed}" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Texture2D BuildSwirlingVortexTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] cols = new Color[size * size];

            Color deepAbyss = new Color(0.05f, 0.02f, 0.12f, 1f);
            Color occultViolet = new Color(0.38f, 0.14f, 0.76f, 1f);
            Color witchEmerald = new Color(0.14f, 0.98f, 0.48f, 1f);
            Color whiteHotRim = new Color(0.72f, 1.0f, 0.85f, 1f);

            for (int y = 0; y < size; y++)
            {
                float dy = ((float)y / (size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((float)x / (size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    float spiral = Mathf.Sin(ang * 4.0f + (1.0f - r) * 11.5f) * 0.5f + 0.5f;
                    float spiral2 = Mathf.Cos(ang * 3.0f - r * 8.0f) * 0.5f + 0.5f;
                    float swirl = Mathf.Clamp01(spiral * 0.65f + spiral2 * 0.35f);

                    Color c = Color.Lerp(deepAbyss, occultViolet, Mathf.Clamp01(r * 1.15f));
                    c = Color.Lerp(c, witchEmerald, swirl * Mathf.SmoothStep(0.12f, 0.88f, r));
                    float rim = Mathf.SmoothStep(0.68f, 0.94f, r) * (1.0f - Mathf.SmoothStep(0.94f, 1.02f, r));
                    c = Color.Lerp(c, whiteHotRim, rim * 0.85f);
                    c.a = 1.0f - Mathf.SmoothStep(0.92f, 1.0f, r);
                    cols[y * size + x] = c;
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        private static Mesh BuildFacetedEmeraldMesh()
        {
            Vector3 top = new Vector3(0f, 1f, 0f);
            Vector3 bot = new Vector3(0f, -1f, 0f);
            Vector3[] eq = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f;
                eq[i] = new Vector3(Mathf.Cos(a) * 0.65f, 0f, Mathf.Sin(a) * 0.65f);
            }

            var verts = new List<Vector3>(36);
            var tris = new List<int>(36);
            for (int i = 0; i < 6; i++)
            {
                Vector3 a = eq[i];
                Vector3 b = eq[(i + 1) % 6];
                int baseIdx = verts.Count;
                verts.Add(top); verts.Add(b); verts.Add(a);
                tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);

                baseIdx = verts.Count;
                verts.Add(bot); verts.Add(a); verts.Add(b);
                tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
            }

            var m = new Mesh { name = "ProceduralWitchEmeraldCrystal" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildDoubleSidedDiscMesh(int segments)
        {
            var verts = new Vector3[segments + 1];
            var uvs = new Vector2[segments + 1];
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a);
                float cy = Mathf.Sin(a);
                verts[i + 1] = new Vector3(cx, cy, 0f);
                uvs[i + 1] = new Vector2(cx * 0.5f + 0.5f, cy * 0.5f + 0.5f);
            }

            var tris = new int[segments * 6];
            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                int i1 = i + 1;
                int i2 = ((i + 1) % segments) + 1;
                tris[t++] = 0; tris[t++] = i2; tris[t++] = i1;
                tris[t++] = 0; tris[t++] = i1; tris[t++] = i2;
            }

            var m = new Mesh { name = "PortalDoubleSidedDisc" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildDoubleSidedRingMesh(int segments, float innerR, float outerR)
        {
            var verts = new Vector3[segments * 2];
            var uvs = new Vector2[segments * 2];
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a);
                float cy = Mathf.Sin(a);
                verts[i * 2] = new Vector3(cx * innerR, cy * innerR, 0f);
                verts[i * 2 + 1] = new Vector3(cx * outerR, cy * outerR, 0f);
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

            var m = new Mesh { name = "PortalDoubleSidedRing" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private void EnsureAudioClips()
        {
            const int sr = 22050;
            if (_portalHumClip == null)
            {
                int len = sr * 2;
                float[] data = new float[len];
                for (int i = 0; i < len; i++)
                {
                    float t = (float)i / sr;
                    float drone = Mathf.Sin(2f * Mathf.PI * 62f * t) * 0.40f
                                + Mathf.Sin(2f * Mathf.PI * 93f * t) * 0.25f
                                + Mathf.Sin(2f * Mathf.PI * 186f * t) * (0.14f + 0.08f * Mathf.Sin(2f * Mathf.PI * 2.5f * t));
                    data[i] = Mathf.Clamp(drone, -1f, 1f);
                }
                _portalHumClip = AudioClip.Create("PortalArcaneVortexHum", len, 1, sr, false);
                _portalHumClip.SetData(data, 0);
            }

            if (_portalShatterClip == null)
            {
                const float dur = 1.25f;
                int len = Mathf.CeilToInt(sr * dur);
                float[] data = new float[len];
                uint rng = 0x51A77E21u;
                float lp = 0f;
                for (int i = 0; i < len; i++)
                {
                    float t = (float)i / sr;
                    rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                    float noise = ((rng & 0xFFFFu) / 32767.5f) - 1f;
                    lp += (noise - lp) * 0.14f;
                    float implosion = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(420f, 34f, Mathf.Clamp01(t / 0.55f)) * t) * Mathf.Exp(-t * 3.8f) * 0.58f;
                    float stoneCrash = lp * Mathf.Exp(-t * 2.8f) * 0.72f;
                    float crack = (Mathf.Sin(2f * Mathf.PI * 1420f * t) + Mathf.Sin(2f * Mathf.PI * 2180f * t) * 0.55f) * Mathf.Exp(-t * 14f) * 0.24f;
                    data[i] = Mathf.Clamp(implosion + stoneCrash + crack, -1f, 1f);
                }
                _portalShatterClip = AudioClip.Create("PortalLightningCollapse", len, 1, sr, false);
                _portalShatterClip.SetData(data, 0);
            }
        }
    }
}
