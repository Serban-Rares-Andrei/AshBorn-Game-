using System.Collections;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SoloLeveling.World
{
    /// <summary>
    /// AI, Camouflage Stealth & Ambush controller for Wild Storm Rabbit ("Iepure Salbatic").
    /// Behaviour:
    ///   1. Starts Hidden in the grass: crouched flat (Rabbit_Hide), overhead HUD hidden,
    ///      shadows off, and semi-transparent grass-tinted camouflage materials (barely visible).
    ///   2. When the player enters ambushTriggerRange, breaks stealth with a dust burst and
    ///      launches a sudden high-speed parabolic Ambush Jump (forcing the player to Dash).
    ///   3. After the one-time ambush jump, chases rapidly (Rabbit_Hop) and performs fast,
    ///      low-damage melee bites/swipes (Rabbit_Quick_Attack).
    /// </summary>
    [RequireComponent(typeof(BoarHealthAndXP))]
    public class WildRabbitEnemy : MonoBehaviour
    {
        public enum RabbitState
        {
            Hidden,
            Ambushing,
            Combat,
            Returning
        }

        [Header("Level & Identity")]
        [Range(1, 20)] public int monsterLevel = 1;
        public float hudVisibleDistance = 24f;
        public float nameplateHeight = 1.05f;

        [Header("Stealth & Ambush")]
        public float ambushTriggerRange = 9.5f;
        public float ambushTelegraphDelay = 0.08f;
        public float ambushJumpDuration = 0.38f;
        public float ambushArcHeight = 1.45f;
        public float ambushHitRadius = 2.0f;
        public float ambushDamageMultiplier = 1.65f;
        [Range(0.04f, 0.40f)] public float hiddenAlpha = 0.13f;
        public float hiddenSinkOffset = 0.0f;

        [Header("Post-Ambush Rapid Combat")]
        public float hopSpeed = 6.2f;
        public float aggroRange = 18f;
        public float leashRange = 28f;
        public float meleeAttackRange = 1.85f;
        public float attackDamage = 3.0f;
        public float quickAttackCooldown = 0.72f;
        public bool snapToWorldHeightField = true;

        private BoarHealthAndXP _health;
        private Animator _animator;
        private Transform _player;
        private Camera _cam;
        private Vector3 _spawnPos;

        private RabbitState _state = RabbitState.Hidden;
        private bool _hasAmbushed;
        private bool _spawnedInSafeZone;
        private float _attackCooldown;
        private bool _isExecutingAttack;
        private Coroutine _activeRoutine;

        // Stealth material swapping
        private Renderer[] _renderers;
        private Material[][] _revealedMaterials;
        private Material[][] _stealthMaterials;
        private bool _isStealthVisualActive;

        // Overhead HUD
        private GameObject _hudRoot;
        private Image _hpFill;
        private Text _levelTitleLabel;
        private static Sprite _solidWhiteSprite;
        private static Font _cachedHudFont;

        private static readonly int HashIsHiding = Animator.StringToHash("IsHiding");
        private static readonly int HashIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int HashAmbushJump = Animator.StringToHash("AmbushJump");
        private static readonly int HashQuickAttack = Animator.StringToHash("QuickAttack");

        private void Awake()
        {
            _health = GetComponent<BoarHealthAndXP>();
            _animator = GetComponentInChildren<Animator>();
            PrepareStealthMaterials();
            BuildOverheadHealthBar();
        }

        private void Start()
        {
            _spawnPos = transform.position;
            _cam = Camera.main;
            RefreshPlayerRef();

            if (snapToWorldHeightField) SnapToTerrain(out _);
            _spawnPos = transform.position;
            _spawnedInSafeZone = WorldHeightField.IsInSpawnSafeZoneOrBridge(_spawnPos);

            EnterHiddenState();
        }

        private void RefreshPlayerRef()
        {
            if (_player != null) return;
            if (HunterController.Instance != null)
            {
                _player = HunterController.Instance.transform;
                return;
            }
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }

        private void OnDisable()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            _isExecutingAttack = false;
            if (_state == RabbitState.Ambushing)
                _state = _hasAmbushed ? RabbitState.Combat : RabbitState.Hidden;
            SetAnimState(isHiding: _state == RabbitState.Hidden, isWalking: false);
        }

        private void OnDestroy()
        {
            if (_stealthMaterials == null) return;
            foreach (var arr in _stealthMaterials)
            {
                if (arr == null) continue;
                foreach (var m in arr)
                {
                    if (m != null) Destroy(m);
                }
            }
        }

        public void ConfigureLevel(int level, string customTitle = null)
        {
            var cfg = GameBalanceConfig.Instance;
            monsterLevel = Mathf.Clamp(level, 1, cfg.maxPlayerLevel);
            float tScale = Mathf.Clamp01((monsterLevel - 1f) / 12f);

            float scaleMul = Mathf.Lerp(0.95f, 1.18f, tScale);
            transform.localScale = Vector3.one * scaleMul;

            float scaledHp = cfg.GetEnemyMaxHp(monsterLevel, EnemyRankCategory.Swarm);
            float scaledDmg = cfg.GetEnemyBaseDamage(monsterLevel, EnemyRankCategory.Swarm, isHeavyAttack: false);
            float ambushDmg = cfg.GetEnemyBaseDamage(monsterLevel, EnemyRankCategory.Swarm, isHeavyAttack: true);
            float scaledArmor = cfg.GetEnemyArmor(monsterLevel, EnemyRankCategory.Swarm);
            int scaledXp = cfg.GetEnemyXpReward(monsterLevel, EnemyRankCategory.Swarm);
            long scaledEssence = cfg.GetEnemyEssenceReward(monsterLevel, EnemyRankCategory.Swarm);

            ambushDamageMultiplier = scaledDmg > 0.1f ? (ambushDmg / scaledDmg) : 1.55f;

            if (_health == null) _health = GetComponent<BoarHealthAndXP>();
            _health.boarDisplayName = !string.IsNullOrEmpty(customTitle) ? customTitle : GetDefaultTitleForLevel(monsterLevel);
            _health.rankLabel = monsterLevel >= 6 ? $"[LV.{monsterLevel} · D-RANK AMBUSH]" : $"[LV.{monsterLevel} · E-RANK AMBUSH]";
            _health.enemyLevel = monsterLevel;
            _health.enemyArmor = scaledArmor;
            _health.rankCategory = EnemyRankCategory.Swarm;
            _health.maxHealth = scaledHp;
            _health.currentHealth = scaledHp;
            _health.totalXpReward = scaledXp;
            _health.essenceReward = scaledEssence;

            attackDamage = scaledDmg;
            hopSpeed = 5.9f * cfg.GetEnemyMoveSpeedMultiplier(monsterLevel);
            quickAttackCooldown = 0.85f * cfg.GetEnemyAttackCooldownMultiplier(monsterLevel, EnemyRankCategory.Swarm);
            RefreshOverheadLabelText();
        }

        private static string GetDefaultTitleForLevel(int lvl)
        {
            switch (lvl)
            {
                case 1: return "Wild Storm Rabbit";
                case 2: return "Thornbush Hare";
                case 3: return "Shadowgrass Ambush Hare";
                case 4: return "Razorclaw Hare";
                default: return "Feral Tempest Hare";
            }
        }

        private void PrepareStealthMaterials()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _revealedMaterials = new Material[_renderers.Length][];
            _stealthMaterials = new Material[_renderers.Length][];

            for (int r = 0; r < _renderers.Length; r++)
            {
                Renderer rend = _renderers[r];
                Material[] orig = rend.sharedMaterials;
                _revealedMaterials[r] = orig;
                _stealthMaterials[r] = new Material[orig.Length];

                for (int m = 0; m < orig.Length; m++)
                {
                    Material src = orig[m];
                    if (src == null) continue;

                    Material camo = new Material(src);
                    // Switch URP Lit to Transparent low-alpha grass-camo ghost so it barely shows
                    if (camo.HasProperty("_Surface")) camo.SetFloat("_Surface", 1f);
                    if (camo.HasProperty("_Blend")) camo.SetFloat("_Blend", 0f);
                    if (camo.HasProperty("_SrcBlend")) camo.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    if (camo.HasProperty("_DstBlend")) camo.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    if (camo.HasProperty("_ZWrite")) camo.SetFloat("_ZWrite", 0f);
                    camo.renderQueue = (int)RenderQueue.Transparent;
                    camo.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

                    Color baseCol = camo.HasProperty("_BaseColor") ? camo.GetColor("_BaseColor") : Color.gray;
                    Color grassTint = Color.Lerp(baseCol, new Color(0.20f, 0.24f, 0.14f, 1f), 0.65f);
                    grassTint.a = hiddenAlpha;
                    if (camo.HasProperty("_BaseColor")) camo.SetColor("_BaseColor", grassTint);
                    if (camo.HasProperty("_Color")) camo.SetColor("_Color", grassTint);

                    // Suppress eye glow while hiding so glowing eyes don't give away position
                    camo.DisableKeyword("_EMISSION");
                    if (camo.HasProperty("_EmissionColor")) camo.SetColor("_EmissionColor", Color.black);

                    _stealthMaterials[r][m] = camo;
                }
            }
        }

        private void ApplyStealthVisuals(bool hidden)
        {
            _isStealthVisualActive = hidden;
            if (_renderers == null) return;

            for (int r = 0; r < _renderers.Length; r++)
            {
                if (_renderers[r] == null) continue;
                _renderers[r].sharedMaterials = hidden ? _stealthMaterials[r] : _revealedMaterials[r];
                _renderers[r].shadowCastingMode = hidden ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }

            if (_hudRoot != null)
                _hudRoot.SetActive(!hidden);
        }

        private void EnterHiddenState()
        {
            _state = RabbitState.Hidden;
            _hasAmbushed = false;
            _isExecutingAttack = false;
            ApplyStealthVisuals(true);
            SetAnimState(isHiding: true, isWalking: false);
            if (snapToWorldHeightField) SnapToTerrain(out _, hiddenSinkOffset);
        }

        private void RevealFromStealth()
        {
            if (!_isStealthVisualActive) return;
            ApplyStealthVisuals(false);
            SetAnimState(isHiding: false, isWalking: false);
            if (snapToWorldHeightField) SnapToTerrain(out _, 0f);
            CombatVFX.SpawnSandDustCloud(transform.position, 0.65f);
        }

        private void Update()
        {
            if (_health == null) return;

            if (_health.IsDead)
            {
                if (_isStealthVisualActive) ApplyStealthVisuals(false);
                if (_hudRoot != null && _hudRoot.activeSelf) _hudRoot.SetActive(false);
                return;
            }

            // If player damaged a hidden rabbit (e.g. AoE/bow), reveal immediately!
            if (_state == RabbitState.Hidden && _health.currentHealth < _health.maxHealth)
            {
                RevealFromStealth();
                _hasAmbushed = true;
                _state = RabbitState.Combat;
            }

            if (_cam == null) _cam = Camera.main;
            if (_player == null) RefreshPlayerRef();

            if (!_isStealthVisualActive)
                UpdateOverheadBar();

            if (_player == null) return;
            if (_attackCooldown > 0f) _attackCooldown -= Time.deltaTime;

            bool isProvoked = _health.IsProvoked(14f);
            float effectiveLeash = isProvoked ? Mathf.Max(leashRange + 26f, 58f) : leashRange;

            bool playerInSafeZone = !_spawnedInSafeZone && WorldHeightField.IsInSpawnSafeZoneOrBridge(_player.position);
            float homeDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_spawnPos.x, _spawnPos.z));

            if (_state == RabbitState.Combat && (playerInSafeZone || homeDist > effectiveLeash))
            {
                StartLeashReturn();
                return;
            }

            if (_state == RabbitState.Returning)
            {
                float dToPlayer = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(_player.position.x, _player.position.z));
                if (!playerInSafeZone && (dToPlayer <= aggroRange || isProvoked) && homeDist <= effectiveLeash - 2.0f)
                {
                    _state = RabbitState.Combat;
                    _hasAmbushed = true;
                }
                else
                {
                    UpdateLeashReturn();
                    return;
                }
            }

            if (_state == RabbitState.Ambushing || _isExecutingAttack)
                return;

            float xzDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_player.position.x, _player.position.z));

            if (_state == RabbitState.Hidden)
            {
                if (!playerInSafeZone && isProvoked)
                {
                    RevealFromStealth();
                    _hasAmbushed = true;
                    _state = RabbitState.Combat;
                }
                else if (!playerInSafeZone && xzDist <= ambushTriggerRange)
                {
                    _activeRoutine = StartCoroutine(PerformAmbushJumpRoutine());
                    return;
                }
                else
                {
                    return;
                }
            }

            // Combat state: fast hop chase + rapid low-damage attacks
            if (!playerInSafeZone && (xzDist <= aggroRange || isProvoked))
            {
                Vector3 toPlayer = _player.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(toPlayer.normalized),
                        13f * Time.deltaTime);
                }

                if (xzDist > meleeAttackRange)
                {
                    SetAnimState(isHiding: false, isWalking: true);
                    transform.position += toPlayer.normalized * (hopSpeed * Time.deltaTime);
                    if (snapToWorldHeightField) SnapToTerrain(out _);
                }
                else
                {
                    SetAnimState(isHiding: false, isWalking: false);
                    if (_attackCooldown <= 0f)
                    {
                        _activeRoutine = StartCoroutine(PerformQuickAttackRoutine());
                    }
                }
            }
            else if (_hasAmbushed)
            {
                StartLeashReturn();
            }
        }

        private IEnumerator PerformAmbushJumpRoutine()
        {
            _state = RabbitState.Ambushing;
            _hasAmbushed = true;
            _isExecutingAttack = true;

            RevealFromStealth();

            Vector3 startPos = transform.position;
            Vector3 targetPos = _player != null ? _player.position : (startPos + transform.forward * 4f);
            Vector3 dir = targetPos - startPos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(dir.normalized);

            FloatingTextManager.SpawnText(transform.position + Vector3.up * 1.05f, "!", new Color(1f, 0.48f, 0.14f), 26);
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.08f);

            // Brief coiled spring telegraph so fast players can hit Dash
            float t = 0f;
            while (t < ambushTelegraphDelay)
            {
                if (_health.IsDead) { _isExecutingAttack = false; yield break; }
                t += Time.deltaTime;
                yield return null;
            }

            if (_animator != null)
                _animator.SetTrigger(HashAmbushJump);

            // Re-sample player position right at liftoff, land cleanly in front of them
            if (_player != null)
            {
                Vector3 toP = _player.position - startPos;
                toP.y = 0f;
                if (toP.sqrMagnitude > 0.05f)
                {
                    transform.rotation = Quaternion.LookRotation(toP.normalized);
                    float stopShort = Mathf.Min(0.95f, toP.magnitude * 0.35f);
                    targetPos = _player.position - toP.normalized * stopShort;
                }
            }
            targetPos.y = WorldHeightField.GetHeight(targetPos.x, targetPos.z);

            float jumpT = 0f;
            bool hitResolved = false;
            while (jumpT < ambushJumpDuration)
            {
                if (_health.IsDead) { _isExecutingAttack = false; yield break; }
                jumpT += Time.deltaTime;
                float u = Mathf.Clamp01(jumpT / ambushJumpDuration);

                Vector3 pos = Vector3.Lerp(startPos, targetPos, u);
                float arc = 4f * u * (1f - u) * ambushArcHeight;
                float groundY = WorldHeightField.GetHeight(pos.x, pos.z);
                pos.y = Mathf.Max(groundY, Mathf.Lerp(startPos.y, targetPos.y, u) + arc);
                transform.position = pos;

                if (!hitResolved && u >= 0.72f && _player != null)
                {
                    hitResolved = true;
                    ResolveAmbushImpact();
                }

                yield return null;
            }

            if (!hitResolved && _player != null)
                ResolveAmbushImpact();

            if (snapToWorldHeightField) SnapToTerrain(out _);
            CombatVFX.SpawnSandDustCloud(transform.position, 0.55f);

            _attackCooldown = 0.45f;
            _isExecutingAttack = false;
            _state = RabbitState.Combat;
            _activeRoutine = null;
        }

        private void ResolveAmbushImpact()
        {
            if (_player == null) return;
            float xzDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_player.position.x, _player.position.z));
            if (xzDist > ambushHitRadius) return;

            var hc = HunterController.Instance;
            if (hc != null && hc.IsDashing)
            {
                FloatingTextManager.SpawnText(_player.position + Vector3.up * 2.1f, "DODGE!", new Color(0.38f, 0.95f, 1f), 24);
                return;
            }

            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.TakeDamage(attackDamage * ambushDamageMultiplier, monsterLevel);
                CombatVFX.SpawnHitSparks(_player.position + Vector3.up * 0.95f, new Color(1f, 0.50f, 0.20f), 7);
            }
        }

        private IEnumerator PerformQuickAttackRoutine()
        {
            _isExecutingAttack = true;
            _attackCooldown = quickAttackCooldown;
            SetAnimState(isHiding: false, isWalking: false);

            if (_animator != null)
                _animator.SetTrigger(HashQuickAttack);

            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("swing", 0.04f);

            float windup = 0.11f;
            float t = 0f;
            while (t < windup)
            {
                if (_health.IsDead) { _isExecutingAttack = false; yield break; }
                t += Time.deltaTime;
                if (_player != null)
                {
                    Vector3 d = _player.position - transform.position;
                    d.y = 0f;
                    if (d.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 16f * Time.deltaTime);
                }
                yield return null;
            }

            bool dealt = false;
            float snapDur = 0.15f;
            t = 0f;
            while (t < snapDur)
            {
                if (_health.IsDead) { _isExecutingAttack = false; yield break; }
                t += Time.deltaTime;
                float curXz = _player != null
                    ? Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(_player.position.x, _player.position.z))
                    : 999f;
                if (curXz > 1.05f)
                {
                    transform.position += transform.forward * (hopSpeed * 0.75f * Time.deltaTime);
                    if (snapToWorldHeightField) SnapToTerrain(out _);
                }

                float xzHitDist = _player != null
                    ? Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(_player.position.x, _player.position.z))
                    : 999f;
                if (!dealt && _player != null && xzHitDist <= meleeAttackRange + 0.35f)
                {
                    dealt = true;
                    var hc = HunterController.Instance;
                    if (hc != null && hc.IsDashing)
                    {
                        FloatingTextManager.SpawnText(_player.position + Vector3.up * 2.0f, "DODGE!", new Color(0.38f, 0.95f, 1f), 22);
                    }
                    else if (HunterStats.Instance != null)
                    {
                        HunterStats.Instance.TakeDamage(attackDamage, monsterLevel);
                    }
                }
                yield return null;
            }

            _isExecutingAttack = false;
            _activeRoutine = null;
        }

        private void StartLeashReturn()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            _isExecutingAttack = false;
            _state = RabbitState.Returning;
            SetAnimState(isHiding: false, isWalking: true);
        }

        private void UpdateLeashReturn()
        {
            Vector3 toHome = _spawnPos - transform.position;
            toHome.y = 0f;
            if (toHome.magnitude <= 1.0f)
            {
                _health.ResetHealthToFull();
                EnterHiddenState();
                return;
            }

            SetAnimState(isHiding: false, isWalking: true);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toHome.normalized), 8f * Time.deltaTime);
            transform.position += toHome.normalized * (hopSpeed * 1.15f * Time.deltaTime);
            if (snapToWorldHeightField) SnapToTerrain(out _);
        }

        private void SetAnimState(bool isHiding, bool isWalking)
        {
            if (_animator == null) return;
            _animator.SetBool(HashIsHiding, isHiding);
            _animator.SetBool(HashIsWalking, isWalking);
        }

        private bool SnapToTerrain(out bool hitBarrier, float extraYOffset = 0f)
        {
            Vector3 clamped = WorldHeightField.ClampEnemyPosition(transform.position, _spawnPos, out hitBarrier);
            clamped.y = WorldHeightField.GetHeight(clamped.x, clamped.z) + extraYOffset;
            transform.position = clamped;
            return hitBarrier;
        }

        private void BuildOverheadHealthBar()
        {
            if (_solidWhiteSprite == null)
            {
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                tex.Apply();
                _solidWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            }
            if (_cachedHudFont == null)
            {
                _cachedHudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_cachedHudFont == null)
                    _cachedHudFont = Font.CreateDynamicFontFromOSFont("Arial", 16);
            }

            _hudRoot = new GameObject("RabbitOverheadBar");
            _hudRoot.transform.SetParent(transform, false);
            _hudRoot.transform.localPosition = Vector3.up * nameplateHeight;

            Canvas canvas = _hudRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform cr = _hudRoot.GetComponent<RectTransform>();
            cr.sizeDelta = new Vector2(180f, 34f);
            _hudRoot.transform.localScale = Vector3.one * 0.0085f;

            var bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(_hudRoot.transform, false);
            Image bg = bgGo.AddComponent<Image>();
            bg.sprite = _solidWhiteSprite;
            bg.color = new Color(0.05f, 0.06f, 0.09f, 0.85f);
            RectTransform bgR = bg.rectTransform;
            bgR.anchorMin = new Vector2(0.08f, 0.06f);
            bgR.anchorMax = new Vector2(0.92f, 0.36f);
            bgR.offsetMin = Vector2.zero;
            bgR.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(bgGo.transform, false);
            _hpFill = fillGo.AddComponent<Image>();
            _hpFill.sprite = _solidWhiteSprite;
            _hpFill.type = Image.Type.Filled;
            _hpFill.fillMethod = Image.FillMethod.Horizontal;
            _hpFill.color = new Color(0.96f, 0.52f, 0.18f, 1f);
            RectTransform fillR = _hpFill.rectTransform;
            fillR.anchorMin = new Vector2(0.02f, 0.12f);
            fillR.anchorMax = new Vector2(0.98f, 0.88f);
            fillR.offsetMin = Vector2.zero;
            fillR.offsetMax = Vector2.zero;

            var lblGo = new GameObject("Title");
            lblGo.transform.SetParent(_hudRoot.transform, false);
            _levelTitleLabel = lblGo.AddComponent<Text>();
            _levelTitleLabel.font = _cachedHudFont;
            _levelTitleLabel.fontSize = 18;
            _levelTitleLabel.fontStyle = FontStyle.Bold;
            _levelTitleLabel.alignment = TextAnchor.MiddleCenter;
            _levelTitleLabel.color = new Color(1f, 0.88f, 0.68f, 1f);
            RectTransform lblR = _levelTitleLabel.rectTransform;
            lblR.anchorMin = new Vector2(0f, 0.40f);
            lblR.anchorMax = new Vector2(1f, 1f);
            lblR.offsetMin = Vector2.zero;
            lblR.offsetMax = Vector2.zero;

            RefreshOverheadLabelText();
        }

        private void RefreshOverheadLabelText()
        {
            if (_levelTitleLabel == null) return;
            string rName = _health != null && !string.IsNullOrEmpty(_health.boarDisplayName)
                ? _health.boarDisplayName
                : "Wild Storm Rabbit";
            _levelTitleLabel.text = $"Lv. {monsterLevel}  ·  {rName}";
        }

        private void UpdateOverheadBar()
        {
            if (_hudRoot == null || _health == null) return;

            bool show = _player != null && Vector3.Distance(transform.position, _player.position) <= hudVisibleDistance;
            if (_hudRoot.activeSelf != show) _hudRoot.SetActive(show);
            if (!show) return;

            if (_cam != null)
                _hudRoot.transform.rotation = _cam.transform.rotation;

            if (_hpFill != null)
                _hpFill.fillAmount = Mathf.Clamp01(_health.currentHealth / Mathf.Max(1f, _health.maxHealth));
        }
    }
}
