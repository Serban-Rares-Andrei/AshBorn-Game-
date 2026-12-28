using System.Collections.Generic;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Visuals;
using UnityEngine;

namespace SoloLeveling.Combat
{
    public class Projectile : MonoBehaviour
    {
        public float speed = 38f;
        public float damage = 15f;
        public bool isCrit = false;
        public WeaponType weaponType = WeaponType.Bow;
        public bool spinVisual = false;
        public bool darkEmpower = false;
        public int remainingPierces = 0;
        public bool applyHawkeyeMarkOnHit = false;
        public bool isGiantShuriken = false;
        public float giantImpactAoERadius = 0f;
        public float giantImpactAoEDamage = 0f;
        public Transform homingTarget;
        public float lifeTime = 3.2f;

        private Vector3 _velocity;
        private Vector3 _launchOrigin;
        private bool _hit;
        private readonly HashSet<IDamageable> _alreadyHitTargets = new HashSet<IDamageable>();

        public void Launch(Vector3 direction, float dmg, bool crit, WeaponType wType, float projSpeed, bool spin)
        {
            _launchOrigin = transform.position;
            speed = projSpeed;
            _velocity = direction.normalized * projSpeed;
            damage = dmg;
            isCrit = crit;
            weaponType = wType;
            spinVisual = spin;
            if (direction.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(direction.normalized);
            }
            Destroy(gameObject, lifeTime);
        }

        private const float ShurikenHitRadius = 0.22f;
        private const float GiantShurikenHitRadius = 0.56f;

        private void Update()
        {
            if (_hit) return;

            float dt = Time.deltaTime;
            if (homingTarget != null)
            {
                Vector3 desired = ((homingTarget.position + Vector3.up * 1.1f) - transform.position).normalized * speed;
                _velocity = Vector3.Slerp(_velocity, desired, 9.5f * dt);
            }
            else if (weaponType == WeaponType.Bow)
            {
                _velocity.y -= 2.2f * dt;
            }

            Vector3 step = _velocity * dt;
            float dist = step.magnitude;
            if (dist > 0.0001f)
            {
                if (weaponType == WeaponType.Shuriken)
                {
                    if (CheckShurikenImpact(step / dist, dist))
                    {
                        return;
                    }
                }
                else if (Physics.Raycast(transform.position, step / dist, out RaycastHit hit, dist + 0.35f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (!hit.collider.CompareTag("Player"))
                    {
                        var dmgTarget = hit.collider.GetComponentInParent<IDamageable>();
                        if (dmgTarget != null && _alreadyHitTargets.Contains(dmgTarget))
                        {
                            transform.position = hit.point + (_velocity.normalized * 0.45f);
                            return;
                        }
                        HandleImpact(hit.collider, hit.point, dmgTarget);
                        return;
                    }
                }
            }

            transform.position += step;
            if (spinVisual)
            {
                float spinRate = isGiantShuriken ? 1680f : 1260f;
                transform.Rotate(0f, spinRate * dt, 0f, Space.Self);
            }
            else if (_velocity.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(_velocity.normalized);
            }
        }

        private static bool IsDeadOrInvalidDamageable(IDamageable dmgTarget)
        {
            if (dmgTarget == null) return true;
            if (dmgTarget is BoarHealthAndXP boar && boar.IsDead) return true;
            if (dmgTarget is SoloLeveling.World.WitchFlyingHatMinion hat && hat.IsDead) return true;
            if (dmgTarget is SoloLeveling.Training.ThrownAppleTarget apple && apple.IsHit) return true;
            if (dmgTarget is SoloLeveling.Training.TrainingTarget target && target.IsHit) return true;
            return false;
        }

        private bool CheckShurikenImpact(Vector3 dir, float dist)
        {
            // 1. Exact raycast for solid world obstacles (walls, terrain, props) so blades do not clip past corners
            float bestSolidDist = float.MaxValue;
            RaycastHit bestSolidHit = default;
            RaycastHit[] rayHits = Physics.RaycastAll(transform.position, dir, dist + 0.20f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < rayHits.Length; i++)
            {
                Collider col = rayHits[i].collider;
                if (col == null || col.CompareTag("Player")) continue;
                var dmgTarget = col.GetComponentInParent<IDamageable>();
                if (col.isTrigger && dmgTarget == null) continue;
                if (dmgTarget != null) continue;

                if (rayHits[i].distance < bestSolidDist)
                {
                    bestSolidDist = rayHits[i].distance;
                    bestSolidHit = rayHits[i];
                }
            }

            // 2. Blade-width spherecast for IDamageable targets (supports both solid and trigger hitboxes)
            float bestDmgDist = float.MaxValue;
            Collider bestDmgCol = null;
            IDamageable bestDmgTarget = null;
            Vector3 bestDmgPoint = Vector3.zero;

            float shurikenRadius = isGiantShuriken ? GiantShurikenHitRadius : ShurikenHitRadius;
            RaycastHit[] sphereHits = Physics.SphereCastAll(transform.position, shurikenRadius, dir, dist + 0.25f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < sphereHits.Length; i++)
            {
                Collider col = sphereHits[i].collider;
                if (col == null || col.CompareTag("Player")) continue;

                var dmgTarget = col.GetComponentInParent<IDamageable>();
                if (IsDeadOrInvalidDamageable(dmgTarget)) continue;
                if (_alreadyHitTargets.Contains(dmgTarget)) continue;

                float hitDist = sphereHits[i].distance;
                if (hitDist > bestSolidDist + 0.10f) continue;

                if (hitDist < bestDmgDist)
                {
                    bestDmgDist = hitDist;
                    bestDmgCol = col;
                    bestDmgTarget = dmgTarget;
                    bestDmgPoint = hitDist <= 0.0001f ? col.ClosestPoint(transform.position) : sphereHits[i].point;
                }
            }

            if (bestDmgTarget != null)
            {
                HandleImpact(bestDmgCol, bestDmgPoint, bestDmgTarget);
                return true;
            }

            if (bestSolidHit.collider != null)
            {
                HandleImpact(bestSolidHit.collider, bestSolidHit.point, null);
                return true;
            }

            return false;
        }

        private void HandleImpact(Collider col, Vector3 point, IDamageable dmgTarget)
        {
            if (dmgTarget != null)
            {
                _alreadyHitTargets.Add(dmgTarget);
                float hitDmg = damage;
                float travelDist = Vector3.Distance(_launchOrigin, point);

                if (HunterStats.Instance != null)
                {
                    var b = HunterStats.Instance.SkillBonuses;
                    float situationalMult = 1f;
                    if (weaponType == WeaponType.Bow && b.archerLongshotMaxBonus > 0f && travelDist > 10f)
                    {
                        float longT = Mathf.Clamp01((travelDist - 10f) / 18f);
                        situationalMult += longT * b.archerLongshotMaxBonus;
                    }
                    else if (weaponType == WeaponType.Shuriken && b.ninjaPointBlankBonus > 0f && travelDist <= 7.2f)
                    {
                        situationalMult += b.ninjaPointBlankBonus;
                    }

                    var debuff = EnemyStatusDebuff.Find(dmgTarget);
                    if (debuff != null)
                    {
                        situationalMult += (debuff.GetIncomingDamageMultiplier(weaponType) - 1f);
                    }

                    hitDmg *= Mathf.Clamp(situationalMult, 1f, HunterStats.Instance.Balance.maxSituationalDamageMultiplier);

                    HunterStats.Instance.OnSkillTreeHitFeedback(weaponType, isCrit);
                    if (darkEmpower) HunterStats.Instance.IsDarkSkillContext = true;
                }

                try
                {
                    dmgTarget.TakeHit(hitDmg, isCrit, point, weaponType);
                }
                finally
                {
                    if (darkEmpower && HunterStats.Instance != null)
                        HunterStats.Instance.IsDarkSkillContext = false;
                }

                if (HunterStats.Instance != null)
                {
                    var b = HunterStats.Instance.SkillBonuses;
                    if (weaponType == WeaponType.Bow && b.archerHawkeyeMark && (isCrit || applyHawkeyeMarkOnHit))
                    {
                        EnemyStatusDebuff.GetOrAdd(dmgTarget)?.ApplyHawkeyeMark();
                    }
                    if (weaponType == WeaponType.Shuriken && b.ninjaVenomBleedRatio > 0f)
                    {
                        EnemyStatusDebuff.GetOrAdd(dmgTarget)?.ApplyVenom(dmgTarget, hitDmg * b.ninjaVenomBleedRatio, 3.0f);
                    }
                }

                if (isGiantShuriken)
                {
                    CombatVFX.SpawnNinjaGiantShurikenImpact(point, _velocity, isCrit);
                    if (ProceduralSFX.Instance != null)
                        ProceduralSFX.Instance.Play(isCrit ? "crit" : "leap_slam", 0.04f);
                }
                else
                {
                    CombatVFX.SpawnHitSparks(point, darkEmpower ? new Color(0.72f, 0.28f, 0.96f) : (isCrit ? new Color(1f, 0.85f, 0.2f) : new Color(0.3f, 0.9f, 1f)), isCrit ? 8 : 5);
                    if (ProceduralSFX.Instance != null)
                        ProceduralSFX.Instance.Play(isCrit ? "crit" : "hit");
                }

                if (remainingPierces > 0)
                {
                    remainingPierces--;
                    transform.position = point + _velocity.normalized * 0.65f;
                    return;
                }

                if (isGiantShuriken) TriggerGiantShurikenSplash(point);
                _hit = true;
                Destroy(gameObject);
            }
            else
            {
                _hit = true;
                if (isGiantShuriken)
                {
                    CombatVFX.SpawnNinjaGiantShurikenImpact(point, _velocity, false);
                    TriggerGiantShurikenSplash(point);
                    if (ProceduralSFX.Instance != null) ProceduralSFX.Instance.Play("leap_slam", 0.08f);
                }
                else
                {
                    CombatVFX.SpawnHitSparks(point, new Color(0.7f, 0.85f, 1f), 3);
                }
                Destroy(gameObject);
            }
        }

        private void TriggerGiantShurikenSplash(Vector3 center)
        {
            if (giantImpactAoERadius <= 0.1f || giantImpactAoEDamage <= 0f) return;

            Collider[] cols = Physics.OverlapSphere(center, giantImpactAoERadius, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null || c.CompareTag("Player")) continue;
                var splashTarget = c.GetComponentInParent<IDamageable>();
                if (IsDeadOrInvalidDamageable(splashTarget)) continue;
                if (!_alreadyHitTargets.Add(splashTarget)) continue;

                Vector3 splashPt = c.ClosestPoint(center);
                splashTarget.TakeHit(giantImpactAoEDamage, false, splashPt, WeaponType.Shuriken);
                if (HunterStats.Instance != null)
                {
                    HunterStats.Instance.OnSkillTreeHitFeedback(WeaponType.Shuriken, false);
                    if (HunterStats.Instance.SkillBonuses.ninjaVenomBleedRatio > 0f)
                    {
                        EnemyStatusDebuff.GetOrAdd(splashTarget)?.ApplyVenom(
                            splashTarget,
                            giantImpactAoEDamage * HunterStats.Instance.SkillBonuses.ninjaVenomBleedRatio,
                            3.0f);
                    }
                }
                CombatVFX.SpawnHitSparks(splashPt, new Color(0.98f, 0.22f, 0.20f), 8);
            }
        }
    }
}
