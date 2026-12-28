using System.Collections;
using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Inventory;
using SoloLeveling.Player;
using SoloLeveling.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoloLeveling.UI
{
    public class SystemUI : MonoBehaviour
    {
        public static SystemUI Instance { get; private set; }

        private const float HiDpiScale = 0.3333333f;

        private Canvas _canvas;
        private Font _font;

        // Procedural Smooth Anti-Aliased UI Sprites (Eliminates boxy Roblox rectangles!)
        private Sprite _glassBarSprite;
        private Sprite _barTrackSprite;
        private Sprite _featherBannerSprite;
        private Sprite _filigreeModalSprite;
        private Sprite _softPillSprite;
        private Sprite _vitalsCardSprite;
        private Sprite _vitalBarTrackSprite;
        private Sprite _vitalBarFillSprite;
        private Sprite _levelBadgeSprite;

        // Top-Left High-Contrast Compact Player Vitals HUD
        private Text _levelBadgeLabel;
        private Image _rankPillBg;
        private Text _rankLevelLabel;
        private Text _hpNumericLabel;
        private Text _mpNumericLabel;
        private Text _xpNumericLabel;
        private GameObject _unspentPtsRoot;
        private Text _unspentPtsHint;
        private Image _hpGhostFill;
        private Image _hpFill;
        private Image _mpFill;
        private Image _xpFill;
        private float _displayedHpGhost = 1f;

        // Bottom-Left Whisper-Thin Skill Micro-Strip + Equipped Flasks [1] & [2]
        private RectTransform _microSkillStripRect;
        private RectTransform _quickPanelStripRect;
        private RectTransform _qMicroBarRect;
        private RectTransform _rMicroBarRect;
        private Image _qCooldownFill;
        private Image _rCooldownFill;
        private Text _qKeyLabel;
        private Text _rKeyLabel;
        private Image _hpFlaskHudIcon;
        private Image _mpFlaskHudIcon;
        private Text _hpFlaskChargeText;
        private Text _mpFlaskChargeText;

        // Upper-Center Sleek Target Enemy Bar (only when locked-on or fighting)
        private GameObject _enemyBarRoot;
        private Text _enemyNameLabel;
        private Text _enemyRankSubLabel;
        private Image _enemyHpGhostFill;
        private Image _enemyHpFill;
        private Image _enemyStaggerFill;
        private float _displayedEnemyGhost = 1f;

        // Subtle Zone Transition Whisper
        private CanvasGroup _zoneBannerGroup;
        private Text _zoneTitleText;
        private string _currentZoneName = "";
        private float _zoneFadeTimer;

        // Feathered Silk System Notification
        private GameObject _notificationBox;
        private CanvasGroup _notifCanvasGroup;
        private Text _notificationText;
        private readonly Queue<string> _notifQueue = new Queue<string>();
        private Coroutine _notifRoutine;

        // Lock-On Reticle Dot/Diamond & Bow Aim Reticle
        private RectTransform _lockReticleRect;
        private Image _centerDotImg;
        private GameObject _bowReticleRoot;
        private RectTransform[] _bowTicks = new RectTransform[4];
        private Image[] _bowTickImgs = new Image[4];

        // Subtle Interact Prompt & Mini-Game Counter
        private GameObject _interactRoot;
        private Text _interactPromptText;
        private GameObject _minigamePanel;
        private Text _minigameTitleText;
        private Text _minigameInfoText;

        // [TAB] Skill Tree, [I] PoE2 Inventory & [C] Refined Dark-Parchment Character & System Sheet
        private SkillTreeUI _skillTreeUI;
        private InventoryUI _inventoryUI;
        private WorldLootOverlay _worldLootOverlay;
        private GameObject _statusWindow;
        private GameObject _charSelectOverlay;
        private Text _statusHeaderText;
        private Text _statPointsText;
        private Text _strText, _dexText, _vitText, _arcText, _agiText, _perText, _intText;
        private Text _combatSummaryText;

        private bool _quest1Done, _quest2Done, _quest3Done;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            GenerateSmoothUISprites();
            BuildRefinedHUD();
        }

        private void Start()
        {
            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.OnStatsChanged += RefreshUI;
                HunterStats.Instance.OnLevelUp += HandleLevelUp;
                HunterStats.Instance.OnSystemMessage += EnqueueNotification;
                RefreshUI();
                EnqueueNotification("System Awakened  ·  Survive the arena waves, or sharpen your skills at the practice posts");
            }
            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.OnInventoryChanged += RefreshHudFlaskSlots;
                RefreshHudFlaskSlots();
            }

            if (_charSelectOverlay != null)
            {
                _charSelectOverlay.SetActive(true);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void OnDestroy()
        {
            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.OnStatsChanged -= RefreshUI;
                HunterStats.Instance.OnLevelUp -= HandleLevelUp;
                HunterStats.Instance.OnSystemMessage -= EnqueueNotification;
            }
            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.OnInventoryChanged -= RefreshHudFlaskSlots;
            }
        }

        private void Update()
        {
            if (IsCharacterSelectOpen)
            {
                if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                if (Keyboard.current != null)
                {
                    if (Keyboard.current.digit1Key.wasPressedThisFrame) ChooseClass(HeroClassType.Knight);
                    else if (Keyboard.current.digit2Key.wasPressedThisFrame) ChooseClass(HeroClassType.Archer);
                    else if (Keyboard.current.digit3Key.wasPressedThisFrame) ChooseClass(HeroClassType.Ninja);
                }
                return;
            }

            if (Keyboard.current != null)
            {
                if (Keyboard.current.iKey.wasPressedThisFrame)
                {
                    ToggleInventory();
                }
                else if (Keyboard.current.tabKey.wasPressedThisFrame)
                {
                    ToggleSkillTree();
                }
                else if (Keyboard.current.cKey.wasPressedThisFrame)
                {
                    ToggleStatusWindow();
                }
                else if (Keyboard.current.escapeKey.wasPressedThisFrame && IsStatusOpen)
                {
                    CloseAllModals();
                }
                else if (!IsBlockingCameraRotation)
                {
                    if (Keyboard.current.digit1Key.wasPressedThisFrame)
                    {
                        InventoryManager.Instance?.TryDrinkEquippedFlask(EquipmentSlot.HealthFlask);
                    }
                    else if (Keyboard.current.digit2Key.wasPressedThisFrame)
                    {
                        InventoryManager.Instance?.TryDrinkEquippedFlask(EquipmentSlot.ManaFlask);
                    }
                }
            }
            CheckQuestMilestones();
            UpdateRealtimeHUD();
        }

        public bool IsSkillTreeOpen => _skillTreeUI != null && _skillTreeUI.IsOpen;
        public bool IsInventoryOpen => _inventoryUI != null && _inventoryUI.IsOpen;
        public bool IsStatusSheetOpen => _statusWindow != null && _statusWindow.activeSelf;
        public bool IsBlockingCameraRotation => IsSkillTreeOpen || IsStatusSheetOpen;
        public bool IsStatusOpen => IsSkillTreeOpen || IsStatusSheetOpen || IsInventoryOpen;
        public bool IsCharacterSelectOpen => _charSelectOverlay != null && _charSelectOverlay.activeSelf;

        public void ToggleInventory()
        {
            if (_inventoryUI == null) return;
            bool next = !_inventoryUI.IsOpen;
            if (next)
            {
                if (_skillTreeUI != null && _skillTreeUI.IsOpen) _skillTreeUI.SetOpen(false);
                if (_statusWindow != null && _statusWindow.activeSelf) _statusWindow.SetActive(false);
            }
            _inventoryUI.SetOpen(next);
            SyncModalCursor();
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.03f);
            RefreshUI();
        }

        public void ToggleSkillTree()
        {
            if (_skillTreeUI == null) return;
            bool next = !_skillTreeUI.IsOpen;
            if (next)
            {
                if (_statusWindow != null && _statusWindow.activeSelf) _statusWindow.SetActive(false);
                if (_inventoryUI != null && _inventoryUI.IsOpen) _inventoryUI.SetOpen(false);
            }
            _skillTreeUI.SetOpen(next);
            SyncModalCursor();
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.02f);
            RefreshUI();
        }

        public void ToggleStatusWindow()
        {
            if (_statusWindow == null) return;
            bool next = !_statusWindow.activeSelf;
            if (next)
            {
                if (_skillTreeUI != null && _skillTreeUI.IsOpen) _skillTreeUI.SetOpen(false);
                if (_inventoryUI != null && _inventoryUI.IsOpen) _inventoryUI.SetOpen(false);
            }
            _statusWindow.SetActive(next);
            SyncModalCursor();
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.02f);
            RefreshUI();
        }

        private void CloseAllModals()
        {
            if (_skillTreeUI != null && _skillTreeUI.IsOpen) _skillTreeUI.SetOpen(false);
            if (_statusWindow != null && _statusWindow.activeSelf) _statusWindow.SetActive(false);
            if (_inventoryUI != null && _inventoryUI.IsOpen) _inventoryUI.SetOpen(false);
            SyncModalCursor();
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.02f);
        }

        private void SyncModalCursor()
        {
            bool anyOpen = IsStatusOpen || IsCharacterSelectOpen;
            Cursor.lockState = anyOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = anyOpen;
        }

        private void HandleLevelUp(int lvl, string rank)
        {
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("levelup", 0.02f);
        }

        public void EnqueueNotification(string msg)
        {
            _notifQueue.Enqueue(msg);
            if (_notifRoutine == null)
            {
                _notifRoutine = StartCoroutine(ProcessNotifications());
            }
        }

        private IEnumerator ProcessNotifications()
        {
            while (_notifQueue.Count > 0)
            {
                string msg = _notifQueue.Dequeue();
                if (_notificationBox != null && _notificationText != null)
                {
                    _notificationText.text = msg;
                    _notificationBox.SetActive(true);
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.03f);

                    // Smooth fade-in
                    float t = 0f;
                    while (t < 0.25f)
                    {
                        t += Time.unscaledDeltaTime;
                        if (_notifCanvasGroup != null) _notifCanvasGroup.alpha = Mathf.Clamp01(t / 0.25f);
                        yield return null;
                    }
                    yield return new WaitForSecondsRealtime(2.4f);
                    // Smooth fade-out
                    t = 0f;
                    while (t < 0.35f)
                    {
                        t += Time.unscaledDeltaTime;
                        if (_notifCanvasGroup != null) _notifCanvasGroup.alpha = 1f - Mathf.Clamp01(t / 0.35f);
                        yield return null;
                    }
                    _notificationBox.SetActive(false);
                }
                yield return new WaitForSecondsRealtime(0.1f);
            }
            _notifRoutine = null;
        }

        public void ShowInteractPrompt(string text)
        {
            if (_interactRoot == null || _interactPromptText == null) return;
            bool active = !string.IsNullOrEmpty(text);
            _interactRoot.SetActive(active);
            if (active) _interactPromptText.text = text;
        }

        public void SetMinigameHUD(bool active, string title = "", string info = "")
        {
            if (_minigamePanel == null) return;
            _minigamePanel.SetActive(active);
            if (active)
            {
                _minigameTitleText.text = title;
                _minigameInfoText.text = info;
            }
        }

        private void CheckQuestMilestones()
        {
            var s = HunterStats.Instance;
            if (s == null) return;
            var cfg = s.Balance;

            if (!_quest1Done && s.dummyHits >= 15)
            {
                _quest1Done = true;
                s.AddEssence(cfg.quest1DummyEssenceReward);
                s.AddXP(cfg.quest1DummyXpReward);
                EnqueueNotification($"Trial Completed: Bailey Practice  (+{cfg.quest1DummyXpReward:F0} XP, +{cfg.quest1DummyEssenceReward} Essence)");
            }

            if (!_quest2Done && (s.archeryScore >= 10 || s.shurikenScore >= 10))
            {
                _quest2Done = true;
                s.AddEssence(cfg.quest2MarksmanEssenceReward);
                s.AddXP(cfg.quest2MarksmanXpReward);
                EnqueueNotification($"Trial Completed: Marksman Discipline  (+{cfg.quest2MarksmanXpReward:F0} XP, +{cfg.quest2MarksmanEssenceReward} Essence)");
            }

            if (!_quest3Done && s.monstersDefeated >= cfg.quest3CullRequiredKills)
            {
                _quest3Done = true;
                s.availableStatPoints += cfg.quest3CullStatPoints;
                s.AddXP(cfg.quest3CullXpReward);
                EnqueueNotification($"Trial Completed: Frontier Cull ({cfg.quest3CullRequiredKills} Kills)  (+{cfg.quest3CullXpReward:F0} XP, +{cfg.quest3CullStatPoints} Stat Pt)");
            }
        }

        private void UpdateRealtimeHUD()
        {
            var s = HunterStats.Instance;
            var hc = HunterController.Instance;
            var tpCam = ThirdPersonCamera.Instance;
            float dt = Time.unscaledDeltaTime;

            if (s != null)
            {
                float hpTarget = Mathf.Clamp01(s.currentHP / Mathf.Max(1f, s.maxHP));
                _hpFill.fillAmount = hpTarget;
                _displayedHpGhost = hpTarget > _displayedHpGhost
                    ? hpTarget
                    : Mathf.MoveTowards(_displayedHpGhost, hpTarget, 0.38f * dt);
                _hpGhostFill.fillAmount = _displayedHpGhost;

                if (hpTarget <= 0.30f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);
                    _hpFill.color = Color.Lerp(new Color(0.84f, 0.14f, 0.18f, 1f), new Color(1.0f, 0.28f, 0.24f, 1f), pulse);
                }
                else
                {
                    _hpFill.color = new Color(0.86f, 0.17f, 0.21f, 1f);
                }

                float mpTarget = Mathf.Clamp01(s.currentMP / Mathf.Max(1f, s.maxMP));
                _mpFill.fillAmount = mpTarget;

                bool atMaxLvl = s.level >= s.Balance.maxPlayerLevel;
                float xpTarget = atMaxLvl ? 1f : Mathf.Clamp01(s.currentXP / Mathf.Max(1f, s.xpToNextLevel));
                _xpFill.fillAmount = xpTarget;

                if (_hpNumericLabel != null)
                    _hpNumericLabel.text = $"{Mathf.CeilToInt(s.currentHP)} / {Mathf.CeilToInt(s.maxHP)}";
                if (_mpNumericLabel != null)
                    _mpNumericLabel.text = $"{Mathf.CeilToInt(s.currentMP)} / {Mathf.CeilToInt(s.maxMP)}";
                if (_xpNumericLabel != null)
                    _xpNumericLabel.text = atMaxLvl ? "XP MAX" : $"{Mathf.FloorToInt(s.currentXP)}/{Mathf.RoundToInt(s.xpToNextLevel)} XP";

                RefreshHudFlaskSlots();
            }

            // Zone Transition Whisper when walking from Starter Village -> Dragon Bridge -> Zone 1 Storm Hills
            if (hc != null)
            {
                Vector3 pPos = hc.transform.position;
                string zName;
                if (WorldHeightField.IsStarterVillageScene())
                {
                    if (pPos.z < -138f)
                        zName = "ZONE 1  ·  STORM HILLS";
                    else if (pPos.z < -72f)
                        zName = "WINDING STORM TRAIL";
                    else if (pPos.z < -42f && pPos.x > 24f && pPos.x < 58f)
                        zName = "DRAGON SKELETON BRIDGE";
                    else
                        zName = "STARTER VILLAGE";
                }
                else
                {
                    float r = new Vector2(pPos.x, pPos.z).magnitude;
                    zName = r < 8f ? "THE COMPASS RING" : "THE SAND ARENA";
                }

                if (zName != _currentZoneName)
                {
                    _currentZoneName = zName;
                    _zoneTitleText.text = zName;
                    _zoneFadeTimer = 2.6f;
                }

                if (_zoneBannerGroup != null)
                {
                    if (_zoneFadeTimer > 0f)
                    {
                        _zoneFadeTimer -= dt;
                        float a = _zoneFadeTimer > 2.1f ? (2.6f - _zoneFadeTimer) / 0.5f : Mathf.Clamp01(_zoneFadeTimer / 0.7f);
                        _zoneBannerGroup.alpha = a * 0.88f;
                    }
                    else
                    {
                        _zoneBannerGroup.alpha = 0f;
                    }
                }

                // Subtle Q & R Micro-Cooldown Bars (hidden completely until unlocked)
                bool qUnlocked = HunterStats.Instance != null && HunterStats.Instance.IsSkillQUnlocked();
                bool rUnlocked = HunterStats.Instance != null && HunterStats.Instance.IsSkillRUnlocked();
                UpdateSkillMicroStrip(qUnlocked, rUnlocked, hc);
            }

            // Target Enemy Upper Bar (supports both MonsterEnemy knights & BoarHealthAndXP boars!)
            MonsterEnemy targetEnemy = tpCam != null && tpCam.LockedMonster != null ? tpCam.LockedMonster : MonsterEnemy.LastDamagedEnemy;
            BoarHealthAndXP targetBoar = tpCam != null && tpCam.LockedBoar != null && !tpCam.LockedBoar.IsDead
                ? tpCam.LockedBoar
                : (BoarHealthAndXP.LastDamagedBoar != null && !BoarHealthAndXP.LastDamagedBoar.IsDead ? BoarHealthAndXP.LastDamagedBoar : null);

            if (tpCam != null && tpCam.LockedBoar != null && !tpCam.LockedBoar.IsDead)
            {
                targetEnemy = null;
            }
            else if (tpCam != null && tpCam.LockedMonster != null)
            {
                targetBoar = null;
            }
            else if (targetEnemy != null && targetBoar != null)
            {
                // Show whichever enemy was hit most recently
                if (BoarHealthAndXP.LastDamagedTime >= MonsterEnemy.LastDamagedTime)
                    targetEnemy = null;
                else
                    targetBoar = null;
            }
            else if (targetEnemy == null && targetBoar == null && MonsterEnemy.ActiveBoss != null && hc != null &&
                     Vector3.Distance(hc.transform.position, MonsterEnemy.ActiveBoss.transform.position) <= 36f)
            {
                targetEnemy = MonsterEnemy.ActiveBoss;
            }
            else if (targetEnemy == null && targetBoar == null && BoarHealthAndXP.ActiveBoarBoss != null &&
                     !BoarHealthAndXP.ActiveBoarBoss.IsDead && hc != null &&
                     Vector3.Distance(hc.transform.position, BoarHealthAndXP.ActiveBoarBoss.transform.position) <= 44f)
            {
                targetBoar = BoarHealthAndXP.ActiveBoarBoss;
            }

            bool showKnight = targetEnemy != null && hc != null && Vector3.Distance(hc.transform.position, targetEnemy.transform.position) <= 34f;
            bool showBoar = !showKnight && targetBoar != null && hc != null && Vector3.Distance(hc.transform.position, targetBoar.transform.position) <= (targetBoar.isBoss ? 44f : 34f);
            bool showEnemy = showKnight || showBoar;

            if (_enemyBarRoot != null)
            {
                _enemyBarRoot.SetActive(showEnemy);
                if (showKnight)
                {
                    _enemyNameLabel.text = targetEnemy.monsterName;
                    _enemyRankSubLabel.text = targetEnemy.rankLabel;
                    float eHp = Mathf.Clamp01(targetEnemy.currentHP / Mathf.Max(1f, targetEnemy.maxHP));
                    _enemyHpFill.fillAmount = eHp;
                    _displayedEnemyGhost = eHp > _displayedEnemyGhost
                        ? eHp
                        : Mathf.MoveTowards(_displayedEnemyGhost, eHp, 0.42f * dt);
                    _enemyHpGhostFill.fillAmount = _displayedEnemyGhost;
                    _enemyStaggerFill.fillAmount = Mathf.Clamp01(targetEnemy.currentStagger / Mathf.Max(1f, targetEnemy.maxStagger));
                }
                else if (showBoar)
                {
                    _enemyNameLabel.text = targetBoar.boarDisplayName;
                    _enemyRankSubLabel.text = targetBoar.rankLabel;
                    float eHp = Mathf.Clamp01(targetBoar.currentHealth / Mathf.Max(1f, targetBoar.maxHealth));
                    _enemyHpFill.fillAmount = eHp;
                    _displayedEnemyGhost = eHp > _displayedEnemyGhost
                        ? eHp
                        : Mathf.MoveTowards(_displayedEnemyGhost, eHp, 0.42f * dt);
                    _enemyHpGhostFill.fillAmount = _displayedEnemyGhost;
                    _enemyStaggerFill.fillAmount = eHp <= targetBoar.stage2WoundThreshold ? 0.25f : (eHp <= targetBoar.stage1WoundThreshold ? 0.60f : 1f);
                }
            }

            // Subtle Diamond Lock-On Reticle on Target Chest/Head
            if (_lockReticleRect != null)
            {
                Transform locked = tpCam != null ? tpCam.LockedTarget : null;
                Camera cam = Camera.main;
                if (locked != null && cam != null)
                {
                    Vector3 screenPt = cam.WorldToScreenPoint(locked.position + Vector3.up * 1.35f);
                    if (screenPt.z > 0.5f)
                    {
                        _lockReticleRect.gameObject.SetActive(true);
                        _lockReticleRect.position = screenPt;
                    }
                    else
                    {
                        _lockReticleRect.gameObject.SetActive(false);
                    }
                }
                else
                {
                    _lockReticleRect.gameObject.SetActive(false);
                }
            }

            // Dynamic Aim Crosshair (Archer while drawing bow, Ninja always with shuriken + tighter on RMB aim)
            if (_bowReticleRoot != null && hc != null)
            {
                bool aimingBow = hc.IsBowAiming;
                bool ninjaActive = hc.IsNinjaActive;
                bool aimingNinja = hc.IsNinjaAiming;
                bool showReticle = aimingBow || ninjaActive;

                if (_bowReticleRoot.activeSelf != showReticle) _bowReticleRoot.SetActive(showReticle);
                if (_centerDotImg != null)
                {
                    _centerDotImg.color = (aimingBow || aimingNinja)
                        ? new Color(0.95f, 1.0f, 0.88f, 0.94f)
                        : ninjaActive
                            ? new Color(0.96f, 0.88f, 0.86f, 0.72f)
                            : new Color(0.95f, 0.92f, 0.85f, 0.35f);
                }
                if (showReticle)
                {
                    float spread;
                    Color tickCol;
                    if (aimingBow)
                    {
                        float charge = hc.BowChargeNormalized;
                        spread = Mathf.Lerp(20f, 8f, charge);
                        tickCol = charge >= 0.98f
                            ? new Color(0.45f, 1.0f, 0.55f, 0.98f)
                            : new Color(0.96f, 0.94f, 0.86f, 0.88f);
                    }
                    else
                    {
                        spread = aimingNinja ? 7.5f : 14.5f;
                        tickCol = aimingNinja
                            ? new Color(1.0f, 0.38f, 0.30f, 0.96f)
                            : new Color(0.95f, 0.86f, 0.84f, 0.65f);
                    }

                    if (_bowTicks[0] != null) _bowTicks[0].anchoredPosition = new Vector2(0f, spread);
                    if (_bowTicks[1] != null) _bowTicks[1].anchoredPosition = new Vector2(0f, -spread);
                    if (_bowTicks[2] != null) _bowTicks[2].anchoredPosition = new Vector2(-spread, 0f);
                    if (_bowTicks[3] != null) _bowTicks[3].anchoredPosition = new Vector2(spread, 0f);
                    for (int t = 0; t < 4; t++)
                    {
                        if (_bowTickImgs[t] != null) _bowTickImgs[t].color = tickCol;
                    }
                }
            }
        }

        public void RefreshUI()
        {
            var s = HunterStats.Instance;
            if (s == null) return;

            if (_levelBadgeLabel != null)
                _levelBadgeLabel.text = $"LV. {s.level}";

            if (_rankLevelLabel != null)
            {
                _rankLevelLabel.text = s.GetRank();
                Color rc = s.GetRankColor();
                _rankLevelLabel.color = Color.Lerp(rc, Color.white, 0.28f);
                if (_rankPillBg != null)
                    _rankPillBg.color = new Color(rc.r * 0.26f + 0.04f, rc.g * 0.26f + 0.04f, rc.b * 0.26f + 0.06f, 0.94f);
            }

            if (_hpNumericLabel != null)
                _hpNumericLabel.text = $"{Mathf.CeilToInt(s.currentHP)} / {Mathf.CeilToInt(s.maxHP)}";
            if (_mpNumericLabel != null)
                _mpNumericLabel.text = $"{Mathf.CeilToInt(s.currentMP)} / {Mathf.CeilToInt(s.maxMP)}";
            if (_xpNumericLabel != null)
            {
                bool atMaxLvl = s.level >= s.Balance.maxPlayerLevel;
                _xpNumericLabel.text = atMaxLvl ? "XP MAX" : $"{Mathf.FloorToInt(s.currentXP)}/{Mathf.RoundToInt(s.xpToNextLevel)} XP";
            }

            if (_unspentPtsHint != null && _unspentPtsRoot != null)
            {
                bool hasSkillPts = s.AvailableSkillPoints > 0;
                bool hasStatPts = s.availableStatPoints > 0;
                _unspentPtsRoot.SetActive(hasSkillPts || hasStatPts);
                if (hasSkillPts && hasStatPts)
                    _unspentPtsHint.text = $"+{s.AvailableSkillPoints} Skill [Tab]   ·   +{s.availableStatPoints} Stat [C]";
                else if (hasSkillPts)
                    _unspentPtsHint.text = $"+{s.AvailableSkillPoints} Skill Pts Available  [Tab]";
                else if (hasStatPts)
                    _unspentPtsHint.text = $"+{s.availableStatPoints} Attribute Pts Available  [C]";
            }

            RefreshHudFlaskSlots();

            if (_statusWindow != null && _statusWindow.activeSelf)
            {
                float armorDrPct = s.GetArmorDamageReduction(s.level) * 100f;
                float atkSpdPct = s.GetEffectiveAttackSpeedMultiplier() * 100f;
                float leechPct = s.GetEffectiveLifestealPercent(false) * 100f;
                _statusHeaderText.text = $"Hunter Status   ·   Lv. {s.level}  {s.GetRank()}   ({Mathf.FloorToInt(s.currentXP)}/{Mathf.RoundToInt(s.xpToNextLevel)} XP)";
                _statPointsText.text = $"Unallocated Points: {s.availableStatPoints}     ·     Essence: {s.essenceStones}     ·     World Tier {s.worldTier}";
                _strText.text = $"Strength  (Attack Damage)      {s.EffectiveStrength}";
                _dexText.text = $"Dexterity  (Miss {s.GetEvasionChance() * 100f:F1}%)       {s.EffectiveDexterity}";
                _vitText.text = $"Vitality  (HP & {armorDrPct:F1}% DR)     {s.EffectiveVitality}";
                _arcText.text = $"Arcana  (Max Mana & Regen)     {s.EffectiveArcana}";
                _agiText.text = $"Agility  (Spd {s.GetMoveSpeed():F1} & Blade)     {s.EffectiveAgility}";
                _perText.text = $"Perception  (Bow & ×{s.GetCritMultiplier():F2} Crit) {s.EffectivePerception}";
                _intText.text = $"Intelligence  (Arts Power)     {s.EffectiveIntelligence}";
                _combatSummaryText.text =
                    $"HP {Mathf.CeilToInt(s.currentHP)}/{Mathf.CeilToInt(s.maxHP)}   ·   MP {Mathf.CeilToInt(s.currentMP)}/{Mathf.CeilToInt(s.maxMP)}   ·   ARMOR {s.GetDefense():F1} ({armorDrPct:F1}% DR)\n" +
                    $"Axe {s.GetMeleeDamage():F1}  ·  Bow {s.GetBowDamage():F1}  ·  Blade {s.GetShurikenDamage():F1}  ·  AtkSpd {atkSpdPct:F0}%  ·  Crit {s.GetCritChance() * 100f:F1}% (×{s.GetCritMultiplier():F2})\n" +
                    $"Leech {leechPct:F1}%  ·  Miss {s.GetEvasionChance() * 100f:F1}%  ·  Foes: {s.monstersDefeated}  ·  Apples: {s.appleBestRound}  ·  Parry: {s.parryBestRound}";
            }
        }

        private void GenerateSmoothUISprites()
        {
            // 1. Cylindrical Enamel Bar Fill Sprite (subtle upper highlight sheen, soft anti-aliased edges)
            _glassBarSprite = MakeProceduralSprite(64, 16, (u, v) =>
            {
                float edgeY = Mathf.SmoothStep(0f, 0.14f, Mathf.Min(v, 1f - v));
                float sheen = Mathf.Lerp(0.76f, 1.08f, Mathf.Sin(v * Mathf.PI * 0.85f));
                if (v > 0.58f && v < 0.82f) sheen += 0.12f;
                return new Color(Mathf.Clamp01(sheen), Mathf.Clamp01(sheen), Mathf.Clamp01(sheen), edgeY);
            });

            // 2. Recessed Dark Track Sprite with 1px muted frame sheen
            _barTrackSprite = MakeProceduralSprite(64, 16, (u, v) =>
            {
                bool border = v < 0.10f || v > 0.90f || u < 0.02f || u > 0.98f;
                return border ? new Color(0.72f, 0.65f, 0.52f, 0.28f) : new Color(0.04f, 0.04f, 0.05f, 0.68f);
            });

            // 3. Feathered Silk Horizontal Fade Banner (dissolves smoothly into 0 alpha at left & right!)
            _featherBannerSprite = MakeProceduralSprite(256, 48, (u, v) =>
            {
                float horizFade = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.6f);
                float vertFade = Mathf.SmoothStep(0f, 0.12f, Mathf.Min(v, 1f - v));
                bool goldHairline = (v > 0.05f && v < 0.095f) || (v > 0.905f && v < 0.95f);
                if (goldHairline)
                {
                    return new Color(0.78f, 0.68f, 0.48f, horizFade * 0.55f);
                }
                return new Color(0.05f, 0.05f, 0.07f, horizFade * vertFade * 0.78f);
            });

            // 4. Soft Whisper Pill Backdrop
            _softPillSprite = MakeProceduralSprite(128, 32, (u, v) =>
            {
                float fadeX = Mathf.SmoothStep(0f, 0.12f, Mathf.Min(u, 1f - u));
                float fadeY = Mathf.SmoothStep(0f, 0.18f, Mathf.Min(v, 1f - v));
                return new Color(0.05f, 0.05f, 0.07f, fadeX * fadeY * 0.46f);
            });

            // 5. 9-Sliced Dark Parchment / Filigree Modal Window Sprite
            _filigreeModalSprite = MakeProceduralSprite(128, 128, (u, v) =>
            {
                int px = Mathf.RoundToInt(u * 127f);
                int py = Mathf.RoundToInt(v * 127f);
                int edge = Mathf.Min(Mathf.Min(px, 127 - px), Mathf.Min(py, 127 - py));
                if (edge == 0) return new Color(0.02f, 0.02f, 0.03f, 0.85f);
                if (edge == 1) return new Color(0.72f, 0.62f, 0.44f, 0.62f); // 1px champagne hairline
                if (edge == 4) return new Color(0.72f, 0.62f, 0.44f, 0.18f); // inner double-hairline
                float radial = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));
                float dark = Mathf.Lerp(0.06f, 0.03f, radial);
                return new Color(dark, dark, dark + 0.015f, 0.94f);
            }, border9Slice: 8);

            // 6. 9-Sliced High-Contrast Obsidian Vitals Card Sprite
            _vitalsCardSprite = MakeProceduralSprite(96, 96, (u, v) =>
            {
                int px = Mathf.RoundToInt(u * 95f);
                int py = Mathf.RoundToInt(v * 95f);
                int edge = Mathf.Min(Mathf.Min(px, 95 - px), Mathf.Min(py, 95 - py));
                if (edge == 0) return new Color(0.01f, 0.01f, 0.02f, 0.95f);
                if (edge == 1) return new Color(0.86f, 0.74f, 0.46f, 0.85f);
                if (edge == 2) return new Color(0.45f, 0.38f, 0.24f, 0.42f);
                float vertGrad = Mathf.Lerp(0.035f, 0.085f, v);
                return new Color(vertGrad, vertGrad + 0.006f, vertGrad + 0.024f, 0.92f);
            }, border9Slice: 10);

            // 7. 9-Sliced Recessed Bar Track for Vitals
            _vitalBarTrackSprite = MakeProceduralSprite(64, 32, (u, v) =>
            {
                int px = Mathf.RoundToInt(u * 63f);
                int py = Mathf.RoundToInt(v * 31f);
                int edge = Mathf.Min(Mathf.Min(px, 63 - px), Mathf.Min(py, 31 - py));
                if (edge == 0) return new Color(0.01f, 0.01f, 0.02f, 0.96f);
                if (edge == 1) return new Color(0.55f, 0.50f, 0.42f, 0.48f);
                float cavity = Mathf.Lerp(0.055f, 0.025f, v);
                return new Color(cavity, cavity, cavity + 0.015f, 0.95f);
            }, border9Slice: 4);

            // 8. Glossy High-Contrast Bar Fill (bright top specular highlight + rich body)
            _vitalBarFillSprite = MakeProceduralSprite(32, 32, (u, v) =>
            {
                float lum = Mathf.Lerp(0.76f, 1.0f, v);
                if (v > 0.62f && v < 0.88f) lum = Mathf.Lerp(lum, 1.18f, Mathf.Sin(((v - 0.62f) / 0.26f) * Mathf.PI));
                else if (v >= 0.88f) lum = 0.96f;
                return new Color(Mathf.Clamp01(lum), Mathf.Clamp01(lum), Mathf.Clamp01(lum), 1f);
            });

            // 9. 9-Sliced Level / Rank Pill Badge
            _levelBadgeSprite = MakeProceduralSprite(64, 32, (u, v) =>
            {
                int px = Mathf.RoundToInt(u * 63f);
                int py = Mathf.RoundToInt(v * 31f);
                int edge = Mathf.Min(Mathf.Min(px, 63 - px), Mathf.Min(py, 31 - py));
                if (edge == 0) return new Color(0.01f, 0.01f, 0.02f, 0.95f);
                if (edge == 1) return new Color(0.90f, 0.77f, 0.45f, 0.92f);
                float bg = Mathf.Lerp(0.05f, 0.11f, v);
                return new Color(bg, bg + 0.01f, bg + 0.03f, 0.96f);
            }, border9Slice: 5);
        }

        private Sprite MakeProceduralSprite(int w, int h, System.Func<float, float, Color> fn, int border9Slice = 0)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] cols = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    cols[y * w + x] = fn((float)x / (w - 1), v);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            Vector4 border = border9Slice > 0 ? new Vector4(border9Slice, border9Slice, border9Slice, border9Slice) : Vector4.zero;
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private void BuildRefinedHUD()
        {
            var canvasObj = new GameObject("SystemCanvas");
            canvasObj.transform.SetParent(transform);
            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasObj.AddComponent<GraphicRaycaster>();

            Color parchmentIvory = new Color(0.95f, 0.92f, 0.86f, 1.0f);
            Color mutedSilver = new Color(0.74f, 0.73f, 0.70f, 0.78f);
            Color champagneGold = new Color(0.92f, 0.79f, 0.48f, 1.0f);
            Color rubyEnamel = new Color(0.86f, 0.17f, 0.21f, 1.0f);
            Color ghostIvory = new Color(0.98f, 0.84f, 0.52f, 0.88f);
            Color deepTealMP = new Color(0.16f, 0.58f, 0.96f, 1.0f);

            // 1. TOP-LEFT: Compact High-Contrast Solo-Leveling Hunter Vitals Card (no portrait)
            var topLeft = CreateRect(canvasObj.transform, "VitalsCluster", new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -18), new Vector2(260, 78));
            var vitalsBg = topLeft.gameObject.AddComponent<Image>();
            vitalsBg.sprite = _vitalsCardSprite;
            vitalsBg.type = Image.Type.Sliced;
            vitalsBg.color = Color.white;

            // Header Row: LV badge + Rank Pill + compact XP %
            var lvlBadge = CreateRect(topLeft, "LevelBadge", new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -7), new Vector2(54, 18));
            var lvlBgImg = lvlBadge.gameObject.AddComponent<Image>();
            lvlBgImg.sprite = _levelBadgeSprite;
            lvlBgImg.type = Image.Type.Sliced;
            _levelBadgeLabel = CreateCrispText(lvlBadge, "LvlText", "LV. 1", 10, TextAnchor.MiddleCenter, new Vector2(0, -1), new Vector2(54, 16), champagneGold, FontStyle.Bold);
            AddCrispOutline(_levelBadgeLabel);

            var rankPill = CreateRect(topLeft, "RankPill", new Vector2(0, 1), new Vector2(0, 1), new Vector2(68, -7), new Vector2(68, 18));
            _rankPillBg = rankPill.gameObject.AddComponent<Image>();
            _rankPillBg.sprite = _levelBadgeSprite;
            _rankPillBg.type = Image.Type.Sliced;
            _rankPillBg.color = new Color(0.20f, 0.20f, 0.24f, 0.95f);
            _rankLevelLabel = CreateCrispText(rankPill, "RankLvl", "E-RANK", 9, TextAnchor.MiddleCenter, new Vector2(0, -1), new Vector2(68, 16), champagneGold, FontStyle.Bold);
            AddCrispOutline(_rankLevelLabel);

            _xpNumericLabel = CreateCrispText(topLeft, "XPNum", "XP 0%", 10, TextAnchor.MiddleRight, new Vector2(140, -8), new Vector2(110, 16), new Color(0.95f, 0.88f, 0.66f, 0.98f), FontStyle.Bold);
            AddCrispOutline(_xpNumericLabel);

            // HP Bar (18px tall, vivid crimson + delayed ghost + bold numeric text inside)
            CreateVitalBarWithOverlay(topLeft, "HPBar", new Vector2(10, -29), new Vector2(240, 18), rubyEnamel, ghostIvory, "HP", new Color(1f, 0.85f, 0.85f, 0.96f), 10, out _hpFill, out _hpGhostFill, out _hpNumericLabel);

            // MP Bar (14px tall, radiant arcane blue + bold numeric text inside)
            CreateVitalBarWithOverlay(topLeft, "MPBar", new Vector2(10, -50), new Vector2(240, 14), deepTealMP, Color.clear, "MP", new Color(0.74f, 0.92f, 1f, 0.96f), 9, out _mpFill, out _, out _mpNumericLabel);

            // XP Segmented Gold Bar (5px sleek bottom strip)
            CreateVitalBarWithOverlay(topLeft, "XPBar", new Vector2(10, -67), new Vector2(240, 5), new Color(0.96f, 0.78f, 0.26f, 1f), Color.clear, null, Color.white, 8, out _xpFill, out _, out _, addQuarterTicks: true);

            // Unspent Points Notification Pill below the Vitals Card
            var unspentRect = CreateRect(canvasObj.transform, "UnspentHintPill", new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -100), new Vector2(260, 21));
            _unspentPtsRoot = unspentRect.gameObject;
            var unspentBg = _unspentPtsRoot.AddComponent<Image>();
            unspentBg.sprite = _levelBadgeSprite;
            unspentBg.type = Image.Type.Sliced;
            unspentBg.color = new Color(0.22f, 0.16f, 0.06f, 0.92f);
            _unspentPtsHint = CreateCrispText(unspentRect, "UnspentHint", "", 10, TextAnchor.MiddleCenter, new Vector2(6, -1), new Vector2(248, 19), champagneGold, FontStyle.Bold);
            AddCrispOutline(_unspentPtsHint);
            _unspentPtsRoot.SetActive(false);

            // 2. BOTTOM-LEFT: Ultra-Subtle, Delicate Skill Micro-Strip (Q & R cooldowns)
            var microStrip = CreateRect(canvasObj.transform, "MicroSkillStrip", new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 48), new Vector2(86, 28));
            _microSkillStripRect = microStrip;
            var stripBg = microStrip.gameObject.AddComponent<Image>();
            stripBg.sprite = _softPillSprite;
            stripBg.color = Color.white;

            _qKeyLabel = CreateCrispText(microStrip, "QMicro", "Q", 11, TextAnchor.MiddleCenter, new Vector2(12, -3), new Vector2(24, 17), champagneGold);
            CreateEnamelBar(microStrip, "QMicroBar", new Vector2(14, -22), new Vector2(20, 2), deepTealMP, out _qCooldownFill);
            _qMicroBarRect = _qCooldownFill.transform.parent as RectTransform;

            _rKeyLabel = CreateCrispText(microStrip, "RMicro", "R", 11, TextAnchor.MiddleCenter, new Vector2(48, -3), new Vector2(24, 17), champagneGold);
            CreateEnamelBar(microStrip, "RMicroBar", new Vector2(50, -22), new Vector2(20, 2), champagneGold, out _rCooldownFill);
            _rMicroBarRect = _rCooldownFill.transform.parent as RectTransform;

            // 2B. Subtle Bottom-Left Quick Menu Strip ([I] Bag, [Tab] Tree, [C] Stats)
            var quickStrip = CreateRect(canvasObj.transform, "QuickPanelStrip", new Vector2(0, 0), new Vector2(0, 0), new Vector2(122, 48), new Vector2(238, 28));
            _quickPanelStripRect = quickStrip;
            _microSkillStripRect.gameObject.SetActive(false);
            _quickPanelStripRect.anchoredPosition = new Vector2(28f, 48f);
            var qsBg = quickStrip.gameObject.AddComponent<Image>();
            qsBg.sprite = _softPillSprite;
            qsBg.color = Color.white;
            CreateHudMicroShortcut(quickStrip, "BagBtn", "[I] BAG", new Vector2(8, -4), new Vector2(72, 20), champagneGold, ToggleInventory);
            CreateHudMicroShortcut(quickStrip, "TreeBtn", "[TAB] TREE", new Vector2(84, -4), new Vector2(76, 20), mutedSilver, ToggleSkillTree);
            CreateHudMicroShortcut(quickStrip, "StatBtn", "[C] STATS", new Vector2(162, -4), new Vector2(72, 20), mutedSilver, ToggleStatusWindow);

            // 2C. PoE2 Equipped Flasks Quick-Slots ([1] HP Flask & [2] MP Flask)
            BuildHudFlaskSlot(canvasObj.transform, "HudHpFlask", new Vector2(28, 108), "[1]", new Color(0.95f, 0.42f, 0.42f),
                () => InventoryManager.Instance?.TryDrinkEquippedFlask(EquipmentSlot.HealthFlask),
                out _hpFlaskHudIcon, out _hpFlaskChargeText);
            BuildHudFlaskSlot(canvasObj.transform, "HudMpFlask", new Vector2(78, 108), "[2]", new Color(0.45f, 0.78f, 1.0f),
                () => InventoryManager.Instance?.TryDrinkEquippedFlask(EquipmentSlot.ManaFlask),
                out _mpFlaskHudIcon, out _mpFlaskChargeText);

            // 3. UPPER-CENTER: Sleek fine-line Target Enemy Bar
            var enemyRoot = CreateRect(canvasObj.transform, "TargetEnemyBar", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-190, -34), new Vector2(380, 44));
            _enemyBarRoot = enemyRoot.gameObject;
            _enemyNameLabel = CreateCrispText(enemyRoot, "EnemyName", "Crimson Templar", 13, TextAnchor.MiddleLeft, new Vector2(2, 0), new Vector2(270, 18), parchmentIvory);
            _enemyRankSubLabel = CreateCrispText(enemyRoot, "EnemyRank", "[A-RANK]", 11, TextAnchor.MiddleRight, new Vector2(270, 0), new Vector2(108, 18), champagneGold);
            CreateEnamelBarWithGhost(enemyRoot, "EnemyHP", new Vector2(0, -21), new Vector2(380, 6), rubyEnamel, ghostIvory, out _enemyHpFill, out _enemyHpGhostFill);
            CreateEnamelBar(enemyRoot, "EnemyStagger", new Vector2(0, -30), new Vector2(380, 2.5f), champagneGold, out _enemyStaggerFill);
            _enemyBarRoot.SetActive(false);

            // 4. Zone Transition Whisper (fades in & out automatically when entering Town / Slums / Darkwood)
            var zoneRect = CreateRect(canvasObj.transform, "ZoneTransitionBanner", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-210, -92), new Vector2(420, 36));
            var zImg = zoneRect.gameObject.AddComponent<Image>();
            zImg.sprite = _featherBannerSprite;
            _zoneBannerGroup = zoneRect.gameObject.AddComponent<CanvasGroup>();
            _zoneBannerGroup.alpha = 0f;
            _zoneBannerGroup.blocksRaycasts = false;
            _zoneTitleText = CreateCrispText(zoneRect, "ZoneTitle", "", 14, TextAnchor.MiddleCenter, new Vector2(0, -6), new Vector2(420, 24), champagneGold);

            // 5. Feathered Silk System Notification Ribbon
            var notifRect = CreateRect(canvasObj.transform, "SystemNotification", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-290, -136), new Vector2(580, 38));
            _notificationBox = notifRect.gameObject;
            var nImg = _notificationBox.AddComponent<Image>();
            nImg.sprite = _featherBannerSprite;
            _notifCanvasGroup = _notificationBox.AddComponent<CanvasGroup>();
            _notifCanvasGroup.blocksRaycasts = false;
            _notificationText = CreateCrispText(notifRect, "NotifText", "", 13, TextAnchor.MiddleCenter, new Vector2(16, -7), new Vector2(548, 24), parchmentIvory);
            _notificationBox.SetActive(false);

            // 6. Subtle Feathered Interact Prompt
            var promptRect = CreateRect(canvasObj.transform, "InteractPromptBanner", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-190, 96), new Vector2(380, 30));
            _interactRoot = promptRect.gameObject;
            var pImg = _interactRoot.AddComponent<Image>();
            pImg.sprite = _featherBannerSprite;
            _interactPromptText = CreateCrispText(promptRect, "PromptTxt", "", 12, TextAnchor.MiddleCenter, new Vector2(10, -5), new Vector2(360, 20), parchmentIvory);
            _interactRoot.SetActive(false);

            // 7. Delicate Mini-Game Trial Overlay (Top-Right, feathered silk)
            var mgRect = CreateRect(canvasObj.transform, "MinigameOverlay", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-276, -28), new Vector2(248, 62));
            _minigamePanel = mgRect.gameObject;
            var mgImg = _minigamePanel.AddComponent<Image>();
            mgImg.sprite = _featherBannerSprite;
            _minigameTitleText = CreateCrispText(mgRect, "MGTitle", "TRIAL", 12, TextAnchor.MiddleCenter, new Vector2(8, -6), new Vector2(232, 18), champagneGold);
            _minigameInfoText = CreateCrispText(mgRect, "MGInfo", "", 12, TextAnchor.MiddleCenter, new Vector2(8, -28), new Vector2(232, 26), parchmentIvory);
            _minigamePanel.SetActive(false);

            // 8. Lock-On Diamond Reticle (tiny 9x9px rotated ivory ring)
            var lockGo = new GameObject("LockReticle");
            lockGo.transform.SetParent(canvasObj.transform, false);
            _lockReticleRect = lockGo.AddComponent<RectTransform>();
            _lockReticleRect.sizeDelta = new Vector2(9, 9);
            _lockReticleRect.localRotation = Quaternion.Euler(0, 0, 45f);
            var lockImg = lockGo.AddComponent<Image>();
            lockImg.color = new Color(0.95f, 0.90f, 0.76f, 0.88f);
            lockGo.SetActive(false);

            // Whisper-tiny 3px center dot
            var cross = new GameObject("CenterDot");
            cross.transform.SetParent(canvasObj.transform, false);
            _centerDotImg = cross.AddComponent<Image>();
            _centerDotImg.color = new Color(0.95f, 0.92f, 0.85f, 0.35f);
            var crossRect = cross.GetComponent<RectTransform>();
            crossRect.anchorMin = new Vector2(0.5f, 0.5f);
            crossRect.anchorMax = new Vector2(0.5f, 0.5f);
            crossRect.sizeDelta = new Vector2(3, 3);

            // Dynamic 4-tick Bow Aim Crosshair
            _bowReticleRoot = new GameObject("BowAimReticle");
            _bowReticleRoot.transform.SetParent(canvasObj.transform, false);
            var brRect = _bowReticleRoot.AddComponent<RectTransform>();
            brRect.anchorMin = new Vector2(0.5f, 0.5f);
            brRect.anchorMax = new Vector2(0.5f, 0.5f);
            brRect.sizeDelta = Vector2.zero;
            Vector2[] tickSizes = { new Vector2(2f, 8f), new Vector2(2f, 8f), new Vector2(8f, 2f), new Vector2(8f, 2f) };
            for (int t = 0; t < 4; t++)
            {
                var tk = new GameObject($"Tick_{t}");
                tk.transform.SetParent(_bowReticleRoot.transform, false);
                var tr = tk.AddComponent<RectTransform>();
                tr.anchorMin = new Vector2(0.5f, 0.5f);
                tr.anchorMax = new Vector2(0.5f, 0.5f);
                tr.sizeDelta = tickSizes[t];
                var ti = tk.AddComponent<Image>();
                ti.raycastTarget = false;
                _bowTicks[t] = tr;
                _bowTickImgs[t] = ti;
            }
            _bowReticleRoot.SetActive(false);

            // 9. [C] Refined Dark-Parchment Character & System Window (9-sliced 1px champagne filigree!)
            var modalRect = CreateRect(canvasObj.transform, "StatusModal", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-240, 226), new Vector2(480, 452));
            _statusWindow = modalRect.gameObject;
            var modalImg = _statusWindow.AddComponent<Image>();
            modalImg.sprite = _filigreeModalSprite;
            modalImg.type = Image.Type.Sliced;

            _statusHeaderText = CreateCrispText(modalRect, "Header", "Hunter Status", 16, TextAnchor.MiddleCenter, new Vector2(20, -16), new Vector2(440, 26), champagneGold);
            _statPointsText = CreateCrispText(modalRect, "PointsSub", "", 12, TextAnchor.MiddleCenter, new Vector2(20, -46), new Vector2(440, 20), mutedSilver);

            // Subtle 1px horizontal divider
            var div = CreateRect(modalRect, "Divider", new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -72), new Vector2(408, 1));
            div.gameObject.AddComponent<Image>().color = new Color(0.74f, 0.64f, 0.46f, 0.32f);

            _strText = CreateRefinedStatRow(modalRect, "STR", -86, () => HunterStats.Instance.AllocateStat("STR"));
            _dexText = CreateRefinedStatRow(modalRect, "DEX", -120, () => HunterStats.Instance.AllocateStat("DEX"));
            _vitText = CreateRefinedStatRow(modalRect, "VIT", -154, () => HunterStats.Instance.AllocateStat("VIT"));
            _arcText = CreateRefinedStatRow(modalRect, "ARC", -188, () => HunterStats.Instance.AllocateStat("ARC"));
            _agiText = CreateRefinedStatRow(modalRect, "AGI", -222, () => HunterStats.Instance.AllocateStat("AGI"));
            _perText = CreateRefinedStatRow(modalRect, "PER", -256, () => HunterStats.Instance.AllocateStat("PER"));
            _intText = CreateRefinedStatRow(modalRect, "INT", -290, () => HunterStats.Instance.AllocateStat("INT"));

            _combatSummaryText = CreateCrispText(modalRect, "Summary", "", 11, TextAnchor.UpperCenter, new Vector2(24, -332), new Vector2(432, 64), mutedSilver);
            CreateMinimalButton(modalRect, "SkillTreeSwitchBtn", "Skill Tree [Tab]", new Vector2(96, -404), new Vector2(138, 28), ToggleSkillTree);
            CreateMinimalButton(modalRect, "CloseBtn", "Close  [C]", new Vector2(250, -404), new Vector2(132, 28), ToggleStatusWindow);
            _statusWindow.SetActive(false);

            // 9B. [TAB] Organic Living Skill Tree Overlay
            var treeHost = new GameObject("SkillTreeController");
            treeHost.transform.SetParent(canvasObj.transform, false);
            _skillTreeUI = treeHost.AddComponent<SkillTreeUI>();
            _skillTreeUI.Initialize(canvasObj.transform, _font, _filigreeModalSprite, _softPillSprite, ToggleStatusWindow, ToggleSkillTree);

            // 9C. [I] Path of Exile 2 Right-Side Inventory & Equipment Panel + World Loot Label Overlay
            var lootOverlayHost = new GameObject("WorldLootOverlayController");
            lootOverlayHost.transform.SetParent(canvasObj.transform, false);
            _worldLootOverlay = lootOverlayHost.AddComponent<WorldLootOverlay>();
            _worldLootOverlay.Initialize(canvasObj.transform, _font);

            var invHost = new GameObject("PoE2InventoryController");
            invHost.transform.SetParent(canvasObj.transform, false);
            _inventoryUI = invHost.AddComponent<InventoryUI>();
            _inventoryUI.Initialize(canvasObj.transform, _font);

            var chestMgrHost = new GameObject("TreasureChestWorldManager");
            chestMgrHost.transform.SetParent(transform, false);
            chestMgrHost.AddComponent<TreasureChestWorldManager>();

            // 10. Start-of-Game 3-Character Class Selection Overlay
            BuildCharacterSelectOverlay(canvasObj.transform, champagneGold, parchmentIvory, mutedSilver);
        }

        private void BuildCharacterSelectOverlay(Transform parent, Color gold, Color ivory, Color silver)
        {
            var dimRect = CreateRect(parent, "CharacterSelectOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dimRect.offsetMin = Vector2.zero;
            dimRect.offsetMax = Vector2.zero;
            _charSelectOverlay = dimRect.gameObject;
            var dimImg = _charSelectOverlay.AddComponent<Image>();
            dimImg.color = new Color(0.02f, 0.02f, 0.04f, 0.82f);

            var panel = CreateRect(dimRect, "SelectPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-430, 210), new Vector2(860, 420));
            var panelImg = panel.gameObject.AddComponent<Image>();
            panelImg.sprite = _filigreeModalSprite;
            panelImg.type = Image.Type.Sliced;

            CreateCrispText(panel, "Title", "CHOOSE YOUR HUNTER", 20, TextAnchor.MiddleCenter, new Vector2(30, -24), new Vector2(800, 32), gold, FontStyle.Bold);
            CreateCrispText(panel, "Sub", "Each hunter wields a unique weapon and distinct dash technique", 13, TextAnchor.MiddleCenter, new Vector2(30, -58), new Vector2(800, 22), silver);

            BuildClassCard(panel, 0, "VANGUARD KNIGHT", "Weapon: War Axe (Melee)", "Dash: Armored Charge · [R] Leap Slam", "Portraits/knight_portrait", new Vector2(32, -104), gold, ivory, () => ChooseClass(HeroClassType.Knight));
            BuildClassCard(panel, 1, "FOREST ARCHER", "Weapon: Recurve Bow", "Dash: Acrobatic Roll · [R] Shockwave", "Portraits/archer_portrait", new Vector2(304, -104), gold, ivory, () => ChooseClass(HeroClassType.Archer));
            BuildClassCard(panel, 2, "SHADOW NINJA", "Weapon: Crimson Shuriken", "Dash: Smoke Teleport · [R] Giant Shuriken", "Portraits/ninja_portrait", new Vector2(576, -104), gold, ivory, () => ChooseClass(HeroClassType.Ninja));

            _charSelectOverlay.SetActive(false);
        }

        private void BuildClassCard(
            Transform parent,
            int idx,
            string title,
            string weaponLine,
            string dashLine,
            string portraitResourcePath,
            Vector2 pos,
            Color gold,
            Color ivory,
            System.Action onSelect)
        {
            var card = CreateRect(parent, $"ClassCard_{idx}", new Vector2(0, 1), new Vector2(0, 1), pos, new Vector2(252, 286));
            var bg = card.gameObject.AddComponent<Image>();
            bg.sprite = _filigreeModalSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(1.08f, 1.05f, 1.0f, 0.98f);

            CreateCrispText(card, "Title", title, 14, TextAnchor.MiddleCenter, new Vector2(12, -14), new Vector2(228, 24), gold, FontStyle.Bold);
            CreateCrispText(card, "Weapon", weaponLine, 11, TextAnchor.MiddleCenter, new Vector2(12, -44), new Vector2(228, 18), ivory, FontStyle.Bold);
            CreateCrispText(card, "Dash", dashLine, 11, TextAnchor.MiddleCenter, new Vector2(12, -64), new Vector2(228, 18), new Color(0.45f, 0.85f, 0.98f), FontStyle.Bold);

            // Framed 3D Character Portrait
            var frameRect = CreateRect(card, "PortraitFrame", new Vector2(0, 1), new Vector2(0, 1), new Vector2(58, -90), new Vector2(136, 136));
            var frameImg = frameRect.gameObject.AddComponent<Image>();
            frameImg.sprite = _filigreeModalSprite;
            frameImg.type = Image.Type.Sliced;
            frameImg.color = new Color(0.9f, 0.88f, 0.85f, 0.95f);

            var portRect = CreateRect(frameRect, "Portrait", new Vector2(0, 1), new Vector2(0, 1), new Vector2(4, -4), new Vector2(128, 128));
            var rawImg = portRect.gameObject.AddComponent<RawImage>();
            Texture2D portTex = Resources.Load<Texture2D>(portraitResourcePath);
            if (portTex != null)
            {
                rawImg.texture = portTex;
                rawImg.color = Color.white;
            }
            else
            {
                rawImg.color = new Color(0.12f, 0.12f, 0.16f, 0.8f);
            }

            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onSelect?.Invoke());

            CreateMinimalButton(card, "PickBtn", "SELECT", new Vector2(56, -238), new Vector2(140, 32), onSelect);
        }

        private void ChooseClass(HeroClassType cls)
        {
            if (HunterStats.Instance != null)
                HunterStats.Instance.SelectHeroClass(cls);

            if (_charSelectOverlay != null)
                _charSelectOverlay.SetActive(false);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("levelup", 0.05f);
        }

        private RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        private Text CreateCrispText(Transform parent, string name, string content, int ptSize, TextAnchor align, Vector2 pos, Vector2 boxSize, Color color, FontStyle style = FontStyle.Normal)
        {
            // 3x Supersampled Font Rendering: eliminates blurry/chunky Roblox bitmap text!
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = pos;
            rect.sizeDelta = boxSize * 3f;
            rect.localScale = Vector3.one * HiDpiScale;

            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = ptSize * 3;
            txt.alignment = align;
            txt.color = color;
            txt.fontStyle = style;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;

            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(2.5f, -2.5f);
            return txt;
        }

        private void AddCrispOutline(Text txt)
        {
            if (txt == null) return;
            var outline = txt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.88f);
            outline.effectDistance = new Vector2(2.2f, -2.2f);
        }

        private void CreateVitalBarWithOverlay(
            Transform parent,
            string name,
            Vector2 pos,
            Vector2 size,
            Color fillCol,
            Color ghostCol,
            string tagLabel,
            Color tagColor,
            int textPtSize,
            out Image fillImg,
            out Image ghostImg,
            out Text valueLabel,
            bool addQuarterTicks = false)
        {
            var track = CreateRect(parent, name, new Vector2(0, 1), new Vector2(0, 1), pos, size);
            var tImg = track.gameObject.AddComponent<Image>();
            tImg.sprite = _vitalBarTrackSprite;
            tImg.type = Image.Type.Sliced;

            ghostImg = null;
            if (ghostCol.a > 0.01f)
            {
                var ghost = CreateRect(track, "GhostFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                ghost.offsetMin = new Vector2(2f, 2f);
                ghost.offsetMax = new Vector2(-2f, -2f);
                ghostImg = ghost.gameObject.AddComponent<Image>();
                ghostImg.sprite = _vitalBarFillSprite;
                ghostImg.color = ghostCol;
                ghostImg.type = Image.Type.Filled;
                ghostImg.fillMethod = Image.FillMethod.Horizontal;
            }

            var fill = CreateRect(track, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.offsetMin = new Vector2(2f, 2f);
            fill.offsetMax = new Vector2(-2f, -2f);
            fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.sprite = _vitalBarFillSprite;
            fillImg.color = fillCol;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;

            if (addQuarterTicks)
            {
                for (int q = 1; q <= 3; q++)
                {
                    float normX = q * 0.25f;
                    var tick = CreateRect(track, $"Tick_{q}", new Vector2(normX, 0f), new Vector2(normX, 1f), Vector2.zero, new Vector2(1.5f, 0f));
                    tick.pivot = new Vector2(0.5f, 0.5f);
                    tick.offsetMin = new Vector2(-0.75f, 1.5f);
                    tick.offsetMax = new Vector2(0.75f, -1.5f);
                    tick.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.02f, 0.03f, 0.72f);
                }
            }

            valueLabel = null;
            if (!string.IsNullOrEmpty(tagLabel))
            {
                var tagTxt = CreateCrispText(track, "Tag", tagLabel, textPtSize - 1, TextAnchor.MiddleLeft, new Vector2(8f, 0f), new Vector2(44f, size.y), tagColor, FontStyle.Bold);
                AddCrispOutline(tagTxt);

                valueLabel = CreateCrispText(track, "Value", "", textPtSize, TextAnchor.MiddleRight, new Vector2(52f, 0f), new Vector2(size.x - 60f, size.y), new Color(0.98f, 0.98f, 0.98f, 1f), FontStyle.Bold);
                AddCrispOutline(valueLabel);
            }
        }

        private void CreateEnamelBar(Transform parent, string name, Vector2 pos, Vector2 size, Color fillCol, out Image fillImg)
        {
            var track = CreateRect(parent, name, new Vector2(0, 1), new Vector2(0, 1), pos, size);
            var tImg = track.gameObject.AddComponent<Image>();
            tImg.sprite = _barTrackSprite;

            var fill = CreateRect(track, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.sprite = _glassBarSprite;
            fillImg.color = fillCol;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
        }

        private void CreateEnamelBarWithGhost(Transform parent, string name, Vector2 pos, Vector2 size, Color fillCol, Color ghostCol, out Image fillImg, out Image ghostImg)
        {
            var track = CreateRect(parent, name, new Vector2(0, 1), new Vector2(0, 1), pos, size);
            var tImg = track.gameObject.AddComponent<Image>();
            tImg.sprite = _barTrackSprite;

            var ghost = CreateRect(track, "GhostFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            ghost.offsetMin = Vector2.zero;
            ghost.offsetMax = Vector2.zero;
            ghostImg = ghost.gameObject.AddComponent<Image>();
            ghostImg.sprite = _glassBarSprite;
            ghostImg.color = ghostCol;
            ghostImg.type = Image.Type.Filled;
            ghostImg.fillMethod = Image.FillMethod.Horizontal;

            var fill = CreateRect(track, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.sprite = _glassBarSprite;
            fillImg.color = fillCol;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
        }

        private Text CreateRefinedStatRow(Transform parent, string key, float yPos, System.Action onAdd)
        {
            Text lbl = CreateCrispText(parent, $"Stat_{key}", key, 13, TextAnchor.MiddleLeft, new Vector2(44, yPos), new Vector2(310, 26), new Color(0.90f, 0.87f, 0.80f));
            CreateMinimalButton(parent, $"Btn_{key}", "+", new Vector2(372, yPos), new Vector2(44, 24), () =>
            {
                onAdd?.Invoke();
                if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("system", 0.05f);
            });
            return lbl;
        }

        private void CreateMinimalButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, System.Action onClick)
        {
            var rect = CreateRect(parent, name, new Vector2(0, 1), new Vector2(0, 1), pos, size);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = _filigreeModalSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(1.1f, 1.05f, 0.95f, 1f);

            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateCrispText(rect, "Txt", label, 12, TextAnchor.MiddleCenter, new Vector2(0, -3), new Vector2(size.x, size.y - 4), new Color(0.90f, 0.82f, 0.62f));
        }

        private void CreateHudMicroShortcut(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color textCol, System.Action onClick)
        {
            var rect = CreateRect(parent, name, new Vector2(0, 1), new Vector2(0, 1), pos, size);
            var hitImg = rect.gameObject.AddComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0.01f);
            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = hitImg;
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateCrispText(rect, "Txt", label, 9, TextAnchor.MiddleCenter, new Vector2(0, -1), size, textCol, FontStyle.Bold);
            txt.raycastTarget = false;
        }

        private void BuildHudFlaskSlot(
            Transform parent,
            string name,
            Vector2 pos,
            string keyLabel,
            Color accentCol,
            System.Action onClick,
            out Image iconImg,
            out Text chargeTxt)
        {
            var slot = CreateRect(parent, name, new Vector2(0, 0), new Vector2(0, 0), pos, new Vector2(44, 54));
            var bg = slot.gameObject.AddComponent<Image>();
            bg.sprite = _levelBadgeSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.85f, 0.85f, 0.90f, 0.90f);

            var btn = slot.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var icRect = CreateRect(slot, "Icon", new Vector2(0, 1), new Vector2(0, 1), new Vector2(6, -6), new Vector2(32, 38));
            iconImg = icRect.gameObject.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var keyTxt = CreateCrispText(slot, "Key", keyLabel, 8, TextAnchor.UpperLeft, new Vector2(4, -3), new Vector2(20, 12), accentCol, FontStyle.Bold);
            keyTxt.raycastTarget = false;
            AddCrispOutline(keyTxt);

            chargeTxt = CreateCrispText(slot, "Charges", "0/0", 8, TextAnchor.LowerRight, new Vector2(4, -39), new Vector2(36, 12), Color.white, FontStyle.Bold);
            chargeTxt.raycastTarget = false;
            AddCrispOutline(chargeTxt);
        }

        private void UpdateSkillMicroStrip(bool qUnlocked, bool rUnlocked, HunterController hc)
        {
            if (_microSkillStripRect == null || _quickPanelStripRect == null) return;

            bool anyUnlocked = qUnlocked || rUnlocked;
            if (_microSkillStripRect.gameObject.activeSelf != anyUnlocked)
                _microSkillStripRect.gameObject.SetActive(anyUnlocked);

            if (!anyUnlocked)
            {
                _quickPanelStripRect.anchoredPosition = new Vector2(28f, 48f);
                return;
            }

            bool bothUnlocked = qUnlocked && rUnlocked;
            _microSkillStripRect.sizeDelta = new Vector2(bothUnlocked ? 86f : 48f, 28f);
            _quickPanelStripRect.anchoredPosition = new Vector2(bothUnlocked ? 122f : 84f, 48f);

            if (_qKeyLabel != null && _qMicroBarRect != null)
            {
                _qKeyLabel.gameObject.SetActive(qUnlocked);
                _qMicroBarRect.gameObject.SetActive(qUnlocked);
                if (qUnlocked)
                {
                    _qKeyLabel.rectTransform.anchoredPosition = new Vector2(12f, -3f);
                    _qMicroBarRect.anchoredPosition = new Vector2(14f, -22f);
                    float qReady = 1f - Mathf.Clamp01(hc.SkillQReadyRemaining / Mathf.Max(0.1f, hc.ActiveSkillQCooldown));
                    _qCooldownFill.fillAmount = qReady;
                    _qKeyLabel.color = qReady >= 0.99f
                        ? new Color(0.92f, 0.86f, 0.72f, 0.95f)
                        : new Color(0.55f, 0.55f, 0.55f, 0.55f);
                }
            }

            if (_rKeyLabel != null && _rMicroBarRect != null)
            {
                _rKeyLabel.gameObject.SetActive(rUnlocked);
                _rMicroBarRect.gameObject.SetActive(rUnlocked);
                if (rUnlocked)
                {
                    float xOffset = qUnlocked ? 36f : 0f;
                    _rKeyLabel.rectTransform.anchoredPosition = new Vector2(12f + xOffset, -3f);
                    _rMicroBarRect.anchoredPosition = new Vector2(14f + xOffset, -22f);
                    float rReady = 1f - Mathf.Clamp01(hc.SkillRReadyRemaining / Mathf.Max(0.1f, hc.ActiveSkillRCooldown));
                    bool hasRMp = HunterStats.Instance == null || HunterStats.Instance.currentMP >= hc.ActiveSkillRMpCost;
                    _rCooldownFill.fillAmount = rReady;
                    _rKeyLabel.color = rReady >= 0.99f
                        ? (hasRMp ? new Color(0.92f, 0.86f, 0.72f, 0.95f) : new Color(0.46f, 0.62f, 0.78f, 0.70f))
                        : new Color(0.55f, 0.55f, 0.55f, 0.55f);
                }
            }
        }

        private void RefreshHudFlaskSlots()
        {
            var inv = InventoryManager.Instance;
            if (inv == null) return;
            UpdateSingleHudFlask(inv.GetEquipped(EquipmentSlot.HealthFlask), _hpFlaskHudIcon, _hpFlaskChargeText, new Color(1f, 0.55f, 0.55f), inv.HpFlaskCooldownRemaining);
            UpdateSingleHudFlask(inv.GetEquipped(EquipmentSlot.ManaFlask), _mpFlaskHudIcon, _mpFlaskChargeText, new Color(0.55f, 0.84f, 1f), inv.MpFlaskCooldownRemaining);
        }

        private static void UpdateSingleHudFlask(ItemInstance flask, Image iconImg, Text chargeTxt, Color activeCol, float cdRemaining)
        {
            if (iconImg == null || chargeTxt == null) return;
            if (flask == null)
            {
                iconImg.enabled = false;
                chargeTxt.text = "--";
                chargeTxt.color = new Color(0.55f, 0.55f, 0.55f);
                return;
            }
            iconImg.enabled = true;
            iconImg.sprite = ItemIconGenerator.GetIcon(flask);
            if (cdRemaining > 0.05f)
            {
                chargeTxt.text = $"{cdRemaining:F1}s";
                chargeTxt.color = new Color(0.95f, 0.78f, 0.36f);
                iconImg.color = new Color(0.45f, 0.45f, 0.45f, 0.75f);
                return;
            }
            var def = flask.GetDefinition();
            int maxC = def != null ? Mathf.Max(1, def.maxFlaskCharges) : 2;
            chargeTxt.text = $"{flask.flaskCharges}/{maxC}";
            chargeTxt.color = flask.flaskCharges > 0 ? activeCol : new Color(0.55f, 0.55f, 0.55f);
            iconImg.color = flask.flaskCharges > 0 ? Color.white : new Color(0.45f, 0.45f, 0.45f, 0.7f);
        }
    }
}
