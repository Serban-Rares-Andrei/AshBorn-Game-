using UnityEngine;

namespace SoloLeveling.Visuals
{
    /// <summary>
    /// Real-time damped spring-chain cloth & feather-plume physics solver.
    /// Drives the 4-bone Cape chain (Cape_01..04) and 2-bone Helmet Plume chain (Plume_01..02)
    /// in response to running velocity, acceleration bursts, jumps/falls, turning centrifugal whip,
    /// heavy weapon swings, and continuous traveling medieval breeze ripples.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class DynamicClothChainPhysics : MonoBehaviour
    {
        [Header("Wrapped Unity-Space Cloth & Plume Pivots")]
        public Transform[] capePivots;
        public Transform[] plumePivots;

        [SerializeField, HideInInspector] private Quaternion[] _capeRestRots;
        [SerializeField, HideInInspector] private Quaternion[] _plumeRestRots;
        [SerializeField, HideInInspector] private bool _restCaptured;

        private Vector3 _prevPos;
        private Vector3 _prevVel;
        private float _prevYaw;
        private float _windSeed;

        // Per-link damped spring states (Degrees in Unity character space: X=Pitch/Billow, Y=Twist, Z=SideSway)
        private Vector3[] _capeAngles;
        private Vector3[] _capeVel;
        private Vector3[] _plumeAngles;
        private Vector3[] _plumeVel;

        private float _swingImpulsePitch;
        private float _swingImpulseYaw;
        private float _dashGustPitch;

        public void CaptureRestPose()
        {
            if (capePivots != null)
            {
                _capeRestRots = new Quaternion[capePivots.Length];
                for (int i = 0; i < capePivots.Length; i++)
                    _capeRestRots[i] = capePivots[i] != null ? capePivots[i].localRotation : Quaternion.identity;
            }

            if (plumePivots != null)
            {
                _plumeRestRots = new Quaternion[plumePivots.Length];
                for (int i = 0; i < plumePivots.Length; i++)
                    _plumeRestRots[i] = plumePivots[i] != null ? plumePivots[i].localRotation : Quaternion.identity;
            }

            _restCaptured = true;
        }

        public void AddAttackWhipImpulse(float billowKick, float yawWhip)
        {
            _swingImpulsePitch = Mathf.Clamp(_swingImpulsePitch + billowKick, -20f, 38f);
            _swingImpulseYaw = Mathf.Clamp(_swingImpulseYaw + yawWhip, -45f, 45f);
        }

        public void AddDashWindGust(float gustStrength = 28f)
        {
            _dashGustPitch = Mathf.Clamp(_dashGustPitch + gustStrength, 0f, 36f);
        }

        private void Start()
        {
            if (!_restCaptured) CaptureRestPose();

            _prevPos = transform.position;
            _prevYaw = transform.eulerAngles.y;
            _windSeed = Random.Range(0f, 100f);

            int nCape = capePivots != null ? capePivots.Length : 0;
            _capeAngles = new Vector3[nCape];
            _capeVel = new Vector3[nCape];

            int nPlume = plumePivots != null ? plumePivots.Length : 0;
            _plumeAngles = new Vector3[nPlume];
            _plumeVel = new Vector3[nPlume];
        }

        private void LateUpdate()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.0005f, 0.05f);

            Vector3 worldVel = (transform.position - _prevPos) / dt;
            Vector3 worldAccel = (worldVel - _prevVel) / dt;
            _prevPos = transform.position;
            _prevVel = Vector3.Lerp(_prevVel, worldVel, 14f * dt);

            float currentYaw = transform.eulerAngles.y;
            float yawDelta = Mathf.DeltaAngle(_prevYaw, currentYaw);
            float angularVelY = Mathf.Clamp(yawDelta / dt, -520f, 520f);
            _prevYaw = currentYaw;

            // Convert world velocity & acceleration into character-local frame (+Z forward, +X right, +Y up)
            Vector3 localVel = transform.InverseTransformDirection(worldVel);
            Vector3 localAccel = transform.InverseTransformDirection(worldAccel);

            float forwardSpeed = Mathf.Max(0f, localVel.z);
            float backwardSpeed = Mathf.Max(0f, -localVel.z);
            float horizSpeed = new Vector2(localVel.x, localVel.z).magnitude;
            float vertVel = worldVel.y;

            _swingImpulsePitch = Mathf.Lerp(_swingImpulsePitch, 0f, 7.5f * dt);
            _swingImpulseYaw = Mathf.Lerp(_swingImpulseYaw, 0f, 8.5f * dt);
            _dashGustPitch = Mathf.Lerp(_dashGustPitch, 0f, 6.2f * dt);

            float t = Time.time + _windSeed;

            // 1. Solve 4-Link Articulated Cape / Cloak Physics
            if (capePivots != null && _capeAngles != null)
            {
                float baseBillow =
                    2.5f
                    + forwardSpeed * 3.1f
                    + Mathf.Clamp(localAccel.z * 0.45f, -4f, 12f)
                    + Mathf.Clamp(-vertVel * 2.4f, -8f, 16f)
                    + _swingImpulsePitch * 0.45f
                    + _dashGustPitch * 0.65f
                    - backwardSpeed * 1.1f;

                float maxLinkPitch = Mathf.Lerp(24f, 33f, Mathf.Clamp01(_dashGustPitch / 28f));

                float baseSideWhip =
                    Mathf.Clamp(-localVel.x * 2.4f - angularVelY * 0.045f + _swingImpulseYaw * 0.42f, -18f, 18f);

                for (int i = 0; i < capePivots.Length; i++)
                {
                    if (capePivots[i] == null) continue;

                    // Traveling multi-harmonic Golden Hour breeze wave from shoulders (i=0) to fringed hem (i=3)
                    float phase = t * (2.6f + horizSpeed * 0.55f + _dashGustPitch * 0.2f) - i * 0.92f;
                    float windAmp = (1.35f + horizSpeed * 0.55f + _dashGustPitch * 0.14f) * (0.55f + i * 0.38f);
                    float windWaveX = (Mathf.Sin(phase) + 0.45f * Mathf.Sin(phase * 2.1f + 0.7f)) * windAmp;
                    float windWaveZ = Mathf.Cos(phase * 0.85f + 1.1f) * windAmp * 0.55f;

                    float linkFlex = 0.65f + i * 0.28f;
                    // Chain inheritance: lower hem follows upper cape with whip lag
                    float inheritedX = i > 0 ? _capeAngles[i - 1].x * 0.32f : 0f;
                    float inheritedZ = i > 0 ? _capeAngles[i - 1].z * 0.32f : 0f;

                    float targetX = Mathf.Clamp(baseBillow * linkFlex + windWaveX + inheritedX * 0.25f, 1.2f, maxLinkPitch);
                    float targetZ = Mathf.Clamp(baseSideWhip * linkFlex + windWaveZ + inheritedZ * 0.25f, -16f, 16f);
                    float targetY = Mathf.Clamp(-baseSideWhip * 0.55f * linkFlex, -12f, 12f);

                    Vector3 targetVec = new Vector3(targetX, targetY, targetZ);

                    // Under-damped spring integration (snappy responsiveness + natural cloth inertia settle!)
                    float stiffness = Mathf.Lerp(105f, 68f, i / 3f);
                    float damping = Mathf.Lerp(13.5f, 9.8f, i / 3f);

                    Vector3 force = (targetVec - _capeAngles[i]) * stiffness - _capeVel[i] * damping;
                    _capeVel[i] += force * dt;
                    _capeAngles[i] += _capeVel[i] * dt;

                    // Hard collision floor against backplate/legs so cape never pokes forward through body!
                    if (_capeAngles[i].x < 0.8f)
                    {
                        _capeAngles[i].x = 0.8f;
                        if (_capeVel[i].x < 0f) _capeVel[i].x *= -0.25f;
                    }

                    Quaternion rest = (_capeRestRots != null && i < _capeRestRots.Length) ? _capeRestRots[i] : Quaternion.identity;
                    capePivots[i].localRotation = rest * Quaternion.Euler(_capeAngles[i]);
                }
            }

            // 2. Solve 2-Link Helmet Feather Plume Physics
            if (plumePivots != null && _plumeAngles != null)
            {
                float plumeDragX =
                    forwardSpeed * 2.2f
                    + Mathf.Clamp(-vertVel * 2.0f, -10f, 14f)
                    + _swingImpulsePitch * 0.35f;
                float plumeWhipZ = Mathf.Clamp(-angularVelY * 0.055f - localVel.x * 1.8f + _swingImpulseYaw * 0.35f, -22f, 22f);

                for (int i = 0; i < plumePivots.Length; i++)
                {
                    if (plumePivots[i] == null) continue;
                    float phase = t * (3.8f + horizSpeed * 0.7f) - i * 1.1f;
                    float flutter = (1.8f + horizSpeed * 0.65f) * (0.7f + i * 0.55f);

                    float targetX = Mathf.Clamp(plumeDragX * (0.7f + i * 0.45f) + Mathf.Sin(phase) * flutter, -12f, 22f);
                    float targetZ = Mathf.Clamp(plumeWhipZ * (0.7f + i * 0.45f) + Mathf.Cos(phase * 1.15f) * flutter * 0.7f, -20f, 20f);
                    Vector3 targetVec = new Vector3(targetX, -targetZ * 0.5f, targetZ);

                    Vector3 force = (targetVec - _plumeAngles[i]) * 125f - _plumeVel[i] * 12.0f;
                    _plumeVel[i] += force * dt;
                    _plumeAngles[i] += _plumeVel[i] * dt;

                    Quaternion rest = (_plumeRestRots != null && i < _plumeRestRots.Length) ? _plumeRestRots[i] : Quaternion.identity;
                    plumePivots[i].localRotation = rest * Quaternion.Euler(_plumeAngles[i]);
                }
            }
        }
    }
}
