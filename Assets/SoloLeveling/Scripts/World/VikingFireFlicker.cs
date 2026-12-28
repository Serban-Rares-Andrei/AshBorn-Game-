using UnityEngine;

namespace SoloLeveling.World
{
    /// <summary>
    /// Subtle procedural firelight flicker for Viking iron braziers and campfires in Zone 2
    /// so warm Norse hearth flames feel alive against the cold winter mist.
    /// </summary>
    public class VikingFireFlicker : MonoBehaviour
    {
        public Light targetLight;
        public float baseIntensity = 2.6f;
        public float flickerAmplitude = 0.55f;
        public float flickerSpeed = 7.5f;
        public float phaseOffset;

        private void Awake()
        {
            if (targetLight == null)
                targetLight = GetComponent<Light>();
            if (Mathf.Abs(phaseOffset) < 0.001f)
                phaseOffset = (transform.position.x * 0.37f + transform.position.z * 0.53f) % 10f;
        }

        private void Update()
        {
            if (targetLight == null) return;
            float t = Time.time * flickerSpeed + phaseOffset;
            float wave = Mathf.Sin(t) * 0.55f + Mathf.Cos(t * 2.13f) * 0.30f + Mathf.Sin(t * 3.77f) * 0.15f;
            targetLight.intensity = Mathf.Max(0.4f, baseIntensity + wave * flickerAmplitude);
        }
    }
}
