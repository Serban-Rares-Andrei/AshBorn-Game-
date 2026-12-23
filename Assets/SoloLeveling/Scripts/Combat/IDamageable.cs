using SoloLeveling.Core;
using UnityEngine;

namespace SoloLeveling.Combat
{
    public interface IDamageable
    {
        void TakeHit(float damage, bool isCrit, Vector3 hitPoint, WeaponType weapon);
    }
}
