using UnityEngine;

namespace Ahoy.Ships
{
    // Keeps enemy ships from sailing through each other and through the player ship.
    // Ships are moved by transform, not by physics, so colliders alone would just overlap:
    // this steers away from nearby ships early, and pushes apart any that still touch.
    // Only enemy ships and the player ship count here. Land and walls are handled separately:
    // HullClear says whether a hull standing somewhere has sea under it and nothing solid in it
    // (the player ship's rule, W8.5), the controller stops at the bow with it, and a few probes
    // ahead steer the ship away before it gets there.
    [RequireComponent(typeof(EnemyShipController))]
    public sealed class EnemyShipAvoidance : MonoBehaviour
    {
        [Tooltip("The ship's hull collider. Leave empty to use the collider on this object, or, if there is none, a box fitted around the ship's meshes at load.")]
        [SerializeField] private Collider hull;

        private const int MaxNeighbours = 16;   // query buffer capacity, not a tuning value
        private readonly Collider[] neighbours = new Collider[MaxNeighbours];

        private const int WallBuffer = 16;   // query buffer capacity, not a tuning value
        private readonly Collider[] wallHits = new Collider[WallBuffer];

        private EnemyShipController controller;
        private EnemyShipDef def;
        private float reach;   // how far the hull sticks out from the pivot, metres
        private float halfLength;   // from the hull collider: where the bow is
        private float halfWidth;
        private bool ready;
        private float nextProbeAt;
        private float wallTurn;         // eased turn command: -1 hard left to 1 hard right
        private float wallTurnTarget;   // what the probes last asked for
        private float holdUntil;        // keep the last turn until then
        private float sideBias;   // which way to turn when dead ahead is blocked, fixed so it never flips

        // Added to the controller's wanted heading each frame.
        public Vector3 SteerOffset { get; private set; }

        private void Awake()
        {
            controller = GetComponent<EnemyShipController>();
            def = controller.Def;
            // Reuse the ship's own collider: fitting a second box on top of it gave every ship two
            // overlapping hulls, so neighbours were pushed against both.
            if (hull == null && !TryGetComponent(out hull))
                hull = FitHull();
            Vector3 extents = hull.bounds.extents;
            reach = Mathf.Max(extents.x, extents.z);
            MeasureHull();
            sideBias = Random.value < 0.5f ? -1f : 1f;
            ready = true;   // the controller may ask before this runs, so HullClear waits for it
        }

        private void Update()
        {
            Vector3 position = transform.position;
            int count = Physics.OverlapSphereNonAlloc(position, reach + def.avoidDistance, neighbours,
                                                      def.shipLayers, QueryTriggerInteraction.Ignore);
            Vector3 offset = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Collider other = neighbours[i];
                if (other.transform.IsChildOf(transform))
                    continue;   // our own hull or parts
                bool enemy = other.GetComponentInParent<EnemyShipController>() != null;
                if (!enemy && !IsPlayerShip(other))
                    continue;

                Vector3 away = position - other.ClosestPointOnBounds(position);
                away.y = 0f;
                if (away.sqrMagnitude < 0.0001f)
                {
                    away = position - other.bounds.center;   // our pivot is inside its bounds
                    away.y = 0f;
                }
                // Don't steer away from the ship it is fighting - EngageHeading keeps the distance,
                // and steering off made it flee a chasing player. Overlaps are still pushed apart.
                Transform target = controller.Target;
                bool isTarget = target != null && other.transform.IsChildOf(target);
                if (!isTarget)
                {
                    float gap = away.magnitude - reach;      // roughly hull to hull
                    offset += away.normalized * Mathf.Clamp01(1f - gap / def.avoidDistance);
                }

                PushApart(other, enemy);
            }
            ProbeWalls();
            // Ease toward what the probes want every frame, so steering never snaps on or off.
            wallTurn = Mathf.MoveTowards(wallTurn, wallTurnTarget, def.wallSteerRate * Time.deltaTime);
            Vector3 flat = transform.forward;
            flat.y = 0f;
            Vector3 rightHand = Vector3.Cross(Vector3.up, flat.normalized);
            SteerOffset = offset * def.avoidStrength + rightHand * (wallTurn * def.wallAvoidStrength);
        }

        // True when a hull standing at `position`, pointing along `forward`, has sea under it and
        // nothing solid in it. The same test the player ship uses to stay at sea.
        public bool HullClear(Vector3 position, Vector3 forward)
        {
            if (!ready)
                return true;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                return true;
            forward.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, forward) * (halfWidth * 0.7f);
            Vector3 bow = position + forward * halfLength;
            float keel = position.y - def.keelClearance;
            if (Ground(position) > keel || Ground(bow) > keel || Ground(bow + side) > keel || Ground(bow - side) > keel)
                return false;

            // Above the waterline, so the seabed in the shallows never counts as a rock.
            float radius = halfWidth * 0.8f;
            int count = Physics.OverlapSphereNonAlloc(bow + Vector3.up * (radius + 0.5f), radius, wallHits,
                                                      def.wallLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (IsWall(wallHits[i]))
                    return false;
            return true;
        }

        // Solid scenery only: not our own hull, other ships (the avoidance above handles those),
        // projectiles, or anything that can be hurt (Zahim, allies, monsters).
        private bool IsWall(Collider other)
        {
            if (other.transform.IsChildOf(transform))
                return false;
            if (other.attachedRigidbody != null)
                return false;
            if (other.GetComponentInParent<ShipController>() != null)
                return false;
            return other.GetComponentInParent<Ahoy.Core.IDamageable>() == null;
        }

        // Looks ahead and to both sides for land or a wall and turns away from it. Steering is
        // refreshed a few times a second, not every frame.
        private void ProbeWalls()
        {
            if (Time.time < nextProbeAt)
                return;
            nextProbeAt = Time.time + def.wallProbeInterval;

            Vector3 position = transform.position;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 left = Quaternion.AngleAxis(-def.wallProbeAngle, Vector3.up) * forward;
            Vector3 right = Quaternion.AngleAxis(def.wallProbeAngle, Vector3.up) * forward;
            float look = def.wallLookAhead;

            bool ahead = !HullClear(position + forward * look, forward);
            bool leftBlocked = !HullClear(position + left * look, left);
            bool rightBlocked = !HullClear(position + right * look, right);

            float turn = (leftBlocked ? 1f : 0f) - (rightBlocked ? 1f : 0f);   // blocked on the left: turn right
            if (ahead && turn == 0f)
                turn = sideBias;   // dead ahead and nothing to choose between: keep to one side
            if (turn != 0f)
            {
                wallTurnTarget = turn;
                holdUntil = Time.time + def.wallHoldSeconds;
            }
            else if (Time.time >= holdUntil)
            {
                wallTurnTarget = 0f;   // clear for a while: ease the turn away
            }
        }

        private static float Ground(Vector3 point)
        {
            Terrain terrain = Terrain.activeTerrain;
            return terrain != null ? terrain.SampleHeight(point) + terrain.transform.position.y : float.NegativeInfinity;
        }

        // How far the bow and the sides are from the pivot, read from the collider's own shape.
        private void MeasureHull()
        {
            Vector3 scale = hull.transform.lossyScale;
            switch (hull)
            {
                case BoxCollider box:
                    halfLength = box.size.z * 0.5f * Mathf.Abs(scale.z);
                    halfWidth = box.size.x * 0.5f * Mathf.Abs(scale.x);
                    break;
                case CapsuleCollider capsule when capsule.direction == 2:
                    halfLength = capsule.height * 0.5f * Mathf.Abs(scale.z);
                    halfWidth = capsule.radius * Mathf.Abs(scale.x);
                    break;
                default:
                    Vector3 e = hull.bounds.extents;
                    halfLength = Mathf.Max(e.x, e.z);
                    halfWidth = Mathf.Min(e.x, e.z);
                    break;
            }
        }

        private static bool IsPlayerShip(Collider other)
        {
            for (Transform t = other.transform; t != null; t = t.parent)
                if (t.CompareTag("PlayerShip"))
                    return true;
            return false;
        }

        private void PushApart(Collider other, bool otherIsEnemy)
        {
            Transform hullTransform = hull.transform;
            Transform otherTransform = other.transform;
            if (!Physics.ComputePenetration(hull, hullTransform.position, hullTransform.rotation,
                                            other, otherTransform.position, otherTransform.rotation,
                                            out Vector3 direction, out float depth))
                return;
            direction.y = 0f;
            // Two enemy ships each move themselves half the way; the player ship doesn't move for us.
            float share = otherIsEnemy ? 0.5f : 1f;
            // Capped per frame: resolving a deep overlap in one frame snapped the hull metres sideways.
            float push = Mathf.Min(depth * share, def.maxPushSpeed * Time.deltaTime);
            Vector3 pushed = transform.position + direction * push;
            if (HullClear(pushed, transform.forward))   // never shove a ship onto land or into a wall
                transform.position = pushed;
        }

        // Load time only: a box around the ship's meshes, in the ship's own axes. Meshes only -
        // particle effects (the death flames), trails and sprites have bounds that are not the hull,
        // and including them blew the box up so it overlapped every ship nearby.
        private Collider FitHull()
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0)
                return box;

            Quaternion rotation = transform.rotation;
            transform.rotation = Quaternion.identity;   // so world bounds line up with the ship's axes
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            Vector3 scale = transform.lossyScale;
            box.center = transform.InverseTransformPoint(bounds.center);
            box.size = new Vector3(bounds.size.x / scale.x, bounds.size.y / scale.y, bounds.size.z / scale.z);
            transform.rotation = rotation;
            return box;
        }
    }
}
