using UnityEngine;

namespace SoloLeveling.Visuals
{
    public class SpinningPortalVortex : MonoBehaviour
    {
        public float spinSpeed = 50f;
        public Vector3 spinAxis = Vector3.up;

        private void Update()
        {
            transform.Rotate(spinAxis, spinSpeed * Time.deltaTime, Space.Self);
        }
    }

    public class FlickeringBrazierLight : MonoBehaviour
    {
        public float baseIntensity = 2.4f;
        public float flickerAmplitude = 0.55f;
        public float flickerSpeed = 6.5f;

        private Light _light;
        private float _seed;

        private void Start()
        {
            _light = GetComponent<Light>();
            _seed = Random.Range(0f, 100f);
        }

        private void Update()
        {
            if (_light == null) return;
            float n = Mathf.PerlinNoise(Time.time * flickerSpeed, _seed);
            _light.intensity = baseIntensity + (n - 0.5f) * 2f * flickerAmplitude;
        }
    }

    public class TransientVFX : MonoBehaviour
    {
        public float duration = 0.25f;
        public Vector3 startScale = Vector3.one;
        public Vector3 endScale = Vector3.one * 2f;

        private float _elapsed;

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, duration));
            transform.localScale = Vector3.Lerp(startScale, endScale, t);
            if (_elapsed >= duration) Destroy(gameObject);
        }
    }

    public static class CombatVFX
    {
        private static Texture2D _softRadialTex;
        private static Material _sparkParticleMat;
        private static Material _dustParticleMat;

        private static Texture2D GetSoftRadialTexture()
        {
            if (_softRadialTex != null) return _softRadialTex;
            const int size = 32;
            _softRadialTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _softRadialTex.wrapMode = TextureWrapMode.Clamp;
            Color[] cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((float)y / (size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((float)x / (size - 1)) * 2f - 1f;
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    cols[y * size + x] = new Color(1f, 1f, 1f, d * d);
                }
            }
            _softRadialTex.SetPixels(cols);
            _softRadialTex.Apply();
            return _softRadialTex;
        }

        private static Material GetParticleMat(bool additiveGlow)
        {
            if (additiveGlow && _sparkParticleMat != null) return _sparkParticleMat;
            if (!additiveGlow && _dustParticleMat != null) return _dustParticleMat;

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");

            var mat = new Material(sh);
            mat.SetTexture("_BaseMap", GetSoftRadialTexture());
            mat.mainTexture = GetSoftRadialTexture();
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additiveGlow ? 2f : 0f);
            mat.SetFloat("_SrcBlend", 5f);
            mat.SetFloat("_DstBlend", additiveGlow ? 1f : 10f);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = 3000;

            if (additiveGlow) _sparkParticleMat = mat;
            else _dustParticleMat = mat;
            return mat;
        }

        /// <summary>
        /// Spawns vivid crimson blood droplets bursting out of the character and dripping downward with gravity.
        /// </summary>
        public static void SpawnBloodSplatter(Vector3 hitPos, int count = 24)
        {
            // 1. High-visibility crimson blood splash streaks
            var go = new GameObject("BloodSplatterVFX");
            go.transform.position = hitPos;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.9f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.gravityModifier = 1.65f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.92f, 0.04f, 0.04f, 1f),
                new Color(0.55f, 0.01f, 0.01f, 1f));

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)count),
                new ParticleSystem.Burst(0.10f, (short)Mathf.Max(6, count / 2)),
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.22f;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.95f, 0.05f, 0.05f), 0f),
                    new GradientColorKey(new Color(0.45f, 0.01f, 0.01f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.92f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.045f;
            psr.lengthScale = 1.85f;
            psr.sharedMaterial = GetParticleMat(false);
            ps.Play();
            Object.Destroy(go, 1.45f);
        }

        /// <summary>
        /// Spawns a dense, full-gray, slightly transparent Ninja Shadow-Smoke burst (no red sparks).
        /// </summary>
        public static void SpawnShadowSmokeBurst(Vector3 pos, int count = 44)
        {
            var go = new GameObject("NinjaShadowSmokeVFX");
            go.transform.position = pos + Vector3.up * 0.85f;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.95f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.70f, 1.45f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.10f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.52f, 0.54f, 0.57f, 0.54f),
                new Color(0.72f, 0.74f, 0.77f, 0.44f));

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)count),
                new ParticleSystem.Burst(0.04f, (short)Mathf.Max(10, count / 3))
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.58f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.80f, 1f, 1.55f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.68f, 0.70f, 0.73f), 0f), new GradientColorKey(new Color(0.52f, 0.54f, 0.57f), 1f) },
                new[] { new GradientAlphaKey(0.54f, 0f), new GradientAlphaKey(0.40f, 0.45f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetParticleMat(false);
            ps.Play();
            Object.Destroy(go, 1.45f);
        }

        public static void SpawnHitSparks(Vector3 hitPos, Color color, int count = 12)
        {
            var go = new GameObject("SteelSparksVFX");
            go.transform.position = hitPos;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5.5f, 12.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
            main.gravityModifier = 1.8f;
            main.startColor = new Color(1.0f, 0.82f, 0.42f, 1f);

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count * 2, 8, 28)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.92f, 0.65f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.12f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.035f;
            psr.lengthScale = 2.2f;
            psr.sharedMaterial = GetParticleMat(additiveGlow: true);

            ps.Play();
            Object.Destroy(go, 0.65f);
        }

        public static void SpawnSandDustCloud(Vector3 groundPos, float scale = 1.0f)
        {
            var go = new GameObject("ArenaSandDustVFX");
            go.transform.position = groundPos + Vector3.up * 0.10f;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.7f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * scale, 2.4f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f * scale, 0.95f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.08f;
            main.startColor = new Color(0.76f, 0.67f, 0.53f, 0.36f);

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.RoundToInt(9 * scale)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.35f * scale;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 1.85f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.78f, 0.69f, 0.55f), 0f), new GradientColorKey(new Color(0.68f, 0.59f, 0.46f), 1f) },
                new[] { new GradientAlphaKey(0.0f, 0f), new GradientAlphaKey(0.38f, 0.18f), new GradientAlphaKey(0.0f, 1f) });
            colOverLife.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = GetParticleMat(additiveGlow: false);

            ps.Play();
            Object.Destroy(go, 1.1f);
        }

        /// <summary>
        /// Spawns a subtle, low-key puff of dust kicked up behind the Archer during an evasive roll.
        /// </summary>
        public static void SpawnArcherRollDust(Vector3 groundPos, Vector3 dashDir, float scale = 0.65f)
        {
            Vector3 backDir = -Vector3.ProjectOnPlane(dashDir, Vector3.up);
            if (backDir.sqrMagnitude < 0.001f) backDir = -Vector3.forward;
            backDir.Normalize();

            var go = new GameObject("ArcherRollDustVFX");
            Quaternion emitRot = Quaternion.LookRotation((backDir + Vector3.up * 0.32f).normalized, Vector3.up);
            go.transform.SetPositionAndRotation(groundPos + backDir * 0.22f + Vector3.up * 0.08f, emitRot);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f * scale, 2.5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f * scale, 0.56f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.76f, 0.68f, 0.55f, 0.26f);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 26f;
            shape.radius = 0.16f;

            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.dampen = 0.18f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 1.65f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.78f, 0.70f, 0.57f), 0f), new GradientColorKey(new Color(0.68f, 0.60f, 0.48f), 1f) },
                new[] { new GradientAlphaKey(0.0f, 0f), new GradientAlphaKey(0.26f, 0.20f), new GradientAlphaKey(0.0f, 1f) });
            colOverLife.color = grad;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetParticleMat(additiveGlow: false);
            ps.Play();
            Object.Destroy(go, 0.85f);
        }

        /// <summary>
        /// Spawns a satisfying multi-layered Dash Burst:
        ///   1) Directional kicked-up dirt & dust plume blasting backward from the knight's boots,
        ///   2) Fast stretched aerodynamic wind-streak particles rushing past the knight's armor & cape,
        ///   3) Expanding swirling air-vortex ring puff behind the torso!
        /// </summary>
        public static void SpawnDashLaunchBurst(Vector3 groundPos, Vector3 dashDir)
        {
            Vector3 backDir = (-dashDir.normalized + Vector3.up * 0.18f).normalized;
            Quaternion backRot = Quaternion.LookRotation(backDir, Vector3.up);

            // 1. Directional Takeoff Ground Dust Burst
            var dustGo = new GameObject("DashTakeoffDustVFX");
            dustGo.transform.SetPositionAndRotation(groundPos + Vector3.up * 0.12f, backRot);
            var psDust = dustGo.AddComponent<ParticleSystem>();
            psDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var dm = psDust.main;
            dm.playOnAwake = false;
            dm.loop = false;
            dm.duration = 0.65f;
            dm.simulationSpace = ParticleSystemSimulationSpace.World;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.78f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 6.2f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.98f);
            dm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            dm.gravityModifier = -0.10f;
            dm.startColor = new Color(0.76f, 0.66f, 0.50f, 0.48f);

            var de = psDust.emission;
            de.rateOverTime = 0f;
            de.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });

            var dsh = psDust.shape;
            dsh.shapeType = ParticleSystemShapeType.Cone;
            dsh.angle = 32f;
            dsh.radius = 0.28f;

            var dlim = psDust.limitVelocityOverLifetime;
            dlim.enabled = true;
            dlim.dampen = 0.16f;
            dlim.limit = 1.2f;

            var dsz = psDust.sizeOverLifetime;
            dsz.enabled = true;
            dsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 2.15f));

            var dcol = psDust.colorOverLifetime;
            dcol.enabled = true;
            var dgrad = new Gradient();
            dgrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.80f, 0.70f, 0.54f), 0f), new GradientColorKey(new Color(0.65f, 0.56f, 0.44f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.46f, 0.15f), new GradientAlphaKey(0f, 1f) });
            dcol.color = dgrad;

            dustGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetParticleMat(additiveGlow: false);
            psDust.Play();
            Object.Destroy(dustGo, 1.0f);

            // 2. Aerodynamic Stretched Wind-Streak Particles ('particule de vânt/aer')
            var windGo = new GameObject("DashWindStreaksVFX");
            windGo.transform.SetPositionAndRotation(groundPos + Vector3.up * 1.05f + dashDir * 0.45f, Quaternion.LookRotation(-dashDir.normalized, Vector3.up));
            var psWind = windGo.AddComponent<ParticleSystem>();
            psWind.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var wm = psWind.main;
            wm.playOnAwake = false;
            wm.loop = false;
            wm.duration = 0.35f;
            wm.simulationSpace = ParticleSystemSimulationSpace.World;
            wm.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            wm.startSpeed = new ParticleSystem.MinMaxCurve(11.0f, 20.5f);
            wm.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.095f);
            wm.startColor = new Color(0.92f, 0.96f, 1.00f, 0.45f);

            var we = psWind.emission;
            we.rateOverTime = 0f;
            we.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.00f, 18),
                new ParticleSystem.Burst(0.07f, 12),
            });

            var wsh = psWind.shape;
            wsh.shapeType = ParticleSystemShapeType.ConeVolume;
            wsh.angle = 8f;
            wsh.radius = 0.68f;
            wsh.length = 1.6f;

            var wcol = psWind.colorOverLifetime;
            wcol.enabled = true;
            var wgrad = new Gradient();
            wgrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.98f, 1.0f), 0f), new GradientColorKey(new Color(0.82f, 0.92f, 0.98f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.52f, 0.22f), new GradientAlphaKey(0f, 1f) });
            wcol.color = wgrad;

            var wpsr = windGo.GetComponent<ParticleSystemRenderer>();
            wpsr.renderMode = ParticleSystemRenderMode.Stretch;
            wpsr.velocityScale = 0.055f;
            wpsr.lengthScale = 4.5f;
            wpsr.sharedMaterial = GetParticleMat(additiveGlow: true);
            psWind.Play();
            Object.Destroy(windGo, 0.75f);

            // 3. Radial Air-Compression Vortex Puff Ring perpendicular to dash trajectory
            var ringGo = new GameObject("DashAirShockRingVFX");
            ringGo.transform.SetPositionAndRotation(groundPos + Vector3.up * 1.0f + dashDir * 0.25f, Quaternion.LookRotation(dashDir.normalized, Vector3.up));
            var psRing = ringGo.AddComponent<ParticleSystem>();
            psRing.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var rm = psRing.main;
            rm.playOnAwake = false;
            rm.loop = false;
            rm.duration = 0.30f;
            rm.simulationSpace = ParticleSystemSimulationSpace.World;
            rm.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.26f);
            rm.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            rm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            rm.startColor = new Color(0.90f, 0.96f, 1.0f, 0.34f);

            var re = psRing.emission;
            re.rateOverTime = 0f;
            re.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

            var rsh = psRing.shape;
            rsh.shapeType = ParticleSystemShapeType.Circle;
            rsh.radius = 0.32f;
            rsh.radiusThickness = 0f;

            var rcol = psRing.colorOverLifetime;
            rcol.enabled = true;
            rcol.color = wgrad;

            var rpsr = ringGo.GetComponent<ParticleSystemRenderer>();
            rpsr.renderMode = ParticleSystemRenderMode.Stretch;
            rpsr.velocityScale = 0.04f;
            rpsr.lengthScale = 2.6f;
            rpsr.sharedMaterial = GetParticleMat(additiveGlow: true);
            psRing.Play();
            Object.Destroy(ringGo, 0.6f);
        }

        public static TrailRenderer CreateDashWindStreamer(Transform parent, string name, Vector3 localOffset, float width = 0.13f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;

            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.20f;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = new AnimationCurve(
                new Keyframe(0f, width * 0.65f),
                new Keyframe(0.25f, width),
                new Keyframe(1f, 0f));
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.sharedMaterial = GetParticleMat(additiveGlow: true);

            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.94f, 0.98f, 1.0f), 0f), new GradientColorKey(new Color(0.78f, 0.90f, 0.98f), 1f) },
                new[] { new GradientAlphaKey(0.42f, 0f), new GradientAlphaKey(0.24f, 0.45f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = grad;
            trail.emitting = false;
            return trail;
        }

        public static void SpawnSlashArc(Vector3 worldPos, Quaternion worldRot, Color color, float size = 2.1f)
        {
            SpawnSandDustCloud(worldPos - Vector3.up * 0.9f, 0.7f);
        }

        public static void SpawnShockwaveRing(Vector3 groundPos, Color color, float maxDiameter = 8f, float duration = 0.35f)
        {
            SpawnSandDustCloud(groundPos, Mathf.Clamp(maxDiameter * 0.25f, 0.9f, 2.2f));

            var go = ModelBuilder.CreateArmorMeshPart(ArmorShape.FlatCircularDisc, null, "ShockwaveDustRing", groundPos + Vector3.up * 0.08f, Vector3.one * 0.5f, GetParticleMat(false));
            var vfx = go.AddComponent<TransientVFX>();
            vfx.duration = duration;
            vfx.startScale = new Vector3(0.6f, 1f, 0.6f);
            vfx.endScale = new Vector3(maxDiameter, 1f, maxDiameter);
        }

        public static void AttachTrail(GameObject projectile, Color color, float startWidth = 0.08f, float time = 0.14f)
        {
            var trail = projectile.AddComponent<TrailRenderer>();
            trail.time = time;
            trail.startWidth = startWidth;
            trail.endWidth = 0.0f;
            trail.minVertexDistance = 0.06f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.sharedMaterial = GetParticleMat(additiveGlow: true);
            trail.startColor = new Color(color.r, color.g, color.b, Mathf.Max(color.a, 0.65f));
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
        }
    }
}
