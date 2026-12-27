using System;
using System.Collections;
using SoloLeveling.Audio;
using SoloLeveling.Combat;
using SoloLeveling.Core;
using SoloLeveling.Inventory;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using SoloLeveling.World;
using UnityEngine;

public class BoarHealthAndXP : MonoBehaviour, IDamageable
{
    public static BoarHealthAndXP LastDamagedBoar { get; private set; }
    public static BoarHealthAndXP ActiveBoarBoss { get; private set; }
    public static float LastDamagedTime { get; private set; }

    [Header("Health, Armor & Rank Metadata")]
    public bool isBoss;
    public int enemyLevel = 1;
    public float enemyArmor = 0f;
    public EnemyRankCategory rankCategory = EnemyRankCategory.Normal;
    public string bossUniqueKey = "";

    public float maxHealth = 105f;
    public float currentHealth;
    [Range(0f, 1f)] public float stage1WoundThreshold = 0.70f;
    [Range(0f, 1f)] public float stage2WoundThreshold = 0.35f;

    [Header("HUD & Solo Leveling Metadata")]
    public string boarDisplayName = "Dreadfang Boar";
    public string rankLabel = "[E-RANK]";
    public long essenceReward = 8;

    [Header("Mesh References (auto-detected if left empty)")]
    public GameObject woundsStage1;
    public GameObject woundsStage2;
    public GameObject bakedXpParticlesMesh;
    public Animator animator;

    [Header("Blue XP Orbs Settings")]
    public Transform playerTarget;
    public int totalXpReward = 20;
    public int xpOrbCount = 10;
    public float dissolveDelay = 1.05f;
    public float burstRadius = 1.15f;
    public float hoverTime = 0.28f;
    public float orbSpeed = 11f;
    public Color xpOrbColor = new Color(0.15f, 0.72f, 1f, 1f);
    [HideInInspector] public bool deferDeathDissolveForCutscene;
    public int PendingCutsceneXp { get; private set; }
    private long _pendingCutsceneEssence;
    private int _pendingCutsceneResolvedLvl;
    private bool _cutsceneRenderersHidden;
    private bool _cutsceneXpAwarded;

    public event Action<int> OnXPCollected;
    public event Action<BoarHealthAndXP> OnBoarDied;
    public event Action<float> OnHealthRatioUpdated;

    public bool IsDead => _isDead;
    public bool IsProvoked(float windowSeconds = 14f) => !_isDead && (Time.time - _lastProvokedTime) <= windowSeconds;
    public void ClearProvoked() => _lastProvokedTime = -999f;

    private bool _isDead;
    private float _lastProvokedTime = -999f;
    private static Material _cachedXpMat;

    private void Awake()
    {
        currentHealth = maxHealth;
        if (isBoss)
        {
            ActiveBoarBoss = this;
            if (rankCategory < EnemyRankCategory.MiniBoss)
                rankCategory = EnemyRankCategory.Boss;
        }

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (woundsStage1 == null) woundsStage1 = FindChildByName(transform, "Boar_Wounds_Stage1");
        if (woundsStage2 == null) woundsStage2 = FindChildByName(transform, "Boar_Wounds_Stage2");
        if (bakedXpParticlesMesh == null) bakedXpParticlesMesh = FindChildByName(transform, "Boar_XP_Particles");

        if (bakedXpParticlesMesh != null)
            bakedXpParticlesMesh.SetActive(false);

        EnsurePlayerTarget();
        UpdateWoundVisuals();
    }

    private void OnEnable()
    {
        if (isBoss && !_isDead) ActiveBoarBoss = this;
    }

    private void OnDisable()
    {
        if (LastDamagedBoar == this)
            LastDamagedBoar = null;
        if (ActiveBoarBoss == this)
            ActiveBoarBoss = null;
    }

    private void OnDestroy()
    {
        if (LastDamagedBoar == this)
            LastDamagedBoar = null;
        if (ActiveBoarBoss == this)
            ActiveBoarBoss = null;
    }

    private void EnsurePlayerTarget()
    {
        if (playerTarget != null) return;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) playerTarget = p.transform;
    }

    /// <summary>
    /// Integrare directă cu sistemul de combat: aplică modificatorii situaționali plafonați, Lifesteal (50% vs Boss)
    /// și reducerea hiperbolică de armură a inamicului (cu Sunder / Hawkeye armor shred).
    /// </summary>
    public void TakeHit(float damage, bool isCrit, Vector3 hitPoint, WeaponType weapon)
    {
        if (_isDead || damage <= 0f) return;
        var bossAi = GetComponent<BoarBossEnemy>();
        if (bossAi != null && bossAi.IsInIntroCutscene) return;

        bool bossTarget = isBoss || rankCategory >= EnemyRankCategory.MiniBoss;
        if (HunterStats.Instance != null)
        {
            float hpRatio = maxHealth > 0f ? currentHealth / maxHealth : 1f;
            damage = HunterStats.Instance.ProcessDarkRootOutgoingHit(damage, hpRatio, isCrit, weapon, bossTarget, out _);
        }

        float armorPen = 0f;
        var debuff = EnemyStatusDebuff.Find(this);
        if (debuff != null)
        {
            armorPen = debuff.GetArmorPenetrationFraction();
        }

        float enemyDr = GameBalanceConfig.Instance.GetEnemyArmorDamageReduction(enemyArmor, Mathf.Max(1, enemyLevel), armorPen);
        float finalDamage = Mathf.Max(0.5f, damage * (1f - enemyDr));

        if (!EnemyStatusDebuff.IsStatusTickContext)
            _lastProvokedTime = Time.time;

        LastDamagedBoar = this;
        LastDamagedTime = Time.unscaledTime;
        FloatingTextManager.SpawnDamage(hitPoint + Vector3.up * 0.3f, finalDamage, isCrit);
        TakeDamage(finalDamage);
    }

    public void TakeDamage(float damage)
    {
        if (_isDead || damage <= 0f) return;
        var bossAi = GetComponent<BoarBossEnemy>();
        if (bossAi != null && bossAi.IsInIntroCutscene) return;

        if (!EnemyStatusDebuff.IsStatusTickContext)
            _lastProvokedTime = Time.time;

        LastDamagedBoar = this;
        LastDamagedTime = Time.unscaledTime;
        currentHealth = Mathf.Max(0f, currentHealth - damage);
        UpdateWoundVisuals();

        if (currentHealth <= 0f)
        {
            Die();
        }
        else if (animator != null)
        {
            animator.SetTrigger("TakeHit");
        }
    }

    public void UpdateWoundVisuals()
    {
        float hpPercent = maxHealth > 0f ? currentHealth / maxHealth : 0f;

        if (woundsStage1 != null)
            woundsStage1.SetActive(hpPercent <= stage1WoundThreshold);

        if (woundsStage2 != null)
            woundsStage2.SetActive(hpPercent <= stage2WoundThreshold);

        OnHealthRatioUpdated?.Invoke(hpPercent);
    }

    public void ResetHealthToFull()
    {
        if (_isDead) return;
        currentHealth = maxHealth;
        ClearProvoked();
        UpdateWoundVisuals();
    }

    private void Die()
    {
        _isDead = true;
        if (LastDamagedBoar == this) LastDamagedBoar = null;
        if (ActiveBoarBoss == this) ActiveBoarBoss = null;

        if (animator != null)
        {
            animator.SetBool("IsWalking", false);
            animator.SetBool("IsCharging", false);
            animator.ResetTrigger("ChargeAttack");
            animator.ResetTrigger("TakeHit");
            if (deferDeathDissolveForCutscene)
            {
                // Keep the Boss upright on his feet (never play the falling-on-side Death clip!)
                animator.ResetTrigger("Death");
                animator.SetTrigger("RoarEnrage");
                animator.speed = 0.50f;
            }
            else
            {
                animator.SetTrigger("Death");
            }
        }

        foreach (var col in GetComponentsInChildren<Collider>())
            col.enabled = false;

        CombatVFX.SpawnHitSparks(transform.position + Vector3.up * 0.85f, xpOrbColor, 10);

        var rabbitAi = GetComponent<WildRabbitEnemy>();
        var boarAi = GetComponent<DreadfangBoarEnemy>();
        string monsterKind = rabbitAi != null ? "rabbit" : "boar";
        int resolvedLvl = Mathf.Max(1, enemyLevel);
        if (rabbitAi != null) resolvedLvl = Mathf.Max(1, rabbitAi.monsterLevel);
        else if (boarAi != null) resolvedLvl = Mathf.Max(1, boarAi.monsterLevel);
        enemyLevel = resolvedLvl;

        int adjustedXp = totalXpReward;
        long delayedEssence = 0L;
        if (HunterStats.Instance != null)
        {
            var stats = HunterStats.Instance;
            stats.monstersDefeated++;

            float xpMult = stats.Balance.GetLevelDifferenceXpMultiplier(stats.level, resolvedLvl);
            adjustedXp = stats.ComputeAdjustedMonsterXp(totalXpReward, resolvedLvl, bossUniqueKey);

            if (essenceReward > 0 && xpMult > 0.01f)
            {
                delayedEssence = Math.Max(1L, (long)Mathf.Round(essenceReward * Mathf.Clamp01(xpMult)));
                if (!deferDeathDissolveForCutscene)
                    stats.AddEssence(delayedEssence);
            }

            if (!deferDeathDissolveForCutscene)
            {
                stats.NotifyEnemyKillHarvest(transform.position, resolvedLvl, rankCategory);

                if (rankCategory >= EnemyRankCategory.MiniBoss && !string.IsNullOrEmpty(bossUniqueKey))
                {
                    stats.MarkBossSlainInCurrentTier(bossUniqueKey);
                    stats.AdvanceWorldTier(boarDisplayName);
                }
            }
        }

        if (deferDeathDissolveForCutscene)
        {
            PendingCutsceneXp = adjustedXp;
            _pendingCutsceneEssence = delayedEssence;
            _pendingCutsceneResolvedLvl = resolvedLvl;
            OnBoarDied?.Invoke(this);
            return;
        }

        OnBoarDied?.Invoke(this);

        WorldLootDrop.SpawnMonsterLoot(monsterKind, resolvedLvl, rankCategory, transform.position + Vector3.up * 0.45f);

        StartCoroutine(DissolveIntoBlueXP(adjustedXp));
    }

    public void HideRenderersForCutsceneBeamTransform()
    {
        if (_cutsceneRenderersHidden) return;
        _cutsceneRenderersHidden = true;
        foreach (var rend in GetComponentsInChildren<Renderer>(true))
            rend.enabled = false;
    }

    public void AwardCutsceneRewardsAfterFinale(Vector3 xpBurstOrigin)
    {
        if (_cutsceneXpAwarded) return;
        _cutsceneXpAwarded = true;
        HideRenderersForCutsceneBeamTransform();

        if (HunterStats.Instance != null)
        {
            var stats = HunterStats.Instance;
            if (_pendingCutsceneEssence > 0)
                stats.AddEssence(_pendingCutsceneEssence);

            stats.NotifyEnemyKillHarvest(xpBurstOrigin, Mathf.Max(1, _pendingCutsceneResolvedLvl), rankCategory);

            if (rankCategory >= EnemyRankCategory.MiniBoss && !string.IsNullOrEmpty(bossUniqueKey))
            {
                stats.MarkBossSlainInCurrentTier(bossUniqueKey);
                stats.AdvanceWorldTier(boarDisplayName);
            }
        }

        int finalXpToAward = PendingCutsceneXp;
        if (finalXpToAward <= 0)
        {
            FloatingTextManager.SpawnText(xpBurstOrigin + Vector3.up * 0.85f, "+0 XP (Trivial)", new Color(0.58f, 0.60f, 0.65f), 20);
            Destroy(gameObject, 1.5f);
            return;
        }

        FloatingTextManager.SpawnText(xpBurstOrigin + Vector3.up * 0.85f, $"+{finalXpToAward} XP", xpOrbColor, 28);

        int count = Mathf.Clamp(xpOrbCount, 1, finalXpToAward);
        int xpPerOrb = finalXpToAward / count;
        int remainder = finalXpToAward - (xpPerOrb * count);

        for (int i = 0; i < count; i++)
        {
            int orbValue = xpPerOrb + (i < remainder ? 1 : 0);
            if (orbValue > 0)
                SpawnHomingXpOrb(xpBurstOrigin, orbValue, i * 0.028f);
        }

        Destroy(gameObject, 5.5f);
    }

    private IEnumerator DissolveIntoBlueXP(int finalXpToAward)
    {
        yield return new WaitForSeconds(dissolveDelay);

        Vector3 spawnOrigin = transform.position + Vector3.up * 0.55f;

        foreach (var rend in GetComponentsInChildren<Renderer>())
            rend.enabled = false;

        if (finalXpToAward <= 0)
        {
            FloatingTextManager.SpawnText(spawnOrigin + Vector3.up * 1.15f, "+0 XP (Trivial)", new Color(0.58f, 0.60f, 0.65f), 20);
            Destroy(gameObject, 1.0f);
            yield break;
        }

        FloatingTextManager.SpawnText(spawnOrigin + Vector3.up * 1.15f, $"+{finalXpToAward} XP", xpOrbColor, 26);

        int count = Mathf.Clamp(xpOrbCount, 1, finalXpToAward);
        int xpPerOrb = finalXpToAward / count;
        int remainder = finalXpToAward - (xpPerOrb * count);

        for (int i = 0; i < count; i++)
        {
            int orbValue = xpPerOrb + (i < remainder ? 1 : 0);
            if (orbValue > 0)
            {
                SpawnHomingXpOrb(spawnOrigin, orbValue, i * 0.03f);
            }
        }

        Destroy(gameObject, 4.5f);
    }

    private void SpawnHomingXpOrb(Vector3 origin, int xpValue, float extraDelay)
    {
        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "Blue_XP_Orb";
        Destroy(orb.GetComponent<Collider>());
        orb.transform.position = origin;
        orb.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.11f, 0.18f);

        Renderer r = orb.GetComponent<Renderer>();
        r.sharedMaterial = GetXpMaterial();

        TrailRenderer trail = orb.AddComponent<TrailRenderer>();
        trail.time = 0.24f;
        trail.startWidth = orb.transform.localScale.x * 0.75f;
        trail.endWidth = 0f;
        trail.sharedMaterial = GetXpMaterial();
        trail.startColor = xpOrbColor;
        trail.endColor = new Color(xpOrbColor.r, xpOrbColor.g, xpOrbColor.b, 0f);

        StartCoroutine(MoveOrbToPlayer(orb, origin, xpValue, extraDelay));
    }

    private IEnumerator MoveOrbToPlayer(GameObject orb, Vector3 origin, int xpValue, float extraDelay)
    {
        EnsurePlayerTarget();

        Vector3 burstDir = UnityEngine.Random.onUnitSphere;
        burstDir.y = Mathf.Abs(burstDir.y) * 0.9f + 0.35f;
        Vector3 burstPos = origin + burstDir.normalized * UnityEngine.Random.Range(burstRadius * 0.55f, burstRadius);

        float t = 0f;
        float burstDuration = 0.26f;
        while (t < burstDuration && orb != null)
        {
            t += Time.deltaTime;
            float eased = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / burstDuration), 3f);
            orb.transform.position = Vector3.Lerp(origin, burstPos, eased);
            yield return null;
        }

        yield return new WaitForSeconds(hoverTime + extraDelay);

        float speed = orbSpeed * 0.45f;
        float life = 0f;
        while (orb != null && life < 3.5f)
        {
            life += Time.deltaTime;
            speed += Time.deltaTime * 22f;

            if (playerTarget == null) EnsurePlayerTarget();

            Vector3 targetPos = playerTarget != null
                ? playerTarget.position + Vector3.up * 1.1f
                : origin + Vector3.up * 2.5f;

            orb.transform.position = Vector3.MoveTowards(orb.transform.position, targetPos, speed * Time.deltaTime);

            if (Vector3.Distance(orb.transform.position, targetPos) < 0.28f)
            {
                AwardOrbXp(xpValue);
                if (ProceduralSFX.Instance != null)
                    ProceduralSFX.Instance.Play("system", 0.02f);
                Destroy(orb);
                yield break;
            }
            yield return null;
        }

        AwardOrbXp(xpValue);
        if (orb != null) Destroy(orb);
    }

    private void AwardOrbXp(int xpValue)
    {
        if (xpValue <= 0) return;
        OnXPCollected?.Invoke(xpValue);
        if (HunterStats.Instance != null)
        {
            // xpValue is already adjusted for level-difference anti-farming at death time
            HunterStats.Instance.AddXP(xpValue, 0);
        }
    }

    private Material GetXpMaterial()
    {
        if (_cachedXpMat != null) return _cachedXpMat;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        _cachedXpMat = new Material(sh);
        if (_cachedXpMat.HasProperty("_BaseColor")) _cachedXpMat.SetColor("_BaseColor", xpOrbColor);
        if (_cachedXpMat.HasProperty("_Color")) _cachedXpMat.SetColor("_Color", xpOrbColor);
        if (_cachedXpMat.HasProperty("_EmissionColor"))
        {
            _cachedXpMat.EnableKeyword("_EMISSION");
            _cachedXpMat.SetColor("_EmissionColor", xpOrbColor * 3.5f);
        }
        return _cachedXpMat;
    }

    private static GameObject FindChildByName(Transform parent, string targetName)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == targetName) return child.gameObject;
        }
        return null;
    }

    [ContextMenu("Test: Scade 35% Viata")]
    private void TestDamage() => TakeDamage(maxHealth * 0.35f);
}
