using System;
using Ahoy.Core;
using Ahoy.Feel;
using UnityEngine;

namespace Ahoy.Player
{
    // Takes damage. The lose condition (R3) belongs to Systems, which subscribes to Died.
    // Also the ship's HP at sea (IPlayerVitals): PlayModeSwitcher hands it to the ship.
    public sealed class PlayerHealth : MonoBehaviour, IDamageable, IPlayerVitals
    {
        [SerializeField] BalanceConfig balance;
        [SerializeField] PlayerMotor motor;
        [SerializeField] HitstopReceiver hitstop;

        public event Action<float, float> HealthChanged;   // current, max
        public event Action Died;
        public event Action<Vector3> Damaged;   // origin of the hit
        public event Action<Vector3> Blocked;   // origin of the blocked hit

        public float Current { get; private set; }
        public float Max => balance.playerHealth;

        public Faction Faction => Faction.Village;
        public bool IsAlive => Current > 0f;

        void Awake() => Current = balance.playerHealth;

        public void TakeDamage(in DamageInfo info)
        {
            if (!IsAlive || motor.IsInvulnerable) return;   // R51 dodge i-frames
            if (motor.TryBlock(in info))                     // R51 guard
            {
                hitstop.Freeze(info.HitstopFrames);
                Blocked?.Invoke(info.Origin);
                return;
            }

            Current = Mathf.Max(0f, Current - info.Amount);
            HealthChanged?.Invoke(Current, Max);
            hitstop.Freeze(info.HitstopFrames);
            Damaged?.Invoke(info.Origin);

            if (Current > 0f)
            {
                motor.ApplyHitReaction(info.Reaction, info.Origin);
                return;
            }
            Die();
        }

        // Hits on the ship (IPlayerVitals): HP only. Zahim's object is switched off at sea, so no
        // reaction, hitstop or flinch.
        public void Damage(float amount)
        {
            if (!IsAlive || amount <= 0f) return;
            Current = Mathf.Max(0f, Current - amount);
            HealthChanged?.Invoke(Current, Max);
            if (Current <= 0f) Die();
        }

        void Die()
        {
            // At sea he is switched off; the ship sinks instead (it listens to Died).
            if (motor.isActiveAndEnabled) motor.Kill();
            Died?.Invoke();
            BattleEvents.RaisePlayerDied();   // R3: the game-over screen (Presentation) listens here
        }

        // Hearts (red urns) and level-ups. Does nothing once he is dead.
        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f) return;
            Current = Mathf.Min(Max, Current + amount);
            HealthChanged?.Invoke(Current, Max);
        }
    }
}
