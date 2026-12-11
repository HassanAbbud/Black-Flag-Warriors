using Ahoy.Core;
using UnityEngine;

namespace Ahoy.Ships
{
    // Swings the player ship's cannon toward where the camera looks and fires it (W8.5: the
    // right stick or mouse moves the camera, so one control aims on gamepad and mouse alike).
    // Sits on the cannon object (a child of the ship). The cannon aims at whatever is under the
    // centre of the screen (an enemy hull, the shore, or the sea), swings round to face it, and tips
    // the barrel to the angle that drops the ball on it. Aims too far to reach use the def's far
    // angle; looking up past that fires the way the camera looks, up to straight overhead.
    // The fire press arrives from PlayerShipController; nothing here reads a device directly.
    [DisallowMultipleComponent]
    public sealed class PlayerShipCannonController : MonoBehaviour
    {
        [Tooltip("The ship this cannon belongs to. Found in the parents automatically if left empty.")]
        [SerializeField] private PlayerShipController ship;
        [Tooltip("Where cannonballs leave the barrel. Its forward is the firing direction.")]
        [SerializeField] private Transform muzzlePoint;
        [Tooltip("Camera whose view the cannon follows. Uses the MainCamera-tagged camera if left empty.")]
        [SerializeField] private Camera aimCamera;
        [SerializeField] private AudioClip fireSound;

        // Flat, normalised world direction from the cannon toward the aim point. Read by PlayerShipAimArrow.
        public Vector3 AimDirection => aimDirection;
        // Where aiming is measured from: the cannon's pivot, which sits toward the bow, not the ship's centre.
        public Vector3 AimOrigin => transform.position;
        // True once the reload is done, so the next press fires at once. Read by PlayerShipAimReticle.
        public bool IsLoaded => Time.time >= readyAt;

        private PlayerShipDef def;
        // The shot's flight, read once from the cannonball prefab, for TryPredictImpact.
        private bool canPredict;
        private float launchSpeed;   // metres per second: the ball's impulse over its mass
        private float seaLevel;
        // The ship's own colliders: a ball fired straight up falls back through the deck instead of
        // resting on it forever (balls have no lifetime; they end only on a hit or in the sea).
        private Collider[] shipColliders;
        private Vector3 aimDirection;
        private float yaw;              // degrees off the bow, what the cannon is pointing at now
        private float elevation;        // degrees above flat, what the barrel is raised to now
        private float wantedElevation;  // what the aim point asks for, -90..90
        private float fireRequestedAt;  // when the last unconsumed fire press happened; < 0 = none
        private float readyAt;

        // Shared by every aim and prediction cast, so none of them allocates.
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private const float AimRayLength = 2000f;    // metres the crosshair looks for something to hit
        private const float ArcStepLength = 8f;      // metres of flight per cast when tracing the arc
        private const int MaxArcSteps = 150;         // straight up and back down is about 65

        private void Awake()
        {
            if (ship == null)
                ship = GetComponentInParent<PlayerShipController>();
            if (aimCamera == null)
                aimCamera = Camera.main;
            def = ship.Def;
            shipColliders = ship.GetComponentsInChildren<Collider>(true);
            ReadBallistics();
        }

        // ShipBullet gives the ball one impulse along the muzzle's forward; after that only gravity
        // acts on it (the prefab has no drag). So the speed is fixed and the arc can be solved exactly.
        private void ReadBallistics()
        {
            GameObject ball = ship.Cannonball;
            if (ball == null || !ball.TryGetComponent(out ShipBullet bullet) || bullet.Def == null
                || !ball.TryGetComponent(out Rigidbody body))
                return;
            launchSpeed = bullet.Def.addedForce / Mathf.Max(0.0001f, body.mass);
            seaLevel = bullet.Def.seaLevel;
            canPredict = muzzlePoint != null;
        }

        // Where a ball fired right now ends: the first hull, rock or shore along its arc, else its
        // splash on the sea. Follows the barrel as it is, not the camera, so while the cannon is
        // still swinging round the answer swings with it. Read by PlayerShipAimReticle.
        public bool TryPredictImpact(out Vector3 point)
        {
            point = default;
            Vector3 gravity = Physics.gravity;
            float g = -gravity.y;
            if (!canPredict || g <= 0.0001f)
                return false;   // no gravity: the ball never comes down

            Vector3 start = muzzlePoint.position;
            Vector3 velocity = muzzlePoint.forward * launchSpeed;
            if (start.y <= seaLevel)
            {
                point = start;   // below the sea already: ShipBullet ends it on its first frame
                return true;
            }

            // start.y + vy t - g t^2 / 2 = seaLevel, the later root (always >= 0 above the sea).
            float vy = velocity.y;
            float splashTime = (vy + Mathf.Sqrt(vy * vy + 2f * g * (start.y - seaLevel))) / g;
            int steps = Mathf.Clamp(Mathf.CeilToInt(splashTime * launchSpeed / ArcStepLength), 1, MaxArcSteps);
            float dt = splashTime / steps;

            Vector3 from = start;
            for (int i = 1; i <= steps; i++)
            {
                float t = dt * i;
                Vector3 to = start + velocity * t + 0.5f * t * t * gravity;
                Vector3 segment = to - from;
                if (TryCast(from, segment, segment.magnitude, out RaycastHit hit))
                {
                    point = hit.point;
                    return true;
                }
                from = to;
            }
            point = from;   // the splash
            return true;
        }

        // Nearest solid thing along the ray that a ball would stop on: not this ship, not a ball,
        // not a trigger. The sea has no collider; callers handle it themselves.
        private bool TryCast(Vector3 origin, Vector3 direction, float length, out RaycastHit nearest)
        {
            nearest = default;
            if (length < 0.0001f)
                return false;
            int count = Physics.RaycastNonAlloc(origin, direction / length, hits, length, ~0, QueryTriggerInteraction.Ignore);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (found && hit.distance >= nearest.distance)
                    continue;
                if (hit.collider.transform.IsChildOf(ship.transform))
                    continue;
                Rigidbody body = hit.collider.attachedRigidbody;
                if (body != null && body.TryGetComponent(out ShipBullet _))
                    continue;
                nearest = hit;
                found = true;
            }
            return found;
        }

        private void OnEnable()
        {
            yaw = 0f;
            elevation = wantedElevation = def.cannonElevation;
            readyAt = 0f;
            fireRequestedAt = -1f;
            aimDirection = ship.transform.forward;
        }

        // Command: remember the press; TryConsumeFire fires it once the cannon is loaded.
        public void BufferFire() => fireRequestedAt = Time.time;

        private void Update()
        {
            if (!ship.IsAlive)
            {
                fireRequestedAt = -1f;
                return;
            }

            UpdateAimDirection();
            TurnTowardAim(Time.deltaTime);
            TryConsumeFire();
        }

        private void UpdateAimDirection()
        {
            if (aimCamera == null)
                return;
            // The sea surface the balls splash on; the ship's height if the ball could not be read.
            float seaHeight = canPredict ? seaLevel : ship.transform.position.y;
            Plane sea = new Plane(Vector3.up, new Vector3(0f, seaHeight, 0f));
            Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

            // What the crosshair is on: the nearer of a hull, rock or shore and the sea.
            bool onSea = sea.Raycast(ray, out float seaDistance);
            float distance = onSea ? seaDistance : AimRayLength;
            bool onSomething = TryCast(ray.origin, ray.direction, distance, out RaycastHit hit);
            float lookPitch = Mathf.Asin(Mathf.Clamp(ray.direction.y, -1f, 1f)) * Mathf.Rad2Deg;

            if (!onSea && !onSomething)
            {
                // Looking at the sky: face the way the camera looks. Just above the horizon the far
                // angle keeps the throw long; looking higher than that fires up where you look.
                Vector3 flat = ray.direction;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.0001f)
                    aimDirection = flat.normalized;
                wantedElevation = Mathf.Clamp(lookPitch, def.cannonFarElevation, 90f);
                return;
            }

            // From the cannon, not the ship's centre: the cannon is near the bow, and aiming from the
            // centre left it pointing parallel to the aim point instead of at it.
            Vector3 target = onSomething ? hit.point : ray.GetPoint(seaDistance);
            Vector3 toAim = target - transform.position;
            toAim.y = 0f;
            if (toAim.sqrMagnitude > 0.0001f)
                aimDirection = toAim.normalized;
            if (canPredict)
            {
                // Hitting what the crosshair is on wins. Only far aims (capped at the far angle)
                // let a high look lift the barrel further, so a slight upward look at a ship
                // close by never turns into a lob into the sky.
                float toHit = ElevationToHit(target, out bool reachable);
                wantedElevation = reachable && toHit < def.cannonFarElevation
                    ? toHit
                    : Mathf.Clamp(lookPitch, def.cannonFarElevation, 90f);
            }
        }

        // The flatter of the two barrel angles that drop a ball from the muzzle onto target, in degrees,
        // -90 (straight down) to 90. reachable is false when even the best throw falls short.
        private float ElevationToHit(Vector3 target, out bool reachable)
        {
            reachable = true;
            Vector3 start = muzzlePoint.position;
            Vector3 d = target - start;
            float dy = d.y;
            d.y = 0f;
            float dx = d.magnitude;
            float g = -Physics.gravity.y;
            if (dx < 0.01f)
                return dy < 0f ? -90f : 90f;   // right below or above the muzzle
            if (g <= 0.0001f)
                return Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;   // no gravity: straight at it

            float v2 = launchSpeed * launchSpeed;
            float root = v2 * v2 - g * (g * dx * dx + 2f * dy * v2);
            if (root < 0f)
            {
                reachable = false;
                return 45f;   // the longest throw
            }
            return Mathf.Atan((v2 - Mathf.Sqrt(root)) / (g * dx)) * Mathf.Rad2Deg;
        }

        private void TurnTowardAim(float dt)
        {
            Transform shipTransform = ship.transform;
            float wanted = Vector3.SignedAngle(shipTransform.forward, aimDirection, Vector3.up);
            wanted = Mathf.Clamp(wanted, -def.cannonYawLimit, def.cannonYawLimit);
            yaw = Mathf.MoveTowardsAngle(yaw, wanted, def.cannonTurnSpeed * dt);
            elevation = Mathf.MoveTowards(elevation, wantedElevation, def.cannonPitchSpeed * dt);
            // Unity is left-handed: a negative x rotation raises the barrel.
            // Measured from the ship as if it sat level: the hull heels in a turn, and a heeled
            // frame would tip a sideways barrel up or down, throwing the splash (and the
            // reticle) metres nearer or further. Any offset the parent has from the ship is kept.
            Quaternion level = Quaternion.Euler(0f, shipTransform.eulerAngles.y, 0f);
            Quaternion parentFromShip = Quaternion.Inverse(shipTransform.rotation) * transform.parent.rotation;
            transform.rotation = level * parentFromShip * Quaternion.Euler(-elevation, yaw, 0f);
        }

        private void TryConsumeFire()
        {
            if (fireRequestedAt < 0f)
                return;
            if (Time.time - fireRequestedAt > def.fireBuffer)
            {
                fireRequestedAt = -1f;   // pressed too long before the reload finished - drop it
                return;
            }
            if (Time.time < readyAt)
                return;

            fireRequestedAt = -1f;
            readyAt = Time.time + def.fireCooldown;
            Fire();
        }

        private void Fire()
        {
            GameObject ball = ship.Cannonball;
            if (ball == null || muzzlePoint == null)
                return;
            GameObject shot = PoolManager.Instance.GetObject(ball.name, ball, muzzlePoint.position, muzzlePoint.rotation);
            Sfx.Play(fireSound, muzzlePoint.position);
            // Again on every shot: Unity forgets an ignore pair when a pooled ball is switched off.
            if (shot.TryGetComponent(out Collider ballCollider))
                for (int i = 0; i < shipColliders.Length; i++)
                    if (shipColliders[i] != null)
                        Physics.IgnoreCollision(ballCollider, shipColliders[i]);
            if (shot.TryGetComponent(out ShipBullet bullet))
                bullet.SetDamage(ship.CannonDamage);
            ShipEvents.RaiseCannonFired(muzzlePoint.position, muzzlePoint.rotation);
        }
    }
}
