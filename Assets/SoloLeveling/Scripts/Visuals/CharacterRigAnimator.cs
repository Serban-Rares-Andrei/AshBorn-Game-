using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using UnityEngine;

namespace SoloLeveling.Visuals
{
    /// <summary>
    /// Full-body 25-bone Biomechanical Medieval Knight Animator:
    ///   - Living idle: chest & clavicle breathing, figure-8 fighter weight shift, ankle ground-plant,
    ///     and dynamic Camera/Target Head & Helmet Look-At.
    ///   - Ground-locked heavy armored Walk & Run cycles with free-swinging left arm at the side
    ///     and one-handed right-side weapon carry (optional two-handed IK disabled by default).
    ///   - Airborne jump/fall poses & coiled dash blitz posture.
    ///   - Visceral full-body 3-hit melee combo coupled to DynamicClothChainPhysics cape & plume whip.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class CharacterRigAnimator : MonoBehaviour
    {
        public bool isQuadruped = false;
        public bool autoPracticeSwings = false;
        public bool isGuarding = false;

        [Header("Core Spine & Head Pivots")]
        public Transform bodyRoot;         // Hips
        public Transform spinePivot;       // Lower Spine
        public Transform chestPivot;       // Upper Chest / Breastplate
        public Transform neckPivot;        // Neck / Gorget
        public Transform headPivot;        // Helmet
        public Transform capeOrTailPivot;  // Legacy fallback cape

        [Header("Upper Limbs & Clavicles")]
        public Transform leftClaviclePivot;
        public Transform leftArmPivot;     // Left Shoulder
        public Transform leftElbowPivot;   // Left Elbow
        public Transform leftHandPivot;    // Left Wrist
        public Transform rightClaviclePivot;
        public Transform rightArmPivot;    // Right Shoulder
        public Transform rightElbowPivot;  // Right Elbow
        public Transform rightHandPivot;   // Right Wrist

        [Header("Lower Limbs & Ankles")]
        public Transform leftLegPivot;     // Left Hip
        public Transform leftKneePivot;    // Left Knee
        public Transform leftFootPivot;    // Left Ankle / Sabaton
        public Transform rightLegPivot;    // Right Hip
        public Transform rightKneePivot;   // Right Knee
        public Transform rightFootPivot;   // Right Ankle / Sabaton

        [Header("Weapon Carry, Trail & Cloth Physics")]
        [Tooltip("Disabled by default so the left arm stays free alongside the body.")]
        public bool useTwoHandedWeaponIK = false;
        public Transform twoHandLeftGripTarget;
        public DynamicClothChainPhysics clothPhysics;
        public GameObject daggerVisual;
        public GameObject bowVisual;
        public GameObject shurikenVisual;
        public TrailRenderer weaponSwingTrail;

        private CharacterController _cc;
        private bool _isPlayer;
        private Vector3 _lastPos;
        private float _lastYaw;
        private float _smoothedSpeed;
        private float _smoothedForwardSpeed;
        private float _smoothedForwardAccel;
        private float _smoothedTurnRate;
        private float _prevForwardSpeed;

        private float _walkCycle;
        private float _locoBlend;
        private float _runRatio;
        private float _currentBodyPitch;
        private float _currentTorsoLean;
        private float _thighLen = 0.44f;
        private float _shinLen = 0.43f;

        private float _idleTime;
        private int _lastLeftStepIdx;
        private int _lastRightStepIdx;

        private float _attackTimer;
        private float _attackDuration = 0.44f;
        private float _staggerTimer;
        private int _comboStep;
        private bool _attackWhipFired;
        private WeaponType _attackWeapon = WeaponType.Melee;
        private float _practiceCooldown = 1.6f;

        private float _whirlwindTimer;
        private float _whirlwindDuration = 1.40f;
        private int _whirlwindWhipCount;

        private float _leapSlamTimer;
        private float _leapSlamDuration = 1.26f;
        private int _leapSlamWhipStage;

        [System.Serializable]
        private struct JsonVec3 { public float x; public float y; public float z; }
        [System.Serializable]
        private struct JsonQuat { public float x; public float y; public float z; public float w; }
        [System.Serializable]
        private class WhirlwindTrackJson { public string bone = null; public JsonQuat[] rotations = null; }
        [System.Serializable]
        private class WhirlwindClipJson
        {
            public string name = null;
            public int fps = 30;
            public int frameCount = 0;
            public float duration = 0f;
            public JsonVec3[] hipsOffsets = null;
            public WhirlwindTrackJson[] tracks = null;
        }

        private static WhirlwindClipJson _cachedWhirlwindClip;
        private static bool _whirlwindLoadAttempted;
        private static WhirlwindClipJson _cachedLeapSlamClip;
        private static bool _leapSlamLoadAttempted;
        private Dictionary<string, (Transform pivot, Quaternion rest)> _whirlwindBoneMap;

        private Vector2 _smoothedHeadLook;
        private float _leftIkWeight = 0f;

        // Dash state, smooth posture blend & aerodynamic wind-streamer trails
        private bool _dashActive;
        private float _dashProgress = 1f;
        private float _dashBlendWeight;
        private bool _windTrailsCreated;
        private TrailRenderer _windTrailLeft;
        private TrailRenderer _windTrailRight;
        private TrailRenderer _windTrailBack;

        [SerializeField, HideInInspector] private bool _restCaptured;
        [SerializeField, HideInInspector] private Vector3 _baseBodyLocalPos;
        [SerializeField, HideInInspector] private float _leftUpperArmLen = 0.295f;
        [SerializeField, HideInInspector] private float _leftLowerArmLen = 0.240f;

        [SerializeField, HideInInspector] private Quaternion _restBodyRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restSpineRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restChestRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restNeckRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restHeadRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restCapeRot = Quaternion.identity;

        [SerializeField, HideInInspector] private Quaternion _restLeftClavRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restLeftArmRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restLeftElbowRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restLeftHandRot = Quaternion.identity;

        [SerializeField, HideInInspector] private Quaternion _restRightClavRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restRightArmRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restRightElbowRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restRightHandRot = Quaternion.identity;

        [SerializeField, HideInInspector] private Quaternion _restLeftLegRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restLeftKneeRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restLeftFootRot = Quaternion.identity;

        [SerializeField, HideInInspector] private Quaternion _restRightLegRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restRightKneeRot = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion _restRightFootRot = Quaternion.identity;

        // 6-Phase Heavy Armored Knight Gait Knots (u in [0, 1))
        private static readonly float[] StrideKnotU = { 0.00f, 0.14f, 0.30f, 0.46f, 0.66f, 0.84f };

        private static readonly float[] WalkWorldHipDeg  = { -27f, -13f,   5f,  23f,   4f, -26f };
        private static readonly float[] WalkKneeDeg      = {  10f,  32f,  12f,  18f,  64f,  34f };
        private static readonly float[] WalkWorldFootDeg = { -15f,   0f,   0f,  26f,  10f,  -6f };

        private static readonly float[] RunWorldHipDeg   = { -35f, -14f,  12f,  32f,   2f, -38f };
        private static readonly float[] RunKneeDeg       = {  15f,  46f,  20f,  24f,  82f,  48f };
        private static readonly float[] RunWorldFootDeg  = { -14f,   0f,   4f,  34f,  16f,  -8f };

        public void CaptureRestPose()
        {
            if (bodyRoot != null)
            {
                _baseBodyLocalPos = bodyRoot.localPosition;
                _restBodyRot = bodyRoot.localRotation;
            }
            if (spinePivot != null) _restSpineRot = spinePivot.localRotation;
            if (chestPivot != null) _restChestRot = chestPivot.localRotation;
            if (neckPivot != null) _restNeckRot = neckPivot.localRotation;
            if (headPivot != null) _restHeadRot = headPivot.localRotation;
            if (capeOrTailPivot != null) _restCapeRot = capeOrTailPivot.localRotation;

            if (leftClaviclePivot != null) _restLeftClavRot = leftClaviclePivot.localRotation;
            if (leftArmPivot != null) _restLeftArmRot = leftArmPivot.localRotation;
            if (leftElbowPivot != null) _restLeftElbowRot = leftElbowPivot.localRotation;
            if (leftHandPivot != null) _restLeftHandRot = leftHandPivot.localRotation;

            if (rightClaviclePivot != null) _restRightClavRot = rightClaviclePivot.localRotation;
            if (rightArmPivot != null) _restRightArmRot = rightArmPivot.localRotation;
            if (rightElbowPivot != null) _restRightElbowRot = rightElbowPivot.localRotation;
            if (rightHandPivot != null) _restRightHandRot = rightHandPivot.localRotation;

            if (leftLegPivot != null) _restLeftLegRot = leftLegPivot.localRotation;
            if (leftKneePivot != null) _restLeftKneeRot = leftKneePivot.localRotation;
            if (leftFootPivot != null) _restLeftFootRot = leftFootPivot.localRotation;

            if (rightLegPivot != null) _restRightLegRot = rightLegPivot.localRotation;
            if (rightKneePivot != null) _restRightKneeRot = rightKneePivot.localRotation;
            if (rightFootPivot != null) _restRightFootRot = rightFootPivot.localRotation;

            MeasureLimbSegments();
            _restCaptured = true;
        }

        private void MeasureLimbSegments()
        {
            if (leftLegPivot != null && leftKneePivot != null)
            {
                float d = Vector3.Distance(leftLegPivot.position, leftKneePivot.position);
                if (d > 0.15f && d < 1.2f) _thighLen = d;
            }
            if (leftKneePivot != null && leftFootPivot != null)
            {
                float d = Vector3.Distance(leftKneePivot.position, leftFootPivot.position);
                if (d > 0.15f && d < 1.2f) _shinLen = d;
            }
            if (leftArmPivot != null && leftElbowPivot != null)
            {
                float d = Vector3.Distance(leftArmPivot.position, leftElbowPivot.position);
                if (d > 0.10f && d < 1.0f) _leftUpperArmLen = d;
            }
            if (leftElbowPivot != null && leftHandPivot != null)
            {
                float d = Vector3.Distance(leftElbowPivot.position, leftHandPivot.position);
                if (d > 0.10f && d < 1.0f) _leftLowerArmLen = d;
            }
        }

        private void Start()
        {
            _cc = GetComponent<CharacterController>();
            _isPlayer = CompareTag("Player");
            _lastPos = transform.position;
            _lastYaw = transform.eulerAngles.y;
            _idleTime = Random.Range(0f, 12f);
            _leftIkWeight = useTwoHandedWeaponIK ? 1f : 0f;
            if (clothPhysics == null) clothPhysics = GetComponent<DynamicClothChainPhysics>();
            if (!_restCaptured) CaptureRestPose();
            else MeasureLimbSegments();
            if (weaponSwingTrail != null) weaponSwingTrail.emitting = false;
        }

        private static float ExpLerpFactor(float sharpness, float dt)
        {
            return 1f - Mathf.Exp(-sharpness * dt);
        }

        private static void SlerpRest(Transform pivot, Quaternion restRot, Quaternion deltaEuler, float t)
        {
            if (pivot != null) pivot.localRotation = Quaternion.Slerp(pivot.localRotation, restRot * deltaEuler, Mathf.Clamp01(t));
        }

        private static void SetRest(Transform pivot, Quaternion restRot, Quaternion deltaEuler)
        {
            if (pivot != null) pivot.localRotation = restRot * deltaEuler;
        }

        private static void BlendOverCurrent(Transform pivot, Quaternion restRot, Quaternion attackDelta, float weight)
        {
            if (pivot == null) return;
            pivot.localRotation = Quaternion.Slerp(pivot.localRotation, restRot * attackDelta, Mathf.Clamp01(weight));
        }

        private void EnsureDashWindStreamers()
        {
            if (_windTrailsCreated) return;
            _windTrailsCreated = true;
            _windTrailLeft = CombatVFX.CreateDashWindStreamer(transform, "DashWindSlipstream_L", new Vector3(-0.44f, 1.36f, -0.06f), 0.11f);
            _windTrailRight = CombatVFX.CreateDashWindStreamer(transform, "DashWindSlipstream_R", new Vector3(0.44f, 1.36f, -0.06f), 0.11f);
            _windTrailBack = CombatVFX.CreateDashWindStreamer(transform, "DashWindSlipstream_Center", new Vector3(0.0f, 0.96f, -0.22f), 0.14f);
        }

        private void SetWindStreamersEmitting(bool emit)
        {
            if (!_windTrailsCreated) return;
            if (_windTrailLeft != null) _windTrailLeft.emitting = emit;
            if (_windTrailRight != null) _windTrailRight.emitting = emit;
            if (_windTrailBack != null) _windTrailBack.emitting = emit;
        }

        public void TriggerDash(float duration = 0.28f)
        {
            _dashActive = true;
            _dashProgress = 0f;
            EnsureDashWindStreamers();
            SetWindStreamersEmitting(true);
            if (clothPhysics != null) clothPhysics.AddDashWindGust(30f);
        }

        public void SetDashState(bool active, float normalizedProgress)
        {
            _dashActive = active;
            _dashProgress = Mathf.Clamp01(normalizedProgress);
            if (!active) SetWindStreamersEmitting(false);
        }

        public void SetWeaponVisual(WeaponType weapon)
        {
            _attackWeapon = weapon;
            if (daggerVisual != null) daggerVisual.SetActive(weapon == WeaponType.Melee);
            if (bowVisual != null) bowVisual.SetActive(weapon == WeaponType.Bow);
            if (shurikenVisual != null) shurikenVisual.SetActive(weapon == WeaponType.Shuriken);
            if (weaponSwingTrail != null && weapon != WeaponType.Melee) weaponSwingTrail.emitting = false;
        }

        public void TriggerAttack(int comboIndex = 0, WeaponType weapon = WeaponType.Melee, float duration = 0.44f)
        {
            _comboStep = comboIndex % 3;
            _attackWeapon = weapon;
            _attackDuration = Mathf.Max(0.22f, duration);
            _attackTimer = _attackDuration;
            _attackWhipFired = false;
        }

        public void TriggerHitRecoil(float duration = 0.24f)
        {
            _staggerTimer = duration;
            if (clothPhysics != null) clothPhysics.AddAttackWhipImpulse(14f, UnityEngine.Random.Range(-18f, 18f));
        }

        public void TriggerWhirlwindQ(float duration = 2.40f)
        {
            EnsureWhirlwindClipLoaded();
            _attackTimer = 0f;
            _leapSlamTimer = 0f;
            _whirlwindDuration = Mathf.Max(0.6f, duration);
            _whirlwindTimer = _whirlwindDuration;
            _whirlwindWhipCount = 0;
            if (clothPhysics != null) clothPhysics.AddAttackWhipImpulse(22f, 48f);
        }

        public void TriggerLeapSlamR(float duration = 1.26f)
        {
            EnsureLeapSlamClipLoaded();
            _attackTimer = 0f;
            _whirlwindTimer = 0f;
            _staggerTimer = 0f;
            _leapSlamDuration = Mathf.Max(0.75f, duration);
            _leapSlamTimer = _leapSlamDuration;
            _leapSlamWhipStage = 0;
            if (clothPhysics != null) clothPhysics.AddAttackWhipImpulse(-14f, 0f);
        }

        private void LateUpdate()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.0005f, 0.05f);
            _idleTime += dt;

            Vector3 worldDelta = transform.position - _lastPos;
            Vector3 horizDelta = new Vector3(worldDelta.x, 0f, worldDelta.z);
            float rawSpeed = horizDelta.magnitude / dt;
            float vertVel = worldDelta.y / dt;
            _lastPos = transform.position;

            float velBlend = ExpLerpFactor(14f, dt);
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, rawSpeed, velBlend);
            Vector3 localMove = transform.InverseTransformDirection(horizDelta / dt);
            _smoothedForwardSpeed = Mathf.Lerp(_smoothedForwardSpeed, localMove.z, velBlend);

            float rawAccel = (localMove.z - _prevForwardSpeed) / dt;
            _prevForwardSpeed = Mathf.Lerp(_prevForwardSpeed, localMove.z, ExpLerpFactor(12f, dt));
            _smoothedForwardAccel = Mathf.Lerp(_smoothedForwardAccel, Mathf.Clamp(rawAccel, -28f, 28f), ExpLerpFactor(10f, dt));

            float currentYaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(_lastYaw, currentYaw) / dt;
            _lastYaw = currentYaw;
            _smoothedTurnRate = Mathf.Lerp(_smoothedTurnRate, Mathf.Clamp(yawRate, -420f, 420f), ExpLerpFactor(11f, dt));

            if (autoPracticeSwings)
            {
                _practiceCooldown -= dt;
                if (_practiceCooldown <= 0f)
                {
                    _practiceCooldown = UnityEngine.Random.Range(1.3f, 2.2f);
                    TriggerAttack(UnityEngine.Random.Range(0, 3), WeaponType.Melee, 0.48f);
                }
            }

            float moveFactor = Mathf.Clamp01(_smoothedSpeed / 5.6f);
            float targetLoco = Mathf.SmoothStep(0.10f, 1.05f, _smoothedSpeed);
            float targetRun = Mathf.SmoothStep(2.65f, 4.85f, _smoothedSpeed);
            _locoBlend = Mathf.Lerp(_locoBlend, targetLoco, ExpLerpFactor(targetLoco > _locoBlend ? 12f : 10f, dt));
            _runRatio = Mathf.Lerp(_runRatio, targetRun, ExpLerpFactor(9f, dt));

            bool isDashing = _dashActive || _smoothedSpeed > 10.5f;
            bool isAirborne = _cc != null && !_cc.isGrounded && Mathf.Abs(vertVel) > 1.25f;

            // Smooth aerodynamic Dash Posture Blend Weight (UNTOUCHED)
            float targetDashW = (_dashActive && _dashProgress < 0.74f)
                ? 1f
                : (_dashActive ? 1f - Mathf.SmoothStep(0f, 1f, (_dashProgress - 0.74f) / 0.26f) : 0f);
            _dashBlendWeight = Mathf.MoveTowards(_dashBlendWeight, targetDashW, (_dashBlendWeight < targetDashW ? 22f : 11f) * dt);
            SetWindStreamersEmitting(_dashActive && _dashProgress < 0.76f);

            if (isQuadruped)
            {
                _walkCycle += dt * Mathf.Lerp(2.0f, 11.5f, moveFactor);
                AnimateQuadruped(Mathf.Sin(_walkCycle), Mathf.Cos(_walkCycle), moveFactor, dt);
                return;
            }

            const float TwoPi = Mathf.PI * 2f;
            if (!isAirborne && _smoothedSpeed > 0.08f)
            {
                float strideLen = Mathf.Lerp(2.35f, 3.45f, _runRatio);
                float effectiveSpeed = _smoothedSpeed <= 5.6f
                    ? _smoothedSpeed
                    : 5.6f * Mathf.Pow(_smoothedSpeed / 5.6f, 0.62f);

                float cyclesPerSec = Mathf.Clamp(effectiveSpeed / strideLen, 0.55f, 2.05f);
                float dirSign = _smoothedForwardSpeed < -0.35f ? -1f : 1f;
                _walkCycle += dt * cyclesPerSec * TwoPi * dirSign * (1f + _dashBlendWeight * 0.15f);

                if (_dashBlendWeight < 0.35f) CheckFootstepDust(moveFactor);
            }
            else if (!isAirborne)
            {
                _lastLeftStepIdx = Mathf.FloorToInt((_walkCycle - 0.25f) / TwoPi);
                _lastRightStepIdx = Mathf.FloorToInt((_walkCycle - (Mathf.PI + 0.25f)) / TwoPi);
            }

            float breath = Mathf.Sin(_idleTime * 1.95f);
            float idleSway = Mathf.Sin(_idleTime * 0.92f);
            float idleSway2 = Mathf.Cos(_idleTime * 1.84f);

            float bankRoll = Mathf.Clamp(-_smoothedTurnRate * 0.038f * _locoBlend, -10f, 10f);
            float accelPitch = Mathf.Clamp(_smoothedForwardAccel * 0.30f, -4.5f, 8.5f);

            bool attacking = _attackTimer > 0f;
            float attackT = 0f;
            float attackEnv = 0f;
            if (attacking)
            {
                _attackTimer -= dt;
                attackT = 1f - Mathf.Clamp01(_attackTimer / _attackDuration);
                float blendIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(attackT / 0.15f));
                float blendOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((attackT - 0.72f) / 0.28f));
                attackEnv = blendIn * blendOut;
            }

            // 1. Pelvis / Hips Motion + Lower Limbs
            if (isAirborne)
            {
                _currentBodyPitch = Mathf.Lerp(_currentBodyPitch, vertVel > 0.2f ? 8f : -4f, ExpLerpFactor(12f, dt));
                AnimateAirbornePose(vertVel, bankRoll, dt);
            }
            else
            {
                AnimateGroundedHipsAndLegs(moveFactor, breath, idleSway, idleSway2, bankRoll, accelPitch, attacking, attackT, attackEnv, dt);
            }

            // 1b. Blender-authored R Two-Handed Overhead Leap Slam Clip Override (uninterruptible by minor hit-recoil)
            if (_leapSlamTimer > 0f)
            {
                _leapSlamTimer -= dt;
                float u = 1f - Mathf.Clamp01(_leapSlamTimer / _leapSlamDuration);
                float envIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.08f));
                float envOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.90f) / 0.10f));
                float blendW = envIn * envOut;

                if (u >= 0.21f && _leapSlamWhipStage == 0)
                {
                    _leapSlamWhipStage = 1;
                    if (clothPhysics != null) clothPhysics.AddDashWindGust(24f);
                }
                else if (u >= 0.58f && _leapSlamWhipStage == 1)
                {
                    _leapSlamWhipStage = 2;
                    if (clothPhysics != null) clothPhysics.AddAttackWhipImpulse(36f, 0f);
                }

                if (weaponSwingTrail != null) weaponSwingTrail.emitting = (u >= 0.52f && u <= 0.78f);
                ApplyLeapSlamClipPose(u, blendW);
                ApplyTwoHandedLeftArmIK(dt, wantIk: false);
                return;
            }

            // 2. Stagger Hit-Recoil Override
            if (_staggerTimer > 0f)
            {
                _staggerTimer -= dt;
                float st = Mathf.Clamp01(_staggerTimer / 0.30f);
                SlerpRest(spinePivot, _restSpineRot, Quaternion.Euler(-24f * st, -14f * st, 8f * st), ExpLerpFactor(28f, dt));
                SlerpRest(chestPivot, _restChestRot, Quaternion.Euler(-26f * st, -12f * st, 7f * st), ExpLerpFactor(28f, dt));
                SlerpRest(headPivot, _restHeadRot, Quaternion.Euler(-18f * st, 10f * st, 0f), ExpLerpFactor(28f, dt));
                SlerpRest(rightArmPivot, _restRightArmRot, Quaternion.Euler(22f * st, 0f, 18f * st), ExpLerpFactor(24f, dt));
                SlerpRest(leftArmPivot, _restLeftArmRot, Quaternion.Euler(20f * st, 0f, -20f * st), ExpLerpFactor(24f, dt));
                if (weaponSwingTrail != null) weaponSwingTrail.emitting = false;
                ApplyTwoHandedLeftArmIK(dt, wantIk: false);
                return;
            }

            // 2b. Blender-authored Q Whirlwind Spin Clip Override
            if (_whirlwindTimer > 0f)
            {
                _whirlwindTimer -= dt;
                float u = 1f - Mathf.Clamp01(_whirlwindTimer / _whirlwindDuration);
                float envIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.08f));
                float envOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.88f) / 0.12f));
                float blendW = envIn * envOut;

                if (u >= 0.16f && _whirlwindWhipCount == 0)
                {
                    _whirlwindWhipCount = 1;
                    if (clothPhysics != null) clothPhysics.AddAttackWhipImpulse(26f, 68f);
                }
                else if (u >= 0.42f && _whirlwindWhipCount == 1)
                {
                    _whirlwindWhipCount = 2;
                    if (clothPhysics != null) clothPhysics.AddAttackWhipImpulse(24f, 64f);
                }
                else if (u >= 0.68f && _whirlwindWhipCount == 2)
                {
                    _whirlwindWhipCount = 3;
                    if (clothPhysics != null) clothPhysics.AddAttackWhipImpulse(24f, 64f);
                }

                if (weaponSwingTrail != null) weaponSwingTrail.emitting = (u >= 0.10f && u <= 0.90f);
                ApplyWhirlwindClipPose(u, blendW);
                ApplyTwoHandedLeftArmIK(dt, wantIk: false);
                return;
            }

            // 3. Base Upper Body (Left arm stays FREE alongside body unless useTwoHandedWeaponIK is explicitly enabled!)
            bool wantTwoHandIk = useTwoHandedWeaponIK && (_attackWeapon == WeaponType.Melee) && (daggerVisual == null || daggerVisual.activeSelf);

            if (isGuarding && !attacking)
            {
                if (weaponSwingTrail != null) weaponSwingTrail.emitting = false;
                _currentTorsoLean = Mathf.Lerp(_currentTorsoLean, 11f, ExpLerpFactor(14f, dt));
                AnimateGuardStance(breath, dt);
            }
            else
            {
                AnimateLivingUpperBody(moveFactor, isDashing, breath, idleSway, bankRoll, accelPitch, dt);
                if (attacking)
                {
                    AnimateWeightyAttack(attackT, attackEnv, dt, ref wantTwoHandIk);
                }
                else if (weaponSwingTrail != null)
                {
                    weaponSwingTrail.emitting = false;
                }
            }

            // 4. Dynamic Head & Helmet Look-At
            UpdateHeadAndNeckLookAt(moveFactor, breath, dt);

            // 5. Legacy single-bone cape fallback
            if (capeOrTailPivot != null && (clothPhysics == null || clothPhysics.capePivots == null || clothPhysics.capePivots.Length == 0))
            {
                float capePitch = 8f + moveFactor * 24f + _dashBlendWeight * 22f + Mathf.Sin(_idleTime * 2.6f) * (2.5f + moveFactor * 5f);
                SlerpRest(capeOrTailPivot, _restCapeRot, Quaternion.Euler(capePitch, 0f, 0f), ExpLerpFactor(10f, dt));
            }

            // 6. Optional two-handed IK (inactive by default so left arm swings naturally at the knight's side)
            ApplyTwoHandedLeftArmIK(dt, wantIk: wantTwoHandIk);
        }

        private void AnimateAirbornePose(float vertVel, float bankRoll, float dt)
        {
            bool rising = vertVel > 0.2f;
            float t = ExpLerpFactor(13f, dt);
            if (bodyRoot != null)
            {
                Vector3 localUp = bodyRoot.parent != null ? bodyRoot.parent.InverseTransformDirection(transform.up) : Vector3.up;
                bodyRoot.localPosition = Vector3.Lerp(bodyRoot.localPosition, _baseBodyLocalPos + localUp * 0.04f, t);
                SlerpRest(bodyRoot, _restBodyRot, Quaternion.Euler(rising ? 8f : -4f, 10f, bankRoll), t);
            }

            SlerpRest(leftLegPivot, _restLeftLegRot, Quaternion.Euler(rising ? -46f : -26f, -6f, -3f), t);
            SlerpRest(leftKneePivot, _restLeftKneeRot, Quaternion.Euler(rising ? 74f : 42f, 0f, 0f), t);
            SlerpRest(leftFootPivot, _restLeftFootRot, Quaternion.Euler(rising ? 18f : -12f, 0f, 0f), t);

            SlerpRest(rightLegPivot, _restRightLegRot, Quaternion.Euler(rising ? 20f : -8f, 8f, 3f), t);
            SlerpRest(rightKneePivot, _restRightKneeRot, Quaternion.Euler(rising ? 32f : 24f, 0f, 0f), t);
            SlerpRest(rightFootPivot, _restRightFootRot, Quaternion.Euler(rising ? 24f : -8f, 0f, 0f), t);
        }

        private void AnimateGroundedHipsAndLegs(
            float moveFactor,
            float breath,
            float idleSway,
            float idleSway2,
            float bankRoll,
            float accelPitch,
            bool attacking,
            float attackT,
            float attackEnv,
            float dt)
        {
            const float TwoPi = Mathf.PI * 2f;
            float cycleU = Mathf.Repeat(_walkCycle / TwoPi, 1f);
            float phaseRad = cycleU * TwoPi;

            float locoW = _locoBlend;
            float runRatio = _runRatio;
            float dashW = _dashBlendWeight;

            float combatFootW = attacking ? attackEnv * (1f - locoW * 0.55f) * (1f - dashW) : 0f;
            float combatYDrop = 0f;
            float combatHipYaw = 0f;
            float combatHipPitch = 0f;
            float combatLHip = 0f, combatLKnee = 0f;
            float combatRHip = 0f, combatRKnee = 0f;

            if (combatFootW > 0.001f)
            {
                float strikePhase = EvaluateMeleeStrikeProgress(attackT);
                if (_attackWeapon == WeaponType.Bow)
                {
                    combatHipYaw = -18f * combatFootW;
                    combatYDrop = -0.025f * combatFootW;
                }
                else if (_attackWeapon == WeaponType.Shuriken)
                {
                    float snap = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(attackT / 0.52f));
                    combatHipYaw = Mathf.Lerp(-14f, 18f, snap) * combatFootW;
                    combatYDrop = -0.03f * combatFootW;
                }
                else if (_comboStep == 0)
                {
                    combatHipYaw = Mathf.Lerp(14f, -22f, strikePhase) * combatFootW;
                    combatHipPitch = Mathf.Lerp(-2f, 7f, strikePhase) * combatFootW;
                    combatYDrop = -0.048f * Mathf.Sin(strikePhase * Mathf.PI * 0.85f) * combatFootW;
                    combatLHip = -16f * strikePhase * combatFootW;
                    combatLKnee = 24f * strikePhase * combatFootW;
                    combatRHip = 12f * strikePhase * combatFootW;
                    combatRKnee = 8f * strikePhase * combatFootW;
                }
                else if (_comboStep == 1)
                {
                    combatHipYaw = Mathf.Lerp(-18f, 22f, strikePhase) * combatFootW;
                    combatHipPitch = Mathf.Lerp(7f, -2f, strikePhase) * combatFootW;
                    combatYDrop = Mathf.Lerp(-0.055f, -0.015f, strikePhase) * combatFootW;
                    combatLHip = -10f * (1f - strikePhase) * combatFootW;
                    combatLKnee = 18f * (1f - strikePhase) * combatFootW;
                    combatRHip = -14f * strikePhase * combatFootW;
                    combatRKnee = 20f * strikePhase * combatFootW;
                }
                else
                {
                    float rise = attackT < 0.28f ? Mathf.Sin((attackT / 0.28f) * Mathf.PI * 0.5f) : 0f;
                    float slam = attackT >= 0.26f ? Mathf.Sin(Mathf.Clamp01((attackT - 0.26f) / 0.65f) * Mathf.PI) : 0f;
                    combatYDrop = (0.026f * rise - 0.086f * slam) * combatFootW;
                    combatHipPitch = (-6f * rise + 11f * slam) * combatFootW;
                    combatLHip = -18f * slam * combatFootW;
                    combatLKnee = 32f * slam * combatFootW;
                    combatRHip = 10f * slam * combatFootW;
                    combatRKnee = 26f * slam * combatFootW;
                }
            }

            float idleHipPitch = 2.0f + idleSway2 * 1.0f;
            float locoHipPitch = Mathf.Lerp(2.5f, 6.8f, runRatio) + accelPitch * 0.26f;
            float hipPitch = Mathf.Lerp(idleHipPitch, locoHipPitch, locoW) + combatHipPitch;

            float hipYawWave = Mathf.Cos(phaseRad);
            float hipYawAmp = Mathf.Lerp(6.0f, 9.5f, runRatio);
            float hipYaw = Mathf.Lerp(10f + idleSway * 2.8f, hipYawWave * hipYawAmp, locoW) + combatHipYaw;

            float stanceWave = Mathf.Sin((cycleU + 0.04f) * TwoPi);
            float strideHipRoll = -stanceWave * Mathf.Lerp(3.0f, 4.0f, runRatio);
            float hipRoll = Mathf.Lerp(-idleSway * 2.0f, strideHipRoll, locoW) + bankRoll * 0.45f;

            // Dash Pelvis Posture (UNTOUCHED)
            hipPitch = Mathf.Lerp(hipPitch, 15.5f, dashW);
            hipYaw = Mathf.Lerp(hipYaw, -8f, dashW);
            _currentBodyPitch = hipPitch;

            float ampScale = Mathf.Lerp(0.55f, 1.0f, Mathf.Clamp01(_smoothedSpeed / 2.2f));
            EvaluateWorldSpaceArmoredStride(cycleU, runRatio, ampScale, out float wLHip, out float sLKnee, out float wLFoot);
            EvaluateWorldSpaceArmoredStride(Mathf.Repeat(cycleU + 0.5f, 1f), runRatio, ampScale, out float wRHip, out float sRKnee, out float wRFoot);

            float standingLegLen = _thighLen + _shinLen;
            float leftDrop = _thighLen * Mathf.Cos(wLHip * Mathf.Deg2Rad) + _shinLen * Mathf.Cos((wLHip + sLKnee) * Mathf.Deg2Rad);
            float rightDrop = _thighLen * Mathf.Cos(wRHip * Mathf.Deg2Rad) + _shinLen * Mathf.Cos((wRHip + sRKnee) * Mathf.Deg2Rad);
            float exactGroundY = Mathf.Clamp(Mathf.Max(leftDrop, rightDrop) - standingLegLen, -0.115f, 0.015f);

            float doublePhase = Mathf.Repeat(cycleU * 2f, 1f);
            float loadPulse = Mathf.Exp(-Mathf.Pow((doublePhase - 0.28f) / 0.16f, 2f));
            float driveLift = Mathf.Exp(-Mathf.Pow((doublePhase - 0.72f) / 0.18f, 2f));
            float dynamicRunBounce = (driveLift * 0.024f - loadPulse * 0.016f) * runRatio;
            float heavyWalkSettle = -loadPulse * 0.010f * (1f - runRatio);

            float locoYOff = exactGroundY + dynamicRunBounce + heavyWalkSettle;
            float idleDrop = -0.032f + breath * 0.008f - Mathf.Abs(idleSway) * 0.005f;
            float yOff = Mathf.Lerp(Mathf.Lerp(idleDrop, locoYOff, locoW) + combatYDrop, -0.115f, dashW);

            float shiftAmp = Mathf.Lerp(0.028f, 0.018f, runRatio);
            float xOff = Mathf.Lerp(idleSway * 0.016f, -stanceWave * shiftAmp, locoW) * (1f - dashW * 0.75f);

            if (bodyRoot != null)
            {
                Vector3 localUp = bodyRoot.parent != null ? bodyRoot.parent.InverseTransformDirection(transform.up) : Vector3.up;
                Vector3 localRight = bodyRoot.parent != null ? bodyRoot.parent.InverseTransformDirection(transform.right) : Vector3.right;
                float rootPosT = ExpLerpFactor(Mathf.Lerp(14f, 26f, Mathf.Max(locoW, dashW)), dt);
                float rootRotT = ExpLerpFactor(Mathf.Lerp(14f, 24f, Mathf.Max(locoW, dashW)), dt);

                bodyRoot.localPosition = Vector3.Lerp(bodyRoot.localPosition, _baseBodyLocalPos + localUp * yOff + localRight * xOff, rootPosT);
                SlerpRest(bodyRoot, _restBodyRot, Quaternion.Euler(hipPitch, hipYaw, hipRoll), rootRotT);
            }

            float iLHip = -10f - idleSway * 1.6f + combatLHip - idleHipPitch * 0.5f;
            float iLKnee = 18f + idleSway * 2.0f + breath * 0.7f + combatLKnee;
            float iLFoot = -(idleHipPitch + iLHip + iLKnee);

            float iRHip = 11f + idleSway * 1.5f + combatRHip - idleHipPitch * 0.5f;
            float iRKnee = 16f - idleSway * 1.8f + breath * 0.7f + combatRKnee;
            float iRFoot = -(idleHipPitch + iRHip + iRKnee);

            float sLHipLocal = wLHip - locoHipPitch;
            float sRHipLocal = wRHip - locoHipPitch;
            float sLFootLocal = wLFoot - (wLHip + sLKnee);
            float sRFootLocal = wRFoot - (wRHip + sRKnee);

            float lh = Mathf.Lerp(iLHip, sLHipLocal, locoW);
            float lk = Mathf.Lerp(iLKnee, sLKnee, locoW);
            float lf = Mathf.Lerp(iLFoot, sLFootLocal, locoW);
            float lYaw = Mathf.Lerp(-7f, -2.5f, locoW);
            float lRoll = Mathf.Lerp(-3.2f, -2.8f, locoW);

            float rh = Mathf.Lerp(iRHip, sRHipLocal, locoW);
            float rk = Mathf.Lerp(iRKnee, sRKnee, locoW);
            float rf = Mathf.Lerp(iRFoot, sRFootLocal, locoW);
            float rYaw = Mathf.Lerp(11f, 2.5f, locoW);
            float rRoll = Mathf.Lerp(3.8f, 2.8f, locoW);

            // Dash Lunge Posture (UNTOUCHED)
            if (dashW > 0.001f)
            {
                lh = Mathf.Lerp(lh, -50f, dashW);
                lk = Mathf.Lerp(lk, 76f, dashW);
                lf = Mathf.Lerp(lf, 10f, dashW);
                lYaw = Mathf.Lerp(lYaw, -3f, dashW);

                rh = Mathf.Lerp(rh, 35f, dashW);
                rk = Mathf.Lerp(rk, 22f, dashW);
                rf = Mathf.Lerp(rf, 28f, dashW);
                rYaw = Mathf.Lerp(rYaw, 4f, dashW);
            }

            float legT = ExpLerpFactor(Mathf.Lerp(14f, 34f, Mathf.Max(locoW, dashW)), dt);
            SlerpRest(leftLegPivot, _restLeftLegRot, Quaternion.Euler(lh, lYaw, lRoll), legT);
            SlerpRest(leftKneePivot, _restLeftKneeRot, Quaternion.Euler(lk, 0f, 0f), legT);
            SlerpRest(leftFootPivot, _restLeftFootRot, Quaternion.Euler(lf, Mathf.Lerp(3f, 1.5f, locoW), Mathf.Lerp(1.5f, 1.0f, locoW)), legT);

            SlerpRest(rightLegPivot, _restRightLegRot, Quaternion.Euler(rh, rYaw, rRoll), legT);
            SlerpRest(rightKneePivot, _restRightKneeRot, Quaternion.Euler(rk, 0f, 0f), legT);
            SlerpRest(rightFootPivot, _restRightFootRot, Quaternion.Euler(rf, Mathf.Lerp(-4f, -1.5f, locoW), Mathf.Lerp(-1.5f, -1.0f, locoW)), legT);
        }

        private static void EvaluateWorldSpaceArmoredStride(
            float u,
            float runRatio,
            float ampScale,
            out float worldHipPitch,
            out float kneeBend,
            out float worldFootPitch)
        {
            float wHip = SamplePeriodicMonotoneCubic(StrideKnotU, WalkWorldHipDeg, u);
            float rHip = SamplePeriodicMonotoneCubic(StrideKnotU, RunWorldHipDeg, u);
            worldHipPitch = Mathf.Lerp(wHip, rHip, runRatio) * ampScale;

            float wKnee = SamplePeriodicMonotoneCubic(StrideKnotU, WalkKneeDeg, u);
            float rKnee = SamplePeriodicMonotoneCubic(StrideKnotU, RunKneeDeg, u);
            kneeBend = Mathf.Max(4f, Mathf.Lerp(16f, Mathf.Lerp(wKnee, rKnee, runRatio), ampScale));

            float wFoot = SamplePeriodicMonotoneCubic(StrideKnotU, WalkWorldFootDeg, u);
            float rFoot = SamplePeriodicMonotoneCubic(StrideKnotU, RunWorldFootDeg, u);
            worldFootPitch = Mathf.Lerp(wFoot, rFoot, runRatio) * ampScale;
        }

        private static float SamplePeriodicMonotoneCubic(float[] knots, float[] vals, float u)
        {
            int n = knots.Length;
            u = Mathf.Repeat(u, 1f);

            int seg = n - 1;
            for (int i = 0; i < n - 1; i++)
            {
                if (u >= knots[i] && u < knots[i + 1])
                {
                    seg = i;
                    break;
                }
            }

            int i0 = (seg - 1 + n) % n;
            int i1 = seg;
            int i2 = (seg + 1) % n;
            int i3 = (seg + 2) % n;

            float u1 = knots[i1];
            float u2 = i2 == 0 ? 1.0f : knots[i2];
            float h1 = Mathf.Max(0.0001f, u2 - u1);
            float localU = u < u1 ? (u + 1.0f - u1) : (u - u1);
            float t = Mathf.Clamp01(localU / h1);

            float h0 = Mathf.Max(0.0001f, i1 == 0 ? (1.0f - knots[n - 1]) : (knots[i1] - knots[i0]));
            float h2 = Mathf.Max(0.0001f, i2 == 0 ? (knots[1] - knots[0]) : ((i3 == 0 ? 1.0f : knots[i3]) - knots[i2]));

            float d0 = (vals[i1] - vals[i0]) / h0;
            float d1 = (vals[i2] - vals[i1]) / h1;
            float d2 = (vals[i3] - vals[i2]) / h2;

            float m1 = (d0 * d1 <= 0f) ? 0f : (2f * d0 * d1) / (d0 + d1);
            float m2 = (d1 * d2 <= 0f) ? 0f : (2f * d1 * d2) / (d1 + d2);

            m1 *= h1;
            m2 *= h1;

            float t2 = t * t;
            float t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * vals[i1]
                 + (t3 - 2f * t2 + t) * m1
                 + (-2f * t3 + 3f * t2) * vals[i2]
                 + (t3 - t2) * m2;
        }

        private void CheckFootstepDust(float moveFactor)
        {
            if (_locoBlend < 0.45f) return;
            const float TwoPi = Mathf.PI * 2f;

            int leftIdx = Mathf.FloorToInt((_walkCycle - 0.25f) / TwoPi);
            if (leftIdx != _lastLeftStepIdx)
            {
                _lastLeftStepIdx = leftIdx;
                Vector3 p = leftFootPivot != null ? leftFootPivot.position : transform.position;
                CombatVFX.SpawnSandDustCloud(new Vector3(p.x, transform.position.y + 0.03f, p.z), Mathf.Lerp(0.18f, 0.38f, _runRatio) * Mathf.Clamp01(moveFactor + 0.25f));
            }

            int rightIdx = Mathf.FloorToInt((_walkCycle - (Mathf.PI + 0.25f)) / TwoPi);
            if (rightIdx != _lastRightStepIdx)
            {
                _lastRightStepIdx = rightIdx;
                Vector3 p = rightFootPivot != null ? rightFootPivot.position : transform.position;
                CombatVFX.SpawnSandDustCloud(new Vector3(p.x, transform.position.y + 0.03f, p.z), Mathf.Lerp(0.18f, 0.38f, _runRatio) * Mathf.Clamp01(moveFactor + 0.25f));
            }
        }

        private void UpdateHeadAndNeckLookAt(float moveFactor, float breath, float dt)
        {
            float targetYaw = 0f;
            float targetPitch = 0f;

            if (_isPlayer)
            {
                Transform lockT = ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.LockedTarget : null;
                if (lockT != null)
                {
                    Vector3 toTarget = (lockT.position + Vector3.up * 1.45f) - (transform.position + Vector3.up * 1.65f);
                    Vector3 localDir = transform.InverseTransformDirection(toTarget.normalized);
                    targetYaw = Mathf.Clamp(Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg, -45f, 45f);
                    targetPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(localDir.y, -1f, 1f)) * Mathf.Rad2Deg, -24f, 24f);
                }
                else if (Camera.main != null)
                {
                    Vector3 camFwd = transform.InverseTransformDirection(Camera.main.transform.forward);
                    if (camFwd.z > -0.15f)
                    {
                        targetYaw = Mathf.Clamp(Mathf.Atan2(camFwd.x, Mathf.Max(0.25f, camFwd.z)) * Mathf.Rad2Deg * 0.72f, -42f, 42f);
                        targetPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(camFwd.y, -1f, 1f)) * Mathf.Rad2Deg * 0.68f, -26f, 24f);
                    }
                }
            }
            else
            {
                if (HunterController.Instance != null)
                {
                    Vector3 toPlayer = (HunterController.Instance.transform.position + Vector3.up * 1.4f) - (transform.position + Vector3.up * 1.75f);
                    if (toPlayer.sqrMagnitude < 26f * 26f)
                    {
                        Vector3 localDir = transform.InverseTransformDirection(toPlayer.normalized);
                        if (localDir.z > 0f)
                        {
                            targetYaw = Mathf.Clamp(Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg, -42f, 42f);
                            targetPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(localDir.y, -1f, 1f)) * Mathf.Rad2Deg, -20f, 22f);
                        }
                    }
                }
            }

            float leanCounterPitch = -(_currentBodyPitch + _currentTorsoLean) * 0.58f * _locoBlend * (1f - _dashBlendWeight);
            targetYaw = Mathf.Clamp(targetYaw + _smoothedTurnRate * 0.045f * _locoBlend, -46f, 46f);
            targetPitch += leanCounterPitch + breath * 1.0f * (1f - _locoBlend * 0.5f) - _dashBlendWeight * 16f;

            _smoothedHeadLook = Vector2.Lerp(_smoothedHeadLook, new Vector2(targetYaw, targetPitch), ExpLerpFactor(10f, dt));

            float headT = ExpLerpFactor(16f, dt);
            SlerpRest(neckPivot, _restNeckRot, Quaternion.Euler(_smoothedHeadLook.y * 0.36f, _smoothedHeadLook.x * 0.36f, 0f), headT);
            SlerpRest(headPivot, _restHeadRot, Quaternion.Euler(_smoothedHeadLook.y * 0.64f, _smoothedHeadLook.x * 0.64f, -_smoothedHeadLook.x * 0.08f), headT);
        }

        private void AnimateLivingUpperBody(
            float moveFactor,
            bool isDashing,
            float breath,
            float idleSway,
            float bankRoll,
            float accelPitch,
            float dt)
        {
            const float TwoPi = Mathf.PI * 2f;
            float cycleU = Mathf.Repeat(_walkCycle / TwoPi, 1f);
            float phaseRad = cycleU * TwoPi;

            // +1 when Left leg is forward (Left arm swings BACKWARD, Right arm swings FORWARD)
            // -1 when Left leg is backward (Left arm swings FORWARD, Right arm swings BACKWARD)
            float armSwingWave = Mathf.Cos(phaseRad - 0.16f);
            float counterWave = Mathf.Cos(phaseRad - 0.28f);
            float doublePhase = Mathf.Repeat(cycleU * 2f, 1f);
            float impactSettle = Mathf.Exp(-Mathf.Pow((doublePhase - 0.32f) / 0.18f, 2f)) * 2f - 0.6f;

            float locoW = _locoBlend;
            float runRatio = _runRatio;
            float dashW = _dashBlendWeight;

            float spineYaw = Mathf.Lerp(-4f - idleSway * 1.6f, -counterWave * Mathf.Lerp(5.0f, 7.6f, runRatio), locoW);
            float chestYaw = Mathf.Lerp(-4f - idleSway * 1.4f, -counterWave * Mathf.Lerp(6.0f, 9.2f, runRatio), locoW);

            float baseSpineLean = Mathf.Lerp(2.8f, 7.4f, runRatio) + impactSettle * Mathf.Lerp(0.9f, 1.8f, runRatio);
            float baseChestLean = Mathf.Lerp(3.2f, 8.8f, runRatio) + impactSettle * Mathf.Lerp(1.2f, 2.4f, runRatio);
            float spinePitch = Mathf.Lerp(1.8f - breath * 0.9f, baseSpineLean + accelPitch * 0.30f, locoW);
            float chestPitch = Mathf.Lerp(1.4f - breath * 1.7f, baseChestLean + accelPitch * 0.38f, locoW);

            // Dash Upper-Body Blitz Posture (UNTOUCHED)
            spinePitch = Mathf.Lerp(spinePitch, 18.5f, dashW);
            chestPitch = Mathf.Lerp(chestPitch, 22.0f, dashW);
            spineYaw = Mathf.Lerp(spineYaw, -10f, dashW);
            chestYaw = Mathf.Lerp(chestYaw, -12f, dashW);
            _currentTorsoLean = spinePitch + chestPitch;

            float stanceWave = Mathf.Sin((cycleU + 0.04f) * TwoPi);
            float lateralBalance = stanceWave * Mathf.Lerp(1.8f, 2.6f, runRatio);
            float chestRoll = Mathf.Lerp(idleSway * 1.5f, lateralBalance, locoW) + bankRoll * 0.45f;

            float torsoT = ExpLerpFactor(Mathf.Lerp(14f, 24f, Mathf.Max(locoW * 0.5f, dashW)), dt);
            SlerpRest(spinePivot, _restSpineRot, Quaternion.Euler(spinePitch, spineYaw, chestRoll * 0.45f), torsoT);
            SlerpRest(chestPivot, _restChestRot, Quaternion.Euler(chestPitch, chestYaw, chestRoll * 0.55f), torsoT);

            float pauldronSettle = -impactSettle * Mathf.Lerp(1.2f, 2.4f, runRatio) * locoW;
            float clavRise = breath * 2.2f * (1f - locoW * 0.45f) + locoW * 1.2f + pauldronSettle + dashW * 3.0f;
            float clavT = ExpLerpFactor(14f, dt);
            SlerpRest(leftClaviclePivot, _restLeftClavRot, Quaternion.Euler(0f, 0f, -clavRise), clavT);
            SlerpRest(rightClaviclePivot, _restRightClavRot, Quaternion.Euler(0f, 0f, clavRise), clavT);

            float armT = ExpLerpFactor(Mathf.Lerp(16f, 26f, Mathf.Max(locoW * 0.5f, dashW)), dt);

            if (_attackWeapon == WeaponType.Bow && bowVisual != null && bowVisual.activeSelf)
            {
                float bowSwing = armSwingWave * Mathf.Lerp(6f, 11f, runRatio) * locoW * (1f - dashW * 0.7f);
                SlerpRest(leftArmPivot, _restLeftArmRot, Quaternion.Euler(-48f + bowSwing + dashW * 22f, 6f, -18f), armT);
                SlerpRest(leftElbowPivot, _restLeftElbowRot, Quaternion.Euler(-28f - dashW * 14f, 0f, 0f), armT);
                SlerpRest(leftHandPivot, _restLeftHandRot, Quaternion.identity, armT);
                SlerpRest(rightArmPivot, _restRightArmRot, Quaternion.Euler(-26f - bowSwing * 1.1f + dashW * 20f, -10f, 16f), armT);
                SlerpRest(rightElbowPivot, _restRightElbowRot, Quaternion.Euler(-52f, 0f, 0f), armT);
                SlerpRest(rightHandPivot, _restRightHandRot, Quaternion.identity, armT);
                return;
            }

            if (_attackWeapon == WeaponType.Shuriken && shurikenVisual != null && shurikenVisual.activeSelf)
            {
                float pump = armSwingWave * Mathf.Lerp(16f, 28f, runRatio) * locoW * (1f - dashW * 0.7f);
                SlerpRest(leftArmPivot, _restLeftArmRot, Quaternion.Euler(-12f + pump + dashW * 34f, -6f, -16f - dashW * 4f), armT);
                SlerpRest(leftElbowPivot, _restLeftElbowRot, Quaternion.Euler(-34f - runRatio * 14f + dashW * 8f, 0f, 0f), armT);
                SlerpRest(leftHandPivot, _restLeftHandRot, Quaternion.identity, armT);
                SlerpRest(rightArmPivot, _restRightArmRot, Quaternion.Euler(-24f - pump + dashW * 26f, -8f, 16f + dashW * 6f), armT);
                SlerpRest(rightElbowPivot, _restRightElbowRot, Quaternion.Euler(-52f - runRatio * 12f + dashW * 14f, 0f, 0f), armT);
                SlerpRest(rightHandPivot, _restRightHandRot, Quaternion.identity, armT);
                return;
            }

            // =========================================================================
            // RIGHT ARM: One-Handed Heavy Knight Weapon Carry (cleanly on the right side)
            // =========================================================================
            float weaponWeightDip = impactSettle * Mathf.Lerp(1.6f, 3.4f, runRatio) * locoW * (1f - dashW * 0.5f);
            float weaponBreathSettle = Mathf.Sin(_idleTime * 1.95f - 0.45f) * 1.3f * (1f - locoW * 0.5f);
            float rightArmSwing = -armSwingWave * Mathf.Lerp(9f, 17f, runRatio) * locoW * (1f - dashW * 0.7f);

            float idleRArmPitch = -14f - weaponBreathSettle;
            float locoRArmPitch = Mathf.Lerp(-13f, -20f, runRatio) + rightArmSwing + weaponWeightDip * 0.55f;
            float rArmPitch = Mathf.Lerp(Mathf.Lerp(idleRArmPitch, locoRArmPitch, locoW), 16f, dashW);
            float rArmYaw = Mathf.Lerp(Mathf.Lerp(2f + idleSway * 1.0f, 6f, locoW), 10f, dashW);
            float rArmRoll = Mathf.Lerp(Mathf.Lerp(15f, 19f, locoW), 22f, dashW);

            float idleRElbPitch = -32f - weaponBreathSettle * 0.7f;
            float locoRElbPitch = Mathf.Lerp(-32f, -48f, runRatio) - Mathf.Max(0f, armSwingWave) * Mathf.Lerp(4f, 10f, runRatio) + weaponWeightDip;
            float rElbPitch = Mathf.Lerp(Mathf.Lerp(idleRElbPitch, locoRElbPitch, locoW), -32f, dashW);

            SlerpRest(rightArmPivot, _restRightArmRot, Quaternion.Euler(rArmPitch, rArmYaw, rArmRoll), armT);
            SlerpRest(rightElbowPivot, _restRightElbowRot, Quaternion.Euler(rElbPitch, -4f, 6f), armT);
            SlerpRest(rightHandPivot, _restRightHandRot, Quaternion.Euler(-8f + weaponWeightDip * 0.4f, -4f, Mathf.Lerp(-10f, -14f, dashW)), armT);

            // =========================================================================
            // LEFT ARM: Completely Free Alongside the Body (ZERO chest clipping!)
            // =========================================================================
            // Idle: relaxed heavy-gauntlet hang beside the hip
            float idleLArmPitch = 2f + breath * 1.1f;
            float idleLArmYaw = -5f;
            float idleLArmRoll = -13f - breath * 0.9f;
            float idleLElbPitch = -17f - breath * 1.4f;

            // Walk & Run: natural contralateral arm swing cleanly outside the armored flank
            float leftSwingAmp = Mathf.Lerp(18f, 32f, runRatio);
            float leftBasePitch = Mathf.Lerp(-2f, -6f, runRatio);
            float locoLArmPitch = leftBasePitch + armSwingWave * leftSwingAmp;
            float locoLArmYaw = Mathf.Lerp(-5f, -8f, runRatio);
            float locoLArmRoll = Mathf.Lerp(-15f, -19f, runRatio);

            // Elbow bends naturally on forward swing (-armSwingWave > 0) and relaxes slightly on back swing
            float forwardSwing01 = Mathf.Max(0f, -armSwingWave);
            float locoLElbPitch = Mathf.Lerp(-22f, -46f, runRatio) - forwardSwing01 * Mathf.Lerp(18f, 26f, runRatio);

            // Dash: swept cleanly back & outward alongside hip for aerodynamic blitz silhouette
            float lArmPitch = Mathf.Lerp(Mathf.Lerp(idleLArmPitch, locoLArmPitch, locoW), 30f, dashW);
            float lArmYaw = Mathf.Lerp(Mathf.Lerp(idleLArmYaw, locoLArmYaw, locoW), -10f, dashW);
            float lArmRoll = Mathf.Lerp(Mathf.Lerp(idleLArmRoll, locoLArmRoll, locoW), -20f, dashW);
            float lElbPitch = Mathf.Lerp(Mathf.Lerp(idleLElbPitch, locoLElbPitch, locoW), -28f, dashW);

            SlerpRest(leftArmPivot, _restLeftArmRot, Quaternion.Euler(lArmPitch, lArmYaw, lArmRoll), armT);
            SlerpRest(leftElbowPivot, _restLeftElbowRot, Quaternion.Euler(lElbPitch, 0f, 0f), armT);
            SlerpRest(leftHandPivot, _restLeftHandRot, Quaternion.Euler(0f, 0f, -4f), armT);
        }

        private void AnimateGuardStance(float breath, float dt)
        {
            float t = ExpLerpFactor(17f, dt);
            SlerpRest(spinePivot, _restSpineRot, Quaternion.Euler(5f, -12f, 0f), t);
            SlerpRest(chestPivot, _restChestRot, Quaternion.Euler(6f - breath * 1.2f, -14f, 0f), t);

            // Right arm braces weapon high to block; left arm holds balanced guard clear of the chest
            SlerpRest(rightArmPivot, _restRightArmRot, Quaternion.Euler(-62f, -24f, 24f), t);
            SlerpRest(rightElbowPivot, _restRightElbowRot, Quaternion.Euler(-74f, -16f, 16f), t);
            SlerpRest(rightHandPivot, _restRightHandRot, Quaternion.Euler(-8f, -12f, -40f), t);

            SlerpRest(leftArmPivot, _restLeftArmRot, Quaternion.Euler(-22f, -10f, -22f), t);
            SlerpRest(leftElbowPivot, _restLeftElbowRot, Quaternion.Euler(-52f, 0f, 0f), t);
            SlerpRest(leftHandPivot, _restLeftHandRot, Quaternion.identity, t);
        }

        private static float EvaluateMeleeStrikeProgress(float t)
        {
            float strikeCurve;
            if (t < 0.24f)
            {
                strikeCurve = -Mathf.Sin((t / 0.24f) * Mathf.PI * 0.5f) * 0.28f;
            }
            else if (t < 0.52f)
            {
                float st = (t - 0.24f) / 0.28f;
                float whip = st * st * (3f - 2f * st);
                strikeCurve = Mathf.Lerp(-0.28f, 1.08f, whip);
            }
            else if (t < 0.68f)
            {
                float st = (t - 0.52f) / 0.16f;
                strikeCurve = Mathf.Lerp(1.08f, 0.96f, Mathf.SmoothStep(0f, 1f, st));
            }
            else
            {
                float ft = (t - 0.68f) / 0.32f;
                strikeCurve = Mathf.Lerp(0.96f, 0.76f, Mathf.SmoothStep(0f, 1f, ft));
            }
            return Mathf.Clamp01((strikeCurve + 0.28f) / 1.36f);
        }

        private void AnimateWeightyAttack(float t, float attackEnv, float dt, ref bool wantTwoHandIk)
        {
            if (_attackWeapon == WeaponType.Bow)
            {
                wantTwoHandIk = false;
                BlendOverCurrent(spinePivot, _restSpineRot, Quaternion.Euler(3f, -22f, 0f), attackEnv);
                BlendOverCurrent(chestPivot, _restChestRot, Quaternion.Euler(3f, -24f, 0f), attackEnv);
                BlendOverCurrent(leftArmPivot, _restLeftArmRot, Quaternion.Euler(-88f, 36f, 0f), attackEnv);
                BlendOverCurrent(leftElbowPivot, _restLeftElbowRot, Quaternion.Euler(-6f, 0f, 0f), attackEnv);
                float pull = t < 0.45f
                    ? Mathf.Lerp(-45f, -96f, Mathf.SmoothStep(0f, 1f, t / 0.45f))
                    : Mathf.Lerp(-96f, -64f, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f));
                BlendOverCurrent(rightArmPivot, _restRightArmRot, Quaternion.Euler(pull, -18f, 22f), attackEnv);
                BlendOverCurrent(rightElbowPivot, _restRightElbowRot, Quaternion.Euler(-98f, 0f, 0f), attackEnv);
                return;
            }

            if (_attackWeapon == WeaponType.Shuriken)
            {
                wantTwoHandIk = false;
                float snap = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.52f));
                BlendOverCurrent(spinePivot, _restSpineRot, Quaternion.Euler(6f, Mathf.Lerp(-24f, 22f, snap), 0f), attackEnv);
                BlendOverCurrent(chestPivot, _restChestRot, Quaternion.Euler(8f, Mathf.Lerp(-28f, 28f, snap), 0f), attackEnv);
                BlendOverCurrent(rightArmPivot, _restRightArmRot, Quaternion.Euler(Mathf.Lerp(-96f, -46f, snap), Mathf.Lerp(48f, -44f, snap), 24f), attackEnv);
                BlendOverCurrent(rightElbowPivot, _restRightElbowRot, Quaternion.Euler(Mathf.Lerp(-82f, -10f, snap), 0f, 0f), attackEnv);
                return;
            }

            bool inStrikeWindow = t >= 0.22f && t <= 0.62f;
            if (weaponSwingTrail != null) weaponSwingTrail.emitting = inStrikeWindow;

            if (!_attackWhipFired && t >= 0.24f)
            {
                _attackWhipFired = true;
                if (clothPhysics != null)
                {
                    float yawKick = _comboStep == 0 ? -38f : (_comboStep == 1 ? 38f : 0f);
                    float pitchKick = _comboStep == 2 ? 30f : 20f;
                    clothPhysics.AddAttackWhipImpulse(pitchKick, yawKick);
                }
            }

            float u = EvaluateMeleeStrikeProgress(t);
            float uChest = Mathf.Clamp01(u * 1.04f - 0.02f);

            if (_comboStep == 0)
            {
                BlendOverCurrent(spinePivot, _restSpineRot, Quaternion.Euler(Mathf.Lerp(-7f, 13f, u), Mathf.Lerp(26f, -32f, u), Mathf.Lerp(-4f, 7f, u)), attackEnv);
                BlendOverCurrent(chestPivot, _restChestRot, Quaternion.Euler(Mathf.Lerp(-9f, 16f, uChest), Mathf.Lerp(32f, -40f, uChest), Mathf.Lerp(-5f, 9f, uChest)), attackEnv);
                BlendOverCurrent(rightClaviclePivot, _restRightClavRot, Quaternion.Euler(0f, Mathf.Lerp(15f, -19f, u), Mathf.Lerp(13f, -5f, u)), attackEnv);
                BlendOverCurrent(rightArmPivot, _restRightArmRot, Quaternion.Euler(Mathf.Lerp(-124f, -24f, u), Mathf.Lerp(44f, -58f, u), Mathf.Lerp(35f, -20f, u)), attackEnv);
                BlendOverCurrent(rightElbowPivot, _restRightElbowRot, Quaternion.Euler(Mathf.Lerp(-70f, -18f, u), -12f, 10f), attackEnv);
                BlendOverCurrent(rightHandPivot, _restRightHandRot, Quaternion.Euler(Mathf.Lerp(-20f, 24f, u), -10f, Mathf.Lerp(-24f, -36f, u)), attackEnv);

                if (!wantTwoHandIk)
                {
                    // Natural free-arm martial counter-balance outside torso
                    BlendOverCurrent(leftArmPivot, _restLeftArmRot, Quaternion.Euler(Mathf.Lerp(-24f, 24f, u), -12f, -22f), attackEnv);
                    BlendOverCurrent(leftElbowPivot, _restLeftElbowRot, Quaternion.Euler(Mathf.Lerp(-48f, -28f, u), 0f, 0f), attackEnv);
                }
            }
            else if (_comboStep == 1)
            {
                BlendOverCurrent(spinePivot, _restSpineRot, Quaternion.Euler(Mathf.Lerp(15f, -5f, u), Mathf.Lerp(-30f, 30f, u), Mathf.Lerp(7f, -7f, u)), attackEnv);
                BlendOverCurrent(chestPivot, _restChestRot, Quaternion.Euler(Mathf.Lerp(17f, -7f, uChest), Mathf.Lerp(-36f, 36f, uChest), Mathf.Lerp(9f, -9f, uChest)), attackEnv);
                BlendOverCurrent(rightClaviclePivot, _restRightClavRot, Quaternion.Euler(0f, Mathf.Lerp(-19f, 17f, u), Mathf.Lerp(-5f, 13f, u)), attackEnv);
                BlendOverCurrent(rightArmPivot, _restRightArmRot, Quaternion.Euler(Mathf.Lerp(-42f, -86f, u), Mathf.Lerp(-64f, 50f, u), Mathf.Lerp(-28f, 35f, u)), attackEnv);
                BlendOverCurrent(rightElbowPivot, _restRightElbowRot, Quaternion.Euler(Mathf.Lerp(-56f, -16f, u), 0f, 0f), attackEnv);
                BlendOverCurrent(rightHandPivot, _restRightHandRot, Quaternion.Euler(Mathf.Lerp(18f, -14f, u), 8f, Mathf.Lerp(-42f, -16f, u)), attackEnv);

                if (!wantTwoHandIk)
                {
                    BlendOverCurrent(leftArmPivot, _restLeftArmRot, Quaternion.Euler(Mathf.Lerp(20f, -22f, u), -12f, -24f), attackEnv);
                    BlendOverCurrent(leftElbowPivot, _restLeftElbowRot, Quaternion.Euler(Mathf.Lerp(-26f, -46f, u), 0f, 0f), attackEnv);
                }
            }
            else
            {
                BlendOverCurrent(spinePivot, _restSpineRot, Quaternion.Euler(Mathf.Lerp(-16f, 22f, u), 0f, 0f), attackEnv);
                BlendOverCurrent(chestPivot, _restChestRot, Quaternion.Euler(Mathf.Lerp(-20f, 26f, uChest), 0f, 0f), attackEnv);
                BlendOverCurrent(rightClaviclePivot, _restRightClavRot, Quaternion.Euler(0f, 0f, Mathf.Lerp(20f, -5f, u)), attackEnv);
                BlendOverCurrent(rightArmPivot, _restRightArmRot, Quaternion.Euler(Mathf.Lerp(-158f, -10f, u), Mathf.Lerp(-10f, -14f, u), Mathf.Lerp(8f, 10f, u)), attackEnv);
                BlendOverCurrent(rightElbowPivot, _restRightElbowRot, Quaternion.Euler(Mathf.Lerp(-58f, -12f, u), -10f, 8f), attackEnv);
                BlendOverCurrent(rightHandPivot, _restRightHandRot, Quaternion.Euler(Mathf.Lerp(-26f, 30f, u), 0f, -24f), attackEnv);

                if (!wantTwoHandIk)
                {
                    BlendOverCurrent(leftArmPivot, _restLeftArmRot, Quaternion.Euler(Mathf.Lerp(-34f, 28f, u), -12f, -24f), attackEnv);
                    BlendOverCurrent(leftElbowPivot, _restLeftElbowRot, Quaternion.Euler(Mathf.Lerp(-44f, -26f, u), 0f, 0f), attackEnv);
                }
            }
        }

        private void ApplyTwoHandedLeftArmIK(float dt, bool wantIk)
        {
            bool canSolve = useTwoHandedWeaponIK && twoHandLeftGripTarget != null && leftArmPivot != null && leftElbowPivot != null && leftHandPivot != null;
            float targetW = (wantIk && canSolve) ? 1f : 0f;
            _leftIkWeight = Mathf.MoveTowards(_leftIkWeight, targetW, 6.5f * dt);
            if (_leftIkWeight <= 0.001f || !canSolve) return;

            if (leftClaviclePivot != null)
            {
                Vector3 sPre = transform.InverseTransformPoint(leftArmPivot.position);
                Vector3 tPre = transform.InverseTransformPoint(twoHandLeftGripTarget.position);
                Vector3 reachDir = (tPre - sPre).normalized;
                float protractYaw = Mathf.Clamp(reachDir.x * 12f, -3f, 10f);
                float liftRoll = -Mathf.Max(0f, reachDir.y * 8f);
                Quaternion clavTarget = _restLeftClavRot * Quaternion.Euler(0f, protractYaw, liftRoll);
                leftClaviclePivot.localRotation = Quaternion.Slerp(leftClaviclePivot.localRotation, clavTarget, _leftIkWeight * 0.65f);
            }

            Vector3 sWorld = leftArmPivot.position;
            Vector3 tWorld = twoHandLeftGripTarget.position;
            Vector3 stWorld = tWorld - sWorld;

            float l1 = _leftUpperArmLen;
            float l2 = _leftLowerArmLen;
            float minReach = Mathf.Abs(l1 - l2) + 0.03f;
            float maxReach = (l1 + l2) * 0.985f;
            float dist = stWorld.magnitude;
            if (dist < 0.001f) return;

            Vector3 dirST = stWorld / dist;
            float clampedD = Mathf.Clamp(dist, minReach, maxReach);

            float cosAlpha = Mathf.Clamp((l1 * l1 + clampedD * clampedD - l2 * l2) / (2f * l1 * clampedD), -1f, 1f);
            float alpha = Mathf.Acos(cosAlpha);

            Vector3 poleWorldHint = transform.TransformDirection(new Vector3(-0.92f, -0.25f, -0.30f));
            Vector3 polePerp = Vector3.ProjectOnPlane(poleWorldHint, dirST);
            if (polePerp.sqrMagnitude < 0.001f) polePerp = Vector3.ProjectOnPlane(-transform.right, dirST);
            polePerp.Normalize();

            Vector3 uWorldDir = (dirST * Mathf.Cos(alpha) + polePerp * Mathf.Sin(alpha)).normalized;
            Vector3 bendForwardWorld = (dirST * Mathf.Sin(alpha) - polePerp * Mathf.Cos(alpha)).normalized;
            Vector3 elbowWorld = sWorld + uWorldDir * l1;
            Vector3 fWorldDir = (sWorld + dirST * clampedD - elbowWorld).normalized;

            Quaternion parentWorldRot = leftArmPivot.parent != null ? leftArmPivot.parent.rotation : transform.rotation;
            Quaternion restUpperWorldRot = parentWorldRot * _restLeftArmRot;
            Quaternion invRestUpper = Quaternion.Inverse(restUpperWorldRot);

            Vector3 uInRest = (invRestUpper * uWorldDir).normalized;
            Vector3 bendFwdInRest = (invRestUpper * bendForwardWorld).normalized;

            Quaternion upperDelta = Quaternion.LookRotation(bendFwdInRest, -uInRest);
            Quaternion ikUpper = _restLeftArmRot * upperDelta;

            Quaternion armWorldRot = restUpperWorldRot * upperDelta;
            Quaternion restLowerWorldRot = armWorldRot * _restLeftElbowRot;
            Vector3 fInLowerRest = (Quaternion.Inverse(restLowerWorldRot) * fWorldDir).normalized;
            float elbowBendDeg = Mathf.Clamp(Mathf.Atan2(fInLowerRest.z, -fInLowerRest.y) * Mathf.Rad2Deg, 2f, 142f);
            Quaternion ikLower = _restLeftElbowRot * Quaternion.Euler(-elbowBendDeg, 0f, 0f);

            leftArmPivot.localRotation = Quaternion.Slerp(leftArmPivot.localRotation, ikUpper, _leftIkWeight);
            leftElbowPivot.localRotation = Quaternion.Slerp(leftElbowPivot.localRotation, ikLower, _leftIkWeight);
            leftHandPivot.localRotation = Quaternion.Slerp(leftHandPivot.localRotation, _restLeftHandRot, _leftIkWeight);
        }

        private void AnimateQuadruped(float sinW, float cosW, float moveFactor, float dt)
        {
            if (bodyRoot != null)
            {
                float bob = moveFactor > 0.05f ? Mathf.Abs(cosW) * 0.05f * moveFactor : Mathf.Sin(_walkCycle) * 0.015f;
                bodyRoot.localPosition = _baseBodyLocalPos + Vector3.up * bob;
            }

            float activeFactor = Mathf.Max(moveFactor, _attackTimer > 0f ? 0.85f : 0f);
            if (_attackTimer > 0f) _attackTimer -= dt;
            float angle = sinW * 36f * activeFactor;

            SetRest(leftArmPivot, _restLeftArmRot, Quaternion.Euler(angle, 0f, 0f));
            SetRest(rightArmPivot, _restRightArmRot, Quaternion.Euler(-angle, 0f, 0f));
            SetRest(leftLegPivot, _restLeftLegRot, Quaternion.Euler(-angle, 0f, 0f));
            SetRest(rightLegPivot, _restRightLegRot, Quaternion.Euler(angle, 0f, 0f));
            SetRest(capeOrTailPivot, _restCapeRot, Quaternion.Euler(22f + Mathf.Sin(_walkCycle * 2f) * 12f, Mathf.Cos(_walkCycle) * 14f, 0f));
        }

        private void EnsureBoneMapInitialized()
        {
            if (_whirlwindBoneMap == null)
            {
                _whirlwindBoneMap = new Dictionary<string, (Transform pivot, Quaternion rest)>
                {
                    { "Hips", (bodyRoot, _restBodyRot) },
                    { "Spine", (spinePivot, _restSpineRot) },
                    { "Chest", (chestPivot, _restChestRot) },
                    { "Neck", (neckPivot, _restNeckRot) },
                    { "Head", (headPivot, _restHeadRot) },
                    { "LeftShoulder", (leftClaviclePivot, _restLeftClavRot) },
                    { "LeftUpperArm", (leftArmPivot, _restLeftArmRot) },
                    { "LeftLowerArm", (leftElbowPivot, _restLeftElbowRot) },
                    { "LeftHand", (leftHandPivot, _restLeftHandRot) },
                    { "RightShoulder", (rightClaviclePivot, _restRightClavRot) },
                    { "RightUpperArm", (rightArmPivot, _restRightArmRot) },
                    { "RightLowerArm", (rightElbowPivot, _restRightElbowRot) },
                    { "RightHand", (rightHandPivot, _restRightHandRot) },
                    { "LeftUpperLeg", (leftLegPivot, _restLeftLegRot) },
                    { "LeftLowerLeg", (leftKneePivot, _restLeftKneeRot) },
                    { "LeftFoot", (leftFootPivot, _restLeftFootRot) },
                    { "RightUpperLeg", (rightLegPivot, _restRightLegRot) },
                    { "RightLowerLeg", (rightKneePivot, _restRightKneeRot) },
                    { "RightFoot", (rightFootPivot, _restRightFootRot) },
                };
            }
        }

        private void EnsureWhirlwindClipLoaded()
        {
            if (!_whirlwindLoadAttempted)
            {
                _whirlwindLoadAttempted = true;
                TextAsset ta = Resources.Load<TextAsset>("KnightWhirlwindClip");
                if (ta != null)
                {
                    _cachedWhirlwindClip = JsonUtility.FromJson<WhirlwindClipJson>(ta.text);
                }
            }
            EnsureBoneMapInitialized();
        }

        private void EnsureLeapSlamClipLoaded()
        {
            if (!_leapSlamLoadAttempted)
            {
                _leapSlamLoadAttempted = true;
                TextAsset ta = Resources.Load<TextAsset>("KnightLeapSlamClip");
                if (ta != null)
                {
                    _cachedLeapSlamClip = JsonUtility.FromJson<WhirlwindClipJson>(ta.text);
                }
            }
            EnsureBoneMapInitialized();
        }

        private static Quaternion ShortestPathQuat(Quaternion reference, Quaternion candidate)
        {
            return Quaternion.Dot(reference, candidate) < 0f
                ? new Quaternion(-candidate.x, -candidate.y, -candidate.z, -candidate.w)
                : candidate;
        }

        private void ApplySampledBlenderClipPose(WhirlwindClipJson clip, float normalizedT, float blendWeight)
        {
            if (clip == null || clip.frameCount < 2) return;

            float fIdx = Mathf.Clamp(normalizedT * (clip.frameCount - 1), 0f, clip.frameCount - 1);
            int i0 = Mathf.FloorToInt(fIdx);
            int i1 = Mathf.Min(i0 + 1, clip.frameCount - 1);
            float frac = fIdx - i0;

            if (bodyRoot != null && clip.hipsOffsets != null && clip.hipsOffsets.Length > i1)
            {
                JsonVec3 o0 = clip.hipsOffsets[i0];
                JsonVec3 o1 = clip.hipsOffsets[i1];
                Vector3 off = Vector3.Lerp(new Vector3(o0.x, o0.y, o0.z), new Vector3(o1.x, o1.y, o1.z), frac);
                Vector3 localOff = bodyRoot.parent != null ? bodyRoot.parent.InverseTransformDirection(transform.TransformDirection(off)) : off;
                bodyRoot.localPosition = Vector3.Lerp(bodyRoot.localPosition, _baseBodyLocalPos + localOff, blendWeight);
            }

            if (clip.tracks == null) return;
            for (int t = 0; t < clip.tracks.Length; t++)
            {
                WhirlwindTrackJson tr = clip.tracks[t];
                if (tr == null || tr.rotations == null || tr.rotations.Length <= i1) continue;
                if (!_whirlwindBoneMap.TryGetValue(tr.bone, out var entry) || entry.pivot == null) continue;

                JsonQuat r0 = tr.rotations[i0];
                JsonQuat r1 = tr.rotations[i1];
                Quaternion q0 = new Quaternion(r0.x, r0.y, r0.z, r0.w);
                Quaternion q1 = ShortestPathQuat(q0, new Quaternion(r1.x, r1.y, r1.z, r1.w));
                Quaternion delta = Quaternion.Slerp(q0, q1, frac);
                Quaternion targetLocal = ShortestPathQuat(entry.pivot.localRotation, entry.rest * delta);
                entry.pivot.localRotation = Quaternion.Slerp(entry.pivot.localRotation, targetLocal, blendWeight);
            }
        }

        private void ApplyWhirlwindClipPose(float normalizedT, float blendWeight)
        {
            EnsureWhirlwindClipLoaded();
            if (_cachedWhirlwindClip == null || _cachedWhirlwindClip.frameCount < 2)
            {
                SlerpRest(bodyRoot, _restBodyRot, Quaternion.Euler(10f, normalizedT * 720f, 0f), blendWeight);
                return;
            }
            ApplySampledBlenderClipPose(_cachedWhirlwindClip, normalizedT, blendWeight);
        }

        private void ApplyLeapSlamClipPose(float normalizedT, float blendWeight)
        {
            EnsureLeapSlamClipLoaded();
            if (_cachedLeapSlamClip == null || _cachedLeapSlamClip.frameCount < 2)
            {
                float slamPitch = normalizedT < 0.56f ? Mathf.Lerp(12f, -18f, normalizedT / 0.56f) : Mathf.Lerp(-18f, 22f, (normalizedT - 0.56f) / 0.44f);
                SlerpRest(bodyRoot, _restBodyRot, Quaternion.Euler(slamPitch, 0f, 0f), blendWeight);
                return;
            }
            ApplySampledBlenderClipPose(_cachedLeapSlamClip, normalizedT, blendWeight);
        }
    }
}