using System.Collections;
using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;

namespace SoloLeveling.World
{
    /// <summary>
    /// Immortal schooling Frost Piranha AI for Zone 2's Great Frost Lake ("LAC").
    /// Behaviour:
    ///   1. No health, no health bar, and cannot be killed (immortal environmental hazard).
    ///   2. A school of 14 piranhas swarms actively through the water ~5m around the player
    ///      whenever the player is near or crossing the lilypads.
    ///   3. Cannot attack while the player is standing on lilypads, docks, or shore;
    ///      attacks exclusively with a light-damage bite ONLY when the player falls into the water.
    /// </summary>
    public class FrostPiranhaEnemy : MonoBehaviour
    {
        public enum PiranhaState
        {
            LakePatrol,
            SwarmNearPlayer,
            BitingInWater
        }

        [Header("School Identity")]
        public int schoolIndex = 0;
        public int schoolCount = 14;

        [Header("Aquatic Swarming (~5m around player)")]
        public float waterSurfaceY = Zone2FrostlandsHeightField.LakeWaterLevelY;
        public float swimSubmergeDepth = 0.43f;
        public float patrolSwimSpeed = 3.4f;
        public float swarmSwimSpeed = 5.4f;
        public float attackSwimSpeed = 7.4f;
        public float playerAwarenessRange = 46.0f;
        public float swarmOrbitRadius = 5.0f;
        public float minSchoolSeparation = 0.95f;

        [Header("Water-Only Light Bite Attack")]
        public float biteAttackRange = 2.20f;
        public float biteHitRadius = 2.55f;
        public float biteLungeArcHeight = 0.32f;
        public float biteDamage = 3.0f;
        public float perFishBiteCooldown = 1.15f;
        public float globalSwarmBiteSpacing = 0.30f;

        private Animator _animator;
        private Transform _player;
        private Transform _wakeTransform;
        private TrailRenderer _wakeTrail;
        private Vector3 _homeAnchorPos;
        private PiranhaState _state = PiranhaState.LakePatrol;

        private float _orbitAngle;
        private float _orbitDirection = 1f;
        private float _bobPhase;
        private float _radialJitter;
        private float _attackCooldown;
        private bool _isExecutingBite;
        private Coroutine _biteRoutine;

        private static readonly List<FrostPiranhaEnemy> ActivePiranhas = new List<FrostPiranhaEnemy>();
        private static float _lastGlobalSwarmBiteTime = -99f;

        private static readonly int HashIsSwimming = Animator.StringToHash("IsSwimming");
        private static readonly int HashIsChasing = Animator.StringToHash("IsChasing");
        private static readonly int HashBiteAttack = Animator.StringToHash("BiteAttack");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActivePiranhas.Clear();
            _lastGlobalSwarmBiteTime = -99f;
        }

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            _wakeTransform = transform.Find("WaterWakeTrail");
            if (_wakeTransform != null)
                _wakeTrail = _wakeTransform.GetComponent<TrailRenderer>();
        }

        private void Start()
        {
            RefreshPlayerRef();

            _homeAnchorPos = transform.position;
            _homeAnchorPos.y = waterSurfaceY - swimSubmergeDepth;
            transform.position = _homeAnchorPos;

            ConfigureSchoolMember(schoolIndex, schoolCount);
            PinWakeToWaterSurface();
            if (_wakeTrail != null) _wakeTrail.Clear();
            SetAnimState(isSwimming: true, isChasing: false);
        }

        private void OnEnable()
        {
            if (!ActivePiranhas.Contains(this))
                ActivePiranhas.Add(this);
        }

        private void OnDisable()
        {
            ActivePiranhas.Remove(this);
            if (_biteRoutine != null)
            {
                StopCoroutine(_biteRoutine);
                _biteRoutine = null;
            }
            _isExecutingBite = false;
        }

        public void ConfigureSchoolMember(int index, int totalCount)
        {
            schoolIndex = Mathf.Max(0, index);
            schoolCount = Mathf.Max(1, totalCount);

            float sizeVar = 0.96f + ((schoolIndex % 5) * 0.055f);
            transform.localScale = Vector3.one * sizeVar;

            _orbitAngle = (schoolIndex / (float)schoolCount) * Mathf.PI * 2f;
            _orbitDirection = (schoolIndex % 3 == 0) ? -1f : 1f;
            _bobPhase = schoolIndex * 0.65f;
            _radialJitter = ((schoolIndex % 4) - 1.5f) * 0.45f; // ~4.3m .. ~5.7m around 5.0m
        }

        private void RefreshPlayerRef()
        {
            if (_player != null) return;
            if (HunterController.Instance != null)
            {
                _player = HunterController.Instance.transform;
                return;
            }
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }

        private void Update()
        {
            RefreshPlayerRef();

            if (_attackCooldown > 0f) _attackCooldown -= Time.deltaTime;
            if (_isExecutingBite) return;

            if (_player == null)
            {
                _state = PiranhaState.LakePatrol;
                UpdateLakePatrol();
                return;
            }

            Vector2 playerXZ = new Vector2(_player.position.x, _player.position.z);
            Vector2 lakeCenter = Zone2FrostlandsHeightField.LakeCenterXZ;
            float playerDistFromLakeCenter = Vector2.Distance(playerXZ, lakeCenter);

            // Attack ONLY when the player actually fell into the lake water (never while standing on lilypads/docks/shore!)
            bool playerInWater = Zone2LakeSafetyVolume.IsPlayerInLakeWater
                || (Zone2FrostlandsHeightField.IsPointInsideDeepLakeBasin(playerXZ.x, playerXZ.y)
                    && _player.position.y <= waterSurfaceY - 0.12f);

            if (playerInWater)
            {
                _state = PiranhaState.BitingInWater;
                UpdateWaterAmbushBite(playerXZ);
            }
            else if (playerDistFromLakeCenter <= playerAwarenessRange)
            {
                _state = PiranhaState.SwarmNearPlayer;
                UpdateSwarmAroundPlayerAt5m(playerXZ);
            }
            else
            {
                _state = PiranhaState.LakePatrol;
                UpdateLakePatrol();
            }
        }

        private void UpdateLakePatrol()
        {
            SetAnimState(isSwimming: true, isChasing: false);
            _orbitAngle += _orbitDirection * 0.38f * Time.deltaTime;

            Vector2 patrolCenter = Zone2FrostlandsHeightField.LakeCenterXZ;
            float patrolR = 16.5f + _radialJitter * 2.5f;
            Vector2 targetXZ = patrolCenter + new Vector2(Mathf.Cos(_orbitAngle), Mathf.Sin(_orbitAngle)) * patrolR;

            Vector2 myXZ = new Vector2(transform.position.x, transform.position.z);
            Vector2 steer = (targetXZ - myXZ).normalized
                          + ComputeSeparationXZ(myXZ, minSchoolSeparation) * 1.4f
                          + ComputeLilypadAvoidanceXZ(myXZ, margin: 0.70f) * 1.3f;

            MoveInWater(steer, patrolSwimSpeed, bobAmp: 0.045f, bobFreq: 2.8f);
        }

        private void UpdateSwarmAroundPlayerAt5m(Vector2 playerXZ)
        {
            // Fast bustling swarm ~5m around the player in the water, never attacking while player is on lilypads!
            SetAnimState(isSwimming: true, isChasing: true);

            _orbitAngle += _orbitDirection * (0.95f + (schoolIndex % 3) * 0.18f) * Time.deltaTime;
            float targetRadius = Mathf.Clamp(swarmOrbitRadius + _radialJitter + Mathf.Sin(Time.time * 1.6f + schoolIndex) * 0.55f, 3.8f, 6.2f);
            Vector2 targetXZ = playerXZ + new Vector2(Mathf.Cos(_orbitAngle), Mathf.Sin(_orbitAngle)) * targetRadius;

            // Keep the orbit target inside the water basin
            if (Zone2FrostlandsHeightField.EvalOrganicGreatLakeRadiusNorm(targetXZ.x, targetXZ.y) > 0.84f)
            {
                Vector2 toCenter = (Zone2FrostlandsHeightField.LakeCenterXZ - playerXZ).normalized;
                targetXZ = playerXZ + toCenter * targetRadius;
            }

            Vector2 myXZ = new Vector2(transform.position.x, transform.position.z);
            Vector2 toOrbit = targetXZ - myXZ;
            Vector2 sep = ComputeSeparationXZ(myXZ, minSchoolSeparation);
            Vector2 lilyAvoid = ComputeLilypadAvoidanceXZ(myXZ, margin: 0.55f);

            Vector2 dir = (toOrbit.sqrMagnitude > 0.04f ? toOrbit.normalized : Vector2.zero)
                        + sep * 1.35f
                        + lilyAvoid * 1.25f;

            float speed = toOrbit.magnitude > 7.5f ? swarmSwimSpeed * 1.25f : swarmSwimSpeed;
            MoveInWater(dir, speed, bobAmp: 0.055f, bobFreq: 4.2f);
        }

        private void UpdateWaterAmbushBite(Vector2 playerXZ)
        {
            Vector2 myXZ = new Vector2(transform.position.x, transform.position.z);
            Vector2 toPlayer = playerXZ - myXZ;
            float dist = toPlayer.magnitude;

            if (dist <= biteAttackRange && _attackCooldown <= 0f && (Time.time - _lastGlobalSwarmBiteTime) >= globalSwarmBiteSpacing)
            {
                _biteRoutine = StartCoroutine(PerformBiteAttackRoutine());
                return;
            }

            SetAnimState(isSwimming: true, isChasing: true);
            Vector2 sep = ComputeSeparationXZ(myXZ, minSchoolSeparation * 0.85f);
            Vector2 dir = (toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : Vector2.zero) + sep * 0.90f;

            if (dist <= biteAttackRange * 0.90f)
            {
                Vector2 tangent = new Vector2(-toPlayer.y, toPlayer.x).normalized * _orbitDirection;
                dir = tangent * 0.70f + sep;
            }

            MoveInWater(dir, attackSwimSpeed, bobAmp: 0.06f, bobFreq: 5.2f);
        }

        private void MoveInWater(Vector2 steerXZ, float speed, float bobAmp, float bobFreq)
        {
            if (steerXZ.sqrMagnitude < 0.0001f)
                steerXZ = new Vector2(transform.forward.x, transform.forward.z);

            Vector2 dir = steerXZ.normalized;
            Vector3 nextPos = transform.position + new Vector3(dir.x, 0f, dir.y) * (speed * Time.deltaTime);

            // Strictly remain inside Great Lake water basin
            if (Zone2FrostlandsHeightField.EvalOrganicGreatLakeRadiusNorm(nextPos.x, nextPos.z) > 0.85f)
            {
                Vector2 toLakeCenter = (Zone2FrostlandsHeightField.LakeCenterXZ - new Vector2(nextPos.x, nextPos.z)).normalized;
                nextPos = transform.position + new Vector3(toLakeCenter.x, 0f, toLakeCenter.y) * (speed * Time.deltaTime);
                dir = toLakeCenter;
            }

            _bobPhase += Time.deltaTime * bobFreq;
            nextPos.y = (waterSurfaceY - swimSubmergeDepth) + Mathf.Sin(_bobPhase) * bobAmp;
            transform.position = nextPos;

            Vector3 fwd = new Vector3(dir.x, 0f, dir.y);
            if (fwd.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(fwd), 10.5f * Time.deltaTime);
            }
            PinWakeToWaterSurface();
        }

        private void PinWakeToWaterSurface()
        {
            if (_wakeTransform != null)
            {
                Vector3 wp = _wakeTransform.position;
                _wakeTransform.position = new Vector3(wp.x, waterSurfaceY + 0.036f, wp.z);
            }
        }

        private IEnumerator PerformBiteAttackRoutine()
        {
            _isExecutingBite = true;
            _attackCooldown = perFishBiteCooldown;
            _lastGlobalSwarmBiteTime = Time.time;
            SetAnimState(isSwimming: false, isChasing: false);

            if (_animator != null)
                _animator.SetTrigger(HashBiteAttack);

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("swing", 0.04f);

            float windup = 0.12f;
            float t = 0f;
            while (t < windup)
            {
                t += Time.deltaTime;
                if (_player != null)
                {
                    Vector3 d = _player.position - transform.position;
                    d.y = 0f;
                    if (d.sqrMagnitude > 0.005f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d.normalized), 18f * Time.deltaTime);
                }
                yield return null;
            }

            Vector3 startPos = transform.position;
            float baseWaterY = waterSurfaceY - swimSubmergeDepth;
            CombatVFX.SpawnHitSparks(new Vector3(startPos.x, waterSurfaceY + 0.06f, startPos.z), new Color(0.50f, 0.90f, 1.0f), 6);

            float lungeDur = 0.26f;
            float elapsed = 0f;
            bool biteResolved = false;

            while (elapsed < lungeDur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / lungeDur);

                Vector3 candidate = transform.position + transform.forward * (0.90f * Time.deltaTime / lungeDur);
                if (Zone2FrostlandsHeightField.EvalOrganicGreatLakeRadiusNorm(candidate.x, candidate.z) < 0.88f)
                {
                    transform.position = new Vector3(candidate.x, baseWaterY + 4f * u * (1f - u) * biteLungeArcHeight, candidate.z);
                }
                else
                {
                    transform.position = new Vector3(transform.position.x, baseWaterY + 4f * u * (1f - u) * biteLungeArcHeight, transform.position.z);
                }

                if (!biteResolved && u >= 0.54f)
                {
                    biteResolved = true;
                    ResolveLightWaterBiteImpact();
                }
                yield return null;
            }

            Vector3 endPos = transform.position;
            endPos.y = baseWaterY;
            transform.position = endPos;

            _isExecutingBite = false;
            _biteRoutine = null;
        }

        private void ResolveLightWaterBiteImpact()
        {
            if (_player == null) return;

            // Double-guard: NEVER deal damage if player is back up on a lilypad/dock/shore!
            bool playerStillInWater = Zone2LakeSafetyVolume.IsPlayerInLakeWater
                || (Zone2FrostlandsHeightField.IsPointInsideDeepLakeBasin(_player.position.x, _player.position.z)
                    && _player.position.y <= waterSurfaceY - 0.12f);
            if (!playerStillInWater) return;

            float xzDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_player.position.x, _player.position.z));
            if (xzDist > biteHitRadius) return;

            var hc = HunterController.Instance;
            if (hc != null && hc.IsDashing)
            {
                FloatingTextManager.SpawnText(_player.position + Vector3.up * 2.0f, "DODGE!", new Color(0.38f, 0.95f, 1f), 20);
                return;
            }

            if (HunterStats.Instance != null)
            {
                // Light chip damage (no instant death!)
                HunterStats.Instance.TakeDamage(biteDamage, 5);
                CombatVFX.SpawnHitSparks(_player.position + Vector3.up * 0.55f, new Color(0.45f, 0.88f, 1.0f), 5);
            }
        }

        private Vector2 ComputeSeparationXZ(Vector2 myXZ, float minSep)
        {
            Vector2 push = Vector2.zero;
            float minSq = minSep * minSep;
            for (int i = 0; i < ActivePiranhas.Count; i++)
            {
                FrostPiranhaEnemy other = ActivePiranhas[i];
                if (other == null || other == this || !other.isActiveAndEnabled) continue;

                Vector2 diff = myXZ - new Vector2(other.transform.position.x, other.transform.position.z);
                float dSq = diff.sqrMagnitude;
                if (dSq >= minSq) continue;

                if (dSq < 0.0004f) diff = new Vector2(Mathf.Cos(i * 1.3f), Mathf.Sin(i * 1.3f));
                float d = Mathf.Max(0.05f, Mathf.Sqrt(dSq));
                push += diff.normalized * ((minSep - d) / minSep);
            }
            return push;
        }

        private static Vector2 ComputeLilypadAvoidanceXZ(Vector2 myXZ, float margin)
        {
            Vector2 avoid = Vector2.zero;
            var pads = Zone2FrostlandsHeightField.GetLakeLilypads();
            for (int i = 0; i < pads.Length; i++)
            {
                Vector2 diff = myXZ - pads[i].centerXZ;
                float safeR = pads[i].radius + margin;
                float d = diff.magnitude;
                if (d < safeR)
                {
                    Vector2 dir = d > 0.01f ? (diff / d) : Vector2.right;
                    avoid += dir * ((safeR - d) / safeR);
                }
            }
            return avoid;
        }

        private void SetAnimState(bool isSwimming, bool isChasing)
        {
            if (_animator == null) return;
            _animator.SetBool(HashIsSwimming, isSwimming);
            _animator.SetBool(HashIsChasing, isChasing);
        }
    }
}
