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
using UnityEngine.SceneManagement;

namespace SoloLeveling.World
{
    /// <summary>
    /// Mounted automatically inside Hero_Mage_Tower onto the sculpted ritual Sanctuary Stone.
    /// Aligns 5 laid-flat ("culcat") emerald sockets, glowing energy conduits, and animated
    /// 3D faceted emeralds directly onto the Blender stone's 5 chiseled cradles.
    /// </summary>
    public class MageTowerSanctumAltar : MonoBehaviour
    {
        public static readonly string[] BossEmeraldIds =
        {
            "emerald_boss_1",
            "emerald_boss_2",
            "emerald_boss_3",
            "emerald_boss_4",
            "emerald_boss_5",
        };

        public static readonly string[] BossEmeraldLabels =
        {
            "Emerald of Stormtusk",
            "Emerald of the Abyssal Warden",
            "Emerald of the Cinder Regent",
            "Emerald of the Frost Sovereign",
            "Emerald of the Shadow Monarch",
        };

        private const int SlotCount = 5;
        private const float InteractRadius = 3.65f;
        private const float AltarTiltDeg = 18f;

        private static readonly Vector2 HubUV = new Vector2(0f, -0.22f);
        private static readonly Vector2[] SocketUV =
        {
            new Vector2(-0.54f, -0.14f),
            new Vector2(-0.29f,  0.14f),
            new Vector2( 0.00f,  0.29f),
            new Vector2( 0.29f,  0.14f),
            new Vector2( 0.54f, -0.14f),
        };

        private static readonly bool[] SessionSocketed = new bool[SlotCount];

        private Transform _stoneFxRoot;
        private readonly Transform[] _socketMounts = new Transform[SlotCount];
        private readonly Renderer[] _socketInlayRenderers = new Renderer[SlotCount];
        private readonly Renderer[] _conduitGlowRenderers = new Renderer[SlotCount];
        private readonly GameObject[] _placedEmeraldVisuals = new GameObject[SlotCount];
        private Renderer _hubGlowRenderer;
        private Light _sanctumFillLight;
        private Light _emeraldAuraLight;

        private Material _emptySocketMat;
        private Material _readySocketMat;
        private Material _conduitDormantMat;
        private Material _emeraldMat;
        private Material _goldRunicMat;
        private Material _towerArcaneMat;
        private Material _towerIronMat;
        private Mesh _octaCrystalMesh;

        private Transform _spireOrbRoot;
        private Transform _spireCorePivot;
        private Transform _spireRingOuter;
        private Transform _spireRingInner;
        private Light _spireBeaconLight;

        private bool _showingPrompt;
        private bool _built;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            for (int i = 0; i < SlotCount; i++)
                SessionSocketed[i] = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstallOnLoad()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAttachToMageTower();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttachToMageTower();
        }

        public static void TryAttachToMageTower()
        {
            Transform uprightTower = DragonBridgeColliderHelper.FindUprightObject("Hero_Mage_Tower");
            if (uprightTower == null) return;

            // Remove any misplaced component attached to a rotated child FBX mesh with the same name
            foreach (MageTowerSanctumAltar existing in uprightTower.GetComponentsInChildren<MageTowerSanctumAltar>(true))
            {
                if (existing != null && existing.transform != uprightTower)
                {
                    if (Application.isPlaying) Destroy(existing);
                    else DestroyImmediate(existing);
                }
            }

            if (uprightTower.GetComponent<MageTowerSanctumAltar>() == null)
            {
                uprightTower.gameObject.AddComponent<MageTowerSanctumAltar>();
            }
        }

        private void Awake()
        {
            // Safety guard: never run on the -90 deg X-rotated child FBX named Hero_Mage_Tower
            Transform uprightRoot = DragonBridgeColliderHelper.ResolveUprightRoot(transform);
            if (uprightRoot != null && uprightRoot != transform)
            {
                if (uprightRoot.GetComponent<MageTowerSanctumAltar>() == null)
                {
                    uprightRoot.gameObject.AddComponent<MageTowerSanctumAltar>();
                }
                Destroy(this);
                return;
            }

            EnsureSanctumBuilt();
        }

        private void OnDisable()
        {
            ClearPromptIfNeeded();
        }

        private void Update()
        {
            if (!_built) EnsureSanctumBuilt();

            AnimatePlacedEmeralds();
            AnimateSpireBlueOrb();
            UpdateReadySocketHighlights();

            var hc = HunterController.Instance;
            if (hc == null || hc.IsInCutscene || _stoneFxRoot == null)
            {
                ClearPromptIfNeeded();
                return;
            }

            Vector3 interactPos = _stoneFxRoot.position + transform.forward * 0.45f;
            float dist = Vector3.Distance(hc.transform.position, interactPos);
            if (dist <= InteractRadius)
            {
                int placedCount = CountSocketed();
                int nextOwnedIdx = FindFirstOwnedUnsocketedEmeraldIndex();
                _showingPrompt = true;

                if (nextOwnedIdx >= 0)
                {
                    string emeraldName = BossEmeraldLabels[nextOwnedIdx];
                    SystemUI.Instance?.ShowInteractPrompt(
                        $"[E] Așază {emeraldName} în Piatra Sanctuarului ({placedCount}/5)");

                    if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                    {
                        TryInsertEmerald(nextOwnedIdx);
                    }
                }
                else if (placedCount >= SlotCount)
                {
                    SystemUI.Instance?.ShowInteractPrompt("Piatra Sanctuarului este completă (5/5 Emeralde)");
                }
                else
                {
                    SystemUI.Instance?.ShowInteractPrompt(
                        $"Piatra Sanctuarului ({placedCount}/5) — Învinge Boss-ul #{placedCount + 1} pentru Emerald");
                    if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                    {
                        if (ProceduralSFX.Instance != null)
                            ProceduralSFX.Instance.Play("block", 0.05f);
                        FloatingTextManager.SpawnText(
                            _stoneFxRoot.position + Vector3.up * 0.65f,
                            $"NEEDS BOSS EMERALD ({placedCount}/5)",
                            new Color(0.55f, 0.92f, 0.68f),
                            18);
                        HunterStats.Instance?.NotifySystem(
                            "Nu ai încă un Emerald de Boss în inventar. Învinge Boss-ul și adu Emeraldul aici!");
                    }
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

        private void TryInsertEmerald(int slotIdx)
        {
            if (slotIdx < 0 || slotIdx >= SlotCount || SessionSocketed[slotIdx]) return;
            if (InventoryManager.Instance == null) return;

            string itemId = BossEmeraldIds[slotIdx];
            if (!InventoryManager.Instance.TryConsumeItemFromGrid(itemId, 1))
                return;

            SessionSocketed[slotIdx] = true;
            SpawnEmeraldInSocket(slotIdx);
            UpdateEmeraldAuraLight();
            ClearPromptIfNeeded();

            int totalPlaced = CountSocketed();
            SecondBridgeGateController.UnlockAndOpenGate(playCutscene: true);
            Vector3 burstPos = _socketMounts[slotIdx] != null
                ? _socketMounts[slotIdx].position
                : _stoneFxRoot.position + Vector3.up * 0.25f;

            Color emeraldVfxCol = new Color(0.18f, 0.95f, 0.45f, 1f);
            CombatVFX.SpawnHitSparks(burstPos, emeraldVfxCol, 28);
            CombatVFX.SpawnShockwaveRing(
                transform.TransformPoint(AltarPlaneToTowerLocal(0f, 0f, -0.58f)),
                emeraldVfxCol, 3.6f, 0.35f, includeDust: false);

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("pickup", 0.06f);

            StartCoroutine(PulseSocketInsertionRoutine(slotIdx));

            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.availableStatPoints += 1;
                HunterStats.Instance.AddEssence(30);
                HunterStats.Instance.NotifyStatsChanged();

                if (totalPlaced >= SlotCount)
                {
                    CombatVFX.SpawnShockwaveRing(
                        transform.TransformPoint(AltarPlaneToTowerLocal(0f, 0f, -0.58f)),
                        emeraldVfxCol, 6.2f, 0.50f);
                }
            }
        }

        private IEnumerator PulseSocketInsertionRoutine(int slotIdx)
        {
            GameObject visual = _placedEmeraldVisuals[slotIdx];
            if (visual == null) yield break;

            Vector3 baseScale = Vector3.one;
            float dur = 0.42f;
            float t = 0f;
            while (t < dur && visual != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float bounce = 1f + Mathf.Sin(u * Mathf.PI) * 0.55f;
                visual.transform.localScale = baseScale * bounce;
                yield return null;
            }
            if (visual != null)
                visual.transform.localScale = baseScale;
        }

        private static Vector3 AltarPlaneToTowerLocal(float u, float v, float h)
        {
            float tiltRad = AltarTiltDeg * Mathf.Deg2Rad;
            float bx = u;
            float by = v * Mathf.Cos(tiltRad) - h * Mathf.Sin(tiltRad);
            float bz = 1.20f + v * Mathf.Sin(tiltRad) + h * Mathf.Cos(tiltRad);
            return new Vector3(-bx, bz, -by);
        }

        private void EnsureSanctumBuilt()
        {
            if (_built) return;
            _built = true;

            InitMaterialsAndMesh();

            // Interior Sanctum Soft Atmospheric Fill Light (ceiling mounted, no glare, no shadows)
            var fillGo = new GameObject("MT_SanctumFillLight");
            fillGo.transform.SetParent(transform, false);
            fillGo.transform.localPosition = new Vector3(0f, 4.45f, 0.25f);
            _sanctumFillLight = fillGo.AddComponent<Light>();
            _sanctumFillLight.type = LightType.Point;
            _sanctumFillLight.color = new Color(1.0f, 0.87f, 0.64f);
            _sanctumFillLight.intensity = 2.65f;
            _sanctumFillLight.range = 10.5f;
            _sanctumFillLight.shadows = LightShadows.None;

            // Overlay FX root anchored at the center of the sculpted Blender Sanctuary Stone top face
            var fxGo = new GameObject("SanctumStoneOverlayFX");
            fxGo.transform.SetParent(transform, false);
            fxGo.transform.localPosition = AltarPlaneToTowerLocal(0f, 0f, 0.02f);
            fxGo.transform.localRotation = Quaternion.identity;
            _stoneFxRoot = fxGo.transform;

            Quaternion flatPlaneRot = Quaternion.Euler(AltarTiltDeg, 0f, 0f);

            // Central focal medallion rune core inlaid flat into MT_AltarFocalMedallion
            var hubDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hubDisc.name = "FocalMedallionRunicCore";
            Destroy(hubDisc.GetComponent<Collider>());
            hubDisc.transform.SetParent(transform, false);
            hubDisc.transform.localPosition = AltarPlaneToTowerLocal(HubUV.x, HubUV.y, 0.028f);
            hubDisc.transform.localRotation = flatPlaneRot;
            hubDisc.transform.localScale = new Vector3(0.21f, 0.008f, 0.21f);
            _hubGlowRenderer = hubDisc.GetComponent<Renderer>();
            if (_hubGlowRenderer != null) _hubGlowRenderer.sharedMaterial = _emptySocketMat;

            for (int i = 0; i < SlotCount; i++)
            {
                Vector2 suv = SocketUV[i];

                // Glowing arcane conduit strip seated cleanly along the carved stone channel from hub to socket rim
                Vector2 delta = suv - HubUV;
                float len = Mathf.Max(0.01f, delta.magnitude);
                Vector2 dir = delta / len;
                Vector2 startUV = HubUV + dir * 0.135f;
                Vector2 endUV = suv - dir * 0.148f;
                Vector3 p0 = AltarPlaneToTowerLocal(startUV.x, startUV.y, 0.014f);
                Vector3 p1 = AltarPlaneToTowerLocal(endUV.x, endUV.y, 0.014f);
                Vector3 seg = p1 - p0;

                var conduit = GameObject.CreatePrimitive(PrimitiveType.Cube);
                conduit.name = $"SanctumConduitGlow_{i + 1}";
                Destroy(conduit.GetComponent<Collider>());
                conduit.transform.SetParent(transform, false);
                conduit.transform.localPosition = (p0 + p1) * 0.5f;
                conduit.transform.localRotation = Quaternion.LookRotation(seg.normalized, flatPlaneRot * Vector3.up);
                conduit.transform.localScale = new Vector3(0.018f, 0.009f, Mathf.Max(0.02f, seg.magnitude));
                var cRend = conduit.GetComponent<Renderer>();
                if (cRend != null) cRend.sharedMaterial = _conduitDormantMat;
                _conduitGlowRenderers[i] = cRend;

                // Laid-flat recessed rune inlay well inside each chiseled hexagonal stone cradle
                var inlay = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                inlay.name = $"EmeraldWellInlay_{i + 1}";
                Destroy(inlay.GetComponent<Collider>());
                inlay.transform.SetParent(transform, false);
                inlay.transform.localPosition = AltarPlaneToTowerLocal(suv.x, suv.y, 0.002f);
                inlay.transform.localRotation = flatPlaneRot;
                inlay.transform.localScale = new Vector3(0.165f, 0.012f, 0.165f);
                var iRend = inlay.GetComponent<Renderer>();
                if (iRend != null) iRend.sharedMaterial = _emptySocketMat;
                _socketInlayRenderers[i] = iRend;

                // Delicate inner metallic rune ring recessed around the pit lip
                var goldRim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                goldRim.name = $"EmeraldWellTrim_{i + 1}";
                Destroy(goldRim.GetComponent<Collider>());
                goldRim.transform.SetParent(transform, false);
                goldRim.transform.localPosition = AltarPlaneToTowerLocal(suv.x, suv.y, -0.004f);
                goldRim.transform.localRotation = flatPlaneRot;
                goldRim.transform.localScale = new Vector3(0.140f, 0.006f, 0.140f);
                var gRend = goldRim.GetComponent<Renderer>();
                if (gRend != null) gRend.sharedMaterial = _goldRunicMat;

                // Mount point aligned with the 18-degree laid-flat stone plane for the resting/hovered emerald
                var mount = new GameObject($"EmeraldMount_{i + 1}");
                mount.transform.SetParent(transform, false);
                mount.transform.localPosition = AltarPlaneToTowerLocal(suv.x, suv.y, 0.044f);
                mount.transform.localRotation = flatPlaneRot;
                _socketMounts[i] = mount.transform;

                if (SessionSocketed[i])
                    SpawnEmeraldInSocket(i);
            }

            // Soft emerald aura light hovering modestly above the ritual stone surface
            var auraGo = new GameObject("SanctumEmeraldAuraLight");
            auraGo.transform.SetParent(transform, false);
            auraGo.transform.localPosition = AltarPlaneToTowerLocal(0f, 0.05f, 0.52f);
            _emeraldAuraLight = auraGo.AddComponent<Light>();
            _emeraldAuraLight.type = LightType.Point;
            _emeraldAuraLight.color = new Color(0.22f, 0.96f, 0.48f);
            _emeraldAuraLight.range = 5.5f;
            _emeraldAuraLight.shadows = LightShadows.None;
            UpdateEmeraldAuraLight();

            BuildSpireBlueOrbAssembly();
        }

        private void BuildSpireBlueOrbAssembly()
        {
            var rootGo = new GameObject("MageTower_LivingBlueSpireOrb");
            rootGo.transform.SetParent(transform, false);
            rootGo.transform.localPosition = new Vector3(0f, 18.45f, 0f);
            rootGo.transform.localRotation = Quaternion.identity;
            _spireOrbRoot = rootGo.transform;

            // Stylized faceted crystal orb matching the exact Blender/StarterVillage aesthetic
            var coreGo = new GameObject("SpireFacetedArcaneOrb");
            coreGo.transform.SetParent(_spireOrbRoot, false);
            coreGo.AddComponent<MeshFilter>().sharedMesh = BuildStylizedCrystalOrbMesh();
            var coreRend = coreGo.AddComponent<MeshRenderer>();
            coreRend.sharedMaterial = _towerArcaneMat;
            coreRend.shadowCastingMode = ShadowCastingMode.Off;
            _spireCorePivot = coreGo.transform;

            // Twin counter-rotating flat-band ForgedDarkIron astrolabe rings matching the tower ironwork
            _spireRingOuter = CreateBandAstrolabeRing("SpireAstrolabeOuter", 1.66f, 0.055f, 0.055f);
            _spireRingInner = CreateBandAstrolabeRing("SpireAstrolabeInner", 1.48f, 0.048f, 0.048f);

            // Soft sapphire beacon light illuminating the surrounding stone cradle prongs
            var lightGo = new GameObject("SpireBlueBeaconLight");
            lightGo.transform.SetParent(_spireOrbRoot, false);
            _spireBeaconLight = lightGo.AddComponent<Light>();
            _spireBeaconLight.type = LightType.Point;
            _spireBeaconLight.color = new Color(0.14f, 0.38f, 0.92f);
            _spireBeaconLight.intensity = 1.65f;
            _spireBeaconLight.range = 12.0f;
            _spireBeaconLight.shadows = LightShadows.None;
        }

        private Transform CreateBandAstrolabeRing(string ringName, float radius, float halfWidth, float halfHeight)
        {
            var ringGo = new GameObject(ringName);
            ringGo.transform.SetParent(_spireOrbRoot, false);
            ringGo.AddComponent<MeshFilter>().sharedMesh = BuildAstrolabeBandMesh(radius, halfWidth, halfHeight, 24);
            var rRend = ringGo.AddComponent<MeshRenderer>();
            rRend.sharedMaterial = _towerIronMat;
            rRend.shadowCastingMode = ShadowCastingMode.On;
            return ringGo.transform;
        }

        private void AnimateSpireBlueOrb()
        {
            if (_spireOrbRoot == null) return;
            float t = Time.time;

            if (_spireCorePivot != null)
            {
                _spireCorePivot.localPosition = new Vector3(0f, Mathf.Sin(t * 1.45f) * 0.09f, 0f);
                _spireCorePivot.localRotation = Quaternion.Euler(0f, t * 18f, 0f);
            }

            if (_spireRingOuter != null)
                _spireRingOuter.localRotation = Quaternion.Euler(26f, t * 14f, 18f);
            if (_spireRingInner != null)
                _spireRingInner.localRotation = Quaternion.Euler(-32f, -t * 19f, -18f);

            if (_spireBeaconLight != null)
                _spireBeaconLight.intensity = 1.65f + Mathf.Sin(t * 1.8f) * 0.28f;
        }

        private static Mesh BuildStylizedCrystalOrbMesh()
        {
            const int segs = 14;
            float[] ys = { -1.36f, -0.72f, 0f, 0.72f, 1.36f };
            float[] rs = {  0.18f,  0.88f, 1.12f, 0.88f, 0.18f };

            var verts = new List<Vector3>(320);
            var uvs = new List<Vector2>(320);
            var tris = new List<int>(480);

            for (int r = 0; r < ys.Length - 1; r++)
            {
                float y0 = ys[r], r0 = rs[r], v0 = (r / (float)(ys.Length - 1)) * 1.6f;
                float y1 = ys[r + 1], r1 = rs[r + 1], v1 = ((r + 1) / (float)(ys.Length - 1)) * 1.6f;

                for (int s = 0; s < segs; s++)
                {
                    float a0 = (s / (float)segs) * Mathf.PI * 2f;
                    float a1 = ((s + 1) / (float)segs) * Mathf.PI * 2f;
                    float u0 = (s / (float)segs) * 2.0f;
                    float u1 = ((s + 1) / (float)segs) * 2.0f;

                    Vector3 p00 = new Vector3(Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0);
                    Vector3 p10 = new Vector3(Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0);
                    Vector3 p11 = new Vector3(Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1);
                    Vector3 p01 = new Vector3(Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1);

                    AddFlatQuad(verts, uvs, tris, p00, p01, p11, p10,
                        new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
                }
            }

            // Bottom & top faceted caps
            AddCapFan(verts, uvs, tris, ys[0], rs[0], segs, faceUp: false);
            AddCapFan(verts, uvs, tris, ys[ys.Length - 1], rs[rs.Length - 1], segs, faceUp: true);

            var mesh = new Mesh { name = "StylizedArcaneSpireOrb" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddCapFan(List<Vector3> verts, List<Vector2> uvs, List<int> tris, float y, float r, int segs, bool faceUp)
        {
            Vector3 center = new Vector3(0f, y, 0f);
            Vector2 cUv = new Vector2(0.5f, 0.5f);
            for (int s = 0; s < segs; s++)
            {
                float a0 = (s / (float)segs) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)segs) * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r, y, Mathf.Sin(a0) * r);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r, y, Mathf.Sin(a1) * r);
                int idx = verts.Count;
                verts.Add(center); uvs.Add(cUv);
                if (faceUp)
                {
                    verts.Add(p1); uvs.Add(new Vector2(0.5f + Mathf.Cos(a1) * 0.4f, 0.5f + Mathf.Sin(a1) * 0.4f));
                    verts.Add(p0); uvs.Add(new Vector2(0.5f + Mathf.Cos(a0) * 0.4f, 0.5f + Mathf.Sin(a0) * 0.4f));
                }
                else
                {
                    verts.Add(p0); uvs.Add(new Vector2(0.5f + Mathf.Cos(a0) * 0.4f, 0.5f + Mathf.Sin(a0) * 0.4f));
                    verts.Add(p1); uvs.Add(new Vector2(0.5f + Mathf.Cos(a1) * 0.4f, 0.5f + Mathf.Sin(a1) * 0.4f));
                }
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            }
        }

        private static Mesh BuildAstrolabeBandMesh(float radius, float halfW, float halfH, int segs)
        {
            var verts = new List<Vector3>(segs * 16);
            var uvs = new List<Vector2>(segs * 16);
            var tris = new List<int>(segs * 24);

            float rIn = radius - halfW;
            float rOut = radius + halfW;

            for (int s = 0; s < segs; s++)
            {
                float a0 = (s / (float)segs) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)segs) * Mathf.PI * 2f;
                float u0 = (s / (float)segs) * 4.0f;
                float u1 = ((s + 1) / (float)segs) * 4.0f;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                Vector3 iB0 = new Vector3(c0 * rIn, -halfH, s0 * rIn);
                Vector3 iT0 = new Vector3(c0 * rIn,  halfH, s0 * rIn);
                Vector3 iB1 = new Vector3(c1 * rIn, -halfH, s1 * rIn);
                Vector3 iT1 = new Vector3(c1 * rIn,  halfH, s1 * rIn);

                Vector3 oB0 = new Vector3(c0 * rOut, -halfH, s0 * rOut);
                Vector3 oT0 = new Vector3(c0 * rOut,  halfH, s0 * rOut);
                Vector3 oB1 = new Vector3(c1 * rOut, -halfH, s1 * rOut);
                Vector3 oT1 = new Vector3(c1 * rOut,  halfH, s1 * rOut);

                // Outer, Inner, Top, Bottom faces
                AddFlatQuad(verts, uvs, tris, oB0, oT0, oT1, oB1, new Vector2(u0, 0f), new Vector2(u0, 0.25f), new Vector2(u1, 0.25f), new Vector2(u1, 0f));
                AddFlatQuad(verts, uvs, tris, iB0, iB1, iT1, iT0, new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 0.25f), new Vector2(u0, 0.25f));
                AddFlatQuad(verts, uvs, tris, iT0, iT1, oT1, oT0, new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 0.25f), new Vector2(u0, 0.25f));
                AddFlatQuad(verts, uvs, tris, iB0, oB0, oB1, iB1, new Vector2(u0, 0f), new Vector2(u0, 0.25f), new Vector2(u1, 0.25f), new Vector2(u1, 0f));
            }

            var mesh = new Mesh { name = $"AstrolabeBand_{radius:F2}" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddFlatQuad(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
        {
            int idx = verts.Count;
            verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
            uvs.Add(uv0); uvs.Add(uv1); uvs.Add(uv2); uvs.Add(uv3);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        private void SpawnEmeraldInSocket(int slotIdx)
        {
            if (_placedEmeraldVisuals[slotIdx] != null || _socketMounts[slotIdx] == null) return;

            // Sculpted multi-shard Boss Emerald resting cradled inside the laid-flat iron claws
            var cluster = new GameObject($"SocketedBossEmerald_{slotIdx + 1}");
            cluster.transform.SetParent(_socketMounts[slotIdx], false);
            cluster.transform.localPosition = Vector3.zero;
            cluster.transform.localRotation = Quaternion.identity;
            cluster.transform.localScale = Vector3.one;

            Vector3[] offsets =
            {
                new Vector3(0f, 0.015f, 0f),
                new Vector3(-0.042f, 0.004f, 0.022f),
                new Vector3(0.044f, 0.004f, -0.020f),
            };
            Vector3[] scales =
            {
                new Vector3(0.068f, 0.115f, 0.068f),
                new Vector3(0.036f, 0.068f, 0.036f),
                new Vector3(0.034f, 0.062f, 0.034f),
            };
            Vector3[] tilts =
            {
                new Vector3(12f, 15f, -8f),
                new Vector3(-24f, 55f, 22f),
                new Vector3(22f, -45f, -24f),
            };

            for (int k = 0; k < offsets.Length; k++)
            {
                var shard = new GameObject($"EmeraldShard_{k}");
                shard.transform.SetParent(cluster.transform, false);
                shard.transform.localPosition = offsets[k];
                shard.transform.localRotation = Quaternion.Euler(tilts[k]);
                shard.transform.localScale = scales[k];
                shard.AddComponent<MeshFilter>().sharedMesh = _octaCrystalMesh;
                var mr = shard.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _emeraldMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            _placedEmeraldVisuals[slotIdx] = cluster;

            if (_socketInlayRenderers[slotIdx] != null)
                _socketInlayRenderers[slotIdx].sharedMaterial = _emeraldMat;
            if (_conduitGlowRenderers[slotIdx] != null)
                _conduitGlowRenderers[slotIdx].sharedMaterial = _emeraldMat;
        }

        private void AnimatePlacedEmeralds()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                GameObject vis = _placedEmeraldVisuals[i];
                if (vis == null) continue;
                // Gentle rotation around the tilted socket normal (local Y of mount) + subtle hover breath
                vis.transform.localRotation = Quaternion.Euler(0f, Time.time * 42f + i * 72f, 0f);
                vis.transform.localPosition = new Vector3(0f, 0.010f + Mathf.Sin(Time.time * 2.2f + i * 1.1f) * 0.008f, 0f);
            }
        }

        private void UpdateReadySocketHighlights()
        {
            var inv = InventoryManager.Instance;
            int placedCount = 0;

            for (int i = 0; i < SlotCount; i++)
            {
                Renderer inlay = _socketInlayRenderers[i];
                Renderer conduit = _conduitGlowRenderers[i];
                if (SessionSocketed[i])
                {
                    placedCount++;
                    if (inlay != null && inlay.sharedMaterial != _emeraldMat) inlay.sharedMaterial = _emeraldMat;
                    if (conduit != null && conduit.sharedMaterial != _emeraldMat) conduit.sharedMaterial = _emeraldMat;
                }
                else
                {
                    bool ready = inv != null && inv.HasItemInGrid(BossEmeraldIds[i]);
                    Material targetInlay = ready ? _readySocketMat : _emptySocketMat;
                    Material targetCond = ready ? _readySocketMat : _conduitDormantMat;
                    if (inlay != null && inlay.sharedMaterial != targetInlay) inlay.sharedMaterial = targetInlay;
                    if (conduit != null && conduit.sharedMaterial != targetCond) conduit.sharedMaterial = targetCond;
                }
            }

            if (_hubGlowRenderer != null)
            {
                Material hubTarget = placedCount >= SlotCount ? _emeraldMat : (placedCount > 0 ? _readySocketMat : _emptySocketMat);
                if (_hubGlowRenderer.sharedMaterial != hubTarget) _hubGlowRenderer.sharedMaterial = hubTarget;
            }
        }

        private void UpdateEmeraldAuraLight()
        {
            if (_emeraldAuraLight == null) return;
            int count = CountSocketed();
            _emeraldAuraLight.intensity = count == 0 ? 0.35f : 0.70f + count * 0.28f;
        }

        private int FindFirstOwnedUnsocketedEmeraldIndex()
        {
            var inv = InventoryManager.Instance;
            if (inv == null) return -1;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!SessionSocketed[i] && inv.HasItemInGrid(BossEmeraldIds[i]))
                    return i;
            }
            return -1;
        }

        private static int CountSocketed()
        {
            int c = 0;
            for (int i = 0; i < SlotCount; i++)
                if (SessionSocketed[i]) c++;
            return c;
        }

        private void InitMaterialsAndMesh()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            _emptySocketMat = CreateLitMat(sh, new Color(0.05f, 0.11f, 0.08f), 0.2f, 0.6f, new Color(0.03f, 0.16f, 0.07f) * 0.45f);
            _conduitDormantMat = CreateLitMat(sh, new Color(0.06f, 0.10f, 0.08f), 0.25f, 0.5f, new Color(0.02f, 0.10f, 0.05f) * 0.30f);
            _readySocketMat = CreateLitMat(sh, new Color(0.14f, 0.65f, 0.34f), 0.2f, 0.7f, new Color(0.12f, 0.78f, 0.34f) * 1.25f);
            _emeraldMat = CreateLitMat(sh, new Color(0.14f, 0.90f, 0.42f), 0.25f, 0.85f, new Color(0.12f, 0.98f, 0.42f) * 2.25f);
            _goldRunicMat = CreateLitMat(sh, new Color(0.62f, 0.50f, 0.24f), 0.78f, 0.68f);

            // Reuse exact textured PBR materials directly from Hero_Mage_Tower (ForgedDarkIron + ArcaneCrystalGlow)
            var towerRend = GetComponentInChildren<Renderer>();
            Material[] towerMats = towerRend != null ? towerRend.sharedMaterials : null;
            if (towerMats != null && towerMats.Length >= 8)
            {
                _towerIronMat = towerMats[3];
                _towerArcaneMat = towerMats[7];
            }
            if (_towerIronMat == null)
                _towerIronMat = CreateLitMat(sh, new Color(0.12f, 0.14f, 0.17f), 0.65f, 0.42f);
            if (_towerArcaneMat == null)
                _towerArcaneMat = CreateLitMat(sh, new Color(0.08f, 0.24f, 0.65f), 0.18f, 0.68f, new Color(0.12f, 0.34f, 0.95f) * 1.45f);

            if (_octaCrystalMesh == null)
            {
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
                _octaCrystalMesh = new Mesh { name = "SanctumEmeraldFacetMesh" };
                _octaCrystalMesh.SetVertices(verts);
                _octaCrystalMesh.SetTriangles(tris, 0);
                _octaCrystalMesh.RecalculateNormals();
                _octaCrystalMesh.RecalculateBounds();
            }
        }

        private static Material CreateLitMat(Shader sh, Color baseCol, float metallic, float smoothness, Color? emission = null)
        {
            var m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }
    }
}
