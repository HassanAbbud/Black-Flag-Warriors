using System;
using UnityEngine;

namespace Ahoy.Core
{
    // What a cannonball ended up hitting.
    public enum ImpactSurface { Ship, Land, Water }

    // Sea-combat news (Code Patterns 2.5). The ship code announces what happened; a listener in the
    // scene turns it into effects. Nobody is commanded. Subscribe in OnEnable, unsubscribe in OnDisable.
    public static class ShipEvents
    {
        // The player ship's cannon went off (muzzle position, firing direction).
        public static event Action<Vector3, Quaternion> CannonFired;
        // A player cannonball ended: it hit a ship, hit land or a wall, or fell into the sea.
        public static event Action<Vector3, ImpactSurface> CannonballImpact;
        // An enemy ship was sunk (its position).
        public static event Action<Vector3> ShipSunk;

        public static void RaiseCannonFired(Vector3 position, Quaternion rotation) => CannonFired?.Invoke(position, rotation);
        public static void RaiseCannonballImpact(Vector3 point, ImpactSurface surface) => CannonballImpact?.Invoke(point, surface);
        public static void RaiseShipSunk(Vector3 position) => ShipSunk?.Invoke(position);

        // The project enters Play Mode without a domain reload, so statics outlive the session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            CannonFired = null;
            CannonballImpact = null;
            ShipSunk = null;
        }
    }
}
