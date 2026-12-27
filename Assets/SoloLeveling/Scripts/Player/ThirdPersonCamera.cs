using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Training;
using SoloLeveling.UI;
using SoloLeveling.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoloLeveling.Player
{
    [DefaultExecutionOrder(30)]
    public class ThirdPersonCamera : MonoBehaviour
    {
        public static ThirdPersonCamera Instance { get; private set; }

        [Header("3rd-Person Action Camera & Spring-Arm")]
        public Transform target;
        public Vector3 targetOffset = new Vector3(0f, 1.32f, 0f);
        public float shoulderOffset = 0.28f;
        public float distance = 5.8f;
        public float minDistance = 2.6f;
        public float maxDistance = 12.5f;
        public float sensitivity = 0.17f;

        // Negative pitch = camera drops low behind knight to look UP at rooftops, trees & sky!
        public float minPitch = -42f;
        public float maxPitch = 76f;

        [Header("Over-the-Shoulder Bow Aim")]
        public float aimDistance = 2.45f;
        public float aimShoulderOffset = 0.84f;
        public float aimHeightOffset = 0.24f;
        public float aimFov = 48f;

        public Transform LockedTarget { get; private set; }
        public MonsterEnemy LockedMonster { get; private set; }
        public BoarHealthAndXP LockedBoar { get; private set; }

        private Camera _cam;
        private float _baseFov = 60f;
        private float _aimBlend;
        private float _ninjaOffsetBlend;
        private float _inventoryShiftBlend;
        private float _yaw;
        private float _pitch = 22f;
        private float _smoothedBoomDist = 5.8f;
        private Vector3 _smoothedFocus;
        private float _shakeTimer;
        private float _shakeIntensity;
        private int _lockCycleIndex;

        private bool _cutsceneActive;
        private Vector3 _cutscenePos;
        private Quaternion _cutsceneRot = Quaternion.identity;
        private float _cutsceneFov = 48f;
        private float _cutsceneBlend;
        private float _cutsceneBlendSpeed = 3.5f;

        private void Awake()
        {
            Instance = this;
            _cam = GetComponent<Camera>();
            if (_cam != null) _baseFov = _cam.fieldOfView;
        }

        private void Start()
        {
            bool selectOpen = SystemUI.Instance != null && SystemUI.Instance.IsCharacterSelectOpen;
            Cursor.lockState = selectOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = selectOpen;
            _smoothedBoomDist = distance;
            if (target != null)
            {
                _yaw = target.eulerAngles.y + 8f;
                _smoothedFocus = target.position + targetOffset;
            }
        }

        public void TriggerShake(float intensity = 0.07f, float duration = 0.10f)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
        }

        public void SetCutsceneCamera(Vector3 worldPos, Quaternion worldRot, float fov = 46f, float blendSpeed = 3.8f)
        {
            _cutsceneActive = true;
            _cutscenePos = worldPos;
            _cutsceneRot = worldRot;
            _cutsceneFov = fov;
            _cutsceneBlendSpeed = Mathf.Max(0.5f, blendSpeed);
        }

        /// <summary>
        /// Locks the cutscene override immediately at full weight (blend = 1) so custom keyframed
        /// dolly/zoom transitions starting from the live gameplay camera pose have zero cut or lag.
        /// </summary>
        public void SetCutsceneCameraImmediate(Vector3 worldPos, Quaternion worldRot, float fov = 46f)
        {
            _cutsceneActive = true;
            _cutscenePos = worldPos;
            _cutsceneRot = worldRot;
            _cutsceneFov = fov;
            _cutsceneBlend = 1f;
            _cutsceneBlendSpeed = 20f;
            transform.position = worldPos;
            transform.rotation = worldRot;
            if (_cam != null) _cam.fieldOfView = fov;
        }

        /// <summary>
        /// Pre-aligns the normal 3rd-person orbit behind the target facing along lookDirectionXZ and
        /// returns the exact obstacle-clamped world position, rotation, and FOV that normal gameplay
        /// will render, enabling a 100% seamless zoom-out transition from a cutscene back behind the character.
        /// </summary>
        public void AlignAndComputeGameplayPose(Vector3 lookDirectionXZ, float pitchDeg, out Vector3 outPos, out Quaternion outRot, out float outFov)
        {
            ClearLockOn();
            _aimBlend = 0f;
            _inventoryShiftBlend = 0f;
            var hc = HunterController.Instance;
            _ninjaOffsetBlend = (hc != null && hc.IsNinjaActive) ? 1f : 0f;

            if (target != null)
            {
                lookDirectionXZ.y = 0f;
                if (lookDirectionXZ.sqrMagnitude > 0.001f)
                    _yaw = Quaternion.LookRotation(lookDirectionXZ.normalized, Vector3.up).eulerAngles.y;
                else
                    _yaw = target.eulerAngles.y;
                _pitch = Mathf.Clamp(pitchDeg, minPitch, maxPitch);

                float skywardT = Mathf.Clamp01(-_pitch / 42f);
                Vector3 dynamicOffset = targetOffset + new Vector3(0f, skywardT * 0.38f, 0f);
                _smoothedFocus = target.position + dynamicOffset;
            }

            outRot = Quaternion.Euler(_pitch, _yaw, 0f);
            outFov = _baseFov;

            if (target == null)
            {
                outPos = transform.position;
                return;
            }

            float baseShoulder = Mathf.Lerp(shoulderOffset, 0.56f, _ninjaOffsetBlend);
            Vector3 pivot = _smoothedFocus + (outRot * Vector3.right) * baseShoulder;
            Vector3 boomDir = -(outRot * Vector3.forward);
            float allowedDist = distance;

            RaycastHit[] hits = Physics.SphereCastAll(pivot, 0.20f, boomDir, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform ht = hits[i].transform;
                if (ht == target || ht.IsChildOf(target)) continue;
                if (ht.GetComponentInParent<MonsterEnemy>() != null) continue;
                if (ht.GetComponentInParent<BoarHealthAndXP>() != null) continue;
                if (hits[i].distance < allowedDist)
                    allowedDist = Mathf.Max(1.35f, hits[i].distance - 0.12f);
            }

            Vector3 candidatePos = pivot + boomDir * allowedDist;
            float groundAtCam = WorldHeightField.GetHeight(candidatePos.x, candidatePos.z) + 0.28f;
            if (candidatePos.y < groundAtCam && boomDir.y < -0.02f)
            {
                float maxGroundDist = (groundAtCam - pivot.y) / boomDir.y;
                allowedDist = Mathf.Clamp(maxGroundDist, 1.35f, allowedDist);
            }

            _smoothedBoomDist = allowedDist;
            Vector3 desiredPos = pivot + boomDir * _smoothedBoomDist;
            WorldHeightField.GetCameraClampBounds(out Vector2 camMinXZ, out Vector2 camMaxXZ);
            desiredPos.x = Mathf.Clamp(desiredPos.x, camMinXZ.x, camMaxXZ.x);
            desiredPos.z = Mathf.Clamp(desiredPos.z, camMinXZ.y, camMaxXZ.y);
            float finalGround = WorldHeightField.GetHeight(desiredPos.x, desiredPos.z) + 0.22f;
            if (desiredPos.y < finalGround) desiredPos.y = finalGround;

            outPos = desiredPos;
        }

        public void ReleaseCutsceneImmediate()
        {
            _cutsceneActive = false;
            _cutsceneBlend = 0f;
        }

        public void ReleaseCutsceneCamera(float blendSpeed = 2.6f, Vector3? lookAtFromPlayer = null)
        {
            _cutsceneActive = false;
            _cutsceneBlendSpeed = Mathf.Max(0.5f, blendSpeed);

            if (target != null && lookAtFromPlayer.HasValue)
            {
                Vector3 dir = lookAtFromPlayer.Value - target.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    _yaw = Quaternion.LookRotation(dir.normalized, Vector3.up).eulerAngles.y;
                    _pitch = 16f;
                }
            }
        }

        public void ClearLockOn()
        {
            LockedTarget = null;
            LockedMonster = null;
            LockedBoar = null;
        }

        private void CycleOrToggleLockOn()
        {
            if (target == null) return;

            var candidates = new List<Transform>();
            MonsterEnemy[] monsters = FindObjectsByType<MonsterEnemy>();
            foreach (var m in monsters)
            {
                if (m != null && Vector3.Distance(target.position, m.transform.position) <= 34f)
                {
                    candidates.Add(m.transform);
                }
            }

            BoarHealthAndXP[] boars = FindObjectsByType<BoarHealthAndXP>();
            foreach (var b in boars)
            {
                if (b != null && !b.IsDead && Vector3.Distance(target.position, b.transform.position) <= 34f)
                {
                    candidates.Add(b.transform);
                }
            }

            SoloLeveling.World.WitchFlyingHatMinion[] flyingHats = FindObjectsByType<SoloLeveling.World.WitchFlyingHatMinion>();
            foreach (var fh in flyingHats)
            {
                if (fh != null && !fh.IsDead && Vector3.Distance(target.position, fh.transform.position) <= 34f)
                {
                    candidates.Add(fh.transform);
                }
            }

            if (candidates.Count == 0)
            {
                TrainingDummy[] dummies = FindObjectsByType<TrainingDummy>();
                foreach (var d in dummies)
                {
                    if (d != null && Vector3.Distance(target.position, d.transform.position) <= 22f)
                    {
                        candidates.Add(d.transform);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                ClearLockOn();
                return;
            }

            candidates.Sort((a, b) =>
                Vector3.SqrMagnitude(a.position - target.position)
                    .CompareTo(Vector3.SqrMagnitude(b.position - target.position)));

            if (LockedTarget == null)
            {
                _lockCycleIndex = 0;
            }
            else
            {
                _lockCycleIndex++;
                if (_lockCycleIndex >= candidates.Count)
                {
                    ClearLockOn();
                    return;
                }
            }

            LockedTarget = candidates[_lockCycleIndex % candidates.Count];
            LockedMonster = LockedTarget != null ? LockedTarget.GetComponent<MonsterEnemy>() : null;
            LockedBoar = LockedTarget != null
                ? (LockedTarget.GetComponent<BoarHealthAndXP>() ?? LockedTarget.GetComponent<SoloLeveling.World.WitchFlyingHatMinion>()?.SharedHealth)
                : null;
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.04f);
        }

        private void LateUpdate()
        {
            if (target == null) return;
            if (SystemUI.Instance != null && (SystemUI.Instance.IsBlockingCameraRotation || SystemUI.Instance.IsCharacterSelectOpen)) return;

            bool isInventoryOpen = SystemUI.Instance != null && SystemUI.Instance.IsInventoryOpen;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (!isInventoryOpen && mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (!isInventoryOpen &&
                ((kb != null && kb.fKey.wasPressedThisFrame) ||
                 (mouse != null && mouse.middleButton.wasPressedThisFrame)))
            {
                CycleOrToggleLockOn();
            }

            if (LockedTarget != null &&
                (Vector3.Distance(target.position, LockedTarget.position) > 38f ||
                 (LockedBoar != null && LockedBoar.IsDead)))
            {
                ClearLockOn();
            }

            var hc = HunterController.Instance;
            bool isBowAiming = hc != null && hc.IsBowAiming;
            bool isNinjaAiming = hc != null && hc.IsNinjaAiming;
            bool isNinjaActive = hc != null && hc.IsNinjaActive;
            bool isAiming = isBowAiming || isNinjaAiming;

            _aimBlend = Mathf.MoveTowards(_aimBlend, isAiming && !isInventoryOpen ? 1f : 0f, dt * (isAiming ? 8.5f : 5.5f));
            _ninjaOffsetBlend = Mathf.MoveTowards(_ninjaOffsetBlend, isNinjaActive ? 1f : 0f, dt * 6f);
            _inventoryShiftBlend = Mathf.MoveTowards(_inventoryShiftBlend, isInventoryOpen ? 1f : 0f, dt * 5.5f);
            float smoothAim = Mathf.SmoothStep(0f, 1f, _aimBlend);
            float smoothInvShift = Mathf.SmoothStep(0f, 1f, _inventoryShiftBlend);

            float activeAimDist = isNinjaAiming && !isBowAiming ? 2.95f : aimDistance;
            float activeAimFov = isNinjaAiming && !isBowAiming ? 51f : aimFov;

            if (_cam != null)
            {
                _cam.fieldOfView = Mathf.Lerp(_baseFov, activeAimFov, smoothAim);
            }

            // Raise focus slightly toward helmet/sky when pitching upward so skyward gaze feels natural & unblocked
            float skywardT = Mathf.Clamp01(-_pitch / 42f);
            Vector3 dynamicOffset = targetOffset + new Vector3(0f, skywardT * 0.38f + smoothAim * aimHeightOffset, 0f);
            Vector3 playerAnchor = target.position + dynamicOffset;
            Vector3 desiredFocus = playerAnchor;
            float targetBoomDist = Mathf.Lerp(distance, activeAimDist, smoothAim);

            if (LockedTarget != null)
            {
                Vector3 enemyAnchor = LockedTarget.position + Vector3.up * 1.25f;
                desiredFocus = Vector3.Lerp(playerAnchor, enemyAnchor, Mathf.Lerp(0.34f, 0.14f, smoothAim));

                Vector3 toEnemy = enemyAnchor - playerAnchor;
                toEnemy.y = 0f;
                float sep = toEnemy.magnitude;
                float lockedDist = Mathf.Clamp(distance + Mathf.Max(0f, sep - 4.5f) * 0.30f, minDistance, maxDistance + 2.0f);
                targetBoomDist = Mathf.Lerp(lockedDist, activeAimDist, smoothAim);

                if (toEnemy.sqrMagnitude > 0.05f)
                {
                    float desiredYaw = Quaternion.LookRotation(toEnemy.normalized).eulerAngles.y + Mathf.Lerp(13f, 0f, smoothAim);
                    _yaw = Mathf.LerpAngle(_yaw, desiredYaw, 7.0f * dt);
                    _pitch = Mathf.Lerp(_pitch, 26f, 4.5f * dt);
                }
            }
            else if (!isInventoryOpen && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                float aimSensMult = Mathf.Lerp(1f, 0.72f, smoothAim);
                _yaw += delta.x * sensitivity * aimSensMult;
                _pitch -= delta.y * sensitivity * aimSensMult;
                _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            }

            if (!isInventoryOpen && mouse != null && !isAiming)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    distance = Mathf.Clamp(distance - scroll * 0.005f, minDistance, maxDistance);
                }
            }

            _smoothedFocus = Vector3.Lerp(_smoothedFocus, desiredFocus, 15f * dt);

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            float baseShoulder = Mathf.Lerp(shoulderOffset, 0.56f, _ninjaOffsetBlend);
            float activeShoulder = Mathf.Lerp(baseShoulder, aimShoulderOffset, smoothAim) + smoothInvShift * 1.48f;
            Vector3 rightVec = (rot * Vector3.right) * activeShoulder;
            Vector3 pivot = _smoothedFocus + rightVec;
            Vector3 boomDir = -(rot * Vector3.forward);

            // 1. Spring-Arm Obstacle Check (houses, palisade walls, boulders)
            float minCamDist = Mathf.Lerp(1.35f, 0.95f, smoothAim);
            float allowedDist = targetBoomDist;
            RaycastHit[] hits = Physics.SphereCastAll(pivot, 0.20f, boomDir, targetBoomDist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform ht = hits[i].transform;
                if (ht == target || ht.IsChildOf(target)) continue;
                if (ht.GetComponentInParent<MonsterEnemy>() != null) continue;
                if (ht.GetComponentInParent<BoarHealthAndXP>() != null) continue;
                if (hits[i].distance < allowedDist)
                {
                    allowedDist = Mathf.Max(minCamDist, hits[i].distance - 0.12f);
                }
            }

            // 2. Spring-Arm Terrain Clearance when looking UP (_pitch < 0 puts boomDir.y < 0 toward ground):
            // Pull boom smoothly closer instead of clamping Y at waist height, allowing unrestricted -42 deg skyward view!
            Vector3 candidatePos = pivot + boomDir * allowedDist;
            float groundAtCam = WorldHeightField.GetHeight(candidatePos.x, candidatePos.z) + 0.28f;
            if (candidatePos.y < groundAtCam && boomDir.y < -0.02f)
            {
                float maxGroundDist = (groundAtCam - pivot.y) / boomDir.y;
                allowedDist = Mathf.Clamp(maxGroundDist, 1.35f, allowedDist);
            }

            float zoomLerp = allowedDist < _smoothedBoomDist ? 22f * dt : 9f * dt;
            _smoothedBoomDist = Mathf.Lerp(_smoothedBoomDist, allowedDist, Mathf.Clamp01(zoomLerp));

            Vector3 desiredPos = pivot + boomDir * _smoothedBoomDist;
            WorldHeightField.GetCameraClampBounds(out Vector2 camMinXZ, out Vector2 camMaxXZ);
            desiredPos.x = Mathf.Clamp(desiredPos.x, camMinXZ.x, camMaxXZ.x);
            desiredPos.z = Mathf.Clamp(desiredPos.z, camMinXZ.y, camMaxXZ.y);
            float finalGround = WorldHeightField.GetHeight(desiredPos.x, desiredPos.z) + 0.22f;
            if (desiredPos.y < finalGround) desiredPos.y = finalGround;

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.unscaledDeltaTime;
                shakeOffset = Random.insideUnitSphere * _shakeIntensity;
                if (_shakeTimer <= 0f) _shakeIntensity = 0f;
            }

            if (_cutsceneActive || _cutsceneBlend > 0.0001f)
            {
                _cutsceneBlend = Mathf.MoveTowards(_cutsceneBlend, _cutsceneActive ? 1f : 0f, dt * _cutsceneBlendSpeed);
                float cb = Mathf.SmoothStep(0f, 1f, _cutsceneBlend);
                desiredPos = Vector3.Lerp(desiredPos, _cutscenePos, cb);
                rot = Quaternion.Slerp(rot, _cutsceneRot, cb);
                if (_cam != null)
                {
                    float gameplayFov = Mathf.Lerp(_baseFov, activeAimFov, smoothAim);
                    _cam.fieldOfView = Mathf.Lerp(gameplayFov, _cutsceneFov, cb);
                }
            }

            transform.position = desiredPos + shakeOffset;
            transform.rotation = rot;
        }
    }
}
