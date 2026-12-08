using Ahoy.Core;
using System;
using UnityEngine;

namespace Ahoy.Ships
{
    // Moves an enemy ship and decides what it is doing. Firing is EnemyShipCannons' job.
    // Wander: sail to a random point near its spawn. Idle: drift there a moment.
    // Engage: circle the player ship at engageDistance so its broadsides bear.
    // Bombard: the player is on land - stay put, turn a broadside on him and fire.
    // Dead: health hit 0 - cannons fall silent, it burns, then it is switched off (never destroyed).
    // Targets are found by tag (PlayerShip / Player), so respawned ones are picked up on their own.
    [DisallowMultipleComponent]
    public sealed class EnemyShipController : ShipController, IShipDamageable
    {
        // State: one enum, one switch, every transition through SetState.
        public enum ShipState { Wander, Idle, Engage, Bombard, Dead }

        private const string PlayerTag = "Player";
        private const string PlayerShipTag = "PlayerShip";
        // Below this squared length a heading is noise, and its direction flips frame to frame.
        // A numerical guard, not a tuning value.
        private const float MinSteer = 0.01f;
        private const int MaxObstacleHits = 8;   // query buffer capacity, not a tuning value
        private const int WanderPointTries = 6;  // attempts at a wander point that is open sea

        [SerializeField] private EnemyShipDef def;
        [Tooltip("Told who to shoot at while engaging. Found on this ship automatically if left empty.")]
        [SerializeField] private EnemyShipCannons cannons;
        [Tooltip("Keeps it clear of other ships. Found on this ship automatically if left empty.")]
        [SerializeField] private EnemyShipAvoidance avoidance;
        [Tooltip("A vfx_Flames_01 instance placed as a child of this ship. Played when the ship is destroyed.")]
        [SerializeField] private ParticleSystem deathFlames;

        // Observer: local news, e.g. for a battle-music or HUD listener. Announces, never commands.
        public event Action<ShipState> StateChanged;

        public EnemyShipDef Def => def;
        public ShipState State => state;
        public Transform Target => target;

        private bool isAlive = true;
        public bool IsAlive => isAlive;

        private ShipState state;
        private Transform target;   // the player ship (Engage) or the player on land (Bombard)
        private readonly System.Collections.Generic.List<GameObject> tagged = new System.Collections.Generic.List<GameObject>(4);
        private Vector3 home;
        private Vector3 wanderPoint;
        private float stateUntil;
        private float speed;
        private float nextScanAt;
        private float lastSeenAt;
        private int maxHealth;
        private float orbitSign = 1f;   // +1 anticlockwise / -1 clockwise, seen from above
        private float engageRadius;     // this ship's own circling distance for the current fight
        private float halfLength;       // pivot to bow, metres (scaled)
        private float halfWidth;        // pivot to side, metres (scaled)
        private readonly Collider[] obstacleHits = new Collider[MaxObstacleHits];
        // Obstacles the hull already sat in when it spawned (e.g. the sea portal a guardian floats
        // in). It could never sail out of them if they counted, so they are ignored.
        private readonly System.Collections.Generic.List<Collider> spawnedInside = new System.Collections.Generic.List<Collider>(4);

        // Own components are resolved once here, never per frame.
        private void Awake()
        {
            if (cannons == null)
                TryGetComponent(out cannons);
            if (avoidance == null)
                TryGetComponent(out avoidance);
            maxHealth = shipHealth;
            MeasureHull();
        }

        // Hull size for the land checks, from its box collider (in the ship's own axes), else a
        // rough guess from its meshes.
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
            halfLength = Mathf.Max(bounds.extents.x, bounds.extents.z, 1f);
            halfWidth = Mathf.Max(Mathf.Min(bounds.extents.x, bounds.extents.z), 1f);
        }

        // Pooled or respawned ships reset their own state here.
        private void OnEnable()
        {
            home = transform.position;
            RememberSpawnOverlaps();
            speed = 0f;
            nextScanAt = 0f;
            target = null;
            shipHealth = maxHealth;
            isAlive = true;
            if (deathFlames != null)
                deathFlames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            SetState(ShipState.Wander);
        }

        private void Update()
        {
            if (state == ShipState.Dead)
            {
                if (Time.time >= stateUntil)
                    gameObject.SetActive(false);   // back to the pool / spawner, never Destroy
                return;   // no scanning, steering or firing while it burns
            }

            if (Time.time >= nextScanAt)
            {
                nextScanAt = Time.time + def.scanInterval;
                Scan();
            }

            switch (state)
            {
                case ShipState.Wander:
                    Steer(wanderPoint - transform.position, def.wanderSpeed);
                    if (FlatDistance(wanderPoint) <= def.arriveDistance)
                        SetState(ShipState.Idle);
                    else if (Time.time >= stateUntil)
                        SetState(ShipState.Wander);   // couldn't get there - pick another point
                    break;

                case ShipState.Idle:
                    Steer(transform.forward, 0f);
                    if (Time.time >= stateUntil)
                        SetState(ShipState.Wander);
                    break;

                case ShipState.Engage:
                case ShipState.Bombard:
                    if (target == null || !target.gameObject.activeInHierarchy)
                    {
                        target = null;
                        SetState(ShipState.Wander);   // destroyed or switched off mid-fight
                        break;
                    }
                    if (state == ShipState.Engage)
                        Steer(EngageHeading(), def.engageSpeed);
                    else
                        Steer(BroadsideHeading(), 0f);   // turn in place, never sail toward land
                    break;
            }
        }

        private void SetState(ShipState next)
        {
            if (next == ShipState.Engage && state != ShipState.Engage)
            {
                orbitSign = def.circleClockwise ? -1f : 1f;
                // Floored at arriveDistance so a large spread can never make the radius 0 or negative.
                engageRadius = Mathf.Max(def.arriveDistance,
                    def.engageDistance + UnityEngine.Random.Range(-def.engageDistanceSpread, def.engageDistanceSpread));
            }
            state = next;
            switch (next)
            {
                case ShipState.Wander:
                    wanderPoint = PickWanderPoint();
                    stateUntil = Time.time + def.wanderTimeout;
                    break;
                case ShipState.Idle:
                    stateUntil = Time.time + UnityEngine.Random.Range(def.idleSeconds.x, def.idleSeconds.y);
                    break;
                case ShipState.Engage:
                case ShipState.Bombard:
                    lastSeenAt = Time.time;
                    break;
                case ShipState.Dead:
                    target = null;
                    stateUntil = Time.time + def.burnSeconds;
                    if (deathFlames != null)
                        deathFlames.Play(true);
                    break;
            }
            if (cannons != null)
                cannons.SetTarget(next == ShipState.Engage || next == ShipState.Bombard ? target : null);
            StateChanged?.Invoke(next);
        }

        private void Scan()
        {
            bool engaged = state == ShipState.Engage || state == ShipState.Bombard;
            Transform seen = FindTarget(engaged ? def.loseRange : def.detectRange, engaged, out ShipState mode);

            if (seen != null)
            {
                lastSeenAt = Time.time;
                if (seen != target || state != mode)
                {
                    target = seen;
                    SetState(mode);
                }
            }
            else if (engaged && Time.time - lastSeenAt > def.loseSightSeconds)
            {
                target = null;
                SetState(ShipState.Wander);   // heads back to a point near home
            }
        }

        // Nearest object tagged PlayerShip or Player within range and in sight. Looked up by tag
        // rather than a physics overlap, so scenery colliders (an island's rocks and trees) can't
        // crowd the player out of the results.
        private Transform FindTarget(float range, bool engaged, out ShipState mode)
        {
            mode = ShipState.Wander;
            Transform best = null;
            float bestDistance = range;
            ConsiderTagged(PlayerShipTag, ref best, ref bestDistance, engaged);
            ConsiderTagged(PlayerTag, ref best, ref bestDistance, engaged);
            if (best != null)
                mode = best.CompareTag(PlayerShipTag) ? ShipState.Engage : ShipState.Bombard;
            return best;
        }

        private void ConsiderTagged(string tag, ref Transform best, ref float bestDistance, bool engaged)
        {
            GameObject.FindGameObjectsWithTag(tag, tagged);   // fills the reused list, no allocation
            for (int i = 0; i < tagged.Count; i++)
            {
                Transform t = tagged[i].transform;
                float distance = FlatDistance(t.position);
                if (distance > bestDistance || !InSight(t, engaged))
                    continue;
                best = t;
                bestDistance = distance;
            }
        }

        private bool InSight(Transform t, bool engaged)
        {
            Vector3 toTarget = t.position - transform.position;
            toTarget.y = 0f;
            if (!engaged && def.viewAngle < 360f
                && Vector3.Angle(transform.forward, toTarget) > def.viewAngle * 0.5f)
                return false;

            if (def.sightBlockers != 0)
            {
                Vector3 lookout = transform.position + Vector3.up * def.lookoutHeight;
                if (Physics.Linecast(lookout, t.position, def.sightBlockers, QueryTriggerInteraction.Ignore))
                    return false;
            }
            return true;
        }

        // Circle the player: sail along the tangent (keeps a broadside on it), plus a pull in or
        // out to hold engageDistance.
        private Vector3 EngageHeading()
        {
            Vector3 toPlayer = target.position - transform.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            if (distance < 0.01f)
                return transform.forward;
            Vector3 radial = toPlayer / distance;
            // Every ship circles the same way: ships going opposite ways round one ring met head-on,
            // and avoidance plus the overlap push made them jiggle and reverse.
            Vector3 tangent = Vector3.Cross(Vector3.up, radial) * orbitSign;
            // Closes in hard but backs off only gently, so a player who chases it gets a broadside, not a stern.
            float pull = Mathf.Clamp((distance - engageRadius) / engageRadius, -def.engageBackOff, 1f);
            return tangent + radial * pull;
        }

        // Heading that puts the nearer side's cannons square on the target, without the pull.
        private Vector3 BroadsideHeading()
        {
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.0001f)
                return transform.forward;
            Vector3 tangent = Vector3.Cross(Vector3.up, toTarget.normalized);
            return Vector3.Dot(tangent, transform.forward) >= 0f ? tangent : -tangent;
        }

        private void Steer(Vector3 direction, float targetSpeed)
        {
            float dt = Time.deltaTime;
            direction.y = 0f;
            if (avoidance != null)
            {
                if (direction.sqrMagnitude > 0.0001f)
                    direction.Normalize();   // so the avoidance weighs the same at any distance
                direction += avoidance.SteerOffset;
                direction.y = 0f;
            }
            if (direction.sqrMagnitude < MinSteer)
                direction = transform.forward;   // wants and avoidance cancel out: hold course rather than flip
            if (targetSpeed > 0f)
                direction = ClearHeading(direction);   // round islands and rocks, not through them
            if (direction.sqrMagnitude > 0.0001f)
            {
                Quaternion wanted = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, def.turnSpeed * dt);
                float turning = Quaternion.Angle(transform.rotation, wanted) / 180f;   // 0..1
                targetSpeed *= Mathf.Lerp(1f, def.turnSlowdown, turning);
            }
            speed = Mathf.MoveTowards(speed, targetSpeed, def.acceleration * dt);

            // Last resort, as the player ship does: never sail the bow into land or a rock. It
            // stops dead and keeps turning toward the clear heading until it can go again.
            Vector3 next = transform.position + transform.forward * (speed * dt);
            if (speed > 0f && Blocked(next + transform.forward * halfLength, next.y))
            {
                speed = 0f;
                return;
            }
            transform.position = next;
        }

        // The wanted heading if the sea ahead is clear; otherwise the nearest clear one, trying
        // further and further round on both sides (the side the bow already points first, so it
        // doesn't flip between the two). Nothing clear: turn back.
        private Vector3 ClearHeading(Vector3 wanted)
        {
            wanted.y = 0f;
            if (wanted.sqrMagnitude < 0.0001f)
                return wanted;
            wanted.Normalize();
            if (PathClear(wanted))
                return wanted;

            float step = Mathf.Max(5f, def.landProbeStep);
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

        // Open sea from the bow out to landLookAhead along this heading.
        private bool PathClear(Vector3 heading)
        {
            Vector3 position = transform.position;
            Vector3 bow = position + heading * halfLength;
            float reach = Mathf.Max(def.landLookAhead, halfWidth);
            return !Blocked(bow + heading * (reach * 0.5f), position.y)
                && !Blocked(bow + heading * reach, position.y);
        }

        // Land or shallows under the point, or a rock, dock or tower at it. Ships (this one, other
        // enemy ships, the player ship) and loose physics objects such as cannonballs don't count:
        // EnemyShipAvoidance handles ships.
        private bool Blocked(Vector3 point, float waterline)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null && terrain.SampleHeight(point) + terrain.transform.position.y > waterline - def.keelClearance)
                return true;

            // Above the waterline, so the seabed in the shallows never counts as a rock.
            float radius = Mathf.Max(0.5f, halfWidth * 0.8f);
            Vector3 centre = new Vector3(point.x, waterline + radius + 0.5f, point.z);
            int count = Physics.OverlapSphereNonAlloc(centre, radius, obstacleHits, def.obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = obstacleHits[i];
                if (hit.transform.IsChildOf(transform) || spawnedInside.Contains(hit))
                    continue;
                Rigidbody body = hit.attachedRigidbody;
                if (body != null && !body.isKinematic)
                    continue;   // cannonballs, fireballs, debris
                if (hit.GetComponentInParent<EnemyShipController>() != null || IsPlayerShip(hit.transform))
                    continue;
                return true;
            }
            return false;
        }

        private static bool IsPlayerShip(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.CompareTag(PlayerShipTag))
                    return true;
            return false;
        }

        private void RememberSpawnOverlaps()
        {
            spawnedInside.Clear();
            Vector3 halfExtents = new Vector3(halfWidth, 3f, halfLength);
            int count = Physics.OverlapBoxNonAlloc(transform.position + Vector3.up * 2f, halfExtents, obstacleHits,
                                                   transform.rotation, def.obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!obstacleHits[i].transform.IsChildOf(transform))
                    spawnedInside.Add(obstacleHits[i]);
        }

        // A random point near home, preferring open sea: a point on land could never be reached.
        private Vector3 PickWanderPoint()
        {
            Vector3 point = home;
            for (int i = 0; i < WanderPointTries; i++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * def.wanderRadius;
                point = home + new Vector3(offset.x, 0f, offset.y);
                if (!Blocked(point, home.y))
                    return point;
            }
            return point;   // all tries on land: the timeout picks again later
        }

        private float FlatDistance(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private void OnDrawGizmosSelected()
        {
            if (def == null)
                return;
            Vector3 centre = Application.isPlaying ? home : transform.position;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(centre, def.wanderRadius);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, def.detectRange);
            if (Application.isPlaying && state == ShipState.Wander)
                Gizmos.DrawLine(transform.position, wanderPoint);
            if (Application.isPlaying && state == ShipState.Engage && target != null)
            {
                Gizmos.color = Color.yellow;   // the ring this ship is trying to hold round the player
                Gizmos.DrawWireSphere(target.position, engageRadius);
            }
        }

        public void TakeDamage(int damage)
        {
            if (isAlive)
            {
                shipHealth -= Mathf.Max(damage - shipDefense, 1);   // a weak hit still scratches, never heals
                Debug.Log("Enemy ship took damage: " + damage + ", remaining health: " + shipHealth);
                if (shipHealth <= 0)
                {
                    isAlive = false;
                    SetState(ShipState.Dead);   // also clears the cannons' target, so it stops firing
                }
            }
        }
    }
}
