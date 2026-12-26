using SoloLeveling.Audio;
using SoloLeveling.Combat;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SoloLeveling.Training
{
    public class SpikedParryDummy : MonoBehaviour, IDamageable
    {
        private enum SwingState
        {
            Idle,
            ApproachPrompt,
            Windup,
            Strike,
            Recover,
            StaggerRecoil
        }

        public float interactRadius = 3.0f;
        public float engageRange = 4.2f;
        public float roundDuration = 26f;
        public int baseParriesPerDex = 15;

        private Transform _player;
        private bool _active;
        private float _timer;
        private int _roundParries;
        private int _roundDexGained;
        private int _progressTowardNextDex;
        private int _totalDexEarned;
        private bool _showingPrompt;
        private WeaponType _previousWeapon = WeaponType.Melee;
        private bool _switchedWeaponForTrial;

        private SwingState _swingState = SwingState.Idle;
        private float _stateTimer;
        private bool _useRightArm = true;
        private bool _parryFlashFired;
        private float _hitWobbleTimer;
        private float _torsoAimYaw;

        private Transform _torsoPivot;
        private Transform _leftArmPivot;
        private Transform _rightArmPivot;
        private Renderer _leftGlowRenderer;
        private Renderer _rightGlowRenderer;
        private Renderer _visorRenderer;
        private Text _boardStatsText;

        private static Material _stoneMat;
        private static Material _darkIronMat;
        private static Material _spikeSteelMat;
        private static Material _charredWoodMat;
        private static Material _brassMat;
        private static Material _boardFaceMat;
        private static Material _visorIdleMat;
        private static Material _telegraphWarnMat;
        private static Material _telegraphStrikeMat;
        private static Mesh _spikeMesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureSpikedDummyInTrainingArea()
        {
            if (FindAnyObjectByType<SpikedParryDummy>() != null) return;

            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName != "StarterVillage" && sceneName != "SoloLevelingWorld") return;

            Vector3 pos;
            Vector3 lookAt;
            if (sceneName == "StarterVillage")
            {
                pos = new Vector3(40.1f, 0.28f, 17.8f);
                lookAt = new Vector3(37.2f, 0.28f, 14.8f);
            }
            else
            {
                GameObject existingDummy = GameObject.Find("MeleeTrainingDummy");
                if (existingDummy != null)
                {
                    pos = existingDummy.transform.position + new Vector3(-3.8f, 0f, 3.2f);
                    lookAt = existingDummy.transform.position + new Vector3(-6.5f, 0f, 0f);
                }
                else
                {
                    pos = new Vector3(-4.5f, 0.0f, -5.5f);
                    lookAt = new Vector3(-1.5f, 0.0f, -3.5f);
                }
            }

            CreateDummyAt(null, pos, lookAt);
        }

        public static SpikedParryDummy CreateDummyAt(Transform parent, Vector3 pos, Vector3 faceTarget)
        {
            var go = new GameObject("SpikedParryDummyStation");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;

            Vector3 dir = faceTarget - pos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                go.transform.rotation = Quaternion.LookRotation(dir.normalized);
            }

            return go.AddComponent<SpikedParryDummy>();
        }

        private void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;

            EnsureMaterials();
            BuildDummyVisuals();
            RefreshStatsBoard();
        }

        private void Update()
        {
            UpdateHitWobble();

            if (_active)
            {
                _timer -= Time.deltaTime;
                UpdateTrialCombat();

                if (SystemUI.Instance != null)
                {
                    int req = CurrentParriesRequired();
                    string cue = _swingState == SwingState.Windup && _stateTimer >= 0.56f
                        ? "   [PARRY NOW!]"
                        : (_swingState == SwingState.ApproachPrompt ? "   [Step Closer]" : "");
                    SystemUI.Instance.SetMinigameHUD(
                        true,
                        "SPIKED DUMMY PARRY  [RMB]",
                        $"{_timer:F1}s   ·   Parries: {_roundParries}   ·   DEX: {_progressTowardNextDex}/{req} (+{_roundDexGained}){cue}");
                }

                if (_timer <= 0f)
                {
                    EndTrial();
                }
                return;
            }

            if (_player != null && Vector3.Distance(transform.position, _player.position) <= interactRadius)
            {
                bool isKnight = HunterStats.Instance != null && HunterStats.Instance.selectedClass == HeroClassType.Knight;
                _showingPrompt = true;
                if (SystemUI.Instance != null)
                {
                    SystemUI.Instance.ShowInteractPrompt(isKnight
                        ? "[E]  Begin Spiked Dummy Trial  (Parry [RMB] -> +DEX)"
                        : "[Knight Only]  Spiked Dummy Parry Trial");
                }

                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                {
                    if (!isKnight)
                    {
                        if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                        FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.25f, "Knight Only!", new Color(0.96f, 0.48f, 0.32f), 21);
                        if (HunterStats.Instance != null)
                        {
                            HunterStats.Instance.NotifySystem("Spiked Dummy Trial is for Knight only! (Archer & Ninja use Apple Toss)");
                        }
                        return;
                    }
                    _showingPrompt = false;
                    StartTrial();
                }
            }
            else if (_showingPrompt)
            {
                _showingPrompt = false;
                if (SystemUI.Instance != null) SystemUI.Instance.ShowInteractPrompt("");
            }
        }

        private void StartTrial()
        {
            if (HunterStats.Instance == null || HunterStats.Instance.selectedClass != HeroClassType.Knight)
            {
                return;
            }

            _active = true;
            _timer = roundDuration;
            _roundParries = 0;
            _roundDexGained = 0;
            _swingState = SwingState.Recover;
            _stateTimer = 0.55f;
            _parryFlashFired = false;

            if (HunterStats.Instance != null)
            {
                _previousWeapon = HunterStats.Instance.activeWeapon;
                if (_previousWeapon != WeaponType.Melee)
                {
                    _switchedWeaponForTrial = true;
                    HunterStats.Instance.SwitchWeapon(WeaponType.Melee);
                    HunterStats.Instance.NotifySystem("Melee Guard equipped! Press [Right Click] right before the spike swing hits!");
                }
                else
                {
                    _switchedWeaponForTrial = false;
                }
            }

            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.04f);
            if (SystemUI.Instance != null) SystemUI.Instance.ShowInteractPrompt("");
            RefreshStatsBoard();
        }

        private int CurrentParriesRequired()
        {
            return baseParriesPerDex + (_totalDexEarned * 4);
        }

        private void UpdateTrialCombat()
        {
            if (_player == null) return;

            float dist = Vector3.Distance(transform.position, _player.position);
            Vector3 toPlayer = _player.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f)
            {
                float worldYaw = Quaternion.LookRotation(toPlayer.normalized).eulerAngles.y;
                float targetLocalYaw = Mathf.DeltaAngle(transform.eulerAngles.y, worldYaw);
                _torsoAimYaw = Mathf.LerpAngle(_torsoAimYaw, targetLocalYaw, 8f * Time.deltaTime);
            }

            if (dist > engageRange && _swingState != SwingState.Windup && _swingState != SwingState.Strike)
            {
                _swingState = SwingState.ApproachPrompt;
                ResetPoseSmooth(8f);
                SetTelegraphMaterials(0);
                return;
            }

            if (_swingState == SwingState.ApproachPrompt)
            {
                _swingState = SwingState.Recover;
                _stateTimer = 0.35f;
            }

            switch (_swingState)
            {
                case SwingState.Recover:
                    _stateTimer -= Time.deltaTime;
                    ResetPoseSmooth(9f);
                    SetTelegraphMaterials(0);
                    if (_stateTimer <= 0f)
                    {
                        _useRightArm = !_useRightArm;
                        _swingState = SwingState.Windup;
                        _stateTimer = 0f;
                        _parryFlashFired = false;
                        SetTelegraphMaterials(1);
                    }
                    break;

                case SwingState.Windup:
                {
                    const float windupDur = 0.88f;
                    _stateTimer += Time.deltaTime;
                    float t = Mathf.Clamp01(_stateTimer / windupDur);
                    float ease = Mathf.SmoothStep(0f, 1f, t);

                    float torsoTwist = _useRightArm ? 28f * ease : -28f * ease;
                    if (_torsoPivot != null)
                    {
                        _torsoPivot.localRotation = Quaternion.Euler(-10f * ease, _torsoAimYaw + torsoTwist, 0f);
                    }

                    Transform activeArm = _useRightArm ? _rightArmPivot : _leftArmPivot;
                    Transform offArm = _useRightArm ? _leftArmPivot : _rightArmPivot;
                    if (activeArm != null)
                    {
                        activeArm.localRotation = Quaternion.Euler(-122f * ease, 0f, _useRightArm ? 18f * ease : -18f * ease);
                    }
                    if (offArm != null)
                    {
                        offArm.localRotation = Quaternion.Slerp(offArm.localRotation, Quaternion.identity, 10f * Time.deltaTime);
                    }

                    // Crisp visual + audio flash right before the strike (~0.32s window before impact!)
                    if (!_parryFlashFired && _stateTimer >= 0.56f)
                    {
                        _parryFlashFired = true;
                        SetTelegraphMaterials(2);
                        if (activeArm != null)
                        {
                            Vector3 fistPos = activeArm.position + activeArm.up * -0.55f + transform.forward * 0.2f;
                            CombatVFX.SpawnHitSparks(fistPos, new Color(1.0f, 0.35f, 0.22f), 8);
                        }
                        if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.16f);
                    }

                    if (_stateTimer >= windupDur)
                    {
                        _swingState = SwingState.Strike;
                        _stateTimer = 0f;
                    }
                    break;
                }

                case SwingState.Strike:
                {
                    const float strikeDur = 0.12f;
                    _stateTimer += Time.deltaTime;
                    float t = Mathf.Clamp01(_stateTimer / strikeDur);

                    float targetTwist = _useRightArm ? -34f : 34f;
                    if (_torsoPivot != null)
                    {
                        _torsoPivot.localRotation = Quaternion.Lerp(
                            Quaternion.Euler(-10f, _torsoAimYaw + (_useRightArm ? 28f : -28f), 0f),
                            Quaternion.Euler(14f, _torsoAimYaw + targetTwist, 0f),
                            t);
                    }

                    Transform activeArm = _useRightArm ? _rightArmPivot : _leftArmPivot;
                    if (activeArm != null)
                    {
                        activeArm.localRotation = Quaternion.Lerp(
                            Quaternion.Euler(-122f, 0f, _useRightArm ? 18f : -18f),
                            Quaternion.Euler(34f, 0f, _useRightArm ? -12f : 12f),
                            t);
                    }

                    if (_stateTimer >= strikeDur)
                    {
                        ResolveStrikeImpact();
                    }
                    break;
                }

                case SwingState.StaggerRecoil:
                    _stateTimer -= Time.deltaTime;
                    if (_torsoPivot != null)
                    {
                        _torsoPivot.localRotation = Quaternion.Slerp(_torsoPivot.localRotation, Quaternion.Euler(-22f, _torsoAimYaw + (_useRightArm ? 38f : -38f), 0f), 14f * Time.deltaTime);
                    }
                    if (_leftArmPivot != null)
                    {
                        _leftArmPivot.localRotation = Quaternion.Slerp(_leftArmPivot.localRotation, Quaternion.Euler(-38f, 0f, -24f), 12f * Time.deltaTime);
                    }
                    if (_rightArmPivot != null)
                    {
                        _rightArmPivot.localRotation = Quaternion.Slerp(_rightArmPivot.localRotation, Quaternion.Euler(-38f, 0f, 24f), 12f * Time.deltaTime);
                    }
                    if (_stateTimer <= 0f)
                    {
                        _swingState = SwingState.Recover;
                        _stateTimer = 0.55f;
                    }
                    break;
            }
        }

        private void ResolveStrikeImpact()
        {
            SetTelegraphMaterials(0);

            if (_player == null || Vector3.Distance(transform.position, _player.position) > engageRange + 0.6f)
            {
                _swingState = SwingState.Recover;
                _stateTimer = 0.55f;
                return;
            }

            var hc = HunterController.Instance;
            var stats = HunterStats.Instance;

            // 1. Perfect Parry right before impact -> award Parry & DEX progress!
            if (hc != null && hc.IsInPerfectParryWindow(0.06f))
            {
                float zeroDmg = 0f;
                hc.TryHandleGuardOrParry(ref zeroDmg);

                Vector3 clashPos = (_player.position + transform.position) * 0.5f + Vector3.up * 1.25f;
                CombatVFX.SpawnShockwaveRing(clashPos, new Color(1.0f, 0.84f, 0.32f), 2.8f, 0.22f);
                CombatVFX.SpawnHitSparks(clashPos, new Color(1.0f, 0.88f, 0.38f), 12);

                OnSuccessfulParry();
                _swingState = SwingState.StaggerRecoil;
                _stateTimer = 0.62f;
                return;
            }

            // 2. Held block too early -> blocks safely with zero damage, but does NOT grant DEX
            if (hc != null && hc.IsGuarding)
            {
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.04f);
                CombatVFX.SpawnHitSparks(_player.position + Vector3.up * 1.25f + _player.forward * 0.45f, new Color(0.78f, 0.82f, 0.88f), 6);
                FloatingTextManager.SpawnText(_player.position + Vector3.up * 2.05f, "TOO EARLY!", new Color(0.84f, 0.86f, 0.90f), 20);
                _swingState = SwingState.Recover;
                _stateTimer = 0.68f;
                return;
            }

            // 3. Unblocked spike hit -> modest training hit (respects existing DEX Miss chance!)
            if (stats != null)
            {
                stats.TakeDamage(5f);
            }
            _swingState = SwingState.Recover;
            _stateTimer = 0.78f;
        }

        private void OnSuccessfulParry()
        {
            _roundParries += 1;
            _progressTowardNextDex += 1;

            var stats = HunterStats.Instance;
            if (stats == null)
            {
                RefreshStatsBoard();
                return;
            }

            stats.parryTotalCount += 1;
            if (_roundParries > stats.parryBestRound)
            {
                stats.parryBestRound = _roundParries;
            }

            stats.AddTrainingXP(0.9f);

            int gainedNow = 0;
            while (_progressTowardNextDex >= CurrentParriesRequired())
            {
                _progressTowardNextDex -= CurrentParriesRequired();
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
                        _player.position + Vector3.up * 2.4f,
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

        private void EndTrial()
        {
            _active = false;
            _swingState = SwingState.Idle;
            SetTelegraphMaterials(0);

            if (SystemUI.Instance != null) SystemUI.Instance.SetMinigameHUD(false);

            if (HunterStats.Instance != null)
            {
                if (_switchedWeaponForTrial && HunterStats.Instance.activeWeapon == WeaponType.Melee && _previousWeapon != WeaponType.Melee)
                {
                    HunterStats.Instance.SwitchWeapon(_previousWeapon);
                }
                _switchedWeaponForTrial = false;

                if (_roundParries > HunterStats.Instance.parryBestRound)
                {
                    HunterStats.Instance.parryBestRound = _roundParries;
                }

                string dexMsg = _roundDexGained > 0 ? $"  (+{_roundDexGained} DEX)" : "";
                HunterStats.Instance.NotifySystem($"Spiked Dummy Complete: {_roundParries} Parries{dexMsg}");
            }

            RefreshStatsBoard();
        }

        public void TakeHit(float damage, bool isCrit, Vector3 hitPoint, WeaponType weapon)
        {
            _hitWobbleTimer = 0.28f;
            CombatVFX.SpawnHitSparks(hitPoint, new Color(0.88f, 0.90f, 0.96f), 6);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("block", 0.06f);

            if (!_active)
            {
                FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.25f, "Press [E] to Parry!", new Color(0.96f, 0.80f, 0.36f), 19);
            }
        }

        private void UpdateHitWobble()
        {
            if (_hitWobbleTimer > 0f && !_active && _torsoPivot != null)
            {
                _hitWobbleTimer -= Time.deltaTime;
                float damp = _hitWobbleTimer / 0.28f;
                float sway = Mathf.Sin((1f - damp) * 26f) * 12f * damp;
                _torsoPivot.localRotation = Quaternion.Euler(sway, 0f, sway * 0.35f);
                return;
            }

            if (!_active)
            {
                ResetPoseSmooth(10f);
            }
        }

        private void ResetPoseSmooth(float speed)
        {
            if (!_active) _torsoAimYaw = Mathf.LerpAngle(_torsoAimYaw, 0f, speed * Time.deltaTime);
            Quaternion restTorso = Quaternion.Euler(0f, _active ? _torsoAimYaw : 0f, 0f);
            if (_torsoPivot != null) _torsoPivot.localRotation = Quaternion.Slerp(_torsoPivot.localRotation, restTorso, speed * Time.deltaTime);
            if (_leftArmPivot != null) _leftArmPivot.localRotation = Quaternion.Slerp(_leftArmPivot.localRotation, Quaternion.identity, speed * Time.deltaTime);
            if (_rightArmPivot != null) _rightArmPivot.localRotation = Quaternion.Slerp(_rightArmPivot.localRotation, Quaternion.identity, speed * Time.deltaTime);
        }

        private void SetTelegraphMaterials(int stage)
        {
            // 0 = idle, 1 = windup warn, 2 = parry flash!
            Material armGlow = stage == 2 ? _telegraphStrikeMat : (stage == 1 ? _telegraphWarnMat : _darkIronMat);
            Material visor = stage >= 1 ? _telegraphStrikeMat : _visorIdleMat;
            if (_leftGlowRenderer != null) _leftGlowRenderer.sharedMaterial = _useRightArm ? _darkIronMat : armGlow;
            if (_rightGlowRenderer != null) _rightGlowRenderer.sharedMaterial = _useRightArm ? armGlow : _darkIronMat;
            if (_visorRenderer != null) _visorRenderer.sharedMaterial = visor;
        }

        private void BuildDummyVisuals()
        {
            if (transform.Find("SpikedBase") != null) return;

            // Stone/Iron Base + Hit Collider
            CreatePart(PrimitiveType.Cylinder, transform, "SpikedBase", new Vector3(0f, 0.08f, 0f), new Vector3(1.18f, 0.08f, 1.18f), _stoneMat);
            CreatePart(PrimitiveType.Cylinder, transform, "IronCollar", new Vector3(0f, 0.20f, 0f), new Vector3(0.54f, 0.08f, 0.54f), _darkIronMat);

            var hitCol = gameObject.AddComponent<CapsuleCollider>();
            hitCol.radius = 0.52f;
            hitCol.height = 2.05f;
            hitCol.center = new Vector3(0f, 1.05f, 0f);

            var torso = new GameObject("SpikedTorsoPivot");
            torso.transform.SetParent(transform, false);
            torso.transform.localPosition = new Vector3(0f, 0.26f, 0f);
            _torsoPivot = torso.transform;

            // Armored wooden & iron body
            CreatePart(PrimitiveType.Cylinder, torso.transform, "SpinePost", new Vector3(0f, 0.65f, 0f), new Vector3(0.24f, 0.65f, 0.24f), _charredWoodMat);
            CreatePart(PrimitiveType.Cylinder, torso.transform, "SpikedChest", new Vector3(0f, 0.92f, 0f), new Vector3(0.64f, 0.38f, 0.50f), _darkIronMat);
            CreatePart(PrimitiveType.Cylinder, torso.transform, "ChestIronBand", new Vector3(0f, 0.94f, 0f), new Vector3(0.68f, 0.05f, 0.54f), _brassMat);
            CreatePart(PrimitiveType.Cube, torso.transform, "ShoulderBar", new Vector3(0f, 1.24f, 0f), new Vector3(1.22f, 0.14f, 0.18f), _charredWoodMat);

            // Spiked Helmet Head + glowing visor
            CreatePart(PrimitiveType.Cylinder, torso.transform, "SpikedHelm", new Vector3(0f, 1.54f, 0f), new Vector3(0.34f, 0.20f, 0.34f), _darkIronMat);
            var visor = CreatePart(PrimitiveType.Cube, torso.transform, "HelmVisor", new Vector3(0f, 1.54f, 0.17f), new Vector3(0.22f, 0.045f, 0.05f), _visorIdleMat);
            _visorRenderer = visor.GetComponent<Renderer>();

            // Crown & Chest Iron Spikes!
            CreateSpike(torso.transform, "CrownSpikeCenter", new Vector3(0f, 1.72f, 0f), Quaternion.identity, 0.10f, 0.34f);
            CreateSpike(torso.transform, "CrownSpikeL", new Vector3(-0.15f, 1.66f, 0f), Quaternion.Euler(0f, 0f, 34f), 0.075f, 0.26f);
            CreateSpike(torso.transform, "CrownSpikeR", new Vector3(0.15f, 1.66f, 0f), Quaternion.Euler(0f, 0f, -34f), 0.075f, 0.26f);

            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI * 2f / 8f;
                Vector3 radial = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                Vector3 pos = new Vector3(radial.x * 0.30f, 0.92f + (i % 2 == 0 ? 0.14f : -0.10f), radial.z * 0.24f);
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, (radial + Vector3.up * 0.18f).normalized);
                CreateSpike(torso.transform, $"TorsoSpike_{i}", pos, rot, 0.08f, 0.28f);
            }

            // Left & Right Swinging Spiked Mace Arms
            _leftArmPivot = BuildSpikedArm(torso.transform, isLeft: true, out _leftGlowRenderer);
            _rightArmPivot = BuildSpikedArm(torso.transform, isLeft: false, out _rightGlowRenderer);

            BuildStatsSignboard();
        }

        private static Transform BuildSpikedArm(Transform torso, bool isLeft, out Renderer fistGlowRenderer)
        {
            float sign = isLeft ? -1f : 1f;
            var pivot = new GameObject(isLeft ? "LeftSpikedArmPivot" : "RightSpikedArmPivot");
            pivot.transform.SetParent(torso, false);
            pivot.transform.localPosition = new Vector3(sign * 0.58f, 1.24f, 0f);

            CreatePart(PrimitiveType.Sphere, pivot.transform, "ShoulderPauldron", Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), _darkIronMat);
            CreateSpike(pivot.transform, "ShoulderSpike", new Vector3(sign * 0.06f, 0.11f, 0f), Quaternion.Euler(0f, 0f, sign * -36f), 0.08f, 0.26f);

            CreatePart(PrimitiveType.Cylinder, pivot.transform, "ArmShaft", new Vector3(0f, -0.34f, 0f), new Vector3(0.12f, 0.34f, 0.12f), _charredWoodMat);

            var maceHead = CreatePart(PrimitiveType.Sphere, pivot.transform, "SpikedFistMace", new Vector3(0f, -0.68f, 0.04f), new Vector3(0.28f, 0.28f, 0.28f), _darkIronMat);
            fistGlowRenderer = maceHead.GetComponent<Renderer>();

            // Heavy spikes on the swinging mace head + forearm!
            CreateSpike(maceHead.transform, "MaceSpikeFwd", new Vector3(0f, 0f, 0.45f), Quaternion.Euler(90f, 0f, 0f), 0.26f, 0.95f);
            CreateSpike(maceHead.transform, "MaceSpikeDown", new Vector3(0f, -0.45f, 0f), Quaternion.Euler(180f, 0f, 0f), 0.24f, 0.85f);
            CreateSpike(maceHead.transform, "MaceSpikeOut", new Vector3(sign * 0.45f, 0f, 0f), Quaternion.Euler(0f, 0f, sign * -90f), 0.24f, 0.80f);
            CreateSpike(pivot.transform, "ForearmSpike1", new Vector3(0f, -0.42f, 0.07f), Quaternion.Euler(82f, 0f, 0f), 0.065f, 0.24f);
            CreateSpike(pivot.transform, "ForearmSpike2", new Vector3(0f, -0.25f, 0.07f), Quaternion.Euler(82f, 0f, 0f), 0.065f, 0.22f);

            return pivot.transform;
        }

        private void BuildStatsSignboard()
        {
            if (transform.Find("ParryStatsSignboard") != null) return;

            // Place signboard cleanly beside the spiked dummy facing outward toward the player
            var signRoot = new GameObject("ParryStatsSignboard");
            signRoot.transform.SetParent(transform, false);
            signRoot.transform.localPosition = new Vector3(-1.42f, 0f, 0.12f);
            signRoot.transform.localRotation = Quaternion.Euler(0f, 24f, 0f);

            CreatePart(PrimitiveType.Cube, signRoot.transform, "SignPostL", new Vector3(-0.74f, 1.02f, 0f), new Vector3(0.12f, 2.04f, 0.12f), _charredWoodMat);
            CreatePart(PrimitiveType.Cube, signRoot.transform, "SignPostR", new Vector3(0.74f, 1.02f, 0f), new Vector3(0.12f, 2.04f, 0.12f), _charredWoodMat);
            CreatePart(PrimitiveType.Cube, signRoot.transform, "SignBoardFrame", new Vector3(0f, 1.50f, 0f), new Vector3(1.74f, 1.12f, 0.06f), _darkIronMat);
            CreatePart(PrimitiveType.Cube, signRoot.transform, "SignBoardFace", new Vector3(0f, 1.50f, 0.015f), new Vector3(1.58f, 0.98f, 0.04f), _boardFaceMat);

            for (int cx = -1; cx <= 1; cx += 2)
            {
                for (int cy = -1; cy <= 1; cy += 2)
                {
                    CreatePart(PrimitiveType.Sphere, signRoot.transform, $"Stud_{cx}_{cy}", new Vector3(cx * 0.74f, 1.50f + cy * 0.45f, 0.042f), new Vector3(0.06f, 0.06f, 0.035f), _brassMat);
                }
            }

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
            var titleText = titleGo.AddComponent<Text>();
            titleText.font = font;
            titleText.fontSize = 46;
            titleText.fontStyle = FontStyle.Bold;
            titleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            titleText.verticalOverflow = VerticalWrapMode.Overflow;
            titleText.alignment = TextAnchor.MiddleCenter;
            titleText.color = new Color(0.98f, 0.82f, 0.36f);
            titleText.text = "PARRY STATS";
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
            bShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            bShadow.effectDistance = new Vector2(2f, -2f);
        }

        private void RefreshStatsBoard()
        {
            if (_boardStatsText == null) return;
            var s = HunterStats.Instance;
            int best = s != null ? s.parryBestRound : 0;
            int total = s != null ? s.parryTotalCount : 0;
            int req = CurrentParriesRequired();
            _boardStatsText.text =
                $"Best Round:  {best}\n" +
                $"Total Parries:  {total}\n" +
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

        private static void CreateSpike(Transform parent, string name, Vector3 localPos, Quaternion localRot, float radius, float height)
        {
            if (_spikeMesh == null) _spikeMesh = BuildSpikeMesh();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = new Vector3(radius, height, radius);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _spikeMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _spikeSteelMat;
        }

        private static Mesh BuildSpikeMesh()
        {
            var mesh = new Mesh { name = "IronSpikeMesh" };
            Vector3 tip = new Vector3(0f, 1f, 0f);
            Vector3 v0 = new Vector3(-1f, 0f, -1f);
            Vector3 v1 = new Vector3(1f, 0f, -1f);
            Vector3 v2 = new Vector3(1f, 0f, 1f);
            Vector3 v3 = new Vector3(-1f, 0f, 1f);

            mesh.vertices = new[]
            {
                v0, v1, tip,
                v1, v2, tip,
                v2, v3, tip,
                v3, v0, tip,
                v0, v3, v2,
                v0, v2, v1
            };
            mesh.triangles = new[]
            {
                0, 1, 2,
                3, 4, 5,
                6, 7, 8,
                9, 10, 11,
                12, 13, 14,
                15, 16, 17
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void EnsureMaterials()
        {
            if (_darkIronMat != null) return;

            _stoneMat = MakeMat(new Color(0.36f, 0.35f, 0.34f), 0.05f, 0.25f);
            _darkIronMat = MakeMat(new Color(0.20f, 0.21f, 0.24f), 0.78f, 0.56f);
            _spikeSteelMat = MakeMat(new Color(0.68f, 0.72f, 0.78f), 0.88f, 0.72f);
            _charredWoodMat = MakeMat(new Color(0.22f, 0.14f, 0.09f), 0.05f, 0.30f);
            _brassMat = MakeMat(new Color(0.76f, 0.58f, 0.24f), 0.74f, 0.62f);
            _boardFaceMat = MakeMat(new Color(0.10f, 0.11f, 0.14f), 0.05f, 0.20f);
            _visorIdleMat = MakeMat(new Color(0.88f, 0.55f, 0.18f), 0.1f, 0.5f, new Color(0.45f, 0.24f, 0.04f));
            _telegraphWarnMat = MakeMat(new Color(0.86f, 0.42f, 0.14f), 0.4f, 0.6f, new Color(0.62f, 0.24f, 0.04f));
            _telegraphStrikeMat = MakeMat(new Color(1.0f, 0.18f, 0.16f), 0.4f, 0.7f, new Color(1.15f, 0.22f, 0.12f));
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
