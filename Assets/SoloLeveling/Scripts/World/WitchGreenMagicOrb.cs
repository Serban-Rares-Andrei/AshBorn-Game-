using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.Visuals;
using UnityEngine;

namespace SoloLeveling.World
{
    /// <summary>
    /// Power 1 Projectile: Cursed Emerald Magic Bolt fired from the Cabin Witch's gnarled wand.
    /// Features glowing green brew core, orbiting hex ring, emerald trail, point light, and subtle arcane homing.
    /// </summary>
    public class WitchGreenMagicOrb : MonoBehaviour
    {
        public float speed = 15.5f;
        public float damage = 13f;
        public int attackerLevel = 5;
        public float homingStrength = 2.4f;
        public float maxLifetime = 4.2f;
        public float hitRadius = 0.58f;

        private Vector3 _direction;
        private Transform _target;
        private Transform _owner;
        private Transform _orbitRing;
        private float _aliveTime;
        private bool _exploded;

        private static Material _coreMat;
        private static Material _ringMat;
        private static Material _trailMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _coreMat = null;
            _ringMat = null;
            _trailMat = null;
        }

        public static WitchGreenMagicOrb Spawn(
            Vector3 origin,
            Vector3 direction,
            Transform target,
            Transform owner,
            float damage,
            float speed = 15.5f,
            float homingStrength = 2.3f,
            int attackerLevel = 5)
        {
            var go = new GameObject("Witch_GreenMagic_Bolt");
            go.transform.position = origin;
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.forward;
            go.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);

            var orb = go.AddComponent<WitchGreenMagicOrb>();
            orb._direction = direction.normalized;
            orb._target = target;
            orb._owner = owner;
            orb.damage = damage;
            orb.speed = speed;
            orb.homingStrength = homingStrength;
            orb.attackerLevel = attackerLevel;
            orb.BuildVisuals();
            return orb;
        }

        private void BuildVisuals()
        {
            EnsureMaterials();

            // Inner blazing emerald magic sphere
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "EmeraldCore";
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(transform, false);
            core.transform.localScale = new Vector3(0.32f, 0.32f, 0.46f);
            core.GetComponent<Renderer>().sharedMaterial = _coreMat;

            // Spinning arcane rune shards around the green orb
            var ringRoot = new GameObject("HexOrbit");
            ringRoot.transform.SetParent(transform, false);
            _orbitRing = ringRoot.transform;

            for (int i = 0; i < 3; i++)
            {
                float ang = i * (Mathf.PI * 2f / 3f);
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = $"HexShard_{i}";
                Destroy(shard.GetComponent<Collider>());
                shard.transform.SetParent(_orbitRing, false);
                shard.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.26f, Mathf.Sin(ang) * 0.26f, 0f);
                shard.transform.localRotation = Quaternion.Euler(35f, 45f, ang * Mathf.Rad2Deg);
                shard.transform.localScale = new Vector3(0.09f, 0.09f, 0.16f);
                shard.GetComponent<Renderer>().sharedMaterial = i == 0 ? _ringMat : _coreMat;
            }

            // Glowing emerald magic trail
            var trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.34f;
            trail.startWidth = 0.28f;
            trail.endWidth = 0.0f;
            trail.minVertexDistance = 0.08f;
            trail.sharedMaterial = _trailMat;
            trail.startColor = new Color(0.18f, 1.0f, 0.44f, 0.92f);
            trail.endColor = new Color(0.45f, 0.18f, 0.95f, 0.0f);

            // Dynamic emerald point light
            var lightGo = new GameObject("GreenMagicLight");
            lightGo.transform.SetParent(transform, false);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(0.20f, 1.0f, 0.42f);
            pt.range = 4.8f;
            pt.intensity = 2.4f;
            pt.shadows = LightShadows.None;
        }

        private static void EnsureMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (_coreMat == null)
            {
                _coreMat = new Material(urpLit) { name = "WitchGreenBoltCore_Mat", hideFlags = HideFlags.DontUnloadUnusedAsset };
                Color c = new Color(0.16f, 0.98f, 0.38f, 1f);
                if (_coreMat.HasProperty("_BaseColor")) _coreMat.SetColor("_BaseColor", c);
                if (_coreMat.HasProperty("_Color")) _coreMat.SetColor("_Color", c);
                _coreMat.EnableKeyword("_EMISSION");
                if (_coreMat.HasProperty("_EmissionColor")) _coreMat.SetColor("_EmissionColor", c * 5.2f);
            }

            if (_ringMat == null)
            {
                _ringMat = new Material(urpLit) { name = "WitchHexShard_Mat", hideFlags = HideFlags.DontUnloadUnusedAsset };
                Color v = new Color(0.58f, 0.20f, 0.98f, 1f);
                if (_ringMat.HasProperty("_BaseColor")) _ringMat.SetColor("_BaseColor", v);
                if (_ringMat.HasProperty("_Color")) _ringMat.SetColor("_Color", v);
                _ringMat.EnableKeyword("_EMISSION");
                if (_ringMat.HasProperty("_EmissionColor")) _ringMat.SetColor("_EmissionColor", v * 4.0f);
            }

            if (_trailMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Particles/Standard Unlit")
                         ?? Shader.Find("Sprites/Default");
                _trailMat = new Material(sh) { name = "WitchGreenTrail_Mat", hideFlags = HideFlags.DontUnloadUnusedAsset };
                if (_trailMat.HasProperty("_BaseColor")) _trailMat.SetColor("_BaseColor", new Color(0.22f, 1.0f, 0.46f, 0.9f));
            }
        }

        private void Update()
        {
            if (_exploded) return;

            float dt = Time.deltaTime;
            _aliveTime += dt;
            if (_aliveTime >= maxLifetime)
            {
                Explode(transform.position, hitPlayer: false);
                return;
            }

            if (_orbitRing != null)
                _orbitRing.Rotate(0f, 0f, 540f * dt, Space.Self);

            // Subtle fair homing toward player torso during initial flight
            if (_target != null && homingStrength > 0.01f && _aliveTime < 1.35f)
            {
                Vector3 aimPoint = _target.position + Vector3.up * 1.05f;
                Vector3 toTarget = aimPoint - transform.position;
                if (toTarget.sqrMagnitude > 0.25f)
                {
                    _direction = Vector3.Slerp(_direction, toTarget.normalized, homingStrength * dt).normalized;
                }
            }

            Vector3 step = _direction * (speed * dt);
            Vector3 nextPos = transform.position + step;

            // Check player proximity hit
            Transform playerTf = _target != null
                ? _target
                : (HunterController.Instance != null ? HunterController.Instance.transform : null);

            if (playerTf != null)
            {
                Vector3 playerCenter = playerTf.position + Vector3.up * 1.0f;
                if (Vector3.Distance(nextPos, playerCenter) <= hitRadius + 0.38f)
                {
                    Explode(nextPos, hitPlayer: true);
                    return;
                }
            }

            // Check environment / terrain impact
            float terrainY = WorldHeightField.GetHeight(nextPos.x, nextPos.z);
            if (nextPos.y <= terrainY + 0.08f)
            {
                Explode(new Vector3(nextPos.x, terrainY + 0.12f, nextPos.z), hitPlayer: false);
                return;
            }

            if (step.sqrMagnitude > 0.0001f &&
                Physics.Raycast(transform.position, _direction, out RaycastHit hit, step.magnitude + 0.22f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (_owner == null || !hit.transform.IsChildOf(_owner))
                {
                    if (hit.collider.CompareTag("Player") || hit.transform.GetComponentInParent<HunterController>() != null)
                    {
                        Explode(hit.point, hitPlayer: true);
                        return;
                    }

                    if (hit.transform.GetComponentInParent<WitchFlyingHatMinion>() == null)
                    {
                        Explode(hit.point, hitPlayer: false);
                        return;
                    }
                }
            }

            transform.position = nextPos;
            if (_direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(_direction, Vector3.up);
        }

        private void Explode(Vector3 impactPos, bool hitPlayer)
        {
            if (_exploded) return;
            _exploded = true;

            if (hitPlayer && HunterStats.Instance != null)
            {
                HunterStats.Instance.TakeDamage(damage, attackerLevel, isBossHeavyAttack: true);
            }

            Color emerald = new Color(0.18f, 1.0f, 0.42f);
            CombatVFX.SpawnHitSparks(impactPos, emerald, hitPlayer ? 14 : 8);
            CombatVFX.SpawnShockwaveRing(impactPos, emerald, hitPlayer ? 1.85f : 1.15f, 0.24f);

            if (ProceduralSFX.Instance != null)
                ProceduralSFX.Instance.Play(hitPlayer ? "hit" : "swing", 0.06f);

            Destroy(gameObject);
        }
    }
}
