using System.Collections;
using SoloLeveling.Audio;
using SoloLeveling.Combat;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace SoloLeveling.World
{
    /// <summary>
    /// Power 2 (Unlocked at <= 50% HP): The Cabin Witch's Sentient Flying Hat ("Pălăria Blestemată").
    ///   - Flies autonomously around the battlefield, attacking the player with Razor-Brim Buzzsaw Spins
    ///     (Hat_Spin_Attack) and Aerial Fang Swoops (Hat_Swoop_Bite).
    ///   - Implements IDamageable and shares 100% of its health pool with WitchMiniBossEnemy!
    ///     Hitting EITHER the Flying Hat OR the Witch damages their shared HP bar & triggers soul-tether feedback.
    /// </summary>
    public class WitchFlyingHatMinion : MonoBehaviour, IDamageable
    {
        [Header("Aerial Combat Settings")]
        public float hoverHeight = 1.65f;
        public float orbitRadius = 3.8f;
        public float flySpeed = 7.4f;
        public float spinDashSpeed = 14.5f;
        public float contactDamage = 11f;
        public float attackInterval = 3.4f;

        private WitchMiniBossEnemy _ownerWitch;
        private Animator _animator;
        private Transform _player;
        private Camera _cam;
        private GameObject _stage3TornMesh;
        private SphereCollider _hitCollider;
        private LineRenderer _soulTether;
        private TrailRenderer _razorTrail;

        private bool _isAttacking;
        private bool _isDead;
        private float _orbitAngle;
        private float _attackTimer = 1.35f;
        private float _soulPulseTimer;
        private Coroutine _activeRoutine;

        private GameObject _miniHudRoot;
        private Image _sharedHpFill;
        private static Sprite _whiteSprite;
        private static Font _hudFont;
        private static Material _tetherMat;

        private static readonly int HashIsSpinning = Animator.StringToHash("IsSpinning");
        private static readonly int HashSwoopBite = Animator.StringToHash("SwoopBite");
        private static readonly int HashTakeHit = Animator.StringToHash("TakeHit");
        private static readonly int HashDeath = Animator.StringToHash("Death");

        public bool IsDead => _isDead;
        public BoarHealthAndXP SharedHealth => _ownerWitch != null ? _ownerWitch.GetComponent<BoarHealthAndXP>() : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _whiteSprite = null;
            _hudFont = null;
            _tetherMat = null;
        }

        public void Initialize(WitchMiniBossEnemy ownerWitch, Transform player, float baseDamage)
        {
            _ownerWitch = ownerWitch;
            _player = player;
            contactDamage = baseDamage;
            _cam = Camera.main;
            _orbitAngle = Random.Range(0f, Mathf.PI * 2f);

            _animator = GetComponentInChildren<Animator>();
            _stage3TornMesh = FindChildExact(transform, "FlyingHat_Stage3_Torn");
            if (_stage3TornMesh != null) _stage3TornMesh.SetActive(false);

            _hitCollider = GetComponent<SphereCollider>();
            if (_hitCollider == null) _hitCollider = gameObject.AddComponent<SphereCollider>();
            _hitCollider.center = new Vector3(0f, 0.22f, 0f);
            _hitCollider.radius = 0.62f;

            SetupSoulTetherAndTrail();
            BuildSharedHpBadge();

            // Dramatic initial upward pop when hurled off the Witch's head!
            _activeRoutine = StartCoroutine(InitialLaunchPopRoutine());
        }

        private IEnumerator InitialLaunchPopRoutine()
        {
            _isAttacking = true;
            if (_animator != null) _animator.SetBool(HashIsSpinning, true);

            Vector3 start = transform.position;
            Vector3 apex = start + Vector3.up * 1.45f + transform.forward * 1.6f;
            float dur = 0.42f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                transform.position = Vector3.Lerp(start, apex, 1f - (1f - u) * (1f - u));
                yield return null;
            }

            if (_animator != null) _animator.SetBool(HashIsSpinning, false);
            _isAttacking = false;
            _activeRoutine = null;
        }

        /// <summary>
        /// SHARED HEALTH IMPLEMENTATION:
        /// Any player hit on the Flying Hat forwards directly to the Witch's shared health pool!
        /// </summary>
        public void TakeHit(float damage, bool isCrit, Vector3 hitPoint, WeaponType weapon)
        {
            if (_isDead || _ownerWitch == null || _ownerWitch.IsDead) return;

            _soulPulseTimer = 0.42f;
            if (_animator != null && !_isAttacking)
                _animator.SetTrigger(HashTakeHit);

            Color linkCol = new Color(0.20f, 1.0f, 0.46f);
            CombatVFX.SpawnHitSparks(hitPoint, linkCol, isCrit ? 12 : 7);

            _ownerWitch.ReceiveSharedHatHit(damage, isCrit, hitPoint, weapon);
        }

        public void SetEnragedStage3(bool stage3Active)
        {
            if (_stage3TornMesh != null)
                _stage3TornMesh.SetActive(stage3Active);

            if (stage3Active)
            {
                flySpeed = 8.8f;
                spinDashSpeed = 16.8f;
                attackInterval = 2.55f;
            }
        }

        public void CommandImmediateBuzzsawAttack()
        {
            if (_isDead || _isAttacking || !gameObject.activeInHierarchy) return;
            if (_activeRoutine != null) StopCoroutine(_activeRoutine);
            _activeRoutine = StartCoroutine(PerformBuzzsawDashRoutine(empowered: true));
        }

        public void TriggerSharedDeath()
        {
            if (_isDead) return;
            _isDead = true;

            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }

            if (_hitCollider != null) _hitCollider.enabled = false;
            if (_soulTether != null) _soulTether.enabled = false;
            if (_miniHudRoot != null) _miniHudRoot.SetActive(false);

            if (_animator != null)
            {
                _animator.SetBool(HashIsSpinning, false);
                _animator.SetTrigger(HashDeath);
            }

            CombatVFX.SpawnHitSparks(transform.position + Vector3.up * 0.2f, new Color(0.20f, 1.0f, 0.45f), 16);
            StartCoroutine(FallAndDissolveRoutine());
        }

        private IEnumerator FallAndDissolveRoutine()
        {
            float groundY = WorldHeightField.GetHeight(transform.position.x, transform.position.z);
            float t = 0f;
            Vector3 start = transform.position;
            Vector3 end = new Vector3(start.x, groundY + 0.08f, start.z);
            while (t < 0.65f)
            {
                t += Time.deltaTime;
                transform.position = Vector3.Lerp(start, end, Mathf.Clamp01(t / 0.65f));
                yield return null;
            }

            yield return new WaitForSeconds(1.1f);
            Destroy(gameObject);
        }

        private void Update()
        {
            if (_isDead) return;

            if (_ownerWitch == null || _ownerWitch.IsDead)
            {
                TriggerSharedDeath();
                return;
            }

            if (_cam == null) _cam = Camera.main;
            if (_player == null && HunterController.Instance != null)
                _player = HunterController.Instance.transform;

            UpdateSoulTetherVisual();
            UpdateSharedBadge();

            if (_player == null || _isAttacking) return;

            float dt = Time.deltaTime;
            _orbitAngle += dt * 1.65f;

            // Hover dynamically around the player while keeping line-of-link near the Witch
            Vector3 anchor = Vector3.Lerp(_player.position, _ownerWitch.transform.position, 0.22f);
            Vector3 desiredXZ = anchor + new Vector3(Mathf.Cos(_orbitAngle) * orbitRadius, 0f, Mathf.Sin(_orbitAngle) * orbitRadius);
            float terrainY = WorldHeightField.GetHeight(desiredXZ.x, desiredXZ.z);
            float bob = Mathf.Sin(Time.time * 4.2f) * 0.22f;
            Vector3 desiredPos = new Vector3(desiredXZ.x, Mathf.Max(terrainY + hoverHeight, _player.position.y + 1.35f) + bob, desiredXZ.z);

            transform.position = Vector3.MoveTowards(transform.position, desiredPos, flySpeed * dt);

            Vector3 look = (_player.position + Vector3.up * 1.15f) - transform.position;
            look.y *= 0.25f;
            if (look.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), 8.5f * dt);
            }

            _attackTimer -= dt;
            if (_attackTimer <= 0f)
            {
                _attackTimer = attackInterval;
                bool useSpin = Random.value < 0.62f;
                _activeRoutine = StartCoroutine(useSpin ? PerformBuzzsawDashRoutine(empowered: false) : PerformFangSwoopRoutine());
            }
        }

        private IEnumerator PerformBuzzsawDashRoutine(bool empowered)
        {
            _isAttacking = true;
            if (_animator != null) _animator.SetBool(HashIsSpinning, true);
            if (_razorTrail != null) _razorTrail.emitting = true;

            Color emerald = new Color(0.18f, 1.0f, 0.42f);
            CombatVFX.SpawnHitSparks(transform.position, emerald, 8);

            // Brief windup hover tilt before slicing through the player!
            float windup = empowered ? 0.28f : 0.38f;
            float t = 0f;
            Vector3 targetPoint = _player != null ? _player.position + Vector3.up * 1.05f : transform.position + transform.forward * 5f;
            while (t < windup)
            {
                if (_isDead) yield break;
                t += Time.deltaTime;
                transform.position += Vector3.up * (0.85f * Time.deltaTime);
                if (_player != null)
                    targetPoint = _player.position + Vector3.up * 1.05f;
                yield return null;
            }

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("swing", 0.09f);

            Vector3 dashDir = (targetPoint - transform.position);
            if (dashDir.sqrMagnitude < 0.01f) dashDir = transform.forward;
            dashDir.Normalize();

            Vector3 dashEnd = targetPoint + dashDir * 2.8f;
            float minEndY = WorldHeightField.GetHeight(dashEnd.x, dashEnd.z) + 1.05f;
            if (dashEnd.y < minEndY) dashEnd.y = minEndY;

            bool dealtHit = false;
            float dashTime = 0f;
            float maxDashTime = 0.62f;
            float spd = empowered ? spinDashSpeed * 1.18f : spinDashSpeed;

            while (dashTime < maxDashTime && Vector3.Distance(transform.position, dashEnd) > 0.25f)
            {
                if (_isDead) yield break;
                dashTime += Time.deltaTime;
                transform.position = Vector3.MoveTowards(transform.position, dashEnd, spd * Time.deltaTime);

                if (!dealtHit && _player != null &&
                    Vector3.Distance(transform.position, _player.position + Vector3.up * 1.0f) <= 1.28f)
                {
                    dealtHit = true;
                    float dmg = empowered ? contactDamage * 1.2f : contactDamage;
                    int lvl = _ownerWitch != null ? _ownerWitch.resolvedWitchLevel : 5;
                    HunterStats.Instance?.TakeDamage(dmg, lvl, isBossHeavyAttack: empowered);
                    CombatVFX.SpawnHitSparks(transform.position, emerald, 12);
                }

                yield return null;
            }

            if (_razorTrail != null) _razorTrail.emitting = false;
            if (_animator != null) _animator.SetBool(HashIsSpinning, false);
            yield return new WaitForSeconds(0.22f);

            _isAttacking = false;
            _activeRoutine = null;
        }

        private IEnumerator PerformFangSwoopRoutine()
        {
            _isAttacking = true;
            if (_animator != null) _animator.SetTrigger(HashSwoopBite);

            // Rear back slightly then snap-swoop toward player
            float t = 0f;
            while (t < 0.28f)
            {
                if (_isDead) yield break;
                t += Time.deltaTime;
                transform.position += (-transform.forward * 1.8f + Vector3.up * 1.1f) * Time.deltaTime;
                yield return null;
            }

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play("swing", 0.07f);

            Vector3 snapTarget = _player != null ? _player.position + Vector3.up * 1.15f : transform.position + transform.forward * 3.5f;
            bool hitDone = false;
            float swoopT = 0f;
            while (swoopT < 0.34f)
            {
                if (_isDead) yield break;
                swoopT += Time.deltaTime;
                transform.position = Vector3.MoveTowards(transform.position, snapTarget, (spinDashSpeed * 0.92f) * Time.deltaTime);

                if (!hitDone && _player != null &&
                    Vector3.Distance(transform.position, _player.position + Vector3.up * 1.05f) <= 1.22f)
                {
                    hitDone = true;
                    int lvl = _ownerWitch != null ? _ownerWitch.resolvedWitchLevel : 5;
                    HunterStats.Instance?.TakeDamage(contactDamage, lvl);
                    CombatVFX.SpawnHitSparks(transform.position, new Color(0.58f, 0.22f, 1.0f), 10);
                }
                yield return null;
            }

            yield return new WaitForSeconds(0.26f);
            _isAttacking = false;
            _activeRoutine = null;
        }

        private void SetupSoulTetherAndTrail()
        {
            if (_tetherMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Particles/Standard Unlit")
                         ?? Shader.Find("Sprites/Default");
                _tetherMat = new Material(sh) { name = "WitchSharedSoulTether_Mat", hideFlags = HideFlags.DontUnloadUnusedAsset };
                if (_tetherMat.HasProperty("_BaseColor")) _tetherMat.SetColor("_BaseColor", Color.white);
            }

            // Soul-Link LineRenderer between Witch & Flying Hat visually communicates SHARED HP!
            var tetherGo = new GameObject("SharedHealth_SoulTether");
            tetherGo.transform.SetParent(transform, false);
            _soulTether = tetherGo.AddComponent<LineRenderer>();
            _soulTether.positionCount = 8;
            _soulTether.useWorldSpace = true;
            _soulTether.sharedMaterial = _tetherMat;
            _soulTether.textureMode = LineTextureMode.Stretch;
            _soulTether.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _soulTether.receiveShadows = false;

            // Razor brim whirlwind trail during spin attacks
            var trailGo = new GameObject("RazorBrimTrail");
            trailGo.transform.SetParent(transform, false);
            trailGo.transform.localPosition = new Vector3(0.38f, 0.08f, 0f);
            _razorTrail = trailGo.AddComponent<TrailRenderer>();
            _razorTrail.time = 0.24f;
            _razorTrail.startWidth = 0.18f;
            _razorTrail.endWidth = 0f;
            _razorTrail.sharedMaterial = _tetherMat;
            _razorTrail.startColor = new Color(0.22f, 1.0f, 0.45f, 0.85f);
            _razorTrail.endColor = new Color(0.58f, 0.20f, 1.0f, 0f);
            _razorTrail.emitting = false;
        }

        private void UpdateSoulTetherVisual()
        {
            if (_soulTether == null || _ownerWitch == null) return;

            if (_soulPulseTimer > 0f) _soulPulseTimer -= Time.deltaTime;
            bool pulsing = _soulPulseTimer > 0f;

            float width = pulsing ? 0.11f : 0.035f;
            _soulTether.startWidth = width;
            _soulTether.endWidth = width * 0.75f;

            Color cA = pulsing ? new Color(0.35f, 1.0f, 0.55f, 0.95f) : new Color(0.16f, 0.95f, 0.42f, 0.36f);
            Color cB = pulsing ? new Color(0.82f, 0.35f, 1.0f, 0.95f) : new Color(0.55f, 0.20f, 0.95f, 0.28f);
            _soulTether.startColor = cA;
            _soulTether.endColor = cB;

            Vector3 p0 = transform.position + Vector3.up * 0.12f;
            Vector3 p1 = _ownerWitch.transform.position + Vector3.up * 1.55f;
            int count = _soulTether.positionCount;
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1);
                Vector3 pos = Vector3.Lerp(p0, p1, u);
                float arc = Mathf.Sin(u * Mathf.PI) * (0.32f + Mathf.Sin(Time.time * 6.5f + u * 5f) * 0.08f);
                pos.y += arc;
                _soulTether.SetPosition(i, pos);
            }
        }

        private void BuildSharedHpBadge()
        {
            if (_whiteSprite == null)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                tex.Apply();
                _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            }
            if (_hudFont == null)
            {
                _hudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_hudFont == null) _hudFont = Font.CreateDynamicFontFromOSFont("Arial", 16);
            }

            _miniHudRoot = new GameObject("HatSharedHP_HUD");
            _miniHudRoot.transform.SetParent(transform, false);
            _miniHudRoot.transform.localPosition = new Vector3(0f, 0.88f, 0f);
            _miniHudRoot.transform.localScale = Vector3.one * 0.0085f;

            var canvas = _miniHudRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 17;
            _miniHudRoot.GetComponent<RectTransform>().sizeDelta = new Vector2(260f, 54f);

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(_miniHudRoot.transform, false);
            var lblRt = lblGo.AddComponent<RectTransform>();
            lblRt.anchoredPosition = new Vector2(0f, 15f);
            lblRt.sizeDelta = new Vector2(320f, 26f);
            var txt = lblGo.AddComponent<Text>();
            txt.font = _hudFont;
            txt.fontSize = 15;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.color = new Color(0.32f, 1.0f, 0.55f, 1f);
            txt.text = "Pălăria Vrăjitoarei [VIAȚĂ ÎMPĂRȚITĂ]";
            var ol = lblGo.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.92f);
            ol.effectDistance = new Vector2(1.2f, -1.2f);

            var bgGo = new GameObject("BarBG");
            bgGo.transform.SetParent(_miniHudRoot.transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchoredPosition = new Vector2(0f, -6f);
            bgRt.sizeDelta = new Vector2(180f, 11f);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = _whiteSprite;
            bgImg.color = new Color(0.05f, 0.07f, 0.06f, 0.88f);

            var fillGo = new GameObject("BarFill");
            fillGo.transform.SetParent(bgGo.transform, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(1.5f, 1.5f);
            fillRt.offsetMax = new Vector2(-1.5f, -1.5f);
            _sharedHpFill = fillGo.AddComponent<Image>();
            _sharedHpFill.sprite = _whiteSprite;
            _sharedHpFill.type = Image.Type.Filled;
            _sharedHpFill.fillMethod = Image.FillMethod.Horizontal;
            _sharedHpFill.color = new Color(0.18f, 0.95f, 0.44f, 1f);
        }

        private void UpdateSharedBadge()
        {
            if (_miniHudRoot == null || _ownerWitch == null || _cam == null) return;

            float dist = Vector3.Distance(_cam.transform.position, transform.position);
            bool show = dist <= 38f;
            if (_miniHudRoot.activeSelf != show) _miniHudRoot.SetActive(show);
            if (!show) return;

            Vector3 fwd = transform.position - _cam.transform.position;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.001f)
                _miniHudRoot.transform.rotation = Quaternion.LookRotation(fwd);

            if (_sharedHpFill != null)
                _sharedHpFill.fillAmount = _ownerWitch.SharedHealthRatio;
        }

        private static GameObject FindChildExact(Transform root, string exactName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == exactName)
                    return t.gameObject;
            }
            return null;
        }
    }
}
