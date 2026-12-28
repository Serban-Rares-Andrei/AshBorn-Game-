using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Combat;
using SoloLeveling.Core;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SoloLeveling.Training
{
    public class ThrownAppleTarget : MonoBehaviour, IDamageable
    {
        public AppleTossMinigame owner;
        public Vector3 velocity;
        public float gravity = 5.2f;
        public float groundY = 0.28f;
        public bool isGolden;
        public Transform visualRoot;

        private bool _hit;
        public bool IsHit => _hit;
        private Vector3 _spinAxis;
        private float _spinSpeed;

        private void Awake()
        {
            _spinAxis = new Vector3(Random.Range(-1f, 1f), Random.Range(0.4f, 1.2f), Random.Range(-1f, 1f)).normalized;
            if (_spinAxis.sqrMagnitude < 0.01f) _spinAxis = Vector3.up;
            _spinSpeed = Random.Range(140f, 260f);
        }

        private void Update()
        {
            if (_hit) return;

            float dt = Time.deltaTime;
            velocity.y -= gravity * dt;
            transform.position += velocity * dt;

            if (visualRoot != null)
            {
                visualRoot.Rotate(_spinAxis, _spinSpeed * dt, Space.Self);
            }

            if (transform.position.y <= groundY + 0.18f && velocity.y < 0f)
            {
                CombatVFX.SpawnHitSparks(transform.position, new Color(0.75f, 0.52f, 0.34f), 4);
                Destroy(gameObject);
            }
        }

        public void TakeHit(float damage, bool isCrit, Vector3 hitPoint, WeaponType weapon)
        {
            if (_hit) return;
            _hit = true;

            if (weapon != WeaponType.Bow && weapon != WeaponType.Shuriken)
            {
                CombatVFX.SpawnHitSparks(hitPoint, new Color(0.95f, 0.55f, 0.22f), 5);
                FloatingTextManager.SpawnText(transform.position + Vector3.up * 0.35f, "Bow / Shuriken!", new Color(1.0f, 0.55f, 0.25f), 20);
                Destroy(gameObject);
                return;
            }

            Color burstColor = isGolden
                ? new Color(1.0f, 0.86f, 0.24f)
                : new Color(0.96f, 0.24f, 0.22f);
            CombatVFX.SpawnHitSparks(transform.position, burstColor, isGolden ? 14 : 10);

            string hitLabel = isGolden ? "GOLDEN +2!" : (isCrit ? "CRIT +1!" : "+1");
            Color labelCol = isGolden
                ? new Color(1.0f, 0.88f, 0.32f)
                : new Color(0.55f, 0.96f, 0.72f);
            FloatingTextManager.SpawnText(transform.position + Vector3.up * 0.35f, hitLabel, labelCol, isGolden ? 24 : 20);

            if (owner != null)
            {
                owner.OnAppleHitWithRanged(isCrit, isGolden);
            }
            Destroy(gameObject);
        }
    }

    public class AppleTossButtonTrigger : MonoBehaviour, IDamageable
    {
        public AppleTossMinigame owner;

        public void TakeHit(float damage, bool isCrit, Vector3 hitPoint, WeaponType weapon)
        {
            if (owner != null)
            {
                owner.TryStartFromTrigger();
            }
        }
    }

    public class AppleTossMinigame : MonoBehaviour
    {
        public float interactRadius = 3.0f;
        public float roundDuration = 25f;
        public int baseHitsPerDex = 18;
        public Transform launchAnchor;

        private Transform _player;
        private Camera _cam;
        private bool _active;
        private float _timer;
        private float _spawnCooldown;
        private int _roundHits;
        private int _roundDexGained;
        private int _progressTowardNextDex;
        private int _totalDexEarned;
        private bool _showingPrompt;
        private float _blockedFeedbackCooldown;

        private Transform _buttonCap;
        private Vector3 _buttonRestLocalPos;
        private float _buttonPressAnim;
        private Renderer _buttonRenderer;
        private Collider _buttonCollider;

        private Transform _launcherBarrel;
        private Quaternion _launcherRestRot = Quaternion.identity;
        private float _launcherKick;

        private Text _boardTitleText;
        private Text _boardStatsText;

        private readonly List<GameObject> _activeApples = new List<GameObject>();

        private static Material _woodDarkMat;
        private static Material _woodPlankMat;
        private static Material _boardFaceMat;
        private static Material _stoneMat;
        private static Material _brassMat;
        private static Material _appleRedMat;
        private static Material _appleGoldMat;
        private static Material _leafGreenMat;
        private static Material _stemBrownMat;
        private static Material _buttonReadyMat;
        private static Material _buttonActiveMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureStationInTrainingArea()
        {
            if (FindAnyObjectByType<AppleTossMinigame>() != null) return;

            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName != "StarterVillage" && sceneName != "SoloLevelingWorld") return;

            Vector3 standPos;
            Vector3 launcherPos;

            if (sceneName == "StarterVillage")
            {
                standPos = new Vector3(45.8f, 0.28f, 8.0f);
                launcherPos = new Vector3(55.4f, 0.28f, 13.7f);
            }
            else
            {
                GameObject existingArchery = GameObject.Find("ArcheryRangeStation");
                if (existingArchery != null)
                {
                    standPos = existingArchery.transform.position + new Vector3(-3.0f, 0f, -3.8f);
                    launcherPos = standPos + existingArchery.transform.forward * 9.5f + existingArchery.transform.right * 1.2f;
                }
                else
                {
                    standPos = new Vector3(10.0f, 0.0f, -4.5f);
                    launcherPos = new Vector3(19.5f, 0.0f, -4.5f);
                }
            }

            CreateStationAt(null, standPos, launcherPos);
        }

        public static AppleTossMinigame CreateStationAt(Transform parent, Vector3 standPos, Vector3 launcherPos)
        {
            var launcherGo = new GameObject("AppleTossLauncherAnchor");
            if (parent != null) launcherGo.transform.SetParent(parent, false);
            launcherGo.transform.position = launcherPos;

            var stationGo = new GameObject("AppleTossStation");
            if (parent != null) stationGo.transform.SetParent(parent, false);
            stationGo.transform.position = standPos;

            Vector3 lookDir = launcherPos - standPos;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.01f)
            {
                stationGo.transform.rotation = Quaternion.LookRotation(lookDir.normalized);
                launcherGo.transform.rotation = Quaternion.LookRotation(-lookDir.normalized);
            }

            var mg = stationGo.AddComponent<AppleTossMinigame>();
            mg.launchAnchor = launcherGo.transform;
            return mg;
        }

        private void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
            _cam = Camera.main;

            EnsureMaterials();
            if (launchAnchor == null)
            {
                var fallback = new GameObject("AppleTossLauncherAnchor");
                fallback.transform.position = transform.position + transform.forward * 9.5f;
                launchAnchor = fallback.transform;
            }

            BuildStationProps();
        }

        private void Update()
        {
            AnimateStationVisuals();

            if (_active)
            {
                _timer -= Time.deltaTime;
                _spawnCooldown -= Time.deltaTime;
                _activeApples.RemoveAll(a => a == null);

                if (_spawnCooldown <= 0f && _activeApples.Count < 3)
                {
                    SpawnThrownApple();
                    _spawnCooldown = Random.Range(0.85f, 1.25f);
                }

                if (SystemUI.Instance != null)
                {
                    int req = CurrentHitsRequired();
                    SystemUI.Instance.SetMinigameHUD(
                        true,
                        "APPLE TOSS TRIAL  [BOW / SHURIKEN]",
                        $"{_timer:F1}s   ·   Apples: {_roundHits}   ·   DEX: {_progressTowardNextDex}/{req} (+{_roundDexGained})");
                }

                if (_timer <= 0f)
                {
                    EndMinigame();
                }
                return;
            }

            bool playerNear = _player != null && Vector3.Distance(transform.position, _player.position) <= interactRadius;
            if (playerNear)
            {
                bool blocked = IsKnightBlocked();
                _showingPrompt = true;
                if (SystemUI.Instance != null)
                {
                    SystemUI.Instance.ShowInteractPrompt(blocked
                        ? "Apple Toss Trial  ·  Archer (Bow) / Ninja (Shuriken) Only"
                        : "[E]  Begin Apple Toss Trial  (Bow / Shuriken -> +DEX)");
                }

                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                {
                    if (blocked)
                    {
                        NotifyKnightBlocked();
                        return;
                    }
                    _showingPrompt = false;
                    StartMinigame();
                    return;
                }
            }
            else if (_showingPrompt)
            {
                _showingPrompt = false;
                if (SystemUI.Instance != null) SystemUI.Instance.ShowInteractPrompt("");
            }

            // Also support pressing the green button directly with mouse click when cursor is unlocked or close
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame &&
                Cursor.lockState != CursorLockMode.Locked && _cam != null && _player != null)
            {
                if (Vector3.Distance(transform.position, _player.position) <= 6.0f)
                {
                    Vector2 mp = Mouse.current.position.ReadValue();
                    Ray ray = _cam.ScreenPointToRay(mp);
                    if (Physics.Raycast(ray, out RaycastHit hit, 14f) &&
                        hit.collider.GetComponent<AppleTossButtonTrigger>() != null)
                    {
                        if (IsKnightBlocked())
                        {
                            NotifyKnightBlocked();
                            return;
                        }
                        _showingPrompt = false;
                        StartMinigame();
                    }
                }
            }
        }

        private static bool IsKnightBlocked()
        {
            var stats = HunterStats.Instance;
            if (stats == null) return false;
            return stats.selectedClass == HeroClassType.Knight || stats.activeWeapon == WeaponType.Melee;
        }

        private void NotifyKnightBlocked()
        {
            if (Time.time - _blockedFeedbackCooldown < 0.75f) return;
            _blockedFeedbackCooldown = Time.time;

            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
            if (_player != null)
            {
                FloatingTextManager.SpawnText(
                    _player.position + Vector3.up * 2.15f,
                    "REQUIRES BOW / SHURIKEN",
                    new Color(0.92f, 0.56f, 0.34f),
                    20);
            }
            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.NotifySystem("Knight cannot activate Apple Toss Trial — requires Archer or Ninja!");
            }
        }

        public void TryStartFromTrigger()
        {
            if (_active) return;
            if (IsKnightBlocked())
            {
                NotifyKnightBlocked();
                return;
            }
            _showingPrompt = false;
            StartMinigame();
        }

        private void StartMinigame()
        {
            if (IsKnightBlocked())
            {
                NotifyKnightBlocked();
                return;
            }

            _active = true;
            _timer = roundDuration;
            _roundHits = 0;
            _roundDexGained = 0;
            _spawnCooldown = 0.35f;
            _buttonPressAnim = 1.0f;

            if (_buttonRenderer != null && _buttonActiveMat != null)
            {
                _buttonRenderer.sharedMaterial = _buttonActiveMat;
            }
            if (_buttonCollider != null)
            {
                _buttonCollider.enabled = false;
            }

            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.04f);
            if (SystemUI.Instance != null) SystemUI.Instance.ShowInteractPrompt("");
            RefreshStatsBoard();
        }

        private int CurrentHitsRequired()
        {
            return baseHitsPerDex + (_totalDexEarned * 4);
        }

        private void SpawnThrownApple()
        {
            if (launchAnchor == null) return;

            _launcherKick = 1.0f;

            Vector3 spawnOrigin = launchAnchor.position + Vector3.up * 1.28f + new Vector3(
                Random.Range(-0.55f, 0.55f),
                0f,
                Random.Range(-1.1f, 1.1f));

            CombatVFX.SpawnHitSparks(spawnOrigin, new Color(0.92f, 0.84f, 0.68f), 4);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.14f);

            bool golden = Random.value < 0.18f;

            var root = new GameObject(golden ? "ThrownGoldenApple" : "ThrownRedApple");
            root.transform.position = spawnOrigin;

            var col = root.AddComponent<SphereCollider>();
            col.radius = golden ? 0.42f : 0.45f;
            col.isTrigger = false;

            var visual = new GameObject("AppleVisual");
            visual.transform.SetParent(root.transform, false);

            // Stylized glossy apple body
            float scale = golden ? 0.40f : 0.44f;
            var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            body.name = "AppleBody";
            body.transform.SetParent(visual.transform, false);
            body.transform.localScale = new Vector3(scale, scale * 0.88f, scale);
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = golden ? _appleGoldMat : _appleRedMat;

            // Stem
            var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.name = "AppleStem";
            stem.transform.SetParent(visual.transform, false);
            stem.transform.localPosition = new Vector3(0f, scale * 0.48f, 0f);
            stem.transform.localScale = new Vector3(0.045f, 0.08f, 0.045f);
            Destroy(stem.GetComponent<Collider>());
            stem.GetComponent<Renderer>().sharedMaterial = _stemBrownMat;

            // Leaf
            var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = "AppleLeaf";
            leaf.transform.SetParent(visual.transform, false);
            leaf.transform.localPosition = new Vector3(0.07f, scale * 0.50f, 0f);
            leaf.transform.localRotation = Quaternion.Euler(12f, 20f, -32f);
            leaf.transform.localScale = new Vector3(0.14f, 0.025f, 0.07f);
            Destroy(leaf.GetComponent<Collider>());
            leaf.GetComponent<Renderer>().sharedMaterial = golden ? _appleGoldMat : _leafGreenMat;

            Vector3 toStand = transform.position - launchAnchor.position;
            toStand.y = 0f;
            Vector3 forwardDir = toStand.sqrMagnitude > 0.01f ? toStand.normalized : Vector3.left;
            Vector3 lateralDir = Vector3.Cross(Vector3.up, forwardDir).normalized;

            float upSpeed = Random.Range(5.7f, 7.3f);
            float forwardDrift = Random.Range(-0.8f, 1.4f);
            float sideDrift = Random.Range(-3.1f, 3.1f);

            var target = root.AddComponent<ThrownAppleTarget>();
            target.owner = this;
            target.visualRoot = visual.transform;
            target.gravity = 5.2f;
            target.groundY = launchAnchor.position.y;
            target.isGolden = golden;
            target.velocity = Vector3.up * upSpeed + forwardDir * forwardDrift + lateralDir * sideDrift;

            _activeApples.Add(root);
        }

        public void OnAppleHitWithRanged(bool isCrit, bool isGolden)
        {
            int credit = isGolden ? 2 : 1;
            _roundHits += 1;
            _progressTowardNextDex += credit;

            var stats = HunterStats.Instance;
            if (stats == null)
            {
                RefreshStatsBoard();
                return;
            }

            stats.appleTotalHits += 1;
            if (_roundHits > stats.appleBestRound)
            {
                stats.appleBestRound = _roundHits;
            }

            stats.AddTrainingXP(isGolden ? 1.2f : 0.7f);

            int gainedNow = 0;
            while (_progressTowardNextDex >= CurrentHitsRequired())
            {
                _progressTowardNextDex -= CurrentHitsRequired();
                if (stats.TryGrantTrainingBonusAttribute("DEX"))
                {
                    _totalDexEarned++;
                    _roundDexGained++;
                    gainedNow++;
                }
            }

            if (gainedNow > 0)
            {
                stats.RecalculateVitals(false);
                if (_player != null)
                {
                    FloatingTextManager.SpawnText(
                        _player.position + Vector3.up * 2.35f,
                        $"+{gainedNow} DEX!",
                        new Color(0.45f, 0.96f, 0.88f),
                        25);
                }
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("levelup", 0.03f);
                stats.NotifySystem($"Dexterity +{gainedNow}!  (Miss Chance: {stats.GetEvasionChance() * 100f:F1}%)");
            }
            else
            {
                stats.NotifyStatsChanged();
            }

            RefreshStatsBoard();
        }

        private void EndMinigame()
        {
            _active = false;
            foreach (var apple in _activeApples)
            {
                if (apple != null) Destroy(apple);
            }
            _activeApples.Clear();

            if (_buttonRenderer != null && _buttonReadyMat != null)
            {
                _buttonRenderer.sharedMaterial = _buttonReadyMat;
            }
            if (_buttonCollider != null)
            {
                _buttonCollider.enabled = true;
            }

            if (SystemUI.Instance != null) SystemUI.Instance.SetMinigameHUD(false);

            if (HunterStats.Instance != null)
            {
                if (_roundHits > HunterStats.Instance.appleBestRound)
                {
                    HunterStats.Instance.appleBestRound = _roundHits;
                }
                string dexMsg = _roundDexGained > 0 ? $"  (+{_roundDexGained} DEX)" : "";
                HunterStats.Instance.NotifySystem($"Apple Toss Complete: {_roundHits} Hits{dexMsg}");
            }
            RefreshStatsBoard();
        }

        private void AnimateStationVisuals()
        {
            if (_buttonCap != null)
            {
                if (_buttonPressAnim > 0f)
                {
                    _buttonPressAnim = Mathf.Max(0f, _buttonPressAnim - Time.deltaTime * 4.5f);
                }
                float depress = _active ? 0.035f : (Mathf.Sin(_buttonPressAnim * Mathf.PI) * 0.045f);
                _buttonCap.localPosition = _buttonRestLocalPos - new Vector3(0f, depress, 0f);
            }

            if (_launcherBarrel != null)
            {
                if (_launcherKick > 0f)
                {
                    _launcherKick = Mathf.Max(0f, _launcherKick - Time.deltaTime * 5.0f);
                }
                float kickAngle = Mathf.Sin(_launcherKick * Mathf.PI) * 14f;
                _launcherBarrel.localRotation = _launcherRestRot * Quaternion.Euler(kickAngle, 0f, 0f);
            }
        }

        private void BuildStationProps()
        {
            if (transform.Find("ApplePedestalPad") != null) return;

            // Stone standing ring pad
            CreatePart(PrimitiveType.Cylinder, transform, "ApplePedestalPad", new Vector3(0f, 0.04f, 0f), new Vector3(2.2f, 0.04f, 2.2f), _stoneMat);

            // Wooden control pedestal
            CreatePart(PrimitiveType.Cube, transform, "PedestalPost", new Vector3(0f, 0.56f, 0.35f), new Vector3(0.38f, 1.04f, 0.38f), _woodDarkMat);
            var topDeck = CreatePart(PrimitiveType.Cube, transform, "PedestalTop", new Vector3(0f, 1.12f, 0.35f), new Vector3(0.62f, 0.12f, 0.54f), _woodPlankMat);
            topDeck.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);

            // Glowing Press Button (hittable/clickable + E-prompt)
            var btnSocket = new GameObject("StartButtonTrigger");
            btnSocket.transform.SetParent(topDeck.transform, false);
            btnSocket.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            var btnCol = btnSocket.AddComponent<SphereCollider>();
            btnCol.radius = 0.24f;
            _buttonCollider = btnCol;
            var btnTrig = btnSocket.AddComponent<AppleTossButtonTrigger>();
            btnTrig.owner = this;

            CreatePart(PrimitiveType.Cylinder, btnSocket.transform, "ButtonCollar", Vector3.zero, new Vector3(0.34f, 0.03f, 0.34f), _brassMat);
            var btnCap = CreatePart(PrimitiveType.Cylinder, btnSocket.transform, "ButtonCap", new Vector3(0f, 0.055f, 0f), new Vector3(0.24f, 0.045f, 0.24f), _buttonReadyMat);
            _buttonCap = btnCap.transform;
            _buttonRestLocalPos = _buttonCap.localPosition;
            _buttonRenderer = btnCap.GetComponent<Renderer>();

            // Decorative Apple Crate right next to the pedestal
            var crateRoot = new GameObject("AppleSupplyCrate");
            crateRoot.transform.SetParent(transform, false);
            crateRoot.transform.localPosition = new Vector3(0.72f, 0f, -0.18f);
            crateRoot.transform.localRotation = Quaternion.Euler(0f, -22f, 0f);
            CreatePart(PrimitiveType.Cube, crateRoot.transform, "CrateBase", new Vector3(0f, 0.24f, 0f), new Vector3(0.68f, 0.46f, 0.54f), _woodPlankMat);
            CreatePart(PrimitiveType.Cube, crateRoot.transform, "CrateTrimTop", new Vector3(0f, 0.49f, 0f), new Vector3(0.72f, 0.05f, 0.58f), _woodDarkMat);

            Vector3[] crateApples =
            {
                new Vector3(-0.14f, 0.56f, 0.06f),
                new Vector3(0.12f, 0.56f, 0.10f),
                new Vector3(0.0f, 0.56f, -0.11f),
                new Vector3(-0.08f, 0.68f, -0.02f),
                new Vector3(0.14f, 0.66f, -0.04f),
            };
            for (int i = 0; i < crateApples.Length; i++)
            {
                CreatePart(PrimitiveType.Sphere, crateRoot.transform, $"DisplayApple_{i}", crateApples[i], new Vector3(0.20f, 0.18f, 0.20f), _appleRedMat);
            }

            // Downrange Apple Launcher Barrel / Catapult
            if (launchAnchor != null && launchAnchor.Find("AppleLauncherBase") == null)
            {
                CreatePart(PrimitiveType.Cube, launchAnchor, "AppleLauncherBase", new Vector3(0f, 0.22f, 0f), new Vector3(1.15f, 0.44f, 1.15f), _woodDarkMat);
                CreatePart(PrimitiveType.Cube, launchAnchor, "LauncherMountL", new Vector3(-0.42f, 0.62f, 0f), new Vector3(0.14f, 0.62f, 0.22f), _woodPlankMat);
                CreatePart(PrimitiveType.Cube, launchAnchor, "LauncherMountR", new Vector3(0.42f, 0.62f, 0f), new Vector3(0.14f, 0.62f, 0.22f), _woodPlankMat);

                var barrelPivot = new GameObject("AppleLauncherBarrelPivot");
                barrelPivot.transform.SetParent(launchAnchor, false);
                barrelPivot.transform.localPosition = new Vector3(0f, 0.78f, 0f);
                barrelPivot.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);
                _launcherBarrel = barrelPivot.transform;
                _launcherRestRot = _launcherBarrel.localRotation;

                CreatePart(PrimitiveType.Cylinder, barrelPivot.transform, "LaunchBarrel", new Vector3(0f, 0.36f, 0f), new Vector3(0.56f, 0.48f, 0.56f), _woodPlankMat);
                CreatePart(PrimitiveType.Cylinder, barrelPivot.transform, "BarrelBandLower", new Vector3(0f, 0.14f, 0f), new Vector3(0.60f, 0.04f, 0.60f), _brassMat);
                CreatePart(PrimitiveType.Cylinder, barrelPivot.transform, "BarrelBandUpper", new Vector3(0f, 0.66f, 0f), new Vector3(0.60f, 0.04f, 0.60f), _brassMat);
            }

            BuildStatsSignboard();
            RefreshStatsBoard();
        }

        private void BuildStatsSignboard()
        {
            if (transform.Find("AppleStatsSignboard") != null) return;

            // Wooden signboard cleanly beside the pedestal on its right side, angled toward the approaching player
            var signRoot = new GameObject("AppleStatsSignboard");
            signRoot.transform.SetParent(transform, false);
            signRoot.transform.localPosition = new Vector3(1.18f, 0f, -0.08f);
            signRoot.transform.localRotation = Quaternion.Euler(0f, -158f, 0f);

            CreatePart(PrimitiveType.Cube, signRoot.transform, "SignPostL", new Vector3(-0.74f, 1.02f, 0f), new Vector3(0.12f, 2.04f, 0.12f), _woodDarkMat);
            CreatePart(PrimitiveType.Cube, signRoot.transform, "SignPostR", new Vector3(0.74f, 1.02f, 0f), new Vector3(0.12f, 2.04f, 0.12f), _woodDarkMat);
            CreatePart(PrimitiveType.Cube, signRoot.transform, "SignBoardFrame", new Vector3(0f, 1.50f, 0f), new Vector3(1.74f, 1.12f, 0.06f), _woodDarkMat);
            CreatePart(PrimitiveType.Cube, signRoot.transform, "SignBoardFace", new Vector3(0f, 1.50f, 0.015f), new Vector3(1.58f, 0.98f, 0.04f), _boardFaceMat);

            for (int cx = -1; cx <= 1; cx += 2)
            {
                for (int cy = -1; cy <= 1; cy += 2)
                {
                    CreatePart(PrimitiveType.Sphere, signRoot.transform, $"Stud_{cx}_{cy}", new Vector3(cx * 0.74f, 1.50f + cy * 0.45f, 0.042f), new Vector3(0.06f, 0.06f, 0.035f), _brassMat);
                }
            }

            // World-space UI plaque cleanly in front of board face (large legible scale)
            var canvasGo = new GameObject("SignTextCanvas");
            canvasGo.transform.SetParent(signRoot.transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, 1.50f, 0.072f);
            canvasGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            canvasGo.transform.localScale = Vector3.one * 0.0028f;

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 5;
            var cRect = canvasGo.GetComponent<RectTransform>();
            cRect.sizeDelta = new Vector2(540f, 340f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            var titleGo = new GameObject("SignTitle");
            titleGo.transform.SetParent(canvasGo.transform, false);
            var tRect = titleGo.AddComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 1f);
            tRect.anchorMax = new Vector2(1f, 1f);
            tRect.pivot = new Vector2(0.5f, 1f);
            tRect.anchoredPosition = new Vector2(0f, -18f);
            tRect.sizeDelta = new Vector2(0f, 74f);
            _boardTitleText = titleGo.AddComponent<Text>();
            _boardTitleText.font = font;
            _boardTitleText.fontSize = 46;
            _boardTitleText.fontStyle = FontStyle.Bold;
            _boardTitleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _boardTitleText.verticalOverflow = VerticalWrapMode.Overflow;
            _boardTitleText.alignment = TextAnchor.MiddleCenter;
            _boardTitleText.color = new Color(0.98f, 0.82f, 0.36f);
            _boardTitleText.text = "APPLE STATS";
            var tShadow = titleGo.AddComponent<Shadow>();
            tShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            tShadow.effectDistance = new Vector2(2f, -2f);

            var bodyGo = new GameObject("SignStats");
            bodyGo.transform.SetParent(canvasGo.transform, false);
            var bRect = bodyGo.AddComponent<RectTransform>();
            bRect.anchorMin = new Vector2(0f, 0f);
            bRect.anchorMax = new Vector2(1f, 1f);
            bRect.offsetMin = new Vector2(16f, 16f);
            bRect.offsetMax = new Vector2(-16f, -92f);
            _boardStatsText = bodyGo.AddComponent<Text>();
            _boardStatsText.font = font;
            _boardStatsText.fontSize = 44;
            _boardStatsText.lineSpacing = 1.18f;
            _boardStatsText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _boardStatsText.verticalOverflow = VerticalWrapMode.Overflow;
            _boardStatsText.alignment = TextAnchor.MiddleCenter;
            _boardStatsText.color = new Color(0.96f, 0.97f, 0.99f);
            var bShadow = bodyGo.AddComponent<Shadow>();
            bShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            bShadow.effectDistance = new Vector2(2f, -2f);
        }

        private void RefreshStatsBoard()
        {
            if (_boardStatsText == null) return;
            var s = HunterStats.Instance;
            int best = s != null ? s.appleBestRound : 0;
            int total = s != null ? s.appleTotalHits : 0;
            int req = CurrentHitsRequired();
            _boardStatsText.text =
                $"Best Round:  {best}\n" +
                $"Total Apples:  {total}\n" +
                $"Next +1 DEX:  {_progressTowardNextDex}/{req}";
        }

        private static GameObject CreatePart(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var rend = go.GetComponent<Renderer>();
            if (rend != null && mat != null) rend.sharedMaterial = mat;
            return go;
        }

        private static void EnsureMaterials()
        {
            if (_appleRedMat != null) return;

            _woodDarkMat = MakeMat(new Color(0.24f, 0.15f, 0.09f), 0.15f, 0.35f);
            _woodPlankMat = MakeMat(new Color(0.46f, 0.31f, 0.18f), 0.10f, 0.32f);
            _boardFaceMat = MakeMat(new Color(0.10f, 0.11f, 0.14f), 0.05f, 0.20f);
            _stoneMat = MakeMat(new Color(0.42f, 0.41f, 0.39f), 0.05f, 0.25f);
            _brassMat = MakeMat(new Color(0.76f, 0.58f, 0.24f), 0.72f, 0.64f);
            _appleRedMat = MakeMat(new Color(0.86f, 0.12f, 0.10f), 0.05f, 0.68f, new Color(0.22f, 0.02f, 0.01f));
            _appleGoldMat = MakeMat(new Color(1.0f, 0.78f, 0.18f), 0.85f, 0.78f, new Color(0.42f, 0.28f, 0.02f));
            _leafGreenMat = MakeMat(new Color(0.22f, 0.66f, 0.20f), 0.0f, 0.42f);
            _stemBrownMat = MakeMat(new Color(0.32f, 0.20f, 0.10f), 0.0f, 0.25f);
            _buttonReadyMat = MakeMat(new Color(0.22f, 0.88f, 0.38f), 0.2f, 0.72f, new Color(0.14f, 0.62f, 0.24f));
            _buttonActiveMat = MakeMat(new Color(0.95f, 0.66f, 0.18f), 0.2f, 0.72f, new Color(0.55f, 0.32f, 0.04f));
        }

        private static Material MakeMat(Color albedo, float metallic, float smoothness, Color? emission = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = albedo;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
            return mat;
        }
    }
}
