using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.Visuals;
using UnityEngine;

namespace SoloLeveling.World
{
    /// <summary>
    /// Safety recovery trigger submerged inside Zone 2's deep Great Frost Lake ("LAC") beneath the
    /// jumpable giant lilypad archipelago ("NUFĂR"). Because the lakebed is an inaccessible ~16m abyss,
    /// falling off a lilypad splashes into the freezing water and returns the player cleanly onto the
    /// nearest safe lilypad or lakeside Viking dock.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class Zone2LakeSafetyVolume : MonoBehaviour
    {
        public float waterSurfaceY = 7.40f;
        public float submergeTriggerY = 5.85f;
        public Vector3 fallbackDockSafePoint = new Vector3(-212.5f, 7.95f, -128.0f);
        public Transform[] safeLandingAnchors;

        private float _lastRescueTime = -99f;

        private void Awake()
        {
            var box = GetComponent<BoxCollider>();
            if (box != null) box.isTrigger = true;
        }

        private void Update()
        {
            var hc = HunterController.Instance;
            if (hc == null || Time.time - _lastRescueTime < 0.85f) return;

            Vector3 p = hc.transform.position;
            if (p.y > submergeTriggerY) return;

            if (!Zone2FrostlandsHeightField.IsPointInsideDeepLakeBasin(p.x, p.z))
                return;

            RescuePlayerToNearestLilypadOrDock(hc, p);
        }

        private void OnTriggerStay(Collider other)
        {
            if (Time.time - _lastRescueTime < 0.85f) return;
            var hc = HunterController.Instance;
            if (hc == null) return;
            if (other.transform != hc.transform && other.transform.root != hc.transform) return;

            if (hc.transform.position.y <= submergeTriggerY)
            {
                RescuePlayerToNearestLilypadOrDock(hc, hc.transform.position);
            }
        }

        private void RescuePlayerToNearestLilypadOrDock(HunterController hc, Vector3 splashPos)
        {
            _lastRescueTime = Time.time;

            Vector3 surfaceSplash = new Vector3(splashPos.x, waterSurfaceY + 0.08f, splashPos.z);
            Color frostSplashCol = new Color(0.45f, 0.90f, 0.96f, 1f);
            CombatVFX.SpawnShockwaveRing(surfaceSplash, frostSplashCol, 3.6f, 0.38f, includeDust: false);
            CombatVFX.SpawnHitSparks(surfaceSplash, frostSplashCol, 18);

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

            HunterStats.Instance?.NotifySystem("Apa glaciară a lacului este adâncă! Sări pe nuferii giganți de gheață.");
        }
    }
}
