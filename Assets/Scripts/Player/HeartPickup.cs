using Ahoy.Core;
using UnityEngine;

namespace Ahoy.Player
{
    // HP Recovery heart that bosses drop (BossController.DropLoot): heals Zahim by
    // BalanceConfig.bossHeartHealAmount the moment he touches it, then goes back to the pool
    // (Code Patterns 2.7) instead of being destroyed.
    [RequireComponent(typeof(Collider))]
    public sealed class HeartPickup : MonoBehaviour
    {
        [SerializeField] private BalanceConfig balance;
        [SerializeField] private AudioClip pickupSound;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            PlayerHealth player = other.GetComponentInParent<PlayerHealth>();
            if (player == null || !player.IsAlive) return;

            player.Heal(balance.bossHeartHealAmount);
            Sfx.Play(pickupSound, transform.position);
            // The pool named it after the prefab when it made it, so the name is its pool key.
            PoolManager.Instance.ReturnObject(gameObject.name, gameObject);
        }
    }
}
