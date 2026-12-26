using System.Collections;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.Visuals;
using UnityEngine;

namespace SoloLeveling.World
{
    /// <summary>
    /// Periodically triggers procedural zig-zag lightning bolts in Zone 1 ("Câmpie cu dealuri și fulgere")
    /// using LineRenderers (main bolt + forked branches), a brief Light flash, ground spark burst,
    /// and subtle synthesized thunder audio. Includes an optional canDamagePlayer toggle (default false).
    /// </summary>
    public class StormLightningManager : MonoBehaviour
    {
        [Header("Strike Frequency (Seconds)")]
        [Tooltip("Minimum delay between lightning strikes in Zone 1.")]
        [Min(0.3f)] public float minStrikeInterval = 1.4f;
        [Tooltip("Maximum delay between lightning strikes in Zone 1.")]
        [Min(0.5f)] public float maxStrikeInterval = 3.2f;
        [Tooltip("Chance to trigger a quick secondary lightning bolt right after the primary strike.")]
        [Range(0f, 1f)] public float secondaryTwinStrikeChance = 0.38f;

        [Header("Strike Area & Hill Crest Attractors")]
        public Vector3 zoneCenter = new Vector3(122f, 11f, -210f);
        public Vector2 zoneHalfExtents = new Vector2(78f, 62f);
        [Tooltip("Optional hilltop / monolith transforms favored by lightning strikes.")]
        public Transform[] crestAttractors;
        [Range(0f, 1f)] public float attractorStrikeChance = 0.58f;
        [Tooltip("Maximum distance from Zone 1 center at which strikes actively trigger (visible from bridge & path too).")]
        public float activePlayerDistance = 260f;

        [Header("Procedural Bolt Visuals")]
        public float boltSkyHeight = 62f;
        [Range(8, 36)] public int boltSegments = 22;
        public float boltJaggedSpread = 3.4f;
        public float mainBoltWidth = 0.52f;
        public float boltVisibleDuration = 0.20f;
        public Color boltCoreHdrColor = new Color(0.75f, 0.94f, 1.0f, 1f) * 5.2f;
        public Material boltMaterial;

        [Header("Flash Light & Impact Sparks")]
        public float flashLightIntensity = 18f;
        public float flashLightRange = 68f;
        public Color flashLightColor = new Color(0.66f, 0.86f, 1.0f, 1f);
        public ZoneAtmosphereTrigger linkedAtmosphereTrigger;
        [Range(0f, 0.6f)] public float thunderVolume = 0.28f;

        [Header("Gameplay Option (Atmospheric by Default)")]
        [Tooltip("Implicit false (pur atmosferic). If true, strikes near the player deal lightningDamage.")]
        public bool canDamagePlayer = false;
        public float damageRadius = 3.2f;
        public float lightningDamage = 14f;

        private class BoltVisualSlot
        {
            public LineRenderer mainBolt;
            public LineRenderer branchBoltA;
            public LineRenderer branchBoltB;
            public Light impactFlashLight;
            public bool inUse;
        }

        private readonly BoltVisualSlot[] _boltPool = new BoltVisualSlot[5];
        private ParticleSystem _impactSparks;
        private AudioSource _thunderAudio;
        private AudioClip _thunderClip;
        private Material _runtimeBoltMat;
        private Transform _player;
        private float _nextStrikeTimer;

        private void Awake()
        {
            EnsureVisualRig();
            ScheduleNextStrike();
        }

        private void Start()
        {
            if (linkedAtmosphereTrigger == null)
                linkedAtmosphereTrigger = FindFirstObjectByType<ZoneAtmosphereTrigger>();
        }

        private void OnDestroy()
        {
            if (_runtimeBoltMat != null)
            {
                Destroy(_runtimeBoltMat);
                _runtimeBoltMat = null;
            }
        }

        private void Update()
        {
            if (_player == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) _player = p.transform;
            }

            _nextStrikeTimer -= Time.deltaTime;
            if (_nextStrikeTimer <= 0f)
            {
                ScheduleNextStrike();

                if (_player != null)
                {
                    float distToZone = Vector3.Distance(_player.position, zoneCenter);
                    if (distToZone > activePlayerDistance)
                        return;
                }

                Vector3 strikePoint = PickStrikeGroundPoint();
                StartCoroutine(ExecuteLightningStrikeRoutine(strikePoint, 0));

                if (Random.value < secondaryTwinStrikeChance)
                {
                    StartCoroutine(DelayedTwinStrikeRoutine(Random.Range(0.16f, 0.38f)));
                }
            }
        }

        /// <summary>
        /// Fires a dramatic, precision-targeted lightning bolt at an exact world position (e.g. Boss Portal keystone!)
        /// using the dedicated cinematic bolt slot so it never drops even if ambient strikes are active.
        /// </summary>
        public void TriggerScriptedStrike(
            Vector3 exactStrikeWorldPos,
            float widthMultiplier = 1.65f,
            float flashIntensityMultiplier = 2.1f,
            float cameraShake = 0.24f,
            float thunderVolumeBoost = 1.65f,
            float durationMultiplier = 1.0f)
        {
            EnsureVisualRig();
            StartCoroutine(ExecuteScriptedStrikeRoutine(
                exactStrikeWorldPos,
                Mathf.Max(0.5f, widthMultiplier),
                Mathf.Max(0.5f, flashIntensityMultiplier),
                Mathf.Max(0f, cameraShake),
                Mathf.Max(0.2f, thunderVolumeBoost),
                Mathf.Max(0.5f, durationMultiplier)));
        }

        private IEnumerator ExecuteScriptedStrikeRoutine(
            Vector3 strikePos,
            float widthMult,
            float flashMult,
            float shakeAmount,
            float volumeMult,
            float durationMult)
        {
            // Pick the first free pooled slot (preferring high-index slots reserved for scripted strikes)
            BoltVisualSlot slot = null;
            for (int i = _boltPool.Length - 1; i >= 0; i--)
            {
                if (_boltPool[i] != null && !_boltPool[i].inUse)
                {
                    slot = _boltPool[i];
                    break;
                }
            }
            if (slot == null) slot = _boltPool[_boltPool.Length - 1];
            if (slot == null) yield break;
            slot.inUse = true;

            float baseWidth = mainBoltWidth * widthMult;
            float peakFlash = flashLightIntensity * flashMult;

            Vector3 skyOrigin = strikePos + new Vector3(Random.Range(-3.2f, 3.2f), boltSkyHeight + 8f, Random.Range(-3.2f, 3.2f));
            Vector3[] mainPts = BuildZigZagPoints(skyOrigin, strikePos, boltSegments + 4, boltJaggedSpread * 1.15f);
            slot.mainBolt.positionCount = mainPts.Length;
            slot.mainBolt.SetPositions(mainPts);
            slot.mainBolt.startWidth = baseWidth;
            slot.mainBolt.endWidth = baseWidth * 0.44f;
            slot.mainBolt.enabled = true;

            int forkIdxA = Mathf.Clamp(mainPts.Length / 3, 2, mainPts.Length - 3);
            Vector3 forkEndA = strikePos + new Vector3(-3.4f, 1.8f, 0.9f);
            Vector3[] branchPtsA = BuildZigZagPoints(mainPts[forkIdxA], forkEndA, 9, boltJaggedSpread * 0.72f);
            slot.branchBoltA.positionCount = branchPtsA.Length;
            slot.branchBoltA.SetPositions(branchPtsA);
            slot.branchBoltA.startWidth = baseWidth * 0.52f;
            slot.branchBoltA.endWidth = 0.05f;
            slot.branchBoltA.enabled = true;

            int forkIdxB = Mathf.Clamp((mainPts.Length * 2) / 3, 3, mainPts.Length - 2);
            Vector3 forkEndB = strikePos + new Vector3(3.4f, 1.6f, -0.8f);
            Vector3[] branchPtsB = BuildZigZagPoints(mainPts[forkIdxB], forkEndB, 8, boltJaggedSpread * 0.60f);
            slot.branchBoltB.positionCount = branchPtsB.Length;
            slot.branchBoltB.SetPositions(branchPtsB);
            slot.branchBoltB.startWidth = baseWidth * 0.42f;
            slot.branchBoltB.endWidth = 0.04f;
            slot.branchBoltB.enabled = true;

            slot.impactFlashLight.transform.position = strikePos + Vector3.up * 1.8f;
            slot.impactFlashLight.color = flashLightColor;
            slot.impactFlashLight.range = flashLightRange * 1.35f;
            slot.impactFlashLight.intensity = peakFlash;
            slot.impactFlashLight.enabled = true;

            if (linkedAtmosphereTrigger != null)
            {
                linkedAtmosphereTrigger.AddLightningFlashPulse(1.35f);
            }

            if (_impactSparks != null)
            {
                _impactSparks.transform.position = strikePos;
                _impactSparks.Emit(56);
            }

            CombatVFX.SpawnShockwaveRing(strikePos, new Color(0.55f, 0.92f, 1.0f), 6.2f, 0.36f);
            CombatVFX.SpawnHitSparks(strikePos, new Color(0.75f, 0.96f, 1.0f), 34);

            if (shakeAmount > 0.001f && ThirdPersonCamera.Instance != null)
            {
                ThirdPersonCamera.Instance.TriggerShake(shakeAmount, 0.42f);
            }

            if (_thunderAudio != null && _thunderClip != null)
            {
                _thunderAudio.transform.position = strikePos;
                _thunderAudio.pitch = 0.86f;
                _thunderAudio.PlayOneShot(_thunderClip, Mathf.Clamp01(Mathf.Max(0.48f, thunderVolume * volumeMult)));
            }

            float dur = Mathf.Max(0.28f, boltVisibleDuration * 1.55f) * durationMult;
            float elapsed = 0f;
            float nextJitterTime = 0.14f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                // Re-jagged restrike pulse for long cinematic bolts so the lightning visibly crackles down into the target
                if (durationMult > 1.3f && elapsed >= nextJitterTime && u < 0.82f)
                {
                    nextJitterTime += 0.14f;
                    Vector3[] restrikePts = BuildZigZagPoints(skyOrigin, strikePos, boltSegments + 4, boltJaggedSpread * 1.15f);
                    slot.mainBolt.SetPositions(restrikePts);
                    int fA = Mathf.Clamp(restrikePts.Length / 3, 2, restrikePts.Length - 3);
                    slot.branchBoltA.SetPositions(BuildZigZagPoints(restrikePts[fA], forkEndA, 9, boltJaggedSpread * 0.72f));
                    int fB = Mathf.Clamp((restrikePts.Length * 2) / 3, 3, restrikePts.Length - 2);
                    slot.branchBoltB.SetPositions(BuildZigZagPoints(restrikePts[fB], forkEndB, 8, boltJaggedSpread * 0.60f));
                }

                float flicker = (u > 0.24f && u < 0.34f) ? 0.38f
                              : ((u > 0.52f && u < 0.62f) ? 0.95f
                              : ((u > 0.74f && u < 0.82f) ? 0.72f : (1.0f - u * 0.65f)));
                slot.impactFlashLight.intensity = peakFlash * flicker;
                float wScale = Mathf.Lerp(1.12f, 0.24f, u) * (flicker > 0.3f ? 1f : 0.50f);
                slot.mainBolt.startWidth = baseWidth * wScale;
                slot.mainBolt.endWidth = baseWidth * 0.44f * wScale;
                yield return null;
            }

            slot.mainBolt.enabled = false;
            slot.branchBoltA.enabled = false;
            slot.branchBoltB.enabled = false;

            float fade = 0.20f;
            float ft = 0f;
            while (ft < fade)
            {
                ft += Time.deltaTime;
                slot.impactFlashLight.intensity = Mathf.Lerp(peakFlash * 0.32f, 0f, ft / fade);
                yield return null;
            }

            slot.impactFlashLight.enabled = false;
            slot.inUse = false;
        }

        private IEnumerator DelayedTwinStrikeRoutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            Vector3 secondPoint = PickStrikeGroundPoint();
            StartCoroutine(ExecuteLightningStrikeRoutine(secondPoint, 1));
        }

        private void ScheduleNextStrike()
        {
            float lo = Mathf.Max(0.3f, Mathf.Min(minStrikeInterval, maxStrikeInterval));
            float hi = Mathf.Max(lo + 0.1f, Mathf.Max(minStrikeInterval, maxStrikeInterval));
            _nextStrikeTimer = Random.Range(lo, hi);
        }

        private Vector3 PickStrikeGroundPoint()
        {
            if (crestAttractors != null && crestAttractors.Length > 0 && Random.value <= attractorStrikeChance)
            {
                Transform pick = crestAttractors[Random.Range(0, crestAttractors.Length)];
                if (pick != null)
                {
                    Vector3 jitter = new Vector3(Random.Range(-1.8f, 1.8f), 0f, Random.Range(-1.8f, 1.8f));
                    Vector3 p = pick.position + jitter;
                    p.y = SampleGroundHeight(p.x, p.z, pick.position.y);
                    return p;
                }
            }

            float rx = zoneCenter.x + Random.Range(-zoneHalfExtents.x, zoneHalfExtents.x);
            float rz = zoneCenter.z + Random.Range(-zoneHalfExtents.y, zoneHalfExtents.y);
            float ry = SampleGroundHeight(rx, rz, zoneCenter.y);
            return new Vector3(rx, ry, rz);
        }

        private static float SampleGroundHeight(float x, float z, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(x, 85f, z), Vector3.down, out RaycastHit hit, 140f, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.point.y;
            }
            return WorldHeightField.GetHeight(x, z);
        }

        private IEnumerator ExecuteLightningStrikeRoutine(Vector3 strikePos, int preferredSlot)
        {
            BoltVisualSlot slot = _boltPool[Mathf.Clamp(preferredSlot, 0, _boltPool.Length - 1)];
            if (slot == null || slot.inUse)
            {
                slot = null;
                for (int i = 0; i < _boltPool.Length; i++)
                {
                    if (_boltPool[i] != null && !_boltPool[i].inUse)
                    {
                        slot = _boltPool[i];
                        break;
                    }
                }
                if (slot == null) yield break;
            }
            slot.inUse = true;

            // Optional brief warning ring only if canDamagePlayer is turned on
            if (canDamagePlayer)
            {
                CombatVFX.SpawnShockwaveRing(strikePos + Vector3.up * 0.08f, new Color(0.45f, 0.85f, 1.0f), damageRadius, 0.55f);
                yield return new WaitForSeconds(0.55f);
            }

            Vector3 skyOrigin = strikePos + new Vector3(
                Random.Range(-8f, 8f),
                boltSkyHeight,
                Random.Range(-8f, 8f));

            // 1. Populate main jagged zig-zag bolt + 2 forked sub-branches
            Vector3[] mainPts = BuildZigZagPoints(skyOrigin, strikePos, boltSegments, boltJaggedSpread);
            slot.mainBolt.positionCount = mainPts.Length;
            slot.mainBolt.SetPositions(mainPts);
            slot.mainBolt.startWidth = mainBoltWidth;
            slot.mainBolt.endWidth = mainBoltWidth * 0.36f;
            slot.mainBolt.enabled = true;

            int forkIdxA = Mathf.Clamp(boltSegments / 3, 2, mainPts.Length - 3);
            Vector3 forkEndA = mainPts[forkIdxA] + new Vector3(Random.Range(-11f, 11f), -Random.Range(14f, 24f), Random.Range(-11f, 11f));
            Vector3[] branchPtsA = BuildZigZagPoints(mainPts[forkIdxA], forkEndA, 8, boltJaggedSpread * 0.65f);
            slot.branchBoltA.positionCount = branchPtsA.Length;
            slot.branchBoltA.SetPositions(branchPtsA);
            slot.branchBoltA.startWidth = mainBoltWidth * 0.45f;
            slot.branchBoltA.endWidth = 0.03f;
            slot.branchBoltA.enabled = true;

            int forkIdxB = Mathf.Clamp((boltSegments * 2) / 3, 3, mainPts.Length - 2);
            Vector3 forkEndB = mainPts[forkIdxB] + new Vector3(Random.Range(-8f, 8f), -Random.Range(10f, 16f), Random.Range(-8f, 8f));
            Vector3[] branchPtsB = BuildZigZagPoints(mainPts[forkIdxB], forkEndB, 7, boltJaggedSpread * 0.50f);
            slot.branchBoltB.positionCount = branchPtsB.Length;
            slot.branchBoltB.SetPositions(branchPtsB);
            slot.branchBoltB.startWidth = mainBoltWidth * 0.35f;
            slot.branchBoltB.endWidth = 0.02f;
            slot.branchBoltB.enabled = true;

            // 2. Impact Flash Light + Sky Atmosphere Pulse + Ground Sparks Burst
            slot.impactFlashLight.transform.position = strikePos + Vector3.up * 2.4f;
            slot.impactFlashLight.color = flashLightColor;
            slot.impactFlashLight.range = flashLightRange;
            slot.impactFlashLight.intensity = flashLightIntensity;
            slot.impactFlashLight.enabled = true;

            if (linkedAtmosphereTrigger != null)
            {
                linkedAtmosphereTrigger.AddLightningFlashPulse(0.85f);
            }

            _impactSparks.transform.position = strikePos + Vector3.up * 0.15f;
            _impactSparks.Emit(32);
            CombatVFX.SpawnShockwaveRing(strikePos + Vector3.up * 0.08f, new Color(0.52f, 0.88f, 1.0f), 2.4f, 0.26f);

            // 3. Subtle distance-scaled camera shake & thunder rumble
            if (_player != null)
            {
                float distToPlayer = Vector3.Distance(_player.position, strikePos);
                if (distToPlayer <= 42f && ThirdPersonCamera.Instance != null)
                {
                    float shake = Mathf.Lerp(0.09f, 0.02f, distToPlayer / 42f);
                    ThirdPersonCamera.Instance.TriggerShake(shake, 0.14f);
                }

                if (_thunderAudio != null && _thunderClip != null && thunderVolume > 0.001f)
                {
                    float atten = Mathf.Clamp01(1.0f - (distToPlayer - 20f) / 170f);
                    if (atten > 0.02f)
                    {
                        _thunderAudio.transform.position = strikePos;
                        _thunderAudio.pitch = Random.Range(0.82f, 1.14f);
                        _thunderAudio.PlayOneShot(_thunderClip, thunderVolume * atten);
                    }
                }

                // 4. Optional player damage (strictly skipped when canDamagePlayer == false)
                if (canDamagePlayer && distToPlayer <= damageRadius && HunterStats.Instance != null)
                {
                    HunterStats.Instance.TakeDamage(lightningDamage);
                }
            }

            // 5. Realistic double-flicker decay over boltVisibleDuration
            float elapsed = 0f;
            float dur = Mathf.Max(0.08f, boltVisibleDuration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                // Double-stroke lightning flicker curve
                float flicker = (u > 0.36f && u < 0.54f) ? 0.25f : (1.0f - u * 0.85f);

                slot.impactFlashLight.intensity = flashLightIntensity * flicker;
                float wScale = Mathf.Lerp(1.0f, 0.18f, u) * (flicker > 0.3f ? 1f : 0.45f);
                slot.mainBolt.startWidth = mainBoltWidth * wScale;
                slot.mainBolt.endWidth = mainBoltWidth * 0.36f * wScale;
                yield return null;
            }

            slot.mainBolt.enabled = false;
            slot.branchBoltA.enabled = false;
            slot.branchBoltB.enabled = false;

            // Brief residual afterglow on the ground light
            float fade = 0.12f;
            float ft = 0f;
            while (ft < fade)
            {
                ft += Time.deltaTime;
                slot.impactFlashLight.intensity = Mathf.Lerp(flashLightIntensity * 0.25f, 0f, ft / fade);
                yield return null;
            }
            slot.impactFlashLight.enabled = false;
            slot.inUse = false;
        }

        private static Vector3[] BuildZigZagPoints(Vector3 start, Vector3 end, int segments, float spread)
        {
            int count = Mathf.Max(4, segments);
            Vector3[] pts = new Vector3[count];
            pts[0] = start;
            pts[count - 1] = end;

            Vector3 offsetAccum = Vector3.zero;
            for (int i = 1; i < count - 1; i++)
            {
                float t = (float)i / (count - 1);
                // Envelope peaks in the middle of the bolt and pinches cleanly to 0 at sky & ground
                float envelope = Mathf.Sin(t * Mathf.PI);
                offsetAccum = Vector3.Lerp(
                    offsetAccum,
                    new Vector3(Random.Range(-spread, spread), Random.Range(-spread * 0.25f, spread * 0.25f), Random.Range(-spread, spread)),
                    0.65f);
                pts[i] = Vector3.Lerp(start, end, t) + offsetAccum * envelope;
            }
            return pts;
        }

        private void EnsureVisualRig()
        {
            if (_boltPool[0] != null) return;

            Material activeMat = boltMaterial;
            if (activeMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Sprites/Default");
                _runtimeBoltMat = new Material(sh) { name = "StormLightningBoltRuntimeMat" };
                if (_runtimeBoltMat.HasProperty("_BaseColor"))
                    _runtimeBoltMat.SetColor("_BaseColor", boltCoreHdrColor);
                if (_runtimeBoltMat.HasProperty("_Color"))
                    _runtimeBoltMat.SetColor("_Color", boltCoreHdrColor);
                if (_runtimeBoltMat.HasProperty("_EmissionColor"))
                {
                    _runtimeBoltMat.EnableKeyword("_EMISSION");
                    _runtimeBoltMat.SetColor("_EmissionColor", boltCoreHdrColor);
                }
                activeMat = _runtimeBoltMat;
            }

            for (int s = 0; s < _boltPool.Length; s++)
            {
                var lightGo = new GameObject($"LightningImpactFlashLight_{s}");
                lightGo.transform.SetParent(transform, false);
                var flash = lightGo.AddComponent<Light>();
                flash.type = LightType.Point;
                flash.shadows = LightShadows.None;
                flash.enabled = false;

                _boltPool[s] = new BoltVisualSlot
                {
                    mainBolt = CreateBoltRenderer($"LightningMainBolt_{s}", activeMat),
                    branchBoltA = CreateBoltRenderer($"LightningForkA_{s}", activeMat),
                    branchBoltB = CreateBoltRenderer($"LightningForkB_{s}", activeMat),
                    impactFlashLight = flash,
                    inUse = false,
                };
            }

            var sparksGo = new GameObject("LightningGroundSparksBurst");
            sparksGo.transform.SetParent(transform, false);
            _impactSparks = sparksGo.AddComponent<ParticleSystem>();
            var main = _impactSparks.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.58f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 12.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.65f, 0.92f, 1.0f, 1f);
            var em = _impactSparks.emission;
            em.rateOverTime = 0f;
            var shShape = _impactSparks.shape;
            shShape.shapeType = ParticleSystemShapeType.Hemisphere;
            shShape.radius = 0.45f;
            var psr = sparksGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = activeMat;

            var audioGo = new GameObject("LightningThunderAudio");
            audioGo.transform.SetParent(transform, false);
            _thunderAudio = audioGo.AddComponent<AudioSource>();
            _thunderAudio.playOnAwake = false;
            _thunderAudio.spatialBlend = 0.45f;
            _thunderAudio.minDistance = 18f;
            _thunderAudio.maxDistance = 200f;
            _thunderClip = BuildProceduralThunderClip();
        }

        private LineRenderer CreateBoltRenderer(string childName, Material mat)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = mat;
            lr.numCapVertices = 3;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.textureMode = LineTextureMode.Stretch;
            lr.enabled = false;
            return lr;
        }

        private static AudioClip BuildProceduralThunderClip()
        {
            const int sampleRate = 22050;
            const float duration = 1.65f;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            float lp1 = 0f;
            float lp2 = 0f;
            uint rng = 0x9E3779B9u;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                // Deterministic fast xorshift noise
                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                float white = ((rng & 0xFFFFu) / 32767.5f) - 1.0f;

                // Sharp initial crack + deep low-pass rolling thunder rumble
                float crackEnv = Mathf.Exp(-t * 22f);
                float rumbleEnv = Mathf.Sin(Mathf.Clamp01(t / 0.14f) * Mathf.PI * 0.5f)
                                * Mathf.Exp(-t * 1.95f)
                                * (0.72f + 0.28f * Mathf.Sin(t * 19f));

                lp1 += (white - lp1) * 0.045f;
                lp2 += (lp1 - lp2) * 0.032f;
                float subBoom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(92f, 36f, t / duration) * t) * Mathf.Exp(-t * 3.4f);

                float sample = white * crackEnv * 0.42f + lp2 * rumbleEnv * 2.1f + subBoom * 0.36f;
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("ProceduralThunderRumble", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.35f, 0.80f, 1.0f, 0.35f);
            Gizmos.DrawWireCube(zoneCenter + Vector3.up * 8f, new Vector3(zoneHalfExtents.x * 2f, 18f, zoneHalfExtents.y * 2f));
        }
    }
}
