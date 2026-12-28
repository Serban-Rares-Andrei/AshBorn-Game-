using UnityEngine;

namespace SoloLeveling.World
{
    /// <summary>
    /// Modular self-contained controller for Zone 2's final Circular Arena Island ("Zone2_CircularArenaIsland").
    /// Holds the 40m-radius circular combat deck, its own 360-degree ring of mountains, rim props,
    /// and a full sculpted conical rock underbelly so the entire sub-assembly can later be raised to
    /// float high in the air as a single unit without tearing or opening holes in Zone 2's base terrain.
    /// </summary>
    public class Zone2CircularArenaIsland : MonoBehaviour
    {
        public static Zone2CircularArenaIsland ActiveInstance { get; private set; }

        [Header("Modular Floating Arena Configuration")]
        public Vector3 groundedWorldPosition = new Vector3(-290.0f, 25.0f, -465.0f);
        public float playableInnerRadius = 40.0f;
        public float outerMountainSkirtRadius = 62.0f;

        /// <summary>
        /// Current vertical lift above the grounded caldera socket (0 when resting on terrain, >0 when floating).
        /// </summary>
        public float CurrentLiftOffsetY => transform.position.y - groundedWorldPosition.y;

        public static float ActiveLiftOffsetY => ActiveInstance != null ? ActiveInstance.CurrentLiftOffsetY : 0f;

        private void OnEnable()
        {
            ActiveInstance = this;
        }

        private void OnDisable()
        {
            if (ActiveInstance == this)
                ActiveInstance = null;
        }

        /// <summary>
        /// Moves the entire modular circular arena + surrounding mountain ring + conical rock underbelly
        /// cleanly to the requested hover altitude above its grounded terrain socket.
        /// </summary>
        public void SetFloatingLiftHeight(float liftMetersAboveGround)
        {
            float clampedLift = Mathf.Max(0f, liftMetersAboveGround);
            transform.position = groundedWorldPosition + Vector3.up * clampedLift;
        }
    }
}
