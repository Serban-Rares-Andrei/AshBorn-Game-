using SoloLeveling.Combat;
using SoloLeveling.Core;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoloLeveling.Training
{
    public class TrainingDummy : MonoBehaviour, IDamageable
    {
        public float interactRadius = 2.8f;
        public Transform wobblePivot;

        private Transform _player;
        private Quaternion _basePivotRot = Quaternion.identity;
        private Vector3 _wobbleAxis = Vector3.right;
        private float _wobbleTimer;

        private bool _challengeActive;
        private float _challengeTimer;
        private int _comboHits;
        private float _challengeDamage;
        private bool _showingPrompt;
        private int _bonusStrEarned;

        private void Start()
        {
            if (wobblePivot == null) wobblePivot = transform;
            _basePivotRot = wobblePivot.localRotation;

            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }

        private void Update()
        {
            if (_wobbleTimer > 0f)
            {
                _wobbleTimer -= Time.deltaTime;
                float damp = _wobbleTimer / 0.36f;
                float angle = Mathf.Sin((1f - damp) * 28f) * 18f * damp;
                wobblePivot.localRotation = _basePivotRot * Quaternion.AngleAxis(angle, _wobbleAxis);
            }
            else if (wobblePivot != null)
            {
                wobblePivot.localRotation = Quaternion.Slerp(wobblePivot.localRotation, _basePivotRot, 12f * Time.deltaTime);
            }

            if (_challengeActive)
            {
                _challengeTimer -= Time.deltaTime;
                if (SystemUI.Instance != null)
                {
                    SystemUI.Instance.SetMinigameHUD(
                        true,
                        "BAILEY MELEE TRIAL",
                        $"{_challengeTimer:F1}s   ·   {_comboHits} Hits  ({_challengeDamage:F0} Dmg)");
                }

                if (_challengeTimer <= 0f)
                {
                    FinishChallenge();
                }
                return;
            }

            if (_player != null && Vector3.Distance(transform.position, _player.position) <= interactRadius)
            {
                _showingPrompt = true;
                if (SystemUI.Instance != null)
                {
                    SystemUI.Instance.ShowInteractPrompt("[E]  Begin Melee Dummy Trial");
                }
                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                {
                    _showingPrompt = false;
                    StartChallenge();
                }
            }
            else if (_showingPrompt)
            {
                _showingPrompt = false;
                if (SystemUI.Instance != null) SystemUI.Instance.ShowInteractPrompt("");
            }
        }

        private void StartChallenge()
        {
            _challengeActive = true;
            _challengeTimer = 18f;
            _comboHits = 0;
            _challengeDamage = 0f;
            if (HunterStats.Instance != null)
            {
                HunterStats.Instance.SwitchWeapon(WeaponType.Melee);
            }
            if (SystemUI.Instance != null) SystemUI.Instance.ShowInteractPrompt("");
        }

        private void FinishChallenge()
        {
            _challengeActive = false;
            if (SystemUI.Instance != null) SystemUI.Instance.SetMinigameHUD(false);

            if (HunterStats.Instance != null)
            {
                float bonusXP = Mathf.Min(_comboHits * 2.2f, 40f);
                int bonusStr = 0;
                if (_comboHits >= 16 && _bonusStrEarned < 2)
                {
                    bonusStr = 1;
                    _bonusStrEarned++;
                    HunterStats.Instance.strength += 1;
                }
                HunterStats.Instance.AddXP(bonusXP);
                HunterStats.Instance.RecalculateVitals(false);
                string strMsg = bonusStr > 0 ? ", +1 STR" : "";
                HunterStats.Instance.NotifySystem($"Melee Trial: {_comboHits} Hits  (+{bonusXP:F0} XP{strMsg})");
            }
        }

        public void TakeHit(float damage, bool isCrit, Vector3 hitPoint, WeaponType weapon)
        {
            _wobbleTimer = 0.36f;
            if (_player != null)
            {
                Vector3 pushDir = (transform.position - _player.position).normalized;
                pushDir.y = 0f;
                Vector3 localPush = transform.InverseTransformDirection(pushDir);
                _wobbleAxis = Vector3.Cross(Vector3.up, localPush.sqrMagnitude > 0.01f ? localPush : Vector3.forward).normalized;
            }

            CombatVFX.SpawnHitSparks(hitPoint, new Color(0.88f, 0.74f, 0.44f), isCrit ? 7 : 4);
            FloatingTextManager.SpawnDamage(hitPoint + Vector3.up * 0.25f, damage, isCrit);

            if (HunterStats.Instance == null) return;

            HunterStats.Instance.dummyHits++;
            // Modest 1 XP per practice strike so leveling requires real effort & forest hunting
            HunterStats.Instance.AddXP(isCrit ? 1.5f : 1.0f);

            if (_challengeActive)
            {
                _comboHits++;
                _challengeDamage += damage;
            }
        }
    }
}
