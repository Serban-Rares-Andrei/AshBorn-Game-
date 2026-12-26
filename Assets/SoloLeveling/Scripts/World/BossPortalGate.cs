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

        [Header("Boss & Portal References")]
        public GameObject boarBossPrefab;
        public Transform archTransform;
        public Transform pedestalSocketPoint;
        public GameObject brokenPillarPrefab;
        public Material archStoneMaterial;

        [Header("Arena Tuning")]
        public float interactRadius = 3.8f;
        public float clearNearbyMonstersRadius = 36.0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticMaterials()
        {
            _cachedEmeraldMat = null;
            _cachedObsidianPedestalMat = null;
            _cachedVortexOuterMat = null;
            _cachedVortexCoreMat = null;
            _cachedOctahedronMesh = null;
            _cachedPortalDiscMesh = null;
            _cachedPortalRingMesh = null;
            _cachedRubbleMeshes = null;
        }

        private static Material _cachedEmeraldMat;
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
        private bool _isCutscenePlaying;
        private bool _showingPrompt;
        private bool _hookedPlayerRespawn;

        private readonly List<GameObject> _clearedSummitMonsters = new List<GameObject>();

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
            if (_socketedGemVisual != null) _socketedGemVisual.gameObject.SetActive(false);
            if (_destroyedRuinsRoot != null) _destroyedRuinsRoot.SetActive(false);
        }

        private void Start()
        {
            TryHookPlayerRespawn();
        }

        private void OnDestroy()
        {
            UnhookBossEvents();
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
            if (_socketedGemVisual != null)
            {
                _socketedGemVisual.gameObject.SetActive(true);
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
            if (_pedestalGlowLight != null)
            {
                _pedestalGlowLight.enabled = true;
                _pedestalGlowLight.intensity = 1.5f;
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
                    _pedestalGlowLight.intensity = Mathf.Lerp(1.2f, 5.2f, u);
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
                    _portalVortexLight.intensity = Mathf.Lerp(0.5f, 11.5f, u);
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
            if (_pedestalGlowLight != null)
                _pedestalGlowLight.intensity = 0.7f;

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
                _spawnedBossHealth.OnBoarDied += HandleBossDefeated;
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
            RestoreSummitMonsters(isVictory: true);
            HunterStats.Instance?.NotifySystem("VICTORIE! Gorgoroth a fost doborât! Poți apăsa [E] pe Emeraldul de pe altar ca să refaci portalul și să-l bați din nou.");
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
            SetVortexActiveImmediate(false);
            SetEnergyBeamActive(false, Vector3.zero, Vector3.zero);
            if (_portalAudio != null) _portalAudio.Stop();

            if (HunterController.Instance != null)
                HunterController.Instance.SetCutsceneLock(false);

            if (ThirdPersonCamera.Instance != null)
            {
                ThirdPersonCamera.Instance.ClearLockOn();
                ThirdPersonCamera.Instance.ReleaseCutsceneCamera(blendSpeed: 10f);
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
            if (_emeraldSocketed && _socketedGemVisual != null)
                _socketedGemVisual.gameObject.SetActive(true);
            if (_pedestalGlowLight != null)
                _pedestalGlowLight.intensity = 1.6f;

            RestoreSummitMonsters(isVictory: false);
            HunterStats.Instance?.NotifySystem("Ai pierdut lupta cu Gorgoroth! Apasă [E] pe Emeraldul de pe altar ca să refaci portalul și să încerci din nou.");
        }

        private void SuppressNearbySummitMonsters()
        {
            _clearedSummitMonsters.Clear();
            Vector2 centerXZ = new Vector2(transform.position.x, transform.position.z);

            void TrySuppress(Component c)
            {
                if (c == null || c.gameObject == null) return;
                if (c.GetComponent<BoarBossEnemy>() != null) return;
                float d = Vector2.Distance(new Vector2(c.transform.position.x, c.transform.position.z), centerXZ);
                if (d <= clearNearbyMonstersRadius && c.gameObject.activeSelf && !_clearedSummitMonsters.Contains(c.gameObject))
                {
                    _clearedSummitMonsters.Add(c.gameObject);
                    c.gameObject.SetActive(false);
                }
            }

            foreach (var b in FindObjectsByType<DreadfangBoarEnemy>(FindObjectsSortMode.None)) TrySuppress(b);
            foreach (var r in FindObjectsByType<WildRabbitEnemy>(FindObjectsSortMode.None)) TrySuppress(r);
        }

        private void RestoreSummitMonsters(bool isVictory)
        {
            for (int i = 0; i < _clearedSummitMonsters.Count; i++)
            {
                GameObject go = _clearedSummitMonsters[i];
                if (go == null) continue;
                if (isVictory)
                {
                    Destroy(go);
                }
                else
                {
                    var hp = go.GetComponent<BoarHealthAndXP>();
                    if (hp == null || !hp.IsDead)
                        go.SetActive(true);
                }
            }
            _clearedSummitMonsters.Clear();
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
                rrMr.sharedMaterial = _cachedEmeraldMat;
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
                _pedestalGlowLight.color = new Color(0.18f, 1.0f, 0.48f);
                _pedestalGlowLight.range = 6.5f;
                _pedestalGlowLight.intensity = 1.1f;
                _pedestalGlowLight.shadows = LightShadows.None;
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

        private void SetVortexActiveImmediate(bool active)
        {
            if (_vortexRoot != null)
            {
                _vortexRoot.gameObject.SetActive(active);
                if (active) _vortexRoot.localScale = Vector3.one;
            }
            if (_portalVortexLight != null)
                _portalVortexLight.enabled = active;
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
                if (_cachedObsidianPedestalMat.HasProperty("_Metallic")) _cachedObsidianPedestalMat.SetFloat("_Metallic", 0.25f);
                if (_cachedObsidianPedestalMat.HasProperty("_Smoothness")) _cachedObsidianPedestalMat.SetFloat("_Smoothness", 0.42f);
            }

            if (_cachedEmeraldMat == null)
            {
                _cachedEmeraldMat = new Material(urpLit) { name = "PortalWitchEmeraldHdrMat" };
                Color baseCol = new Color(0.14f, 0.96f, 0.46f, 1f);
                Color hdr = new Color(0.16f, 1.0f, 0.48f, 1f) * 5.2f;
                if (_cachedEmeraldMat.HasProperty("_BaseColor")) _cachedEmeraldMat.SetColor("_BaseColor", baseCol);
                if (_cachedEmeraldMat.HasProperty("_Color")) _cachedEmeraldMat.SetColor("_Color", baseCol);
                if (_cachedEmeraldMat.HasProperty("_Smoothness")) _cachedEmeraldMat.SetFloat("_Smoothness", 0.90f);
                _cachedEmeraldMat.EnableKeyword("_EMISSION");
                if (_cachedEmeraldMat.HasProperty("_EmissionColor")) _cachedEmeraldMat.SetColor("_EmissionColor", hdr);
            }

            if (_cachedVortexOuterMat == null)
            {
                _cachedVortexOuterMat = new Material(urpUnlit) { name = "PortalVortexOuterRingMat" };
                Color hdr = new Color(0.18f, 1.0f, 0.54f, 0.92f) * 3.8f;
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
