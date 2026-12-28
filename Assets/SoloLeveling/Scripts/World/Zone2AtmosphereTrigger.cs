using SoloLeveling.Core;
using SoloLeveling.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoloLeveling.World
{
    /// <summary>
    /// Distance-progressive winter atmosphere & snowfall controller for Zone 2 ("Map_Zone2_Frostlands").
    /// As the player advances deeper past Hero_NE_Arched_BridgeGate into the Frostlands Valley:
    ///   - Foothills (0.10..0.35): Crisp cool Nordic sunlight, misty fjord haze, rare drifting snowflakes.
    ///   - Mid-Valley & Great Lake (0.35..0.70): Cold winter light, pale ice-blue fog, steady gentle snowfall.
    ///   - Northern Snowfields & Circular Arena (0.70..1.00): Deep arctic lighting, cold winter skybox,
    ///     thick pale-blue winter fog, dense snowfall, and light swirling blizzard wind gusts.
    /// Coexists cleanly with Zone 1's ZoneAtmosphereTrigger without overwriting Golden Hour village baseline.
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public class Zone2AtmosphereTrigger : MonoBehaviour
    {
        [Header("Zone Info & Smooth Progression")]
        public string zoneDisplayName = "Zona 2  ·  Ținutul Înghețat al Nordului (Lv. 5–15)";
        public string deepWinterArenaNotice = "Vârful Viscolului  ·  Arena Nordică Înghețată";
        public bool showNotificationOnEnter = true;
        [Range(0.3f, 5.0f)] public float blendResponseSpeed = 1.45f;

        [Header("Mid-Valley Nordic Cold Lighting (Progress ~ 0.45)")]
        public Light directionalSun;
        public Color midFrostSunColor = new Color(0.84f, 0.90f, 0.98f, 1f);
        public float midFrostSunIntensity = 1.42f;
        public Color midFrostFogColor = new Color(0.68f, 0.77f, 0.87f, 1f);
        public float midFrostFogStart = 64f;
        public float midFrostFogEnd = 420f;

        [Header("Deep Winter / Circular Arena Lighting (Progress = 1.0)")]
        public Color deepWinterSunColor = new Color(0.68f, 0.82f, 1.00f, 1f);
        public float deepWinterSunIntensity = 1.18f;
        public float deepWinterShadowStrength = 0.64f;
        public Color deepWinterFogColor = new Color(0.75f, 0.84f, 0.94f, 1f);
        public float deepWinterFogStart = 36f;
        public float deepWinterFogEnd = 295f;

        [Header("Winter Ambient (Trilight)")]
        public Color winterAmbientSky = new Color(0.54f, 0.67f, 0.86f, 1f);
        public Color winterAmbientEquator = new Color(0.50f, 0.59f, 0.72f, 1f);
        public Color winterAmbientGround = new Color(0.40f, 0.47f, 0.58f, 1f);

        [Header("Winter Skybox Gradient")]
        public Color winterSkyTopColor = new Color(0.20f, 0.33f, 0.54f, 1f);
        public Color winterSkyHorizonColor = new Color(0.74f, 0.84f, 0.94f, 1f);
        public Color winterSkyGroundColor = new Color(0.44f, 0.51f, 0.60f, 1f);
        public Color winterSkySunDiscColor = new Color(0.84f, 0.93f, 1.00f, 1f);

        [Header("Player-Following Snowfall & Blizzard Particles")]
        public ParticleSystem snowfallParticles;
        public float minMidSnowEmissionRate = 22f;
        public float maxDeepSnowEmissionRate = 340f;
        public ParticleSystem blizzardWindGustParticles;
        public float maxBlizzardGustEmissionRate = 95f;
        public Vector3 snowFollowOffset = new Vector3(0f, 16.5f, 0f);

        public float CurrentFrostBlend => _currentBlend;

        private Transform _playerTransform;
        private float _currentBlend;
        private bool _wasInZone2;
        private bool _announcedDeepWinter;
        private float _lastNotifTime = -99f;

        // Captured Village Golden Hour baseline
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

        private bool _hasSkyboxColors;
        private Color _baseSkyTop;
        private Color _baseSkyHorizon;
        private Color _baseSkyGround;
        private Color _baseSkySun;

        private void Awake()
        {
            CaptureVillageBaseline();
        }

        private void Start()
        {
            CaptureVillageBaseline();
            SetParticleRate(snowfallParticles, 0f);
            SetParticleRate(blizzardWindGustParticles, 0f);

            if (HunterStats.Instance != null)
                HunterStats.Instance.OnPlayerRespawned += HandlePlayerRespawned;
        }

        private void OnDisable()
        {
            if (_currentBlend > 0.0001f)
            {
                _currentBlend = 0f;
                RestoreVillageBaseline();
            }
        }

        private void OnDestroy()
        {
            if (HunterStats.Instance != null)
                HunterStats.Instance.OnPlayerRespawned -= HandlePlayerRespawned;
            if (_currentBlend > 0.0001f)
            {
                _currentBlend = 0f;
                RestoreVillageBaseline();
            }
        }

        private void HandlePlayerRespawned()
        {
            bool hadEffect = _currentBlend > 0.0001f;
            _currentBlend = 0f;
            _wasInZone2 = false;
            _announcedDeepWinter = false;

            if (hadEffect)
                RestoreVillageBaseline();

            if (snowfallParticles != null)
                snowfallParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (blizzardWindGustParticles != null)
                blizzardWindGustParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void CaptureVillageBaseline()
        {
            if (_capturedBaseline) return;

            if (directionalSun == null)
            {
                GameObject sunGo = GameObject.Find("Directional Light");
                if (sunGo != null) directionalSun = sunGo.GetComponent<Light>();
                if (directionalSun == null) directionalSun = RenderSettings.sun;
            }

            if (directionalSun == null) return;
            _capturedBaseline = true;

            _baseSunColor = directionalSun.color;
            _baseSunIntensity = directionalSun.intensity;
            _baseShadowStrength = directionalSun.shadowStrength;

            _baseFogEnabled = RenderSettings.fog;
            _baseFogMode = RenderSettings.fogMode;
            _baseFogColor = RenderSettings.fogColor;
            _baseFogStart = RenderSettings.fogStartDistance;
            _baseFogEnd = RenderSettings.fogEndDistance;

            _baseAmbSky = RenderSettings.ambientSkyColor;
            _baseAmbEquator = RenderSettings.ambientEquatorColor;
            _baseAmbGround = RenderSettings.ambientGroundColor;

            Material sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_TopSkyColor") && sky.HasProperty("_HorizonColor"))
            {
                _hasSkyboxColors = true;
                _baseSkyTop = sky.GetColor("_TopSkyColor");
                _baseSkyHorizon = sky.GetColor("_HorizonColor");
                _baseSkyGround = sky.HasProperty("_GroundColor") ? sky.GetColor("_GroundColor") : _baseAmbGround;
                _baseSkySun = sky.HasProperty("_SunColor") ? sky.GetColor("_SunColor") : Color.white;
            }
        }

        private void RestoreVillageBaseline()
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

            Material sky = RenderSettings.skybox;
            if (sky != null && _hasSkyboxColors && sky.HasProperty("_TopSkyColor"))
            {
                sky.SetColor("_TopSkyColor", _baseSkyTop);
                sky.SetColor("_HorizonColor", _baseSkyHorizon);
                if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", _baseSkyGround);
                if (sky.HasProperty("_SunColor")) sky.SetColor("_SunColor", _baseSkySun);
            }

            SetParticleRate(snowfallParticles, 0f);
            SetParticleRate(blizzardWindGustParticles, 0f);
        }

        private void Update()
        {
            if (!_capturedBaseline) CaptureVillageBaseline();

            if (_playerTransform == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) _playerTransform = p.transform;
                if (_playerTransform == null) return;
            }

            Vector3 pos = _playerTransform.position;
            float targetFrost = Zone2FrostlandsHeightField.EvalAtmosphereColdProgression(pos.x, pos.z);

            bool inZoneNow = targetFrost > 0.08f;
            if (inZoneNow && !_wasInZone2)
            {
                _wasInZone2 = true;
                if (showNotificationOnEnter && Time.time - _lastNotifTime > 12f)
                {
                    _lastNotifTime = Time.time;
                    if (SystemUI.Instance != null && !string.IsNullOrEmpty(zoneDisplayName))
                        SystemUI.Instance.EnqueueNotification(zoneDisplayName);
                }
            }
            else if (!inZoneNow && targetFrost < 0.02f)
            {
                _wasInZone2 = false;
                _announcedDeepWinter = false;
            }

            if (targetFrost > 0.85f && !_announcedDeepWinter)
            {
                _announcedDeepWinter = true;
                if (showNotificationOnEnter && SystemUI.Instance != null && !string.IsNullOrEmpty(deepWinterArenaNotice))
                    SystemUI.Instance.EnqueueNotification(deepWinterArenaNotice);
            }

            float prev = _currentBlend;
            _currentBlend = Mathf.MoveTowards(_currentBlend, targetFrost, blendResponseSpeed * Time.deltaTime);

            if (Mathf.Abs(_currentBlend - prev) > 0.0001f)
            {
                if (_currentBlend <= 0.0001f)
                    RestoreVillageBaseline();
                else
                    ApplyProgressiveWinterAtmosphere(_currentBlend);
            }

            if (_currentBlend > 0.02f)
            {
                Vector3 snowPos = pos + snowFollowOffset;
                if (snowfallParticles != null)
                    snowfallParticles.transform.position = snowPos;
                if (blizzardWindGustParticles != null)
                    blizzardWindGustParticles.transform.position = pos + new Vector3(10f, 5.5f, 6f);
            }
        }

        private void ApplyProgressiveWinterAtmosphere(float frostT)
        {
            float smoothT = Mathf.SmoothStep(0f, 1f, frostT);
            float lowerHalf = Mathf.Clamp01(smoothT / 0.50f);
            float upperHalf = Mathf.Clamp01((smoothT - 0.50f) / 0.50f);

            if (directionalSun != null)
            {
                Color sunCol = smoothT < 0.50f
                    ? Color.Lerp(_baseSunColor, midFrostSunColor, lowerHalf)
                    : Color.Lerp(midFrostSunColor, deepWinterSunColor, upperHalf);
                float sunInt = smoothT < 0.50f
                    ? Mathf.Lerp(_baseSunIntensity, midFrostSunIntensity, lowerHalf)
                    : Mathf.Lerp(midFrostSunIntensity, deepWinterSunIntensity, upperHalf);

                directionalSun.color = sunCol;
                directionalSun.intensity = sunInt;
                directionalSun.shadowStrength = Mathf.Lerp(_baseShadowStrength, deepWinterShadowStrength, smoothT);
            }

            RenderSettings.fog = true;
            Color fogCol = smoothT < 0.50f
                ? Color.Lerp(_baseFogColor, midFrostFogColor, lowerHalf)
                : Color.Lerp(midFrostFogColor, deepWinterFogColor, upperHalf);
            float fogStart = smoothT < 0.50f
                ? Mathf.Lerp(_baseFogStart, midFrostFogStart, lowerHalf)
                : Mathf.Lerp(midFrostFogStart, deepWinterFogStart, upperHalf);
            float fogEnd = smoothT < 0.50f
                ? Mathf.Lerp(_baseFogEnd, midFrostFogEnd, lowerHalf)
                : Mathf.Lerp(midFrostFogEnd, deepWinterFogEnd, upperHalf);

            RenderSettings.fogColor = fogCol;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;

            RenderSettings.ambientSkyColor = Color.Lerp(_baseAmbSky, winterAmbientSky, smoothT);
            RenderSettings.ambientEquatorColor = Color.Lerp(_baseAmbEquator, winterAmbientEquator, smoothT);
            RenderSettings.ambientGroundColor = Color.Lerp(_baseAmbGround, winterAmbientGround, smoothT);

            Material sky = RenderSettings.skybox;
            if (sky != null && _hasSkyboxColors && sky.HasProperty("_TopSkyColor"))
            {
                sky.SetColor("_TopSkyColor", Color.Lerp(_baseSkyTop, winterSkyTopColor, smoothT));
                sky.SetColor("_HorizonColor", Color.Lerp(_baseSkyHorizon, winterSkyHorizonColor, smoothT));
                if (sky.HasProperty("_GroundColor"))
                    sky.SetColor("_GroundColor", Color.Lerp(_baseSkyGround, winterSkyGroundColor, smoothT));
                if (sky.HasProperty("_SunColor"))
                    sky.SetColor("_SunColor", Color.Lerp(_baseSkySun, winterSkySunDiscColor, smoothT));
            }

            // Snowfall ramps from sparse flakes after frostT > 0.16 up to dense snowfall (340/s) near the northern arena!
            float snowRate = 0f;
            if (frostT > 0.16f)
            {
                float snowU = Mathf.Clamp01((frostT - 0.16f) / 0.84f);
                snowRate = Mathf.Lerp(minMidSnowEmissionRate * 0.35f, maxDeepSnowEmissionRate, snowU * snowU);
            }
            SetParticleRate(snowfallParticles, snowRate);

            // Lateral blizzard wind gusts kick in across the snowy northern third (frostT > 0.58 -> 1.0)
            float gustRate = 0f;
            if (frostT > 0.58f)
            {
                float gustU = Mathf.Clamp01((frostT - 0.58f) / 0.42f);
                gustRate = maxBlizzardGustEmissionRate * gustU * gustU;
            }
            SetParticleRate(blizzardWindGustParticles, gustRate);
        }

        private static void SetParticleRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
            if (rate > 0.15f && !ps.isPlaying) ps.Play();
            else if (rate <= 0.08f && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
