using System.Collections.Generic;
using SoloLeveling.Combat;
using SoloLeveling.Core;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoloLeveling.Training
{
    public enum RangeMode
    {
        Archery,
        Shuriken
    }

    public class TrainingTarget : MonoBehaviour, IDamageable
    {
        public TargetRangeMinigame owner;
        public bool moveHorizontal;
        public float moveSpeed = 3.0f;
        private Vector3 _origin;
        private float _phase;
        private Transform _player;

        private void Start()
        {
            _origin = transform.position;
            _phase = Random.Range(0f, Mathf.PI * 2f);
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }

        private void Update()
        {
            if (moveHorizontal)
            {
                float offset = Mathf.Sin(Time.time * moveSpeed + _phase) * 3.4f;
                float bob = Mathf.Cos(Time.time * (moveSpeed * 0.7f) + _phase) * 0.4f;
                transform.position = _origin + Vector3.right * offset + Vector3.up * bob;
            }

            if (_player != null)
            {
                Vector3 dir = _player.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(dir);
                }
            }
        }

        public void TakeHit(float damage, bool isCrit, Vector3 hitPoint, WeaponType weapon)
        {
            CombatVFX.SpawnHitSparks(transform.position, new Color(0.95f, 0.78f, 0.35f), 8);
            FloatingTextManager.SpawnText(transform.position + Vector3.up * 0.3f, isCrit ? "+2" : "+1", new Color(0.92f, 0.82f, 0.48f), 19);

            if (owner != null)
            {
                owner.OnTargetDestroyed(this, isCrit, weapon);
            }
            Destroy(gameObject);
        }
    }

    public class TargetRangeMinigame : MonoBehaviour
    {
        public RangeMode mode = RangeMode.Archery;
        public float interactRadius = 2.7f;
        public Material bullseyeMaterial;
        public Material frameMaterial;
        public Transform spawnAnchor;

        private Transform _player;
        private bool _active;
        private float _timer;
        private int _score;
        private bool _showingPrompt;
        private int _bonusStatEarned;
        private readonly List<GameObject> _activeTargets = new List<GameObject>();

        private void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }

        private void Update()
        {
            if (_active)
            {
                _timer -= Time.deltaTime;
                _activeTargets.RemoveAll(t => t == null);
                int desiredCount = mode == RangeMode.Archery ? 3 : 4;
                while (_activeTargets.Count < desiredCount)
                {
                    SpawnTarget();
                }

                if (SystemUI.Instance != null)
                {
                    string title = mode == RangeMode.Archery ? "ARCHERY TRIAL" : "THROWING BLADE TRIAL";
                    SystemUI.Instance.SetMinigameHUD(true, title, $"{_timer:F1}s   ·   Score: {_score}");
                }

                if (_timer <= 0f)
                {
                    EndMinigame();
                }
                return;
            }

            if (_player != null && Vector3.Distance(transform.position, _player.position) <= interactRadius)
            {
                _showingPrompt = true;
                if (SystemUI.Instance != null)
                {
                    string label = mode == RangeMode.Archery
                        ? "[E]  Begin Archery Trial"
                        : "[E]  Begin Throwing Blade Trial";
                    SystemUI.Instance.ShowInteractPrompt(label);
                }

                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                {
                    _showingPrompt = false;
                    StartMinigame();
                }
            }
            else if (_showingPrompt)
            {
                _showingPrompt = false;
                if (SystemUI.Instance != null) SystemUI.Instance.ShowInteractPrompt("");
            }
        }

        private void StartMinigame()
        {
            _active = true;
            _timer = mode == RangeMode.Archery ? 22f : 18f;
            _score = 0;

            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.SwitchWeapon(mode == RangeMode.Archery ? WeaponType.Bow : WeaponType.Shuriken);
            }

            if (SystemUI.Instance != null) SystemUI.Instance.ShowInteractPrompt("");
        }

        private void SpawnTarget()
        {
            Vector3 center = spawnAnchor != null ? spawnAnchor.position : transform.position + transform.forward * 12f;
            Vector3 offset = mode == RangeMode.Archery
                ? new Vector3(Random.Range(-6.0f, 6.0f), Random.Range(1.6f, 4.4f), Random.Range(-1.5f, 4.5f))
                : new Vector3(Random.Range(-5.5f, 5.5f), Random.Range(1.3f, 3.8f), Random.Range(-2.5f, 2.5f));

            float diameter = mode == RangeMode.Archery ? 1.25f : 0.98f;

            var root = new GameObject("BullseyeTarget");
            root.transform.position = center + offset;
            var hitSphere = root.AddComponent<SphereCollider>();
            hitSphere.radius = diameter * 0.54f;

            ModelBuilder.CreateArmorMeshPart(
                ArmorShape.FlatCircularDisc,
                root.transform,
                "TargetDisc",
                Vector3.zero,
                new Vector3(diameter, 1f, diameter),
                bullseyeMaterial,
                Quaternion.Euler(90f, 0f, 0f));

            var backing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            backing.name = "TargetFrame";
            backing.transform.SetParent(root.transform, false);
            backing.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            backing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            backing.transform.localScale = new Vector3(diameter * 1.10f, 0.05f, diameter * 1.10f);
            Destroy(backing.GetComponent<Collider>());
            if (frameMaterial != null) backing.GetComponent<Renderer>().sharedMaterial = frameMaterial;

            var tgt = root.AddComponent<TrainingTarget>();
            tgt.owner = this;
            tgt.moveHorizontal = Random.value > 0.30f;
            tgt.moveSpeed = mode == RangeMode.Archery ? Random.Range(1.8f, 3.4f) : Random.Range(3.0f, 4.8f);

            _activeTargets.Add(root);
        }

        public void OnTargetDestroyed(TrainingTarget target, bool isCrit, WeaponType weapon)
        {
            int pts = isCrit ? 2 : 1;
            _score += pts;

            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.AddXP(4.5f * pts);
            }
        }

        private void EndMinigame()
        {
            _active = false;
            foreach (var t in _activeTargets)
            {
                if (t != null) Destroy(t);
            }
            _activeTargets.Clear();

            if (SystemUI.Instance != null) SystemUI.Instance.SetMinigameHUD(false);

            if (HunterStats.Instance != null)
            {
                if (mode == RangeMode.Archery)
                {
                    if (_score > HunterStats.Instance.archeryScore) HunterStats.Instance.archeryScore = _score;
                    int bonus = 0;
                    if (_score >= 8 && _bonusStatEarned < 2) { bonus = 1; _bonusStatEarned++; HunterStats.Instance.perception += 1; }
                    HunterStats.Instance.RecalculateVitals(false);
                    HunterStats.Instance.NotifySystem($"Archery Trial Score: {_score}" + (bonus > 0 ? "  (+1 PER)" : ""));
                }
                else
                {
                    if (_score > HunterStats.Instance.shurikenScore) HunterStats.Instance.shurikenScore = _score;
                    int bonus = 0;
                    if (_score >= 10 && _bonusStatEarned < 2) { bonus = 1; _bonusStatEarned++; HunterStats.Instance.agility += 1; }
                    HunterStats.Instance.RecalculateVitals(false);
                    HunterStats.Instance.NotifySystem($"Throwing Blade Score: {_score}" + (bonus > 0 ? "  (+1 AGI)" : ""));
                }
            }
        }
    }
}
