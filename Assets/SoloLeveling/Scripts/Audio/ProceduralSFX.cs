using System.Collections.Generic;
using UnityEngine;

namespace SoloLeveling.Audio
{
    public class ProceduralSFX : MonoBehaviour
    {
        public static ProceduralSFX Instance { get; private set; }

        private AudioSource _source;
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.volume = 0.50f;

            GenerateClips();
        }

        private void GenerateClips()
        {
            _clips["system"] = CreateToneClip("SystemPing", 0.26f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 11f);
                float f1 = Mathf.Sin(2f * Mathf.PI * 784f * t);
                float f2 = Mathf.Sin(2f * Mathf.PI * 1176f * t) * 0.5f;
                return (f1 + f2) * 0.28f * env;
            });

            _clips["levelup"] = CreateToneClip("LevelUp", 0.65f, (t, dur) =>
            {
                float freq = t < 0.16f ? 440f : (t < 0.32f ? 554.37f : (t < 0.48f ? 659.25f : 880f));
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / dur));
                return Mathf.Sin(2f * Mathf.PI * freq * t) * 0.35f * env;
            });

            // Heavy War-Axe / Steel Whoosh
            _clips["swing"] = CreateToneClip("HeavyAxeWhoosh", 0.24f, (t, dur) =>
            {
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / dur)) * Mathf.Exp(-t * 7f);
                float noise = (Random.value * 2f - 1f) * 0.42f;
                float lowWhoosh = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(240f, 85f, t / dur) * t) * 0.52f;
                return (noise + lowWhoosh) * env;
            });

            // Armored Steel Impact + Crunch
            _clips["hit"] = CreateToneClip("ArmorImpact", 0.20f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 20f);
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(175f, 48f, t / dur) * t) * 0.6f;
                float metalClink = Mathf.Sin(2f * Mathf.PI * 1420f * t) * Mathf.Exp(-t * 35f) * 0.35f;
                float grit = (Random.value * 2f - 1f) * Mathf.Exp(-t * 40f) * 0.25f;
                return (thud + metalClink + grit) * env;
            });

            // Heavy Metallic Critical Cleave
            _clips["crit"] = CreateToneClip("HeavySteelCrit", 0.30f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 11f);
                float slam = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 52f, t / dur) * t) * 0.55f;
                float ring1 = Mathf.Sin(2f * Mathf.PI * 1240f * t) * 0.28f;
                float ring2 = Mathf.Sin(2f * Mathf.PI * 1890f * t) * 0.20f;
                return (slam + ring1 + ring2) * env;
            });

            // Shield / Weapon Steel Block Clang
            _clips["block"] = CreateToneClip("SteelBlockClang", 0.28f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 14f);
                float clang1 = Mathf.Sin(2f * Mathf.PI * 960f * t) * 0.45f;
                float clang2 = Mathf.Sin(2f * Mathf.PI * 1580f * t) * 0.35f;
                float clang3 = Mathf.Sin(2f * Mathf.PI * 2340f * t) * 0.20f;
                return (clang1 + clang2 + clang3) * env;
            });

            _clips["bow"] = CreateToneClip("WarBow", 0.18f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 16f);
                float twang = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(460f, 180f, t / dur) * t);
                return twang * 0.42f * env;
            });

            _clips["shuriken"] = CreateToneClip("Shuriken", 0.13f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 22f);
                float zing = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(1500f, 680f, t / dur) * t);
                return zing * 0.32f * env;
            });
        }

        private AudioClip CreateToneClip(string name, float duration, System.Func<float, float, float> sampleFunc)
        {
            int sampleRate = 22050;
            int length = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / sampleRate;
                data[i] = Mathf.Clamp(sampleFunc(t, duration), -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Play(string key, float pitchVariance = 0.08f)
        {
            if (_source == null || !_clips.TryGetValue(key, out AudioClip clip)) return;
            _source.pitch = 1f + Random.Range(-pitchVariance, pitchVariance);
            _source.PlayOneShot(clip);
        }
    }
}
