using Ahoy.Core;
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ahoy.Ships
{
    // Sails the player ship and takes its damage. Aiming and firing are PlayerShipCannonController's
    // job; this class only hands it the fire press. Steering is Black Flag style (W8.5): W/S or the
    // left stick sets the speed, A/D turns the ship, and the camera swings round behind it.
    // Land, shallows, rocks and docks stop it: it only sails where there is sea under the hull.
    // PlayerInput (Invoke Unity Events) calls OnMove and OnAttack.
    [DisallowMultipleComponent]
    public sealed class PlayerShipController : ShipController, IShipDamageable
    {
        // State: one enum, one switch, every transition through SetState.
        public enum ShipState { Sailing, Dead }

        [SerializeField] private PlayerShipDef def;
        [Tooltip("Aims and fires. Found in this ship's children automatically if left empty.")]
        [SerializeField] private PlayerShipCannonController cannon;

        [SerializeField] private int playerAttackInherited = 100;

        // Observer: local news, e.g. for a HUD or respawn listener. Announces, never commands.
        public event Action Died;
        public event Action<int, int> HealthChanged;   // current, max

        public PlayerShipDef Def => def;
        public ShipState State => state;
        public bool IsAlive => state != ShipState.Dead;
        public Faction Faction => Faction.Village;
        public GameObject Cannonball => shipBullet;
        public int CannonDamage => shipAttack + playerAttackInherited;
        // Zahim's shared HP once PlayModeSwitcher has handed it over (ShareHealth); the ship's own before.
        public int CurrentHealth => vitals != null ? Mathf.CeilToInt(vitals.Current) : shipHealth;
        public int MaxHealth => vitals != null ? Mathf.RoundToInt(vitals.Max) : maxHealth;

        private ShipState state;
        private Vector2 moveInput;
        private float speed;
        private float speedVelocity;   // SmoothDamp state
        private float turnRate;        // degrees per second, eased toward the stick
        private float turnVelocity;
        private float heading;         // yaw only; the heel is added on top
        private int maxHealth;
        private float halfLength;   // from the hull collider: where the bow and stern are
        private float halfWidth;
        private float waterline;    // pivot height when it sank, to sink from and float back to
        private IPlayerVitals vitals;   // Zahim's HP, shared on foot and at sea; null: the ship's own
        private bool listening;

        // Own components are resolved once here, never per frame.
        private void Awake()
        {
            if (cannon == null)
                cannon = GetComponentInChildren<PlayerShipCannonController>();
            maxHealth = shipHealth;
            var hull = GetComponent<CapsuleCollider>();
            Debug.Assert(hull != null && hull.direction == 2, "PlayerShipController: needs a CapsuleCollider along the bow (Z)", this);
            halfLength = hull.height * 0.5f * transform.lossyScale.z;
            halfWidth = hull.radius * transform.lossyScale.x;
        }

        // Ship and Zahim share one HP pool (IPlayerVitals): cannon hits on the ship come off his bar,
        // and whatever he lost ashore is what the ship sails with. Called by PlayModeSwitcher.
        public void ShareHealth(IPlayerVitals shared)
        {
            StopListening();
            vitals = shared;
            if (isActiveAndEnabled) Listen();
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        // Runs every time Zahim boards (PlayModeSwitcher turns this on at sea and off on foot), so
        // the bar shows the HP he boards with. A sunk ship refloats (its own HP back to full when
        // nothing is shared; shared HP at 0 is already the game over).
        private void OnEnable()
        {
            if (state == ShipState.Dead)
            {
                if (vitals == null) shipHealth = maxHealth;
                Vector3 p = transform.position;
                transform.position = new Vector3(p.x, waterline, p.z);   // refloat the wreck
            }
            Listen();
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            speed = speedVelocity = turnRate = turnVelocity = 0f;
            moveInput = Vector2.zero;
            heading = transform.eulerAngles.y;
            SetState(ShipState.Sailing);
        }

        private void OnDisable() => StopListening();
        private void OnDestroy() => StopListening();

        private void Listen()
        {
            if (vitals == null || listening) return;
            vitals.HealthChanged += OnSharedHealthChanged;
            vitals.Died += OnSharedDied;
            listening = true;
        }

        private void StopListening()
        {
            if (vitals == null || !listening) return;
            vitals.HealthChanged -= OnSharedHealthChanged;
            vitals.Died -= OnSharedDied;
            listening = false;
        }

        private void OnSharedHealthChanged(float current, float max) =>
            HealthChanged?.Invoke(Mathf.CeilToInt(current), Mathf.RoundToInt(max));

        // Zahim's HP ran out while he sails: the ship goes down with him.
        private void OnSharedDied()
        {
            if (state != ShipState.Dead) SetState(ShipState.Dead);
        }

        private void Update()
        {
            switch (state)
            {
                case ShipState.Sailing:
                    Sail();
                    break;
                case ShipState.Dead:
                    Sink();   // no steering while it sinks
                    break;
            }
        }

        private void SetState(ShipState next)
        {
            state = next;
            switch (next)
            {
                case ShipState.Sailing:
                    break;
                case ShipState.Dead:
                    speed = speedVelocity = turnRate = turnVelocity = 0f;
                    moveInput = Vector2.zero;
                    waterline = transform.position.y;
                    Died?.Invoke();
                    // Zahim goes down with his ship: the same game over as dying on foot (R3).
                    // With shared HP, PlayerHealth has already announced it.
                    if (vitals == null) BattleEvents.RaisePlayerDied();
                    break;
            }
        }

        private void Sail()
        {
            float dt = Time.deltaTime;
            float turn = Mathf.Abs(moveInput.x) > def.inputDeadZone ? moveInput.x : 0f;
            float throttle = Mathf.Abs(moveInput.y) > def.inputDeadZone ? moveInput.y : 0f;

            // Eased rudder and sails: no snapping into a turn or to a new speed.
            turnRate = Mathf.SmoothDamp(turnRate, turn * def.turnSpeed, ref turnVelocity, def.turnEaseTime, Mathf.Infinity, dt);
            float targetSpeed = throttle >= 0f ? def.maxSpeed * throttle : def.maxSpeed * def.reverseFactor * throttle;
            float ease = Mathf.Abs(targetSpeed) > Mathf.Abs(speed) ? def.speedUpTime : def.slowDownTime;
            speed = Mathf.SmoothDamp(speed, targetSpeed, ref speedVelocity, ease, Mathf.Infinity, dt);

            // Ports and respawns may have moved the ship since last frame: follow their yaw.
            heading = Mathf.Abs(Mathf.DeltaAngle(heading, transform.eulerAngles.y)) > 1f ? transform.eulerAngles.y : heading;
            heading += turnRate * dt;
            float heel = -turnRate / Mathf.Max(1f, def.turnSpeed) * def.heelAngle * Mathf.Clamp01(Mathf.Abs(speed) / def.maxSpeed);
            transform.rotation = Quaternion.Euler(0f, heading, heel);

            Vector3 next = transform.position + transform.forward * (speed * dt);
            if (speed != 0f && !SeaAhead(next, Mathf.Sign(speed)))
            {
                speed = speedVelocity = 0f;   // ran aground or into a rock: stop dead, steer off
                return;
            }
            transform.position = next;
        }

        // Settles into the sea and rolls over, down to sinkDepth, then stays there.
        private void Sink()
        {
            Vector3 p = transform.position;
            float depth = Mathf.Min(waterline - p.y + def.sinkSpeed * Time.deltaTime, def.sinkDepth);
            transform.position = new Vector3(p.x, waterline - depth, p.z);
            float roll = def.sinkRoll * (def.sinkDepth > 0f ? depth / def.sinkDepth : 1f);
            transform.rotation = Quaternion.Euler(0f, heading, roll);
        }

        // The end of the hull that leads (bow forward, stern in reverse) must have sea under it
        // and nothing solid in it.
        private bool SeaAhead(Vector3 position, float direction)
        {
            Vector3 tip = position + transform.forward * (direction * halfLength);
            Vector3 side = transform.right * (halfWidth * 0.7f);
            if (!InsideMap(tip)) return false;   // the edge of the world: no sailing off the map
            float keel = position.y - def.keelClearance;
            // Ground above the keel only blocks a move that makes it shallower (level is fine), so a ship already in
            // the shallows (a dock in a sandy lagoon) can always sail back out toward deep water.
            Vector3 nowTip = transform.position + transform.forward * (direction * halfLength);
            if (Shoals(tip, nowTip, keel) || Shoals(tip + side, nowTip + side, keel) || Shoals(tip - side, nowTip - side, keel))
                return false;
            // Above the waterline, so the seabed in the shallows never counts as a rock.
            float radius = halfWidth * 0.8f;
            return !Physics.CheckSphere(tip + Vector3.up * (radius + 0.5f), radius, def.obstacleMask, QueryTriggerInteraction.Ignore);
        }

        private static bool Shoals(Vector3 next, Vector3 now, float keel)
        {
            float ground = Ground(next);
            return ground > keel && ground > Ground(now) + 0.02f;
        }

        private bool InsideMap(Vector3 p)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain == null) return true;
            Vector3 min = terrain.transform.position, size = terrain.terrainData.size;
            float m = def.mapEdgeMargin;
            return p.x > min.x + m && p.x < min.x + size.x - m && p.z > min.z + m && p.z < min.z + size.z - m;
        }

        private static float Ground(Vector3 point)
        {
            Terrain terrain = Terrain.activeTerrain;
            return terrain != null ? terrain.SampleHeight(point) + terrain.transform.position.y : float.NegativeInfinity;
        }

        public void OnMove(InputAction.CallbackContext context)
        {
            moveInput = context.ReadValue<Vector2>();
        }

        // Command: the press becomes an intent; the cannon fires it when it is loaded.
        public void OnAttack(InputAction.CallbackContext context)
        {
            if (context.performed && cannon != null)
                cannon.BufferFire();
        }

        public void SetPlayerAttackInherited(int attack)
        {
            playerAttackInherited = attack;
        }

        public void TakeDamage(int damage)
        {
            if (!IsAlive)
                return;
            int loss = Mathf.Max(damage - shipDefense, 1);   // a weak hit still scratches, never heals
            if (vitals != null)
            {
                vitals.Damage(loss);   // the bar and a sinking come back through the shared events
                return;
            }
            shipHealth -= loss;
            HealthChanged?.Invoke(shipHealth, maxHealth);
            if (shipHealth <= 0)
                SetState(ShipState.Dead);
        }
    }
}
