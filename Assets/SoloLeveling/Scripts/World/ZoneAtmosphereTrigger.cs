using SoloLeveling.Core;
using SoloLeveling.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoloLeveling.World
{
    /// <summary>
    /// Smoothly transitions lighting, fog, ambient colors, skybox tint, and optional storm rain/spark particles
    /// when the Player enters Zone 1 ("Câmpie cu dealuri și fulgere"), and smoothly restores the normal
    /// Golden Hour village atmosphere when returning toward the Village.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ZoneAtmosphereTrigger : MonoBehaviour
    {
        [Header("Zone Info & Transition")]
        public string zoneDisplayName = "Zona 1  ·  Câmpia Furtunii (Lv. 1–5)";
        public bool showNotificationOnEnter = true;
        [Range(0.2f, 6.0f)] public float transitionSpeed = 1.35f;

        [Header("Storm Directional Light")]
        public Light directionalSun;
        public Color stormSunColor = new Color(0.54f, 0.65f, 0.84f, 1f);
        [Range(0.2f, 2.5f)] public float stormSunIntensity = 0.96f;
        [Range(0.1f, 1.0f)] public float stormShadowStrength = 0.62f;

        [Header("Storm Fog Settings")]
        public Color stormFogColor = new Color(0.19f, 0.24f, 0.33f, 1f);
        public float stormFogStartDistance = 28f;
        public float stormFogEndDistance = 148f;

        [Header("Storm Ambient (Trilight)")]
        public Color stormAmbientSky = new Color(0.32f, 0.40f, 0.56f, 1f);
        public Color stormAmbientEquator = new Color(0.26f, 0.31f, 0.40f, 1f);
        public Color stormAmbientGround = new Color(0.16f, 0.19f, 0.24f, 1f);

        [Header("Storm Skybox Gradient")]
        public Color stormSkyTopColor = new Color(0.09f, 0.13f, 0.22f, 1f);
        public Color stormSkyHorizonColor = new Color(0.24f, 0.30f, 0.41f, 1f);
        public Color stormSkyGroundColor = new Color(0.14f, 0.16f, 0.21f, 1f);
        public Color stormSkySunDiscColor = new Color(0.52f, 0.66f, 0.90f, 1f);

        [Header("Optional Overhead Weather Particles (Rain / Static Sparks)")]
        public ParticleSystem stormRainParticles;
        public float maxRainEmissionRate = 115f;
        public ParticleSystem stormStaticSparksParticles;
        public float maxSparksEmissionRate = 16f;
        public Vector3 weatherFollowOffset = new Vector3(0f, 15f, 0f);

        public bool IsPlayerInsideZone => _playerInside;
        public float CurrentStormBlend => _blend;

        private bool _playerInside;
        private float _blend;
        private float _lastNotifTime = -99f;
        private Transform _playerTransform;
        private Collider _triggerCollider;

        // Cached baseline Village settings
        private bool _capturedBaseline;
        private Color _baseSunColor;
        private float _baseSunIntensity;
        private float _baseShadowStrength;

        private bool _baseFogEnabled;
        private FogMode _baseFogMode;
        private Color _baseFogColor;
        private float _baseFogStart;
        private float _baseFogEnd;

        private Color _baseAmbSky;
        private Color _baseAmbEquator;
        private Color _baseAmbGround;

        private Material _originalSharedSkybox;
        private Material _runtimeSkyboxInstance;
        private bool _hasCustomSkyboxProps;
        private Color _baseSkyTop;
        private Color _baseSkyHorizon;
        private Color _baseSkyGround;
        private Color _baseSkySun;

        // External lightning flash boost injected by StormLightningManager
        private float _lightningSkyFlashBoost;

        private void Awake()
        {
            _triggerCollider = GetComponent<Collider>();
            if (_triggerCollider != null) _triggerCollider.isTrigger = true;
        }

        private void Start()
        {
            CaptureVillageBaseline();
            ApplyAtmosphereBlend(0f);
            if (HunterStats.Instance != null)
                HunterStats.Instance.OnPlayerRespawned += HandlePlayerRespawned;
        }

        private void OnDisable()
        {
            RestoreBaselineImmediate();
        }

        private void OnDestroy()
        {
            if (HunterStats.Instance != null)
                HunterStats.Instance.OnPlayerRespawned -= HandlePlayerRespawned;
            RestoreBaselineImmediate();
            if (_runtimeSkyboxInstance != null)
            {
                Destroy(_runtimeSkyboxInstance);
                _runtimeSkyboxInstance = null;
            }
        }

        private void HandlePlayerRespawned()
        {
            _playerInside = false;
            _blend = 0f;
            _lightningSkyFlashBoost = 0f;
            ApplyAtmosphereBlend(0f);
            if (stormRainParticles != null)
                stormRainParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (stormStaticSparksParticles != null)
                stormStaticSparksParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void AddLightningFlashPulse(float intensityBoost)
        {
            _lightningSkyFlashBoost = Mathf.Clamp(_lightningSkyFlashBoost + intensityBoost, 0f, 1.8f);
        }

        private void CaptureVillageBaseline()
        {
            if (_capturedBaseline) return;
            _capturedBaseline = true;

            if (directionalSun == null)
            {
                GameObject sunGo = GameObject.Find("Directional Light");
                if (sunGo != null) directionalSun = sunGo.GetComponent<Light>();
                if (directionalSun == null) directionalSun = RenderSettings.sun;
            }

            if (directionalSun != null)
            {
                _baseSunColor = directionalSun.color;
                _baseSunIntensity = directionalSun.intensity;
                _baseShadowStrength = directionalSun.shadowStrength;
            }

            _baseFogEnabled = RenderSettings.fog;
            _baseFogMode = RenderSettings.fogMode;
            _baseFogColor = RenderSettings.fogColor;
            _baseFogStart = RenderSettings.fogStartDistance;
            _baseFogEnd = RenderSettings.fogEndDistance;

            _baseAmbSky = RenderSettings.ambientSkyColor;
            _baseAmbEquator = RenderSettings.ambientEquatorColor;
            _baseAmbGround = RenderSettings.ambientGroundColor;

            _originalSharedSkybox = RenderSettings.skybox;
            if (_originalSharedSkybox != null)
            {
                _runtimeSkyboxInstance = new Material(_originalSharedSkybox)
                {
                    name = _originalSharedSkybox.name + " (ZoneRuntimeClone)"
                };
                RenderSettings.skybox = _runtimeSkyboxInstance;

                _hasCustomSkyboxProps = _runtimeSkyboxInstance.HasProperty("_TopSkyColor")
                                     && _runtimeSkyboxInstance.HasProperty("_HorizonColor");
                if (_hasCustomSkyboxProps)
                {
                    _baseSkyTop = _runtimeSkyboxInstance.GetColor("_TopSkyColor");
                    _baseSkyHorizon = _runtimeSkyboxInstance.GetColor("_HorizonColor");
                    _baseSkyGround = _runtimeSkyboxInstance.HasProperty("_GroundColor")
                        ? _runtimeSkyboxInstance.GetColor("_GroundColor")
                        : _baseAmbGround;
                    _baseSkySun = _runtimeSkyboxInstance.HasProperty("_SunColor")
                        ? _runtimeSkyboxInstance.GetColor("_SunColor")
                        : Color.white;
                }
            }
        }

        private void RestoreBaselineImmediate()
        {
            if (!_capturedBaseline) return;

            if (directionalSun != null)
            {
                directionalSun.color = _baseSunColor;
                directionalSun.intensity = _baseSunIntensity;
                directionalSun.shadowStrength = _baseShadowStrength;
            }

            RenderSettings.fog = _baseFogEnabled;
            RenderSettings.fogMode = _baseFogMode;
            RenderSettings.fogColor = _baseFogColor;
            RenderSettings.fogStartDistance = _baseFogStart;
            RenderSettings.fogEndDistance = _baseFogEnd;

            RenderSettings.ambientSkyColor = _baseAmbSky;
            RenderSettings.ambientEquatorColor = _baseAmbEquator;
            RenderSettings.ambientGroundColor = _baseAmbGround;

            if (_originalSharedSkybox != null)
            {
                RenderSettings.skybox = _originalSharedSkybox;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsPlayerCollider(other, out Transform playerRoot)) return;

            _playerTransform = playerRoot;
            _playerInside = true;

            if (showNotificationOnEnter && Time.time - _lastNotifTime > 12f)
            {
                _lastNotifTime = Time.time;
                if (SystemUI.Instance != null && !string.IsNullOrEmpty(zoneDisplayName))
                {
                    SystemUI.Instance.EnqueueNotification(zoneDisplayName);
                }
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (!IsPlayerCollider(other, out _)) return;
            _playerInside = false;
        }

        private static bool IsPlayerCollider(Collider col, out Transform playerRoot)
        {
            playerRoot = null;
            if (col == null) return false;
            if (col.CompareTag("Player"))
            {
                playerRoot = col.transform;
                return true;
            }
            if (col.transform.root != null && col.transform.root.CompareTag("Player"))
            {
                playerRoot = col.transform.root;
                return true;
            }
            return false;
        }

        private void Update()
        {
            if (!_capturedBaseline) CaptureVillageBaseline();

            if (_playerTransform == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) _playerTransform = p.transform;
            }

            // Safety sync in case the player teleported out (e.g., respawn) without firing OnTriggerExit
            if (_playerInside && _playerTransform != null && _triggerCollider != null)
            {
                Vector3 checkPos = _playerTransform.position + Vector3.up * 0.5f;
                if ((_triggerCollider.ClosestPoint(checkPos) - checkPos).sqrMagnitude > 0.25f)
                {
                    _playerInside = false;
                }
            }

            float target = _playerInside ? 1f : 0f;
            float prevBlend = _blend;
            _blend = Mathf.MoveTowards(_blend, target, transitionSpeed * Time.deltaTime);

            if (_lightningSkyFlashBoost > 0f)
            {
                _lightningSkyFlashBoost = Mathf.MoveTowards(_lightningSkyFlashBoost, 0f, 5.5f * Time.deltaTime);
            }

            if (Mathf.Abs(_blend - prevBlend) > 0.0001f || _lightningSkyFlashBoost > 0.001f)
            {
                ApplyAtmosphereBlend(Mathf.SmoothStep(0f, 1f, _blend));
            }

            if (_playerTransform != null && _blend > 0.01f)
            {
                Vector3 weatherPos = _playerTransform.position + weatherFollowOffset;
                if (stormRainParticles != null)
                    stormRainParticles.transform.position = weatherPos;
                if (stormStaticSparksParticles != null)
                    stormStaticSparksParticles.transform.position = _playerTransform.position + Vector3.up * 2.5f;
            }
        }

        private void ApplyAtmosphereBlend(float t)
        {
            float flash = _lightningSkyFlashBoost * Mathf.Lerp(0.25f, 1.0f, t);

            if (directionalSun != null)
            {
                Color c = Color.Lerp(_baseSunColor, stormSunColor, t);
                if (flash > 0.01f)
                    c = Color.Lerp(c, new Color(0.76f, 0.90f, 1.0f), Mathf.Clamp01(flash * 0.55f));

                directionalSun.color = c;
                directionalSun.intensity = Mathf.Lerp(_baseSunIntensity, stormSunIntensity, t) + flash * 0.95f;
                directionalSun.shadowStrength = Mathf.Lerp(_baseShadowStrength, stormShadowStrength, t);
            }

            RenderSettings.fog = true;
            Color fogCol = Color.Lerp(_baseFogColor, stormFogColor, t);
            if (flash > 0.01f)
                fogCol = Color.Lerp(fogCol, new Color(0.46f, 0.58f, 0.78f), Mathf.Clamp01(flash * 0.35f));

            RenderSettings.fogColor = fogCol;
            RenderSettings.fogStartDistance = Mathf.Lerp(_baseFogStart, stormFogStartDistance, t);
            RenderSettings.fogEndDistance = Mathf.Lerp(_baseFogEnd, stormFogEndDistance, t);

            RenderSettings.ambientSkyColor = Color.Lerp(_baseAmbSky, stormAmbientSky, t) * (1f + flash * 0.35f);
            RenderSettings.ambientEquatorColor = Color.Lerp(_baseAmbEquator, stormAmbientEquator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(_baseAmbGround, stormAmbientGround, t);

            if (_runtimeSkyboxInstance != null && _hasCustomSkyboxProps)
            {
                Color top = Color.Lerp(_baseSkyTop, stormSkyTopColor, t);
                Color hor = Color.Lerp(_baseSkyHorizon, stormSkyHorizonColor, t);
                if (flash > 0.01f)
                {
                    top = Color.Lerp(top, new Color(0.38f, 0.52f, 0.75f), Mathf.Clamp01(flash * 0.40f));
                    hor = Color.Lerp(hor, new Color(0.55f, 0.70f, 0.92f), Mathf.Clamp01(flash * 0.45f));
                }
                _runtimeSkyboxInstance.SetColor("_TopSkyColor", top);
                _runtimeSkyboxInstance.SetColor("_HorizonColor", hor);
                if (_runtimeSkyboxInstance.HasProperty("_GroundColor"))
                    _runtimeSkyboxInstance.SetColor("_GroundColor", Color.Lerp(_baseSkyGround, stormSkyGroundColor, t));
                if (_runtimeSkyboxInstance.HasProperty("_SunColor"))
                    _runtimeSkyboxInstance.SetColor("_SunColor", Color.Lerp(_baseSkySun, stormSkySunDiscColor, t));
            }

            SetParticleRate(stormRainParticles, maxRainEmissionRate * t);
            SetParticleRate(stormStaticSparksParticles, maxSparksEmissionRate * t);
        }

        private static void SetParticleRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
            if (rate > 0.1f && !ps.isPlaying) ps.Play();
            else if (rate <= 0.05f && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
