using Ahoy.Core;
using UnityEngine;

namespace Ahoy.Feel
{
    // A burst where a monster falls, so every kill on land reads as a hit landing. Only listens
    // (Observer) to the battle's kill news; nothing in the battle knows about it.
    public sealed class KillBurst : MonoBehaviour
    {
        [SerializeField] private VfxPool burst;
        [Tooltip("Metres above the monster's pivot (its feet) the burst appears.")]
        [SerializeField] private float height = 1f;

        private void OnEnable() => BattleEvents.UnitKilled += OnKilled;
        private void OnDisable() => BattleEvents.UnitKilled -= OnKilled;

        private void OnKilled(IUnit unit, IUnit killer)
        {
            if (unit.Faction != Faction.Monsters || !(unit is Component body))
                return;
            burst.Play(body.transform.position + Vector3.up * height, Quaternion.identity);
        }
    }
}
