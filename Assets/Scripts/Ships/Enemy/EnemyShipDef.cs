using Ahoy.Core;
using UnityEngine;

namespace Ahoy.Ships
{
    // Type Object: one EnemyShipController, many kinds of enemy ship. A new kind is a new
    // MON_ asset, not a new class. Every ship of a kind shares the asset (Flyweight).
    [CreateAssetMenu(menuName = "Ahoy/Ships/Enemy Ship", fileName = "MON_EnemyShip")]
    public sealed class EnemyShipDef : ScriptableObject
    {
        [Header("Wander")]
        [Tooltip("Metres from its spawn point that it picks wander points within.")]
        public float wanderRadius = 25f;
        [Tooltip("Cruising speed while wandering, metres per second.")]
        public float wanderSpeed = 4f;
        [Tooltip("Metres from a wander point that counts as arrived.")]
        public float arriveDistance = 4f;
        [Tooltip("Seconds it idles at a wander point before picking the next one (min, max).")]
        public Vector2 idleSeconds = new Vector2(1f, 4f);
        [Tooltip("Seconds before it gives up on a wander point it can't reach and picks another.")]
        public float wanderTimeout = 20f;

        [Header("Steering")]
        [Tooltip("How fast it turns, degrees per second.")]
        public float turnSpeed = 35f;
        [Tooltip("Speed multiplier (0..1) while turning hard - ships slow down in a tight turn.")]
        public float turnSlowdown = 0.5f;
        [Tooltip("How fast it speeds up or slows down, metres per second squared.")]
        public float acceleration = 2f;

        [Header("Spotting the player")]
        [Tooltip("Metres at which it spots the player or the player ship.")]
        public float detectRange = 60f;
        [Tooltip("Width of its view, degrees. 360 sees all round.")]
        public float viewAngle = 360f;
        [Tooltip("Metres at which it loses the player or the player ship again. Keep above detectRange.")]
        public float loseRange = 80f;
        [Tooltip("Seconds out of range or sight before it gives up and goes back to wandering.")]
        public float loseSightSeconds = 3f;
        [Tooltip("Seconds between spotting checks.")]
        public float scanInterval = 0.2f;
        [Tooltip("Height of its lookout above the ship's pivot, metres (line-of-sight checks).")]
        public float lookoutHeight = 6f;
        [Tooltip("Layers that block its line of sight, e.g. islands. Nothing = no line-of-sight check.")]
        public LayerMask sightBlockers;

        [Header("Engaging")]
        [Tooltip("Speed while engaging, metres per second.")]
        public float engageSpeed = 6f;
        [Tooltip("Metres it tries to keep from the player ship while it circles and fires broadsides.")]
        public float engageDistance = 30f;
        [Tooltip("How hard it backs away when the player ship is closer than engageDistance (0 = never backs off, just circles; 1 = flees as hard as it closes in).")]
        [Range(0f, 1f)] public float engageBackOff = 0.2f;
        [Tooltip("Metres each ship adds to or takes from engageDistance at random when a fight starts, so they don't all crowd one ring.")]
        public float engageDistanceSpread = 10f;
        [Tooltip("Which way round every ship circles the player, seen from above. All ships go the same way so they follow each other instead of meeting head-on.")]
        public bool circleClockwise = true;

        [Header("Chasing")]
        [Tooltip("Speed while the player ship is beyond its circling ring, metres per second. Just under the player's top speed: full sail escapes, slowing down does not.")]
        public float chaseSpeed = 16f;
        [Tooltip("Beyond this many times its circling distance it stops circling and chases.")]
        public float chaseBeyond = 1.4f;
        [Tooltip("Most seconds ahead it aims at where the player ship is heading, to cut it off.")]
        public float leadSeconds = 2f;
        [Tooltip("Degrees per second it turns while chasing (circling uses turnSpeed).")]
        public float chaseTurnSpeed = 60f;

        [Header("Keeping clear of other ships")]
        [Tooltip("Metres of clearance at which it starts steering away from another ship.")]
        public float avoidDistance = 15f;
        [Tooltip("How hard it steers away, compared with where it wants to go (1 = equally).")]
        public float avoidStrength = 2f;
        [Tooltip("Layers ship colliders are on. Only enemy ships and the player ship are avoided.")]
        public LayerMask shipLayers = ~0;
        [Tooltip("Fastest it is shoved sideways out of an overlap, metres per second. Keeps a collision a push, not a teleport.")]
        public float maxPushSpeed = 12f;

        [Header("Keeping off land and walls")]
        [Tooltip("The seabed must be at least this far below the hull's waterline, metres. Land and shallows stop the ship, as they do the player's.")]
        public float keelClearance = 0.15f;
        [Tooltip("Walls, rocks, docks and cliffs: anything solid on these layers stops the ship. Ships, units and projectiles on them are ignored. Leave Water and UI off.")]
        public LayerMask wallLayers = ~((1 << 4) | (1 << 5));
        [Tooltip("Metres ahead it looks for land or a wall and starts turning away. Should be a little more than it needs to stop.")]
        public float wallLookAhead = 20f;
        [Tooltip("Degrees to each side of the bow that the two side probes look.")]
        [Range(10f, 80f)] public float wallProbeAngle = 40f;
        [Tooltip("How hard it turns away from land, compared with where it wants to go (1 = equally).")]
        public float wallAvoidStrength = 3f;
        [Tooltip("How fast the turn away from land builds and eases off, per second (1 = a full turn in one second). Lower is smoother.")]
        public float wallSteerRate = 2f;
        [Tooltip("Seconds it keeps turning after the probes clear, so it does not swing back at the wall and wobble.")]
        public float wallHoldSeconds = 0.8f;
        [Tooltip("Seconds between look-ahead checks. The hard stop at the bow still runs every frame.")]
        public float wallProbeInterval = 0.1f;
        [Tooltip("Seconds a wandering ship may be held up by land or a wall before it picks another point.")]
        public float stuckSeconds = 1.5f;

        [Header("Cannons")]
        [Tooltip("Seconds between broadsides from the same side.")]
        public float fireCooldown = 3f;
        [Tooltip("Seconds between each cannon of one broadside going off.")]
        public float cannonStagger = 0.15f;
        [Tooltip("Degrees off the beam (straight out sideways) that a side's cannons can still fire.")]
        public float broadsideArc = 45f;
        [Tooltip("Cannonball launch speed, metres per second. Max range is about speed squared / gravity.")]
        public float muzzleSpeed = 35f;
        [Tooltip("Random aim error per cannon, degrees.")]
        public float aimSpread = 2f;
        [Tooltip("Metres above the target's pivot the guns aim at. Pivots sit at the feet or waterline, so aim at the body instead of the ground.")]
        public float aimHeight = 1f;
        [Tooltip("How far ahead of a moving target it aims (0 = straight at it, 1 = full prediction).")]
        [Range(0f, 1f)] public float leadFraction = 0.5f;
        [Tooltip("Damage per cannonball hit.")]
        public float cannonDamage = 50f;
        [Tooltip("How a hit target reacts.")]
        public HitReaction hitReaction = HitReaction.Knockback;

        [Header("Boss health bar")]
        [Tooltip("Set for a boss ship (e.g. the boss warship): its health bar and this name show at the bottom " +
                 "of the screen while it fights. Empty for ordinary enemy ships, which show no bar.")]
        public string bossName = "";

        [Header("Destroyed")]
        [Tooltip("Seconds it burns after its health reaches 0 before it disappears.")]
        public float burnSeconds = 3f;
    }
}
