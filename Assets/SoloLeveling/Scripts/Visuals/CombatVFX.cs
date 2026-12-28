using System.Collections.Generic;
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

    public class TransientBakedMeshOwner : MonoBehaviour
    {
        public Mesh ownedMesh;

        private void OnDestroy()
        {
            if (ownedMesh != null) Destroy(ownedMesh);
        }
    }

    public class TransientVFX : MonoBehaviour
    {
        public float duration = 0.25f;
        public Vector3 startScale = Vector3.one;
        public Vector3 endScale = Vector3.one * 2f;
        public Color baseColor = Color.white;
        public bool fadeAlpha;

        private float _elapsed;
        private Renderer _rend;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            _rend = GetComponent<Renderer>();
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, duration));
            float eased = 1f - Mathf.Pow(1f - t, 2.2f);
            transform.localScale = Vector3.Lerp(startScale, endScale, eased);

            if (fadeAlpha && _rend != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                _rend.GetPropertyBlock(_mpb);
                Color c = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - t));
                _mpb.SetColor("_BaseColor", c);
                _mpb.SetColor("_Color", c);
                _rend.SetPropertyBlock(_mpb);
            }

            if (_elapsed >= duration) Destroy(gameObject);
        }
    }

    public static class CombatVFX
    {
        private static Texture2D _softRadialTex;
        private static Texture2D _shockwaveRingTex;
        private static Texture2D _smokeCloudTex;
        private static Material _sparkParticleMat;
        private static Material _dustParticleMat;
        private static Material _ringAlphaMat;
        private static Material _ringGlowMat;
        private static Material _smokeCloudMat;
        private static Material _smokeGlowCloudMat;
        private static Material _shadowCloneMat;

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

        /// <summary>
        /// Procedural 128x128 billowy FBM cloud puff texture so smoke particles look like
        /// organic swirling mist & smoke clouds rather than smooth radial circles or polygons.
        /// </summary>
        private static Texture2D GetSmokeCloudTexture()
        {
            if (_smokeCloudTex != null) return _smokeCloudTex;
            const int size = 128;
            _smokeCloudTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _smokeCloudTex.wrapMode = TextureWrapMode.Clamp;
            _smokeCloudTex.filterMode = FilterMode.Bilinear;

            Color[] cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / (size - 1);
                float dy = ny * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (float)x / (size - 1);
                    float dx = nx * 2f - 1f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    // 4-octave Perlin FBM turbulence for realistic wispy smoke edges
                    float n1 = Mathf.PerlinNoise(nx * 3.4f + 1.7f, ny * 3.4f + 4.3f);
                    float n2 = Mathf.PerlinNoise(nx * 6.8f + 9.1f, ny * 6.8f + 2.6f) * 0.50f;
                    float n3 = Mathf.PerlinNoise(nx * 13.6f + 3.2f, ny * 13.6f + 7.9f) * 0.25f;
                    float n4 = Mathf.PerlinNoise(nx * 24.0f + 5.5f, ny * 24.0f + 1.1f) * 0.12f;
                    float fbm = (n1 + n2 + n3 + n4) / 1.87f;

                    float distortedDist = dist + (0.48f - fbm) * 0.36f;
                    float radial = Mathf.SmoothStep(0.95f, 0.14f, distortedDist);
                    float puffDensity = Mathf.Lerp(0.58f, 1.0f, fbm);
                    float alpha = Mathf.Clamp01(radial * puffDensity);
                    float shade = Mathf.Lerp(0.76f, 1.0f, fbm);
                    cols[y * size + x] = new Color(shade, shade, shade, alpha * alpha);
                }
            }
            _smokeCloudTex.SetPixels(cols);
            _smokeCloudTex.Apply();
            return _smokeCloudTex;
        }

        private static Material CreateParticleMaterial(Texture2D tex, bool additiveGlow)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");

            var mat = new Material(sh);
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additiveGlow ? 2f : 0f);
            mat.SetFloat("_SrcBlend", 5f);
            mat.SetFloat("_DstBlend", additiveGlow ? 1f : 10f);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = additiveGlow ? 3010 : 3000;
            return mat;
        }

        public static Material GetParticleMat(bool additiveGlow)
        {
            if (additiveGlow && _sparkParticleMat != null) return _sparkParticleMat;
            if (!additiveGlow && _dustParticleMat != null) return _dustParticleMat;

            var mat = CreateParticleMaterial(GetSoftRadialTexture(), additiveGlow);
            if (additiveGlow) _sparkParticleMat = mat;
            else _dustParticleMat = mat;
            return mat;
        }

        private static Texture2D GetShockwaveRingTexture()
        {
            if (_shockwaveRingTex != null) return _shockwaveRingTex;
            const int size = 96;
            _shockwaveRingTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _shockwaveRingTex.wrapMode = TextureWrapMode.Clamp;
            _shockwaveRingTex.filterMode = FilterMode.Bilinear;
            Color[] cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((float)y / (size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((float)x / (size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float outerFade = Mathf.SmoothStep(0.98f, 0.78f, r);
                    float innerHollow = Mathf.SmoothStep(0.48f, 0.74f, r);
                    float corePeak = Mathf.Exp(-Mathf.Pow((r - 0.76f) / 0.11f, 2f));
                    float alpha = Mathf.Clamp01(outerFade * innerHollow * (0.45f + 0.55f * corePeak));
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            _shockwaveRingTex.SetPixels(cols);
            _shockwaveRingTex.Apply();
            return _shockwaveRingTex;
        }

        private static Material GetShockwaveRingMat(bool additiveGlow)
        {
            if (additiveGlow && _ringGlowMat != null) return _ringGlowMat;
            if (!additiveGlow && _ringAlphaMat != null) return _ringAlphaMat;

            var mat = CreateParticleMaterial(GetShockwaveRingTexture(), additiveGlow);
            if (additiveGlow) _ringGlowMat = mat;
            else _ringAlphaMat = mat;
            return mat;
        }

        private static Material GetDarkShadowCloneMaterial()
        {
            if (_shadowCloneMat != null) return _shadowCloneMat;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", 5f);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", 10f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = 2950;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.018f, 0.018f, 0.024f, 0.86f));
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.018f, 0.018f, 0.024f, 0.86f));
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.1f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.08f, 0.012f, 0.020f));
            }
            _shadowCloneMat = mat;
            return _shadowCloneMat;
        }

        public static Material GetSmokeCloudMat(bool additiveGlow)
        {
            if (additiveGlow && _smokeGlowCloudMat != null) return _smokeGlowCloudMat;
            if (!additiveGlow && _smokeCloudMat != null) return _smokeCloudMat;

            var mat = CreateParticleMaterial(GetSmokeCloudTexture(), additiveGlow);
            if (additiveGlow) _smokeGlowCloudMat = mat;
            else _smokeCloudMat = mat;
            return mat;
        }

        /// <summary>
        /// Spawns a multi-layered atmospheric dark-fantasy smoke column & ground mist vortex
        /// for Morwenna's cabin ambush apparition (replacing rigid polygon strips).
        /// </summary>
        public static WitchApparitionSmokeVFX SpawnWitchApparitionSmoke(Vector3 pos, Vector3 forwardDir)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(forwardDir, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;

            var go = new GameObject("Witch_Mysterious_Smoke_VFX");
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd.normalized, Vector3.up));
            var ctrl = go.AddComponent<WitchApparitionSmokeVFX>();
            ctrl.Initialize(GetSmokeCloudMat(false), GetSmokeCloudMat(true), GetParticleMat(true));
            return ctrl;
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
        /// Spawns a dense, dark-abyssal billowing FBM smoke burst for Ninja Shadow Dash.
        /// </summary>
        public static void SpawnShadowSmokeBurst(Vector3 pos, int count = 44)
        {
            var go = new GameObject("NinjaShadowSmokeVFX");
            go.transform.position = pos + Vector3.up * 0.88f;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.85f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.82f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1.65f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.14f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.04f, 0.04f, 0.055f, 0.82f),
                new Color(0.14f, 0.14f, 0.17f, 0.70f));

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)Mathf.Max(14, count / 2)),
                new ParticleSystem.Burst(0.04f, (short)Mathf.Max(8, count / 4))
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.54f;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.3f, 1.3f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.65f),
                new Keyframe(0.35f, 1.15f),
                new Keyframe(1f, 1.75f)));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.12f, 0.12f, 0.15f), 0f), new GradientColorKey(new Color(0.03f, 0.03f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(0.84f, 0f), new GradientAlphaKey(0.58f, 0.42f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sortMode = ParticleSystemSortMode.Distance;
            psr.sharedMaterial = GetSmokeCloudMat(false);
            ps.Play();
            Object.Destroy(go, 1.35f);
        }

        /// <summary>
        /// Spawns a dark shadow slipstream between teleport takeoff and arrival positions.
        /// </summary>
        public static void SpawnDarkBlinkTrail(Vector3 startPos, Vector3 endPos)
        {
            Vector3 delta = endPos - startPos;
            float dist = delta.magnitude;
            if (dist < 0.4f) return;

            Vector3 dir = delta / dist;
            Vector3 mid = (startPos + endPos) * 0.5f + Vector3.up * 0.95f;
            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);

            // 1. Dark wispy shadow wake along the dash path
            var smokeGo = new GameObject("DarkBlinkWakeSmokeVFX");
            smokeGo.transform.SetPositionAndRotation(mid, look);
            var psSmoke = smokeGo.AddComponent<ParticleSystem>();
            psSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = psSmoke.main;
            sm.playOnAwake = false;
            sm.loop = false;
            sm.duration = 0.55f;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sm.gravityModifier = -0.10f;
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.03f, 0.03f, 0.045f, 0.80f),
                new Color(0.11f, 0.11f, 0.14f, 0.65f));

            var se = psSmoke.emission;
            se.rateOverTime = 0f;
            se.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

            var ssh = psSmoke.shape;
            ssh.shapeType = ParticleSystemShapeType.Box;
            ssh.scale = new Vector3(0.42f, 0.55f, dist * 0.88f);

            var scol = psSmoke.colorOverLifetime;
            scol.enabled = true;
            var sgrad = new Gradient();
            sgrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.09f, 0.09f, 0.12f), 0f), new GradientColorKey(new Color(0.02f, 0.02f, 0.03f), 1f) },
                new[] { new GradientAlphaKey(0.80f, 0f), new GradientAlphaKey(0.48f, 0.45f), new GradientAlphaKey(0f, 1f) });
            scol.color = sgrad;

            smokeGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetSmokeCloudMat(false);
            psSmoke.Play();
            Object.Destroy(smokeGo, 0.95f);

            // 2. Sharp crimson-ash speed lines cutting through the shadow wake
            var streakGo = new GameObject("DarkBlinkSlashLinesVFX");
            streakGo.transform.SetPositionAndRotation(mid, look);
            var psStreak = streakGo.AddComponent<ParticleSystem>();
            psStreak.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var stm = psStreak.main;
            stm.playOnAwake = false;
            stm.loop = false;
            stm.duration = 0.25f;
            stm.simulationSpace = ParticleSystemSimulationSpace.World;
            stm.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            stm.startSpeed = new ParticleSystem.MinMaxCurve(9f, 16f);
            stm.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            stm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.10f, 0.14f, 0.72f),
                new Color(0.55f, 0.58f, 0.66f, 0.58f));

            var ste = psStreak.emission;
            ste.rateOverTime = 0f;
            ste.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });

            var stsh = psStreak.shape;
            stsh.shapeType = ParticleSystemShapeType.Box;
            stsh.scale = new Vector3(0.55f, 0.75f, dist * 0.7f);

            var stcol = psStreak.colorOverLifetime;
            stcol.enabled = true;
            var stgrad = new Gradient();
            stgrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.86f, 0.16f, 0.20f), 0f), new GradientColorKey(new Color(0.24f, 0.26f, 0.34f), 1f) },
                new[] { new GradientAlphaKey(0.78f, 0f), new GradientAlphaKey(0f, 1f) });
            stcol.color = stgrad;

            var stPsr = streakGo.GetComponent<ParticleSystemRenderer>();
            stPsr.renderMode = ParticleSystemRenderMode.Stretch;
            stPsr.velocityScale = 0.045f;
            stPsr.lengthScale = 4.2f;
            stPsr.sharedMaterial = GetParticleMat(true);
            psStreak.Play();
            Object.Destroy(streakGo, 0.55f);
        }

        /// <summary>
        /// Spawns a dark posed shadow-silhouette clone (baked from the Ninja's actual meshes)
        /// wrapped in swirling pitch-black FBM shadow smoke & subtle crimson shadow embers.
        /// </summary>
        public static GameObject SpawnDarkShadowCloneVFX(
            Vector3 clonePos,
            Quaternion cloneRot,
            IReadOnlyList<Renderer> sourceRenderers)
        {
            var root = new GameObject("NinjaDarkShadowClone");
            root.transform.SetPositionAndRotation(clonePos, cloneRot);

            var silhouettePivot = new GameObject("SilhouettePivot");
            silhouettePivot.transform.SetParent(root.transform, false);

            Material shadowMat = GetDarkShadowCloneMaterial();
            int bakedCount = 0;

            if (sourceRenderers != null)
            {
                for (int i = 0; i < sourceRenderers.Count; i++)
                {
                    Renderer src = sourceRenderers[i];
                    if (src == null) continue;

                    Mesh cloneMesh = null;
                    if (src is SkinnedMeshRenderer smr)
                    {
                        cloneMesh = new Mesh();
                        cloneMesh.name = $"BakedShadow_{src.name}";
                        smr.BakeMesh(cloneMesh, true);
                    }
                    else
                    {
                        var mf = src.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            cloneMesh = mf.sharedMesh;
                        }
                    }

                    if (cloneMesh == null) continue;

                    var partGo = new GameObject($"ShadowPart_{src.name}");
                    partGo.transform.SetParent(silhouettePivot.transform, false);
                    partGo.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
                    partGo.transform.localScale = src is SkinnedMeshRenderer ? Vector3.one : src.transform.lossyScale;

                    var outMf = partGo.AddComponent<MeshFilter>();
                    outMf.sharedMesh = cloneMesh;
                    if (src is SkinnedMeshRenderer)
                    {
                        var cleanup = partGo.AddComponent<TransientBakedMeshOwner>();
                        cleanup.ownedMesh = cloneMesh;
                    }
                    var outMr = partGo.AddComponent<MeshRenderer>();
                    outMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    outMr.receiveShadows = false;

                    int matCount = Mathf.Max(1, src.sharedMaterials != null ? src.sharedMaterials.Length : 1);
                    var mats = new Material[matCount];
                    for (int m = 0; m < matCount; m++) mats[m] = shadowMat;
                    outMr.sharedMaterials = mats;
                    bakedCount++;
                }
            }

            if (bakedCount == 0)
            {
                var fallback = ModelBuilder.CreateArmorMeshPart(
                    ArmorShape.CuirassBreastplate,
                    silhouettePivot.transform,
                    "ShadowCoreFallback",
                    Vector3.up * 1.15f,
                    Vector3.one,
                    shadowMat);
                fallback.transform.localRotation = Quaternion.identity;
            }

            // Creeping obsidian shadow pool beneath the clone
            var pool = ModelBuilder.CreateArmorMeshPart(
                ArmorShape.FlatCircularDisc,
                root.transform,
                "ShadowCloneGroundPool",
                Vector3.up * 0.045f,
                new Vector3(1.55f, 1f, 1.55f),
                GetParticleMat(false));
            var poolRend = pool.GetComponent<Renderer>();
            if (poolRend != null)
            {
                poolRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                poolRend.receiveShadows = false;
                var mpb = new MaterialPropertyBlock();
                Color poolCol = new Color(0.02f, 0.02f, 0.03f, 0.85f);
                mpb.SetColor("_BaseColor", poolCol);
                mpb.SetColor("_Color", poolCol);
                poolRend.SetPropertyBlock(mpb);
            }

            // Rising dark FBM shadow smoke column coiling around the clone silhouette
            var smokeGo = new GameObject("ShadowCloneMistVFX");
            smokeGo.transform.SetParent(root.transform, false);
            smokeGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            smokeGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = smokeGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.52f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 2.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.025f, 0.025f, 0.035f, 0.88f),
                new Color(0.09f, 0.09f, 0.12f, 0.75f));

            var em = ps.emission;
            em.rateOverTime = 36f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 12f;
            sh.radius = 0.42f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalZ = 3.6f;
            vel.radial = -0.35f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.08f, 0.08f, 0.11f), 0f), new GradientColorKey(new Color(0.015f, 0.015f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.86f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            smokeGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetSmokeCloudMat(false);
            ps.Play();

            return root;
        }

        /// <summary>
        /// Dark abyssal detonation for Ninja's Shadow Clone: pitch-black billowing FBM smoke vortex,
        /// crimson-steel shadow blade streaks, and expanding dark shockwave rings.
        /// </summary>
        public static void SpawnDarkShadowDetonation(Vector3 clonePos, float radius = 3.8f)
        {
            // 1. Thick pitch-black FBM smoke eruption
            SpawnShadowSmokeBurst(clonePos, 56);

            // 2. Crisp dark shockwave ring + tight blood-crimson edge ring
            SpawnShockwaveRing(clonePos, new Color(0.06f, 0.06f, 0.09f, 0.92f), radius * 1.48f, 0.34f);
            SpawnShockwaveRing(clonePos + Vector3.up * 0.02f, new Color(0.78f, 0.10f, 0.15f, 0.78f), radius * 1.25f, 0.26f);

            // 3. Radial razor-slash shadow & dark-crimson ember streaks bursting outward
            var slashGo = new GameObject("DarkShadowDetonationSlashesVFX");
            slashGo.transform.position = clonePos + Vector3.up * 0.95f;
            var psSlash = slashGo.AddComponent<ParticleSystem>();
            psSlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = psSlash.main;
            sm.playOnAwake = false;
            sm.loop = false;
            sm.duration = 0.42f;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(9.5f, 17.5f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.84f, 0.10f, 0.14f, 0.92f),
                new Color(0.48f, 0.52f, 0.62f, 0.85f));

            var se = psSlash.emission;
            se.rateOverTime = 0f;
            se.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });

            var ssh = psSlash.shape;
            ssh.shapeType = ParticleSystemShapeType.Sphere;
            ssh.radius = 0.22f;

            var scol = psSlash.colorOverLifetime;
            scol.enabled = true;
            var sgrad = new Gradient();
            sgrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.18f, 0.22f), 0f), new GradientColorKey(new Color(0.14f, 0.14f, 0.18f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.65f, 0.45f), new GradientAlphaKey(0f, 1f) });
            scol.color = sgrad;

            var sPsr = slashGo.GetComponent<ParticleSystemRenderer>();
            sPsr.renderMode = ParticleSystemRenderMode.Stretch;
            sPsr.velocityScale = 0.048f;
            sPsr.lengthScale = 3.8f;
            sPsr.sharedMaterial = GetParticleMat(true);
            psSlash.Play();
            Object.Destroy(slashGo, 0.65f);

            // 4. Ground dark embers & brief crimson-shadow impact flash
            var flashGo = new GameObject("DarkShadowDetonationLight");
            flashGo.transform.position = clonePos + Vector3.up * 0.95f;
            var light = flashGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.72f, 0.12f, 0.16f);
            light.range = 5.0f;
            light.intensity = 3.6f;
            light.shadows = LightShadows.None;
            Object.Destroy(flashGo, 0.14f);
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

        public static void SpawnShockwaveRing(Vector3 groundPos, Color color, float maxDiameter = 8f, float duration = 0.35f, bool includeDust = true)
        {
            if (includeDust)
            {
                SpawnSandDustCloud(groundPos, Mathf.Clamp(maxDiameter * 0.22f, 0.75f, 1.9f));
            }

            bool isDarkTone = color.r < 0.25f && color.g < 0.25f && color.b < 0.25f;
            var go = ModelBuilder.CreateArmorMeshPart(
                ArmorShape.FlatCircularDisc,
                null,
                "ShockwaveDustRing",
                groundPos + Vector3.up * 0.08f,
                Vector3.one * 0.5f,
                GetShockwaveRingMat(additiveGlow: !isDarkTone));
            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", color);
                mpb.SetColor("_Color", color);
                rend.SetPropertyBlock(mpb);
            }
            var vfx = go.AddComponent<TransientVFX>();
            vfx.duration = duration;
            vfx.startScale = new Vector3(0.6f, 1f, 0.6f);
            vfx.endScale = new Vector3(maxDiameter, 1f, maxDiameter);
            vfx.baseColor = color;
            vfx.fadeAlpha = true;
        }

        private static void DisableMeshShadows(GameObject go)
        {
            if (go == null) return;
            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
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

        /// <summary>
        /// Takeoff burst when the Knight launches vertically into the Two-Handed Overhead Leap Slam [R].
        /// </summary>
        public static void SpawnKnightLeapTakeoffBurst(Vector3 groundPos, Vector3 forwardDir)
        {
            SpawnSandDustCloud(groundPos, 0.88f);

            var draftGo = new GameObject("KnightLeapTakeoffDraftVFX");
            draftGo.transform.SetPositionAndRotation(groundPos + Vector3.up * 0.18f, Quaternion.Euler(-90f, 0f, 0f));
            var ps = draftGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.32f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6.5f, 12.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
            main.startColor = new Color(0.96f, 0.92f, 0.80f, 0.48f);

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 18f;
            sh.radius = 0.42f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1.0f, 0.94f, 0.78f), 0f), new GradientColorKey(new Color(0.84f, 0.76f, 0.62f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.48f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = draftGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.045f;
            psr.lengthScale = 3.2f;
            psr.sharedMaterial = GetParticleMat(additiveGlow: true);
            ps.Play();
            Object.Destroy(draftGo, 0.7f);
        }

        /// <summary>
        /// High-impact Crimson & Shadow Chakra Burst when Ninja's [R] Giant Back-Shuriken cleaves or detonates.
        /// </summary>
        public static void SpawnNinjaGiantShurikenImpact(Vector3 impactPos, Vector3 flightDir, bool isCrit)
        {
            Vector3 groundPos = impactPos;
            groundPos.y = SoloLeveling.World.WorldHeightField.GetHeight(impactPos.x, impactPos.z) + 0.05f;
            if (Mathf.Abs(impactPos.y - groundPos.y) <= 2.4f)
            {
                SpawnShockwaveRing(groundPos, new Color(0.95f, 0.14f, 0.18f, 0.88f), isCrit ? 6.8f : 5.4f, 0.34f, false);
                SpawnShockwaveRing(groundPos + Vector3.up * 0.02f, new Color(0.08f, 0.04f, 0.09f, 0.90f), isCrit ? 5.2f : 4.2f, 0.28f, false);
            }

            SpawnHitSparks(impactPos, isCrit ? new Color(1.0f, 0.82f, 0.28f) : new Color(1.0f, 0.24f, 0.24f), isCrit ? 18 : 13);

            var slashGo = new GameObject("NinjaGiantShurikenSlashBurst");
            slashGo.transform.position = impactPos;
            var ps = slashGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.25f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(9f, 18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.18f);
            main.startColor = isCrit ? new Color(1f, 0.65f, 0.24f, 1f) : new Color(1f, 0.18f, 0.22f, 1f);

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(isCrit ? 22 : 16)) });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.25f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.88f, 0.72f), 0f), new GradientColorKey(new Color(0.95f, 0.14f, 0.20f), 0.45f), new GradientColorKey(new Color(0.16f, 0.04f, 0.08f), 1f) },
                new[] { new GradientAlphaKey(0.98f, 0f), new GradientAlphaKey(0.70f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = slashGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.06f;
            psr.lengthScale = 3.8f;
            psr.sharedMaterial = GetParticleMat(additiveGlow: true);
            ps.Play();
            Object.Destroy(slashGo, 0.55f);
        }

        /// <summary>
        /// Concentrated Single-Target Two-Handed Overhead Axe Slam Impact VFX:
        ///   1) Vertical downward steel/amber guillotine cleave streak,
        ///   2) Focused directional ground fissure scar + tight sub-blade compression pulse (not a wide AoE ring),
        ///   3) High-velocity anvil sparks, rock/earth grit, and concentrated dust cloud.
        /// </summary>
        public static void SpawnKnightLeapSlamImpact(Vector3 bladeGroundPos, Vector3 forwardDir, bool hitTarget, bool isCrit)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(forwardDir, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Quaternion fwdRot = Quaternion.LookRotation(fwd, Vector3.up);

            Color coreAmber = isCrit
                ? new Color(1.0f, 0.86f, 0.32f, 1f)
                : new Color(1.0f, 0.64f, 0.22f, 1f);

            // 1. Vertical Guillotine Cleave Slash Pillar dropping onto the impact point
            var slashGo = new GameObject("KnightLeapVerticalCleaveVFX");
            slashGo.transform.SetPositionAndRotation(bladeGroundPos + Vector3.up * 2.15f, Quaternion.Euler(90f, 0f, 0f));
            var psSlash = slashGo.AddComponent<ParticleSystem>();
            psSlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = psSlash.main;
            sm.playOnAwake = false;
            sm.loop = false;
            sm.duration = 0.22f;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.10f, 0.18f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(14f, 22f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            sm.startColor = coreAmber;

            var se = psSlash.emission;
            se.rateOverTime = 0f;
            se.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

            var ssh = psSlash.shape;
            ssh.shapeType = ParticleSystemShapeType.Box;
            ssh.scale = new Vector3(0.10f, 0.55f, 0.18f);

            var scol = psSlash.colorOverLifetime;
            scol.enabled = true;
            var sgrad = new Gradient();
            sgrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.96f, 0.82f), 0f), new GradientColorKey(coreAmber, 0.45f), new GradientColorKey(new Color(0.92f, 0.34f, 0.08f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.75f, 0.4f), new GradientAlphaKey(0f, 1f) });
            scol.color = sgrad;

            var spsr = slashGo.GetComponent<ParticleSystemRenderer>();
            spsr.renderMode = ParticleSystemRenderMode.Stretch;
            spsr.velocityScale = 0.055f;
            spsr.lengthScale = 4.6f;
            spsr.sharedMaterial = GetParticleMat(additiveGlow: true);
            psSlash.Play();
            Object.Destroy(slashGo, 0.48f);

            // 2. Focused Ground Fissure Crack directly along the axe blade line + tight concentrated pulse
            var fissureRoot = new GameObject("KnightLeapGroundFissureVFX");
            fissureRoot.transform.SetPositionAndRotation(bladeGroundPos + Vector3.up * 0.045f, fwdRot);

            var mainCrack = ModelBuilder.CreateArmorMeshPart(
                ArmorShape.FlatCircularDisc,
                fissureRoot.transform,
                "BladeFissureCore",
                Vector3.zero,
                new Vector3(0.22f, 1f, 1.95f),
                GetParticleMat(additiveGlow: true));
            DisableMeshShadows(mainCrack);
            var crackAnim = mainCrack.AddComponent<TransientVFX>();
            crackAnim.duration = 0.42f;
            crackAnim.startScale = new Vector3(0.14f, 1f, 0.75f);
            crackAnim.endScale = new Vector3(0.32f, 1f, 2.35f);

            // Two tight splinter cracks branching slightly off the main axe cleave line
            for (int side = -1; side <= 1; side += 2)
            {
                var branch = ModelBuilder.CreateArmorMeshPart(
                    ArmorShape.FlatCircularDisc,
                    fissureRoot.transform,
                    $"BladeFissureSplinter_{side}",
                    new Vector3(side * 0.18f, 0.005f, 0.22f),
                    new Vector3(0.09f, 1f, 0.95f),
                    GetParticleMat(additiveGlow: true));
                DisableMeshShadows(branch);
                branch.transform.localRotation = Quaternion.Euler(0f, side * 24f, 0f);
                var bAnim = branch.AddComponent<TransientVFX>();
                bAnim.duration = 0.36f;
                bAnim.startScale = new Vector3(0.05f, 1f, 0.35f);
                bAnim.endScale = new Vector3(0.12f, 1f, 1.15f);
            }

            // Tight concentrated sub-blade compression ring (~2.3m max diameter — strictly single-target footprint!)
            var tightPulse = ModelBuilder.CreateArmorMeshPart(
                ArmorShape.FlatCircularDisc,
                null,
                "LeapSlamConcentratedPulse",
                bladeGroundPos + Vector3.up * 0.055f,
                Vector3.one * 0.4f,
                GetParticleMat(additiveGlow: true));
            DisableMeshShadows(tightPulse);
            var pulseVfx = tightPulse.AddComponent<TransientVFX>();
            pulseVfx.duration = 0.24f;
            pulseVfx.startScale = new Vector3(0.45f, 1f, 0.45f);
            pulseVfx.endScale = new Vector3(hitTarget ? 2.45f : 2.05f, 1f, hitTarget ? 2.45f : 2.05f);

            Object.Destroy(fissureRoot, 0.46f);

            // 3. Heavy V-Spray Anvil Sparks + Concentrated Dust Plume
            SpawnSandDustCloud(bladeGroundPos, hitTarget ? 1.18f : 0.96f);
            SpawnHitSparks(bladeGroundPos + Vector3.up * 0.35f, coreAmber, isCrit ? 18 : (hitTarget ? 14 : 10));

            var emberGo = new GameObject("KnightLeapImpactEmbersVFX");
            emberGo.transform.SetPositionAndRotation(bladeGroundPos + Vector3.up * 0.14f, Quaternion.Euler(-90f, 0f, 0f));
            var psEmber = emberGo.AddComponent<ParticleSystem>();
            psEmber.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var emMain = psEmber.main;
            emMain.playOnAwake = false;
            emMain.loop = false;
            emMain.duration = 0.55f;
            emMain.simulationSpace = ParticleSystemSimulationSpace.World;
            emMain.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            emMain.startSpeed = new ParticleSystem.MinMaxCurve(4.8f, 11.5f);
            emMain.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            emMain.gravityModifier = 1.95f;
            emMain.startColor = coreAmber;

            var emBurst = psEmber.emission;
            emBurst.rateOverTime = 0f;
            emBurst.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(hitTarget ? 26 : 18)) });

            var emShape = psEmber.shape;
            emShape.shapeType = ParticleSystemShapeType.Cone;
            emShape.angle = 34f;
            emShape.radius = 0.20f;

            var emCol = psEmber.colorOverLifetime;
            emCol.enabled = true;
            emCol.color = sgrad;

            var emPsr = emberGo.GetComponent<ParticleSystemRenderer>();
            emPsr.renderMode = ParticleSystemRenderMode.Stretch;
            emPsr.velocityScale = 0.04f;
            emPsr.lengthScale = 2.4f;
            emPsr.sharedMaterial = GetParticleMat(additiveGlow: true);
            psEmber.Play();
            Object.Destroy(emberGo, 0.80f);

            // Brief warm impact flash light at blade strike point
            var flashGo = new GameObject("KnightLeapImpactFlashLight");
            flashGo.transform.position = bladeGroundPos + Vector3.up * 0.55f;
            var light = flashGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = coreAmber;
            light.range = 4.2f;
            light.intensity = hitTarget ? 4.2f : 2.8f;
            light.shadows = LightShadows.None;
            Object.Destroy(flashGo, 0.14f);
        }
    }

    /// <summary>
    /// Multi-layered procedural billowing smoke & eerie mist controller for Morwenna's apparition.
    /// Phases:
    ///   1) Buildup: thick creeping ground fog + swirling dark-violet rising smoke column + occult embers.
    ///   2) TriggerRevealBurst(): parts the smoke outward around Morwenna as she emerges and dims the center haze.
    ///   3) StopAndDissipate(): gracefully stops new emission and fades out the occult light before cleanup.
    /// </summary>
    public class WitchApparitionSmokeVFX : MonoBehaviour
    {
        private readonly List<ParticleSystem> _allSystems = new List<ParticleSystem>();
        private ParticleSystem _coreColumn;
        private ParticleSystem _groundMist;
        private ParticleSystem _innerOccultMist;
        private ParticleSystem _partingBurst;
        private Light _occultLight;

        private bool _fadingOut;
        private float _fadeTimer;
        private float _fadeDuration = 1.4f;
        private float _lightPeakIntensity = 3.2f;
        private float _lightPulseTimer;

        public void Initialize(Material smokeMat, Material glowSmokeMat, Material sparkMat)
        {
            BuildCoreColumn(smokeMat);
            BuildGroundMist(smokeMat);
            BuildInnerOccultMist(glowSmokeMat);
            BuildOccultEmbers(sparkMat);
            BuildPartingRevealBurst(smokeMat);
            BuildOccultLight();
        }

        public void TriggerRevealBurst()
        {
            if (_partingBurst != null)
            {
                _partingBurst.Play();
            }

            // Thin out the dense center column slightly once Morwenna appears so she's framed clearly in the mist
            if (_coreColumn != null)
            {
                var em = _coreColumn.emission;
                em.rateOverTime = 16f;
            }
            if (_innerOccultMist != null)
            {
                var em = _innerOccultMist.emission;
                em.rateOverTime = 8f;
            }

            _lightPulseTimer = 0.75f;
        }

        public void StopAndDissipate(float lightFadeSeconds = 1.4f, float destroyDelay = 3.2f)
        {
            _fadingOut = true;
            _fadeDuration = Mathf.Max(0.2f, lightFadeSeconds);
            _fadeTimer = _fadeDuration;

            for (int i = 0; i < _allSystems.Count; i++)
            {
                if (_allSystems[i] != null)
                {
                    _allSystems[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            Destroy(gameObject, destroyDelay);
        }

        private void Update()
        {
            if (_occultLight == null) return;

            if (_fadingOut)
            {
                _fadeTimer = Mathf.Max(0f, _fadeTimer - Time.deltaTime);
                _occultLight.intensity = _lightPeakIntensity * (_fadeTimer / _fadeDuration);
                return;
            }

            float flicker = Mathf.Sin(Time.time * 7.5f) * 0.35f + Mathf.Sin(Time.time * 13.2f) * 0.18f;
            float pulse = 0f;
            if (_lightPulseTimer > 0f)
            {
                _lightPulseTimer = Mathf.Max(0f, _lightPulseTimer - Time.deltaTime);
                pulse = (_lightPulseTimer / 0.75f) * 2.2f;
            }
            _occultLight.intensity = Mathf.Max(0.5f, _lightPeakIntensity + flicker + pulse);
        }

        private void BuildOccultLight()
        {
            var lightGo = new GameObject("SmokeOccultLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.15f, 0.25f);
            _occultLight = lightGo.AddComponent<Light>();
            _occultLight.type = LightType.Point;
            _occultLight.color = new Color(0.26f, 0.96f, 0.56f);
            _occultLight.range = 7.2f;
            _occultLight.intensity = _lightPeakIntensity;
            _occultLight.shadows = LightShadows.None;
        }

        private void BuildCoreColumn(Material smokeMat)
        {
            var go = new GameObject("SmokeCoreColumn");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            _coreColumn = go.AddComponent<ParticleSystem>();
            _coreColumn.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _allSystems.Add(_coreColumn);

            var main = _coreColumn.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 2.0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.45f, 2.20f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.85f, 1.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.10f, 1.95f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.08f;
            main.maxParticles = 140;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.08f, 0.06f, 0.12f, 0.72f),
                new Color(0.20f, 0.10f, 0.26f, 0.64f));

            var em = _coreColumn.emission;
            em.enabled = true;
            em.rateOverTime = 36f;
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.00f, 22),
                new ParticleSystem.Burst(0.20f, 14),
            });

            var shape = _coreColumn.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.72f;
            shape.radiusThickness = 0.65f;

            var vel = _coreColumn.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalZ = 1.65f;
            vel.radial = -0.18f;

            var rot = _coreColumn.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.9f, 0.9f);

            var sz = _coreColumn.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.45f),
                new Keyframe(0.25f, 1.05f),
                new Keyframe(1f, 1.70f)));

            var col = _coreColumn.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.14f, 0.09f, 0.20f), 0f),
                    new GradientColorKey(new Color(0.22f, 0.11f, 0.30f), 0.45f),
                    new GradientColorKey(new Color(0.08f, 0.07f, 0.12f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0f),
                    new GradientAlphaKey(0.76f, 0.18f),
                    new GradientAlphaKey(0.55f, 0.62f),
                    new GradientAlphaKey(0.0f, 1f)
                });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sortMode = ParticleSystemSortMode.Distance;
            psr.sharedMaterial = smokeMat;

            _coreColumn.Play();
        }

        private void BuildGroundMist(Material smokeMat)
        {
            var go = new GameObject("GroundFogVortex");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            _groundMist = go.AddComponent<ParticleSystem>();
            _groundMist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _allSystems.Add(_groundMist);

            var main = _groundMist.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 2.0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.35f, 2.25f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 90;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.11f, 0.12f, 0.16f, 0.56f),
                new Color(0.16f, 0.10f, 0.22f, 0.52f));

            var em = _groundMist.emission;
            em.enabled = true;
            em.rateOverTime = 24f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

            var shape = _groundMist.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.05f;
            shape.radiusThickness = 0.75f;

            var vel = _groundMist.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalZ = -1.35f;
            vel.radial = 0.75f;

            var rot = _groundMist.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);

            var sz = _groundMist.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 1.85f));

            var col = _groundMist.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.14f, 0.15f, 0.20f), 0f),
                    new GradientColorKey(new Color(0.10f, 0.16f, 0.18f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0f),
                    new GradientAlphaKey(0.58f, 0.20f),
                    new GradientAlphaKey(0.0f, 1f)
                });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sortMode = ParticleSystemSortMode.Distance;
            psr.sharedMaterial = smokeMat;

            _groundMist.Play();
        }

        private void BuildInnerOccultMist(Material glowSmokeMat)
        {
            var go = new GameObject("OccultInnerMist");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            _innerOccultMist = go.AddComponent<ParticleSystem>();
            _innerOccultMist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _allSystems.Add(_innerOccultMist);

            var main = _innerOccultMist.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 2.0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 60;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.14f, 0.88f, 0.42f, 0.26f),
                new Color(0.52f, 0.18f, 0.92f, 0.24f));

            var em = _innerOccultMist.emission;
            em.enabled = true;
            em.rateOverTime = 16f;

            var shape = _innerOccultMist.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.48f;

            var vel = _innerOccultMist.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalZ = 2.1f;

            var sz = _innerOccultMist.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 1.45f));

            var col = _innerOccultMist.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.20f, 0.95f, 0.48f), 0f),
                    new GradientColorKey(new Color(0.56f, 0.22f, 0.96f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0f),
                    new GradientAlphaKey(0.28f, 0.25f),
                    new GradientAlphaKey(0.0f, 1f)
                });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = glowSmokeMat;

            _innerOccultMist.Play();
        }

        private void BuildOccultEmbers(Material sparkMat)
        {
            var go = new GameObject("OccultAshEmbers");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _allSystems.Add(ps);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 2.0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.maxParticles = 60;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.22f, 1.00f, 0.48f, 0.95f),
                new Color(0.68f, 0.30f, 1.00f, 0.95f));

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 20f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.78f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalZ = 2.4f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.32f, 1f, 0.56f), 0f), new GradientColorKey(new Color(0.66f, 0.28f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = sparkMat;

            ps.Play();
        }

        private void BuildPartingRevealBurst(Material smokeMat)
        {
            var go = new GameObject("PartingRevealSmokeBurst");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            _partingBurst = go.AddComponent<ParticleSystem>();
            _partingBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _allSystems.Add(_partingBurst);

            var main = _partingBurst.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.25f, 2.15f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.06f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.10f, 0.08f, 0.16f, 0.78f),
                new Color(0.24f, 0.12f, 0.30f, 0.70f));

            var em = _partingBurst.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.00f, 26),
                new ParticleSystem.Burst(0.14f, 14),
            });

            var shape = _partingBurst.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.55f;

            var limit = _partingBurst.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.22f;
            limit.limit = 0.9f;

            var rot = _partingBurst.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.1f, 1.1f);

            var sz = _partingBurst.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 1.95f));

            var col = _partingBurst.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.18f, 0.11f, 0.26f), 0f),
                    new GradientColorKey(new Color(0.10f, 0.09f, 0.15f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.80f, 0f),
                    new GradientAlphaKey(0.55f, 0.40f),
                    new GradientAlphaKey(0.0f, 1f)
                });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sortMode = ParticleSystemSortMode.Distance;
            psr.sharedMaterial = smokeMat;
        }
    }
}
