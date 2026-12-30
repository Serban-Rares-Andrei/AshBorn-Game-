using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.Visuals;
using UnityEngine;

namespace SoloLeveling.World
{
    /// <summary>
    /// Safety recovery trigger submerged inside Zone 2's deep Great Frost Lake ("LAC") beneath the
    /// jumpable giant lilypad archipelago ("NUFĂR").
    /// When the player falls off a lilypad into the freezing water, buoys them at the surface for
    /// ~2.1 seconds (letting the Frost Piranha school rush in for a few light bites) before rescuing
    /// them back onto the nearest safe lilypad or lakeside Viking dock.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class Zone2LakeSafetyVolume : MonoBehaviour
    {
        public static bool IsPlayerInLakeWater { get; private set; }

        public float waterSurfaceY = 7.40f;
        public float submergeTriggerY = 7.05f;
        public float buoySurfaceOffset = -0.82f;
        public float piranhaAmbushWindowSeconds = 2.10f;
        public Vector3 fallbackDockSafePoint = new Vector3(-212.5f, 7.95f, -128.0f);
        public Transform[] safeLandingAnchors;

        private float _lastRescueTime = -99f;
        private float _inWaterElapsed = 0f;
        private bool _isBuoyedInWater = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsPlayerInLakeWater = false;
        }

        private void Awake()
        {
            var box = GetComponent<BoxCollider>();
            if (box != null) box.isTrigger = true;
        }

        private void OnDisable()
        {
            IsPlayerInLakeWater = false;
            _isBuoyedInWater = false;
        }

        private void Update()
        {
            var hc = HunterController.Instance;
            if (hc == null)
            {
                IsPlayerInLakeWater = false;
                _isBuoyedInWater = false;
                return;
            }

            if (Time.time - _lastRescueTime < 0.85f)
            {
                IsPlayerInLakeWater = false;
                _isBuoyedInWater = false;
                return;
            }

            Vector3 p = hc.transform.position;
            bool inBasin = Zone2FrostlandsHeightField.IsPointInsideDeepLakeBasin(p.x, p.z);

            if (!inBasin)
            {
                IsPlayerInLakeWater = false;
                _isBuoyedInWater = false;
                _inWaterElapsed = 0f;
                return;
            }

            // Player jumped back out onto a lilypad or dock safely
            if (!_isBuoyedInWater && p.y > submergeTriggerY)
            {
                IsPlayerInLakeWater = false;
                _inWaterElapsed = 0f;
                return;
            }

            if (_isBuoyedInWater && p.y > waterSurfaceY + 0.10f)
            {
                IsPlayerInLakeWater = false;
                _isBuoyedInWater = false;
                _inWaterElapsed = 0f;
                return;
            }

            if (!_isBuoyedInWater)
            {
                _isBuoyedInWater = true;
                _inWaterElapsed = 0f;
                IsPlayerInLakeWater = true;

                Vector3 surfaceSplash = new Vector3(p.x, waterSurfaceY + 0.08f, p.z);
                Color frostSplashCol = new Color(0.45f, 0.90f, 0.96f, 1f);
                CombatVFX.SpawnShockwaveRing(surfaceSplash, frostSplashCol, 3.6f, 0.38f, includeDust: false);
                CombatVFX.SpawnHitSparks(surfaceSplash, frostSplashCol, 18);
                HunterStats.Instance?.NotifySystem("Ai căzut în lac! Piranha de gheață atacă!");
            }

            IsPlayerInLakeWater = true;
            _inWaterElapsed += Time.deltaTime;

            if (_inWaterElapsed >= piranhaAmbushWindowSeconds)
            {
                RescuePlayerToNearestLilypadOrDock(hc, p);
            }
        }

        private void LateUpdate()
        {
            if (!_isBuoyedInWater) return;
            var hc = HunterController.Instance;
            if (hc == null) return;

            // Keep player buoyed near the water surface while in the ambush window instead of sinking into -8.5m abyss
            float buoyY = waterSurfaceY + buoySurfaceOffset;
            Vector3 p = hc.transform.position;
            if (p.y < buoyY)
            {
                var cc = hc.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                hc.transform.position = new Vector3(p.x, buoyY, p.z);
                if (cc != null) cc.enabled = true;
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (_isBuoyedInWater || Time.time - _lastRescueTime < 0.85f) return;
            var hc = HunterController.Instance;
            if (hc == null) return;
            if (other.transform != hc.transform && other.transform.root != hc.transform) return;

            if (hc.transform.position.y <= submergeTriggerY &&
                Zone2FrostlandsHeightField.IsPointInsideDeepLakeBasin(hc.transform.position.x, hc.transform.position.z))
            {
                // Handled smoothly in Update/LateUpdate so the piranhas get the 2.1s ambush window
            }
        }

        private void RescuePlayerToNearestLilypadOrDock(HunterController hc, Vector3 splashPos)
        {
            _lastRescueTime = Time.time;
            _isBuoyedInWater = false;
            _inWaterElapsed = 0f;
            IsPlayerInLakeWater = false;

            Vector3 surfaceSplash = new Vector3(splashPos.x, waterSurfaceY + 0.08f, splashPos.z);
            Color frostSplashCol = new Color(0.45f, 0.90f, 0.96f, 1f);
            CombatVFX.SpawnShockwaveRing(surfaceSplash, frostSplashCol, 3.2f, 0.34f, includeDust: false);

            Vector3 bestTarget = fallbackDockSafePoint;
            float bestDistSq = float.MaxValue;

            if (safeLandingAnchors != null)
            {
                for (int i = 0; i < safeLandingAnchors.Length; i++)
                {
                    Transform a = safeLandingAnchors[i];
                    if (a == null) continue;
                    float dSq = (a.position - splashPos).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestTarget = a.position + Vector3.up * 0.35f;
                    }
                }
            }

            var cc = hc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            hc.transform.position = bestTarget;
            if (cc != null) cc.enabled = true;

            HunterStats.Instance?.NotifySystem("Ai reușit să ieși din apa înghețată! Sări pe nuferi.");
        }
    }
}
