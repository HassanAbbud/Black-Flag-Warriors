using System.Collections.Generic;
using UnityEngine;

namespace Ahoy.Ships
{
    // Keeps an enemy ship off islands, shallows and rocks, as the player ship's own checks do.
    // Ships are moved by transform, so colliders alone never stop them; EnemyShipController asks
    // this component, and EnemyShipAvoidance still handles other ships.
    //   ClearHeading: the wanted heading if the sea ahead is open, else the nearest open one.
    //   BowBlocked:   last resort - the controller stops rather than sail the bow into land.
    //   IsOpenSea:    for picking wander points that can actually be reached.
    // Land is the terrain above the keel; rocks are colliders on the def's obstacle layers.
    [RequireComponent(typeof(EnemyShipController))]
    public sealed class EnemyShipLandAvoidance : MonoBehaviour
    {
        private const int MaxObstacleHits = 8;      // query buffer capacity, not a tuning value
        private const float MinProbeStep = 5f;      // degrees; a guard so a zero step cannot loop forever
        private const float MinProbeRadius = 0.5f;  // metres; a guard for a hull too small to measure

        private readonly Collider[] hits = new Collider[MaxObstacleHits];
        // Obstacles the hull already sat in when it spawned (e.g. the sea portal a guardian floats
        // in). It could never sail out of them if they counted, so they are ignored.
        private readonly List<Collider> spawnedInside = new List<Collider>(4);

        private EnemyShipDef def;
        private float halfLength;   // pivot to bow, metres (scaled)
        private float halfWidth;    // pivot to side, metres (scaled)

        // Own components are resolved once, never per frame. The controller calls this from its own
        // Awake, because its OnEnable already asks for wander points before this component's Awake
        // may have run (Unity wakes the components of one object in order).
        private void Awake() => Init();

        public void Init()
        {
            if (def != null)
                return;
            def = GetComponent<EnemyShipController>().Def;
            MeasureHull();
        }

        // Pooled or respawned ships start wherever they were placed: forget the last spawn's overlaps.
        private void OnEnable() => RememberSpawnOverlaps();

        // The wanted heading if the sea ahead is clear; otherwise the nearest clear one, trying
        // further and further round on both sides (the side the bow already points first, so it
        // doesn't flip between the two). Nothing clear: turn back.
        public Vector3 ClearHeading(Vector3 wanted)
        {
            wanted.y = 0f;
            if (wanted.sqrMagnitude < 0.0001f)
                return wanted;
            wanted.Normalize();
            if (PathClear(wanted))
                return wanted;

            float step = Mathf.Max(MinProbeStep, def.landProbeStep);
            for (float angle = step; angle <= 180f; angle += step)
            {
                Vector3 left = Quaternion.Euler(0f, -angle, 0f) * wanted;
                Vector3 right = Quaternion.Euler(0f, angle, 0f) * wanted;
                bool leftFirst = Vector3.Dot(left, transform.forward) >= Vector3.Dot(right, transform.forward);
                Vector3 first = leftFirst ? left : right;
                Vector3 second = leftFirst ? right : left;
                if (PathClear(first))
                    return first;
                if (PathClear(second))
                    return second;
            }
            return -transform.forward;
        }

        // Would the bow be in land or a rock with the pivot at this position?
        public bool BowBlocked(Vector3 position) =>
            Blocked(position + transform.forward * halfLength, position.y);

        public bool IsOpenSea(Vector3 point, float waterline) => !Blocked(point, waterline);

        // Open sea from the bow out to landLookAhead along this heading: checked halfway and at the end.
        private bool PathClear(Vector3 heading)
        {
            Vector3 position = transform.position;
            Vector3 bow = position + heading * halfLength;
            float reach = Mathf.Max(def.landLookAhead, halfWidth);
            return !Blocked(bow + heading * (reach * 0.5f), position.y)
                && !Blocked(bow + heading * reach, position.y);
        }

        // Land or shallows under the point, or a rock, dock or tower at it. Ships (this one, other
        // enemy ships, the player ship) and loose physics objects such as cannonballs don't count.
        private bool Blocked(Vector3 point, float waterline)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null && terrain.SampleHeight(point) + terrain.transform.position.y > waterline - def.keelClearance)
                return true;

            // Above the waterline, so the seabed in the shallows never counts as a rock.
            float radius = Mathf.Max(MinProbeRadius, halfWidth * def.obstacleProbeWidth);
            Vector3 centre = new Vector3(point.x, waterline + radius + def.obstacleProbeLift, point.z);
            int count = Physics.OverlapSphereNonAlloc(centre, radius, hits, def.obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = hits[i];
                if (hit.transform.IsChildOf(transform) || spawnedInside.Contains(hit))
                    continue;
                Rigidbody body = hit.attachedRigidbody;
                if (body != null && !body.isKinematic)
                    continue;   // cannonballs, fireballs, debris
                if (hit.GetComponentInParent<EnemyShipController>() != null || IsPlayerShip(hit.transform))
                    continue;   // ships are EnemyShipAvoidance's job
                return true;
            }
            return false;
        }

        private static bool IsPlayerShip(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.CompareTag("PlayerShip"))
                    return true;
            return false;
        }

        private void RememberSpawnOverlaps()
        {
            spawnedInside.Clear();
            Vector3 halfExtents = new Vector3(halfWidth, def.spawnOverlapHalfHeight, halfLength);
            int count = Physics.OverlapBoxNonAlloc(transform.position + Vector3.up * def.spawnOverlapHalfHeight * 0.5f,
                                                   halfExtents, hits, transform.rotation, def.obstacleMask,
                                                   QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!hits[i].transform.IsChildOf(transform))
                    spawnedInside.Add(hits[i]);
        }

        // Load time only: hull size from its box collider (in the ship's own axes), else a rough
        // guess from its meshes.
        private void MeasureHull()
        {
            Vector3 scale = transform.lossyScale;
            if (TryGetComponent(out BoxCollider box))
            {
                halfLength = box.size.z * Mathf.Abs(scale.z) * 0.5f;
                halfWidth = box.size.x * Mathf.Abs(scale.x) * 0.5f;
                return;
            }
            Bounds bounds = new Bounds(transform.position, Vector3.zero);
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>())
                bounds.Encapsulate(r.bounds);
            halfLength = Mathf.Max(bounds.extents.x, bounds.extents.z, MinProbeRadius);
            halfWidth = Mathf.Max(Mathf.Min(bounds.extents.x, bounds.extents.z), MinProbeRadius);
        }
    }
}
