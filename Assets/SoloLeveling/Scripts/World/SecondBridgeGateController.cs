using System.Collections;
using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoloLeveling.World
{
    /// <summary>
    /// Automatically attached to Hero_NE_Arched_BridgeGate (the second/normal arched stone bridge).
    /// Separates the static bridge/arch geometry cleanly from the movable gate parts (iron portcullis,
    /// wooden cross-bar, and double oak doors) so the closed bridge gate blocks passage until an
    /// Emerald is placed into the Mage Tower Sanctum Stone, then smoothly unlocks and opens physically.
    /// </summary>
    public class SecondBridgeGateController : MonoBehaviour
    {
        private enum GatePiece
        {
            BridgeStatic = 0,
            Portcullis = 1,
            LockBar = 2,
            LeftDoor = 3,
            RightDoor = 4,
        }

        // Temporary testing toggle: keeps the second bridge gate open on load so Zone 2 can be tested freely.
        private const bool ForceOpenForTesting = true;
        private static bool _sessionUnlocked = ForceOpenForTesting;
        private static SecondBridgeGateController _activeInstance;

        private Transform _meshChild;
        private MeshFilter _srcMeshFilter;
        private MeshRenderer _srcRenderer;
        private MeshCollider _srcCollider;

        private Transform _portcullisTf;
        private Transform _lockBarTf;
        private Transform _leftDoorTf;
        private Transform _rightDoorTf;
        private BoxCollider _blockerCollider;

        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();
        private bool _initialized;
        private bool _isUnlocked;
        private bool _isOpening;
        private bool _showingLockedPrompt;
        private Coroutine _openRoutine;

        private static readonly Vector3 LeftDoorHingeLocal = new Vector3(-1.83f, 2.43f, 0f);
        private static readonly Vector3 RightDoorHingeLocal = new Vector3(1.83f, 2.43f, 0f);

        public static bool IsGateUnlocked => _sessionUnlocked || (_activeInstance != null && _activeInstance._isUnlocked);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _sessionUnlocked = ForceOpenForTesting;
            _activeInstance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstallOnLoad()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAttachToSecondBridge();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttachToSecondBridge();
        }

        public static SecondBridgeGateController TryAttachToSecondBridge()
        {
            Transform uprightBridge = DragonBridgeColliderHelper.FindUprightObject("Hero_NE_Arched_BridgeGate");
            if (uprightBridge == null) return null;

            foreach (SecondBridgeGateController existing in uprightBridge.GetComponentsInChildren<SecondBridgeGateController>(true))
            {
                if (existing != null && existing.transform != uprightBridge)
                {
                    if (Application.isPlaying) Destroy(existing);
                    else DestroyImmediate(existing);
                }
            }

            var ctrl = uprightBridge.GetComponent<SecondBridgeGateController>();
            if (ctrl == null)
                ctrl = uprightBridge.gameObject.AddComponent<SecondBridgeGateController>();

            _activeInstance = ctrl;
            return ctrl;
        }

        /// <summary>
        /// Unlocks and opens the second bridge's gate with a short camera cutscene showing the gate opening.
        /// </summary>
        public static bool UnlockAndOpenGate(bool playCutscene = true)
        {
            bool wasUnlocked = _sessionUnlocked;
            _sessionUnlocked = true;

            if (_activeInstance == null)
                TryAttachToSecondBridge();

            if (_activeInstance != null)
            {
                bool newlyOpened = _activeInstance.OpenGateInternal(immediate: false, playCutscene: playCutscene);
                return newlyOpened || !wasUnlocked;
            }

            return !wasUnlocked;
        }

        private void Awake()
        {
            Transform uprightRoot = DragonBridgeColliderHelper.ResolveUprightRoot(transform);
            if (uprightRoot != null && uprightRoot != transform)
            {
                if (uprightRoot.GetComponent<SecondBridgeGateController>() == null)
                    uprightRoot.gameObject.AddComponent<SecondBridgeGateController>();
                Destroy(this);
                return;
            }

            _activeInstance = this;
            EnsureInitialized();

            if (_sessionUnlocked)
            {
                OpenGateInternal(immediate: true, playCutscene: false);
            }
        }

        private void OnDisable()
        {
            ClearLockedPromptIfNeeded();
        }

        private void OnDestroy()
        {
            if (_activeInstance == this) _activeInstance = null;
            for (int i = 0; i < _runtimeMeshes.Count; i++)
            {
                if (_runtimeMeshes[i] != null) Destroy(_runtimeMeshes[i]);
            }
            _runtimeMeshes.Clear();
        }

        private void Update()
        {
            if (!_initialized) EnsureInitialized();

            if (_isUnlocked || _isOpening || _blockerCollider == null)
            {
                ClearLockedPromptIfNeeded();
                return;
            }

            var hc = HunterController.Instance;
            if (hc == null || hc.IsInCutscene)
            {
                ClearLockedPromptIfNeeded();
                return;
            }

            Vector3 gateWorldPos = _blockerCollider.transform.TransformPoint(_blockerCollider.center);
            float dist = Vector3.Distance(hc.transform.position, gateWorldPos);
            if (dist <= 4.5f)
            {
                _showingLockedPrompt = true;
                SystemUI.Instance?.ShowInteractPrompt(
                    "Poartă Sigilată — Așază Emeraldul în Piatra Sanctuarului din Turnul Magicianului");
            }
            else
            {
                ClearLockedPromptIfNeeded();
            }
        }

        private void ClearLockedPromptIfNeeded()
        {
            if (!_showingLockedPrompt) return;
            _showingLockedPrompt = false;
            SystemUI.Instance?.ShowInteractPrompt(null);
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _srcMeshFilter = GetComponentInChildren<MeshFilter>(true);
            if (_srcMeshFilter == null || _srcMeshFilter.sharedMesh == null) return;

            _meshChild = _srcMeshFilter.transform;
            _srcRenderer = _meshChild.GetComponent<MeshRenderer>();
            _srcCollider = _meshChild.GetComponent<MeshCollider>();

            Mesh srcMesh = _srcMeshFilter.sharedMesh;
            if (!srcMesh.isReadable)
            {
                Debug.LogWarning("[SecondBridgeGate] Hero_NE_Arched_BridgeGate mesh is not readable; cannot split gate doors.");
                return;
            }

            SplitGateMeshAndBuildMovableParts(srcMesh);
        }

        private void SplitGateMeshAndBuildMovableParts(Mesh srcMesh)
        {
            Vector3[] verts = srcMesh.vertices;
            Material[] srcMats = _srcRenderer != null ? _srcRenderer.sharedMaterials : System.Array.Empty<Material>();

            // Bucket triangles by GatePiece and source submesh index
            int subCount = srcMesh.subMeshCount;
            var buckets = new Dictionary<(GatePiece, int), List<int>>();
            for (int sm = 0; sm < subCount; sm++)
            {
                Material smMat = sm < srcMats.Length ? srcMats[sm] : null;
                bool isGateMaterial = smMat != null &&
                    (smMat.name.IndexOf("AgedDarkOak", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     smMat.name.IndexOf("ForgedDarkIron", System.StringComparison.OrdinalIgnoreCase) >= 0);

                int[] tris = srcMesh.GetTriangles(sm);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t];
                    int i1 = tris[t + 1];
                    int i2 = tris[t + 2];
                    GatePiece piece = isGateMaterial
                        ? ClassifyTriangle((verts[i0] + verts[i1] + verts[i2]) * (1f / 3f))
                        : GatePiece.BridgeStatic;

                    var key = (piece, sm);
                    if (!buckets.TryGetValue(key, out List<int> list))
                    {
                        list = new List<int>();
                        buckets[key] = list;
                    }
                    list.Add(i0);
                    list.Add(i1);
                    list.Add(i2);
                }
            }

            // 1. Rebuild static arch + cobblestone bridge deck mesh (without the closed gate triangles)
            Mesh staticMesh = BuildExtractedSubMesh(srcMesh, buckets, GatePiece.BridgeStatic, Vector3.zero, srcMats, out _);
            if (staticMesh != null)
            {
                staticMesh.name = "Hero_NE_Arched_BridgeGate_StaticOpenable";
                _runtimeMeshes.Add(staticMesh);
                _srcMeshFilter.sharedMesh = staticMesh;
                if (_srcCollider != null)
                {
                    _srcCollider.sharedMesh = null;
                    _srcCollider.sharedMesh = staticMesh;
                }
            }

            // 2. Build movable gate parts parented directly under _meshChild (shares exact mesh local coords!)
            _portcullisTf = CreateGatePieceObject("SecondBridge_Portcullis", srcMesh, buckets, GatePiece.Portcullis, Vector3.zero, srcMats);
            _lockBarTf = CreateGatePieceObject("SecondBridge_LockBar", srcMesh, buckets, GatePiece.LockBar, Vector3.zero, srcMats);
            _leftDoorTf = CreateGatePieceObject("SecondBridge_LeftDoor", srcMesh, buckets, GatePiece.LeftDoor, LeftDoorHingeLocal, srcMats);
            _rightDoorTf = CreateGatePieceObject("SecondBridge_RightDoor", srcMesh, buckets, GatePiece.RightDoor, RightDoorHingeLocal, srcMats);

            // 3. Solid doorway blocker active while gate is closed (disabled when unlocked)
            var blockerGo = new GameObject("SecondBridge_GateBlockerCollider");
            blockerGo.transform.SetParent(_meshChild, false);
            blockerGo.transform.localPosition = new Vector3(0f, 2.20f, 3.80f);
            _blockerCollider = blockerGo.AddComponent<BoxCollider>();
            _blockerCollider.size = new Vector3(3.75f, 0.75f, 3.70f);
        }

        private static GatePiece ClassifyTriangle(Vector3 c)
        {
            // Gate opening inside the stone archway lies strictly in X[-1.85..1.85], Y[1.82..2.55], Z[1.96..5.58]
            if (c.x < -1.85f || c.x > 1.85f || c.y < 1.82f || c.y > 2.55f || c.z < 1.96f || c.z > 5.58f)
                return GatePiece.BridgeStatic;

            // Iron portcullis grille sits in front plane Y[1.82..2.12]
            if (c.y <= 2.12f)
                return GatePiece.Portcullis;

            // Horizontal wooden lock bar across center of double oak doors
            if (c.y <= 2.37f && c.z >= 3.38f && c.z <= 3.66f)
                return GatePiece.LockBar;

            // Left vs right oak door leaves (+ iron hinge straps)
            return c.x <= 0f ? GatePiece.LeftDoor : GatePiece.RightDoor;
        }

        private Transform CreateGatePieceObject(
            string goName,
            Mesh srcMesh,
            Dictionary<(GatePiece, int), List<int>> buckets,
            GatePiece piece,
            Vector3 pivotOffset,
            Material[] srcMats)
        {
            Mesh partMesh = BuildExtractedSubMesh(srcMesh, buckets, piece, pivotOffset, srcMats, out Material[] usedMats);
            if (partMesh == null) return null;

            partMesh.name = goName + "_Mesh";
            _runtimeMeshes.Add(partMesh);

            var go = new GameObject(goName);
            go.transform.SetParent(_meshChild, false);
            go.transform.localPosition = pivotOffset;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = partMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = usedMats;
            if (_srcRenderer != null)
            {
                mr.shadowCastingMode = _srcRenderer.shadowCastingMode;
                mr.receiveShadows = _srcRenderer.receiveShadows;
            }
            return go.transform;
        }

        private static Mesh BuildExtractedSubMesh(
            Mesh src,
            Dictionary<(GatePiece, int), List<int>> buckets,
            GatePiece targetPiece,
            Vector3 pivotOffset,
            Material[] srcMats,
            out Material[] outMats)
        {
            Vector3[] srcVerts = src.vertices;
            Vector3[] srcNorms = src.normals;
            Vector4[] srcTangents = src.tangents;
            Vector2[] srcUv = src.uv;
            bool hasNorms = srcNorms != null && srcNorms.Length == srcVerts.Length;
            bool hasTangents = srcTangents != null && srcTangents.Length == srcVerts.Length;
            bool hasUv = srcUv != null && srcUv.Length == srcVerts.Length;

            var remap = new Dictionary<int, int>();
            var newVerts = new List<Vector3>();
            var newNorms = hasNorms ? new List<Vector3>() : null;
            var newTangents = hasTangents ? new List<Vector4>() : null;
            var newUv = hasUv ? new List<Vector2>() : null;

            var subMeshTris = new List<int[]>();
            var matsList = new List<Material>();

            for (int sm = 0; sm < src.subMeshCount; sm++)
            {
                if (!buckets.TryGetValue((targetPiece, sm), out List<int> srcTris) || srcTris.Count < 3)
                    continue;

                int[] outTris = new int[srcTris.Count];
                for (int i = 0; i < srcTris.Count; i++)
                {
                    int oldIdx = srcTris[i];
                    if (!remap.TryGetValue(oldIdx, out int newIdx))
                    {
                        newIdx = newVerts.Count;
                        remap[oldIdx] = newIdx;
                        newVerts.Add(srcVerts[oldIdx] - pivotOffset);
                        if (hasNorms) newNorms.Add(srcNorms[oldIdx]);
                        if (hasTangents) newTangents.Add(srcTangents[oldIdx]);
                        if (hasUv) newUv.Add(srcUv[oldIdx]);
                    }
                    outTris[i] = newIdx;
                }

                subMeshTris.Add(outTris);
                matsList.Add(sm < srcMats.Length ? srcMats[sm] : null);
            }

            if (subMeshTris.Count == 0)
            {
                outMats = System.Array.Empty<Material>();
                return null;
            }

            var mesh = new Mesh
            {
                indexFormat = newVerts.Count > 65000
                    ? UnityEngine.Rendering.IndexFormat.UInt32
                    : UnityEngine.Rendering.IndexFormat.UInt16
            };
            mesh.SetVertices(newVerts);
            if (hasNorms) mesh.SetNormals(newNorms);
            if (hasTangents) mesh.SetTangents(newTangents);
            if (hasUv) mesh.SetUVs(0, newUv);

            mesh.subMeshCount = subMeshTris.Count;
            for (int i = 0; i < subMeshTris.Count; i++)
                mesh.SetTriangles(subMeshTris[i], i);

            mesh.RecalculateBounds();
            outMats = matsList.ToArray();
            return mesh;
        }

        private bool OpenGateInternal(bool immediate, bool playCutscene)
        {
            if (_isUnlocked) return false;
            EnsureInitialized();
            _isUnlocked = true;
            ClearLockedPromptIfNeeded();

            if (_blockerCollider != null)
                _blockerCollider.enabled = false;

            if (immediate)
            {
                if (_lockBarTf != null) _lockBarTf.gameObject.SetActive(false);
                if (_portcullisTf != null) _portcullisTf.localPosition = new Vector3(0f, 0f, 3.65f);
                if (_leftDoorTf != null) _leftDoorTf.localRotation = Quaternion.Euler(0f, 0f, 84f);
                if (_rightDoorTf != null) _rightDoorTf.localRotation = Quaternion.Euler(0f, 0f, -84f);
                return true;
            }

            if (_openRoutine != null) StopCoroutine(_openRoutine);
            _openRoutine = StartCoroutine(OpenGateSequenceRoutine(playCutscene));
            return true;
        }

        private IEnumerator OpenGateSequenceRoutine(bool playCutscene)
        {
            _isOpening = true;

            HunterController hc = HunterController.Instance;
            ThirdPersonCamera cam = ThirdPersonCamera.Instance;

            if (playCutscene && _meshChild != null)
            {
                hc?.SetCutsceneLock(true);
                // Brief beat so the emerald insertion glow in the Sanctum Stone registers cleanly
                yield return new WaitForSeconds(0.28f);

                Vector3 lookTarget = _meshChild.TransformPoint(new Vector3(0f, 2.15f, 3.55f));
                Vector3 shotStartPos = _meshChild.TransformPoint(new Vector3(-2.35f, -8.80f, 4.95f));
                Vector3 shotEndPos = _meshChild.TransformPoint(new Vector3(-1.45f, -6.70f, 4.35f));
                Quaternion shotStartRot = Quaternion.LookRotation((lookTarget - shotStartPos).normalized, Vector3.up);
                Quaternion shotEndRot = Quaternion.LookRotation((lookTarget - shotEndPos).normalized, Vector3.up);

                cam?.SetCutsceneCameraImmediate(shotStartPos, shotStartRot, fov: 46f);
                yield return new WaitForSeconds(0.18f);
                cam?.SetCutsceneCamera(shotEndPos, shotEndRot, fov: 43f, blendSpeed: 1.45f);
            }

            Vector3 gateCenterWorld = _meshChild != null
                ? _meshChild.TransformPoint(new Vector3(0f, 2.20f, 3.60f))
                : transform.position + Vector3.up * 3.5f;

            Color emeraldCol = new Color(0.18f, 0.96f, 0.48f, 1f);
            CombatVFX.SpawnHitSparks(gateCenterWorld, emeraldCol, 28);
            CombatVFX.SpawnShockwaveRing(
                _meshChild != null ? _meshChild.TransformPoint(new Vector3(0f, 2.20f, 1.85f)) : transform.position + Vector3.up * 1.85f,
                emeraldCol,
                5.4f,
                0.45f,
                includeDust: false);

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("leap_slam", 0.05f);

            // 1. Unlatch & remove cross lock bar cleanly
            if (_lockBarTf != null)
            {
                Vector3 barStart = _lockBarTf.localPosition;
                Vector3 barDrop = barStart + new Vector3(0f, -0.25f, -0.35f);
                float barDur = 0.26f;
                float t = 0f;
                while (t < barDur && _lockBarTf != null)
                {
                    t += Time.deltaTime;
                    _lockBarTf.localPosition = Vector3.Lerp(barStart, barDrop, Mathf.Clamp01(t / barDur));
                    yield return null;
                }
                if (_lockBarTf != null) _lockBarTf.gameObject.SetActive(false);
            }

            // 2. Lift iron portcullis up into the gatehouse arch & swing both oak doors inward cleanly
            float openDur = 1.60f;
            float elapsed = 0f;
            while (elapsed < openDur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / openDur);
                float ease = u * u * (3f - 2f * u);

                if (_portcullisTf != null)
                    _portcullisTf.localPosition = new Vector3(0f, 0f, Mathf.Lerp(0f, 3.65f, ease));

                float doorEase = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.12f) / 0.88f));
                if (_leftDoorTf != null)
                    _leftDoorTf.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 84f, doorEase));
                if (_rightDoorTf != null)
                    _rightDoorTf.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -84f, doorEase));

                yield return null;
            }

            if (playCutscene)
            {
                yield return new WaitForSeconds(0.45f);
                cam?.ReleaseCutsceneCamera(blendSpeed: 3.4f);
                yield return new WaitForSeconds(0.30f);
                hc?.SetCutsceneLock(false);
            }

            _isOpening = false;
            _openRoutine = null;
        }
    }
}
