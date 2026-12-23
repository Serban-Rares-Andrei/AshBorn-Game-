using SoloLeveling.Core;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;

namespace SoloLeveling.Combat
{
    /// <summary>
    /// Lightweight runtime debuff tracker attached to damageable enemies for
    /// Knight Sunder Armor, Archer Hawkeye Mark, and Ninja Crimson Venom/Bleed.
    /// </summary>
    public class EnemyStatusDebuff : MonoBehaviour
    {
        public static bool IsStatusTickContext { get; private set; }

        private IDamageable _target;
        private float _sunderTimer;
        private float _sunderBonus = 0.16f;
        private float _hawkeyeTimer;
        private float _hawkeyeBonus = 0.14f;

        private float _venomTimer;
        private float _venomTickTimer;
        private float _venomDmgPerTick;

        public float GetIncomingDamageMultiplier(WeaponType weapon)
        {
            float mult = 1f;
            if (_sunderTimer > 0f) mult += _sunderBonus;
            if (_hawkeyeTimer > 0f && weapon == WeaponType.Bow) mult += _hawkeyeBonus;
            return mult;
        }

        public static EnemyStatusDebuff GetOrAdd(IDamageable target)
        {
            if (target is Component comp && comp != null)
            {
                var debuff = comp.GetComponent<EnemyStatusDebuff>();
                if (debuff == null) debuff = comp.gameObject.AddComponent<EnemyStatusDebuff>();
                debuff._target = target;
                return debuff;
            }
            return null;
        }

        public static EnemyStatusDebuff Find(IDamageable target)
        {
            if (target is Component comp && comp != null)
            {
                return comp.GetComponent<EnemyStatusDebuff>();
            }
            return null;
        }

        public void ApplySunder(float duration = 4.0f, float bonusRatio = 0.16f)
        {
            bool fresh = _sunderTimer <= 0f;
            _sunderTimer = Mathf.Max(_sunderTimer, duration);
            _sunderBonus = Mathf.Max(_sunderBonus, bonusRatio);
            if (fresh)
            {
                FloatingTextManager.SpawnText(transform.position + Vector3.up * 1.9f, "SUNDERED", new Color(1.0f, 0.62f, 0.28f), 17);
            }
        }

        public void ApplyHawkeyeMark(float duration = 5.0f, float bonusRatio = 0.14f)
        {
            bool fresh = _hawkeyeTimer <= 0f;
            _hawkeyeTimer = Mathf.Max(_hawkeyeTimer, duration);
            _hawkeyeBonus = Mathf.Max(_hawkeyeBonus, bonusRatio);
            if (fresh)
            {
                FloatingTextManager.SpawnText(transform.position + Vector3.up * 2.0f, "MARKED", new Color(0.55f, 1.0f, 0.64f), 17);
            }
        }

        public void ApplyVenom(IDamageable target, float totalDamage, float duration = 3.0f)
        {
            _target = target;
            int ticks = 5;
            float perTick = Mathf.Max(0.8f, totalDamage / ticks);
            _venomDmgPerTick = Mathf.Max(_venomDmgPerTick, perTick);
            bool fresh = _venomTimer <= 0f;
            _venomTimer = duration;
            if (fresh)
            {
                _venomTickTimer = 0.60f;
                FloatingTextManager.SpawnText(transform.position + Vector3.up * 1.85f, "VENOM", new Color(0.95f, 0.30f, 0.42f), 17);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_sunderTimer > 0f) _sunderTimer -= dt;
            if (_hawkeyeTimer > 0f) _hawkeyeTimer -= dt;

            if (_venomTimer > 0f)
            {
                _venomTimer -= dt;
                _venomTickTimer -= dt;
                if (_venomTickTimer <= 0f)
                {
                    _venomTickTimer = 0.60f;
                    DealVenomTick();
                }
            }
        }

        private void DealVenomTick()
        {
            if (_target == null) return;
            if (_target is BoarHealthAndXP boar && boar.IsDead)
            {
                _venomTimer = 0f;
                return;
            }

            Vector3 pt = transform.position + Vector3.up * 0.9f;
            CombatVFX.SpawnHitSparks(pt, new Color(0.92f, 0.22f, 0.38f), 3);

            IsStatusTickContext = true;
            try
            {
                _target.TakeHit(_venomDmgPerTick, false, pt, WeaponType.Shuriken);
            }
            finally
            {
                IsStatusTickContext = false;
            }
        }
    }
}
