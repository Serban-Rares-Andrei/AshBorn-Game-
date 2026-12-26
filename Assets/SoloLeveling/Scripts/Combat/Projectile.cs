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
            if (dist > 0.0001f && Physics.Raycast(transform.position, step / dist, out RaycastHit hit, dist + 0.35f, ~0, QueryTriggerInteraction.Ignore))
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

            transform.position += step;
            if (spinVisual)
            {
                transform.Rotate(0f, 1260f * dt, 0f, Space.Self);
            }
            else if (_velocity.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(_velocity.normalized);
            }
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

                CombatVFX.SpawnHitSparks(point, darkEmpower ? new Color(0.72f, 0.28f, 0.96f) : (isCrit ? new Color(1f, 0.85f, 0.2f) : new Color(0.3f, 0.9f, 1f)), isCrit ? 8 : 5);
                if (ProceduralSFX.Instance != null)
                {
                    ProceduralSFX.Instance.Play(isCrit ? "crit" : "hit");
                }

                if (remainingPierces > 0)
                {
                    remainingPierces--;
                    transform.position = point + _velocity.normalized * 0.65f;
                    return;
                }

                _hit = true;
                Destroy(gameObject);
            }
            else
            {
                _hit = true;
                CombatVFX.SpawnHitSparks(point, new Color(0.7f, 0.85f, 1f), 3);
                Destroy(gameObject);
            }
        }
    }
}
