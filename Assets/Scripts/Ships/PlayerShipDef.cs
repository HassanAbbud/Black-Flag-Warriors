using UnityEngine;

namespace Ahoy.Ships
{
    // Type Object: everything about the player ship that a designer might tune.
    // Shared by the ship, its cannon and its aim arrow so there is exactly one asset to assign.
    [CreateAssetMenu(menuName = "Ahoy/Ships/Player Ship", fileName = "ALLY_PlayerShip")]
    public sealed class PlayerShipDef : ScriptableObject
    {
        [Header("Sailing")]
        [Tooltip("Top speed, metres per second.")]
        public float maxSpeed = 20f;
        [Tooltip("Seconds to ease up to a new, faster speed.")]
        public float speedUpTime = 1.1f;
        [Tooltip("Seconds to drift down to a slower speed or a stop.")]
        public float slowDownTime = 1.5f;
        [Tooltip("How fast A/D or the stick turns it, degrees per second at full deflection.")]
        public float turnSpeed = 70f;
        [Tooltip("Seconds the rudder takes to follow the stick, so turns ease in and out.")]
        public float turnEaseTime = 0.35f;
        [Tooltip("Degrees the hull heels over at full turn and full speed.")]
        public float heelAngle = 6f;
        [Tooltip("Reverse top speed as a share of Max Speed.")]
        [Range(0f, 1f)] public float reverseFactor = 0.35f;

        [Header("Staying at sea (W8.5)")]
        [Tooltip("The seabed must be at least this far below the hull's waterline, metres. Land and shallows stop the ship.")]
        public float keelClearance = 0.15f;
        [Tooltip("Rocks, docks, towers: anything on these layers stops the ship.")]
        public LayerMask obstacleMask = 1 | (1 << 8);   // Default, Obstacle (layer 7 is Monster)
        [Tooltip("W11.1: metres inside the terrain's edge the ship must stay, so it can never sail off the map.")]
        public float mapEdgeMargin = 30f;
        [Tooltip("Input below this length counts as no input (stick drift).")]
        public float inputDeadZone = 0.1f;

        [Header("Cannon")]
        [Tooltip("How fast the cannon swings toward where the camera looks, degrees per second.")]
        public float cannonTurnSpeed = 240f;
        [Tooltip("Degrees left or right of the bow the cannon can swing. 180 = all the way round.")]
        [Range(0f, 180f)] public float cannonYawLimit = 180f;
        [Tooltip("Degrees the barrel is raised above flat when Zahim boards, before it follows the aim.")]
        public float cannonElevation = 10f;
        [Tooltip("Barrel angle, degrees above flat, for aims past what a flatter shot reaches (the far sea, the horizon). Looking up higher than this fires where you look, up to straight overhead.")]
        public float cannonFarElevation = 15f;
        [Tooltip("How fast the barrel tips up or down toward the aim, degrees per second. It can point anywhere, straight up or down included.")]
        public float cannonPitchSpeed = 120f;
        [Tooltip("Seconds between shots.")]
        public float fireCooldown = 0.6f;
        [Tooltip("Seconds a fire press is remembered while the cannon reloads.")]
        public float fireBuffer = 0.2f;

        [Header("Sinking")]
        [Tooltip("Metres per second the hull settles into the sea once its health reaches 0.")]
        public float sinkSpeed = 1.2f;
        [Tooltip("Metres below the waterline it stops sinking (the game-over screen is up by then).")]
        public float sinkDepth = 6f;
        [Tooltip("Degrees it rolls onto its side while it sinks.")]
        public float sinkRoll = 25f;

        [Header("Aim arrow")]
        [Tooltip("Metres from the ship's centre to the arrow.")]
        public float arrowDistance = 8f;
        [Tooltip("Metres above the ship's pivot the arrow floats, so it clears the deck and waves.")]
        public float arrowHeight = 1.5f;
    }
}
