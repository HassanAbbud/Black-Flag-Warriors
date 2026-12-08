using Ahoy.Core;
using Ahoy.Feel;
using UnityEngine;

namespace Ahoy.Ships
{
    // Turns sea-combat news into effects: muzzle flash, a burst where a ball hits a ship, a puff
    // where it hits land or a wall, a splash where it falls into the sea, and a blast when an
    // enemy ship sinks. Only listens (Observer); the ship code knows nothing about it.
    public sealed class ShipCombatFeedback : MonoBehaviour
    {
        [Header("Pools (a VfxPool each, see the Bomb's explosion pool)")]
        [SerializeField] private VfxPool muzzleFlash;
        [SerializeField] private VfxPool shipHit;
        [SerializeField] private VfxPool landHit;
        [SerializeField] private VfxPool splash;
        [SerializeField] private VfxPool shipSunk;

        private void OnEnable()
        {
            ShipEvents.CannonFired += OnFired;
            ShipEvents.CannonballImpact += OnImpact;
            ShipEvents.ShipSunk += OnSunk;
        }

        private void OnDisable()
        {
            ShipEvents.CannonFired -= OnFired;
            ShipEvents.CannonballImpact -= OnImpact;
            ShipEvents.ShipSunk -= OnSunk;
        }

        private void OnFired(Vector3 position, Quaternion rotation) => Play(muzzleFlash, position, rotation);

        private void OnImpact(Vector3 point, ImpactSurface surface)
        {
            switch (surface)
            {
                case ImpactSurface.Ship: Play(shipHit, point, Quaternion.identity); break;
                case ImpactSurface.Land: Play(landHit, point, Quaternion.identity); break;
                case ImpactSurface.Water: Play(splash, point, Quaternion.identity); break;
            }
        }

        private void OnSunk(Vector3 position) => Play(shipSunk, position, Quaternion.identity);

        // A pool left empty simply plays nothing, so effects can be added one at a time.
        private static void Play(VfxPool pool, Vector3 position, Quaternion rotation)
        {
            if (pool != null)
                pool.Play(position, rotation);
        }
    }
}
