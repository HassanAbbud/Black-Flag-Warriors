using Ahoy.Core;
using Ahoy.Ships;
using UnityEngine;

namespace Ahoy.Portal
{
    // Sits on an enemy ship that escorts a sea portal's guardian. When that portal is sealed (its
    // guardian sunk), this ship sinks with it. Listens to BattleEvents.PortalPhaseChanged, as
    // SeaPortalLook does, so neither the guardian nor the portal needs a list of its minions:
    // to add one, put this on the ship and set the same locationId as the portal's SeaPortalGuardian.
    [RequireComponent(typeof(EnemyShipController))]
    public sealed class SeaPortalMinion : MonoBehaviour
    {
        [Tooltip("The sea location whose guardian this ship escorts (2, 5 or 8). Same as its SeaPortalGuardian.")]
        [SerializeField] int locationId;

        EnemyShipController ship;

        void Awake() => ship = GetComponent<EnemyShipController>();

        void OnEnable() => BattleEvents.PortalPhaseChanged += OnPortalPhaseChanged;
        void OnDisable() => BattleEvents.PortalPhaseChanged -= OnPortalPhaseChanged;

        void OnPortalPhaseChanged(int id, PortalPhase phase)
        {
            if (id != locationId || phase != PortalPhase.Sealed) return;
            ship.Sink();
        }
    }
}
