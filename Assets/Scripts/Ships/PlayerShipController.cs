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

        public PlayerShipDef Def => def;
        public ShipState State => state;
        public bool IsAlive => state != ShipState.Dead;
        public Faction Faction => Faction.Village;
        public GameObject Cannonball => shipBullet;
        public int CannonDamage => shipAttack + playerAttackInherited;

        private ShipState state;
        private Vector2 moveInput;
        private float speed;
        private int maxHealth;
        private float halfLength;   // from the hull collider: where the bow and stern are
        private float halfWidth;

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

        // A respawned ship resets its own state here.
        private void OnEnable()
        {
            shipHealth = maxHealth;
            speed = 0f;
            moveInput = Vector2.zero;
            SetState(ShipState.Sailing);
        }

        private void Update()
        {
            switch (state)
            {
                case ShipState.Sailing:
                    Sail();
                    break;
                case ShipState.Dead:
                    break;   // no steering while it sinks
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
                    speed = 0f;
                    Died?.Invoke();
                    break;
            }
        }

        private void Sail()
        {
            float dt = Time.deltaTime;
            float turn = Mathf.Abs(moveInput.x) > def.inputDeadZone ? moveInput.x : 0f;
            float throttle = Mathf.Abs(moveInput.y) > def.inputDeadZone ? moveInput.y : 0f;

            transform.Rotate(0f, turn * def.turnSpeed * dt, 0f, Space.World);
            float targetSpeed = throttle >= 0f ? def.maxSpeed * throttle : def.maxSpeed * def.reverseFactor * throttle;
            float rate = Mathf.Abs(targetSpeed) > Mathf.Abs(speed) ? def.acceleration : def.deceleration;
            speed = Mathf.MoveTowards(speed, targetSpeed, rate * dt);

            Vector3 next = transform.position + transform.forward * (speed * dt);
            if (speed != 0f && !SeaAhead(next, Mathf.Sign(speed)))
            {
                speed = 0f;   // ran aground or into a rock: stop dead, steer off
                return;
            }
            transform.position = next;
        }

        // The end of the hull that leads (bow forward, stern in reverse) must have sea under it
        // and nothing solid in it.
        private bool SeaAhead(Vector3 position, float direction)
        {
            Vector3 tip = position + transform.forward * (direction * halfLength);
            Vector3 side = transform.right * (halfWidth * 0.7f);
            float keel = position.y - def.keelClearance;
            if (Ground(tip) > keel || Ground(tip + side) > keel || Ground(tip - side) > keel)
                return false;
            // Above the waterline, so the seabed in the shallows never counts as a rock.
            float radius = halfWidth * 0.8f;
            return !Physics.CheckSphere(tip + Vector3.up * (radius + 0.5f), radius, def.obstacleMask, QueryTriggerInteraction.Ignore);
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
            shipHealth -= Mathf.Max(damage - shipDefense, 1);   // a weak hit still scratches, never heals
            if (shipHealth <= 0)
                SetState(ShipState.Dead);
        }
    }
}
