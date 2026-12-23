using SoloLeveling.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SoloLeveling.UI
{
    public class SkillTree3DPreview : MonoBehaviour
    {
        private const int PreviewLayer = 30;
        private const int TexWidth = 1280;
        private const int TexHeight = 920;

        private GameObject _rigRoot;
        private Camera _previewCam;
        private RenderTexture _rt;
        private GameObject _modelInstance;

        private readonly GameObject[] _upperStages = new GameObject[6];
        private readonly GameObject[] _rootStages = new GameObject[6];

        private Material _veinGlowMat;
        private Material _foliageMat;
        private Material _rootVeinMat;
        private Material _particleMat;

        private Light _canopyLight;
        private Light _abyssalLight;
        private ParticleSystem _canopyMotesPs;
        private ParticleSystem _rootWispsPs;
        private ParticleSystem _unlockBurstPs;

        private Color _baseVeinColor = new Color(1.0f, 0.78f, 0.30f, 1f);
        private Color _baseRootVeinColor = new Color(0.58f, 0.26f, 0.88f, 1f);

        private int _activeUpper = -1;
        private int _activeRoot = -1;
        private float _popTimer;
        private const float PopDuration = 0.56f;
        private float _flashTimer;
        private Transform _popTargetUpper;
        private Transform _popTargetRoot;

        public RenderTexture Texture => _rt;
        public bool Has3DModel => _modelInstance != null;

        public void Initialize()
        {
            if (_rigRoot != null) return;

            _rt = new RenderTexture(TexWidth, TexHeight, 24, RenderTextureFormat.ARGB32)
            {
                name = "SkillTree3D_RT",
                antiAliasing = 4,
                filterMode = FilterMode.Bilinear
            };
            _rt.Create();

            _rigRoot = new GameObject("SkillTree3DPreviewRig");
            _rigRoot.transform.SetParent(transform, false);
            _rigRoot.transform.position = new Vector3(0f, -650f, 0f);

            var camGo = new GameObject("SkillTreePreviewCamera");
            camGo.transform.SetParent(_rigRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.1f, -12f);
            camGo.transform.localRotation = Quaternion.identity;

            _previewCam = camGo.AddComponent<Camera>();
            _previewCam.orthographic = true;
            _previewCam.orthographicSize = 4.6f; // 9.2 units tall x 12.8 units wide -> 1 unit = 100 UI px!
            _previewCam.nearClipPlane = 0.5f;
            _previewCam.farClipPlane = 30f;
            _previewCam.clearFlags = CameraClearFlags.SolidColor;
            _previewCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _previewCam.cullingMask = 1 << PreviewLayer;
            _previewCam.targetTexture = _rt;
            _previewCam.allowHDR = false;
            _previewCam.allowMSAA = true;

            var camData = camGo.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderType = CameraRenderType.Base;
            camData.renderPostProcessing = false;
            camData.renderShadows = false;
            camData.requiresColorOption = CameraOverrideOption.Off;
            camData.requiresDepthOption = CameraOverrideOption.Off;

            BuildStudioLights();
            LoadBlenderModelPrefab();
            Build3DAmbientParticles();

            SetActive(false);
        }

        private void BuildStudioLights()
        {
            CreateDirectionalLight("KeyLight", new Vector3(28f, -26f, 0f), new Color(1.0f, 0.94f, 0.86f), 2.25f);
            CreateDirectionalLight("RimLight", new Vector3(-24f, 152f, 0f), new Color(0.62f, 0.82f, 1.0f), 1.30f);

            _canopyLight = CreatePointLight("CanopyGlow", new Vector3(0f, 2.2f, -3.4f), new Color(1.0f, 0.88f, 0.55f), 9.5f, 4.8f);
            _abyssalLight = CreatePointLight("AbyssalGlow", new Vector3(0f, -2.5f, -3.2f), new Color(0.64f, 0.34f, 0.95f), 8.0f, 4.2f);
        }

        private void CreateDirectionalLight(string name, Vector3 euler, Color col, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_rigRoot.transform, false);
            go.transform.localRotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = col;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << PreviewLayer;
        }

        private Light CreatePointLight(string name, Vector3 localPos, Color col, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_rigRoot.transform, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << PreviewLayer;
            return l;
        }

        private void LoadBlenderModelPrefab()
        {
            GameObject prefab = Resources.Load<GameObject>("SkillTree/SkillTree3DStages");
            if (prefab == null)
            {
                Debug.LogWarning("[SkillTree3DPreview] Could not load Resources/SkillTree/SkillTree3DStages prefab.");
                return;
            }

            _modelInstance = Instantiate(prefab, _rigRoot.transform);
            _modelInstance.name = "BlenderSkillTree3D";
            _modelInstance.transform.localPosition = Vector3.zero;
            _modelInstance.transform.localRotation = Quaternion.identity;
            _modelInstance.transform.localScale = Vector3.one;

            SetLayerRecursively(_modelInstance, PreviewLayer);

            for (int i = 0; i < 6; i++)
            {
                Transform ut = FindChildRecursive(_modelInstance.transform, $"Tree_Stage_{i}");
                if (ut != null)
                {
                    _upperStages[i] = ut.gameObject;
                    _upperStages[i].SetActive(false);
                }

                Transform rt = FindChildRecursive(_modelInstance.transform, $"Root_Stage_{i}");
                if (rt != null)
                {
                    _rootStages[i] = rt.gameObject;
                    _rootStages[i].SetActive(false);
                }
            }

            foreach (Renderer r in _modelInstance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name;
                    if (n.Contains("Tree_Vein_Glow") && _veinGlowMat == null)
                        _veinGlowMat = mats[i];
                    else if (n.Contains("Tree_Foliage_Canopy") && _foliageMat == null)
                        _foliageMat = mats[i];
                    else if (n.Contains("Root_Vein_Shadow") && _rootVeinMat == null)
                        _rootVeinMat = mats[i];
                }
            }

            foreach (Renderer r in _modelInstance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    if (shared[i].name.Contains("Tree_Vein_Glow") && _veinGlowMat != null)
                    {
                        shared[i] = _veinGlowMat;
                        changed = true;
                    }
                    else if (shared[i].name.Contains("Tree_Foliage_Canopy") && _foliageMat != null)
                    {
                        shared[i] = _foliageMat;
                        changed = true;
                    }
                    else if (shared[i].name.Contains("Root_Vein_Shadow") && _rootVeinMat != null)
                    {
                        shared[i] = _rootVeinMat;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }
        }

        private void Build3DAmbientParticles()
        {
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                          ?? Shader.Find("Universal Render Pipeline/Unlit")
                          ?? Shader.Find("Sprites/Default");
            _particleMat = new Material(pShader) { name = "SkillTree3DParticleMat" };

            var glowTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    pixels[y * 32 + x] = new Color(1f, 1f, 1f, a);
                }
            }
            glowTex.SetPixels(pixels);
            glowTex.Apply();

            if (_particleMat.HasProperty("_BaseMap")) _particleMat.SetTexture("_BaseMap", glowTex);
            if (_particleMat.HasProperty("_BaseColor")) _particleMat.SetColor("_BaseColor", Color.white);
            if (_particleMat.HasProperty("_Surface")) _particleMat.SetFloat("_Surface", 1f);
            if (_particleMat.HasProperty("_Blend")) _particleMat.SetFloat("_Blend", 2f);
            _particleMat.SetFloat("_ZWrite", 0f);
            _particleMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _particleMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            _particleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _particleMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            _canopyMotesPs = CreatePreviewParticleSystem("CanopyManaMotes", new Vector3(0f, 1.4f, -0.5f), new Vector3(9.2f, 4.4f, 1.2f), 14f, 0.14f, 0.35f, new Color(1f, 0.85f, 0.45f, 0.72f));
            _rootWispsPs = CreatePreviewParticleSystem("RootShadowWisps", new Vector3(0f, -2.5f, -0.4f), new Vector3(7.4f, 2.5f, 1.0f), 9f, 0.12f, -0.22f, new Color(0.68f, 0.36f, 0.98f, 0.65f));

            // Evolution / Skill-Unlock Burst Particle System
            var burstGo = new GameObject("UnlockEvolutionBurstPS");
            burstGo.transform.SetParent(_rigRoot.transform, false);
            burstGo.transform.localPosition = new Vector3(0f, 0.6f, -0.8f);
            burstGo.layer = PreviewLayer;
            _unlockBurstPs = burstGo.AddComponent<ParticleSystem>();
            var bm = _unlockBurstPs.main;
            bm.loop = false;
            bm.playOnAwake = false;
            bm.useUnscaledTime = true;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            bm.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.8f);
            bm.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            bm.maxParticles = 90;
            var bem = _unlockBurstPs.emission;
            bem.rateOverTime = 0f;
            var bsh = _unlockBurstPs.shape;
            bsh.shapeType = ParticleSystemShapeType.Sphere;
            bsh.radius = 0.85f;
            var bcol = _unlockBurstPs.colorOverLifetime;
            bcol.enabled = true;
            var bgrad = new Gradient();
            bgrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.84f, 0.42f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            bcol.color = bgrad;
            burstGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = _particleMat;
        }

        private ParticleSystem CreatePreviewParticleSystem(
            string goName,
            Vector3 localPos,
            Vector3 boxScale,
            float rate,
            float size,
            float ySpeed,
            Color startCol)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(_rigRoot.transform, false);
            go.transform.localPosition = localPos;
            go.layer = PreviewLayer;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.useUnscaledTime = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size * 1.15f);
            main.maxParticles = 80;
            main.startColor = startCol;

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = boxScale;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(ySpeed * 0.7f, ySpeed * 1.3f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(startCol, 0f), new GradientColorKey(Color.white, 0.5f), new GradientColorKey(startCol, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.75f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _particleMat;
            return ps;
        }

        public void SetActive(bool active)
        {
            if (_rigRoot != null) _rigRoot.SetActive(active);
            if (_previewCam != null) _previewCam.enabled = active;
            if (active)
            {
                if (_canopyMotesPs != null && !_canopyMotesPs.isPlaying) _canopyMotesPs.Play();
                if (_rootWispsPs != null && !_rootWispsPs.isPlaying) _rootWispsPs.Play();
            }
        }

        public void UpdateStages(int upperStage, int rootStage, HeroClassType heroClass, bool animateGrowthPop)
        {
            upperStage = Mathf.Clamp(upperStage, 0, 5);
            rootStage = Mathf.Clamp(rootStage, 0, 5);

            ApplyClassTint(heroClass);

            bool upperChanged = upperStage != _activeUpper;
            bool rootChanged = rootStage != _activeRoot;
            _activeUpper = upperStage;
            _activeRoot = rootStage;

            for (int i = 0; i < 6; i++)
            {
                if (_upperStages[i] != null)
                {
                    bool on = (i == upperStage);
                    _upperStages[i].SetActive(on);
                    if (on) _popTargetUpper = _upperStages[i].transform;
                }
                if (_rootStages[i] != null)
                {
                    bool on = (i == rootStage);
                    _rootStages[i].SetActive(on);
                    if (on) _popTargetRoot = _rootStages[i].transform;
                }
            }

            if (animateGrowthPop)
            {
                _popTimer = PopDuration;
                _flashTimer = 0.65f;
                if (_unlockBurstPs != null)
                {
                    _unlockBurstPs.Emit(upperChanged || rootChanged ? 44 : 20);
                }
            }
        }

        private void ApplyClassTint(HeroClassType heroClass)
        {
            Color leafBase;
            Color leafEmissive;

            switch (heroClass)
            {
                case HeroClassType.Knight:
                    _baseVeinColor = new Color(1.0f, 0.80f, 0.30f, 1f);
                    leafBase = new Color(0.56f, 0.72f, 0.34f, 1f);
                    leafEmissive = new Color(0.68f, 0.54f, 0.16f, 1f);
                    break;
                case HeroClassType.Archer:
                    _baseVeinColor = new Color(0.42f, 0.98f, 0.58f, 1f);
                    leafBase = new Color(0.28f, 0.80f, 0.44f, 1f);
                    leafEmissive = new Color(0.22f, 0.68f, 0.36f, 1f);
                    break;
                case HeroClassType.Ninja:
                    _baseVeinColor = new Color(1.0f, 0.32f, 0.40f, 1f);
                    leafBase = new Color(0.76f, 0.28f, 0.36f, 1f);
                    leafEmissive = new Color(0.68f, 0.18f, 0.24f, 1f);
                    break;
                default:
                    _baseVeinColor = new Color(0.95f, 0.80f, 0.38f, 1f);
                    leafBase = new Color(0.38f, 0.72f, 0.42f, 1f);
                    leafEmissive = new Color(0.26f, 0.55f, 0.30f, 1f);
                    break;
            }

            if (_veinGlowMat != null)
            {
                if (_veinGlowMat.HasProperty("_BaseColor")) _veinGlowMat.SetColor("_BaseColor", _baseVeinColor);
                if (_veinGlowMat.HasProperty("_EmissionColor")) _veinGlowMat.SetColor("_EmissionColor", _baseVeinColor * 2.2f);
            }
            if (_foliageMat != null)
            {
                if (_foliageMat.HasProperty("_BaseColor")) _foliageMat.SetColor("_BaseColor", leafBase);
                if (_foliageMat.HasProperty("_EmissionColor")) _foliageMat.SetColor("_EmissionColor", leafEmissive * 0.72f);
            }
            if (_canopyLight != null)
            {
                _canopyLight.color = Color.Lerp(Color.white, _baseVeinColor, 0.55f);
            }
            if (_canopyMotesPs != null)
            {
                var m = _canopyMotesPs.main;
                m.startColor = new Color(_baseVeinColor.r, _baseVeinColor.g, _baseVeinColor.b, 0.75f);
            }
            if (_unlockBurstPs != null)
            {
                var m = _unlockBurstPs.main;
                m.startColor = _baseVeinColor;
            }
        }

        private void Update()
        {
            if (_rigRoot == null || !_rigRoot.activeSelf) return;

            float tNow = Time.unscaledTime;

            // Gentle alive 3D sway + subtle breathing life
            if (_modelInstance != null)
            {
                float yaw = Mathf.Sin(tNow * 0.85f) * 3.2f;
                float pitch = Mathf.Cos(tNow * 0.65f) * 1.1f;
                _modelInstance.transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
            }

            // Living sap-vein & shadow-vein breathing glow
            float pulse = 0.85f + 0.25f * Mathf.Sin(tNow * 2.6f);
            float flashMul = _flashTimer > 0f ? (1f + (_flashTimer / 0.65f) * 1.8f) : 1f;
            if (_flashTimer > 0f) _flashTimer = Mathf.Max(0f, _flashTimer - Time.unscaledDeltaTime);

            if (_veinGlowMat != null && _veinGlowMat.HasProperty("_EmissionColor"))
                _veinGlowMat.SetColor("_EmissionColor", _baseVeinColor * (2.2f * pulse * flashMul));
            if (_rootVeinMat != null && _rootVeinMat.HasProperty("_EmissionColor"))
                _rootVeinMat.SetColor("_EmissionColor", _baseRootVeinColor * (2.0f * pulse * flashMul));

            if (_canopyLight != null)
                _canopyLight.intensity = 4.8f * flashMul;
            if (_abyssalLight != null)
                _abyssalLight.intensity = 4.2f * Mathf.Lerp(1f, flashMul, 0.7f);

            // Elastic growth surge animation when unlocking skills / evolving stages
            if (_popTimer > 0f)
            {
                _popTimer = Mathf.Max(0f, _popTimer - Time.unscaledDeltaTime);
                float u = 1f - (_popTimer / PopDuration);
                float s;
                if (u < 0.48f)
                    s = Mathf.Lerp(0.76f, 1.11f, Mathf.SmoothStep(0f, 1f, u / 0.48f));
                else if (u < 0.76f)
                    s = Mathf.Lerp(1.11f, 0.97f, Mathf.SmoothStep(0f, 1f, (u - 0.48f) / 0.28f));
                else
                    s = Mathf.Lerp(0.97f, 1.0f, Mathf.SmoothStep(0f, 1f, (u - 0.76f) / 0.24f));

                float yLift = Mathf.Lerp(-0.22f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.4f)));
                if (_popTargetUpper != null)
                {
                    _popTargetUpper.localScale = Vector3.one * s;
                    _popTargetUpper.localPosition = new Vector3(0f, yLift, 0f);
                }
                if (_popTargetRoot != null)
                {
                    _popTargetRoot.localScale = Vector3.one * s;
                    _popTargetRoot.localPosition = new Vector3(0f, -yLift * 0.6f, 0f);
                }
            }
            else
            {
                if (_popTargetUpper != null)
                {
                    _popTargetUpper.localScale = Vector3.one;
                    _popTargetUpper.localPosition = Vector3.zero;
                }
                if (_popTargetRoot != null)
                {
                    _popTargetRoot.localScale = Vector3.one;
                    _popTargetRoot.localPosition = Vector3.zero;
                }
            }
        }

        private void OnDestroy()
        {
            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
                _rt = null;
            }
            if (_particleMat != null)
            {
                Destroy(_particleMat);
                _particleMat = null;
            }
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform)
            {
                SetLayerRecursively(t.gameObject, layer);
            }
        }

        private static Transform FindChildRecursive(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
