using Ahoy.Core;
using UnityEngine;

namespace Ahoy.Ships
{
    public class ShipBullet : MonoBehaviour
    {
        [SerializeField] private int shipDamage;
        [SerializeField] private ShipCannonBall shipBullet;
        [SerializeField] private int totalDamage;
        private Rigidbody rigidbody;

        public int TotalDamage => totalDamage;
        // The ball's Type Object (damage, force, sea level), e.g. for the cannon to predict where it lands.
        public ShipCannonBall Def => shipBullet;

        private void Awake()
        {
            rigidbody = GetComponent<Rigidbody>();
        }

        // No timer: a ball ends only when it hits something or drops below the sea (Update).
        void OnEnable()
        {
            totalDamage = shipDamage + shipBullet.damage;
            rigidbody.AddForce(transform.forward * shipBullet.addedForce, ForceMode.Impulse);
        }


        // A ball that drops below the sea surface splashes down. The sea has no collider.
        private void Update()
        {
            if (transform.position.y > shipBullet.seaLevel)
                return;
            ShipEvents.RaiseCannonballImpact(transform.position, ImpactSurface.Water);
            RemoveMe();
        }

        void RemoveMe()
        {
            rigidbody.linearVelocity = Vector3.zero;
            rigidbody.angularVelocity = Vector3.zero;
            PoolManager.Instance.ReturnObject(gameObject.name, gameObject);
        }

        public void SetDamage(int damage)
        {
            shipDamage = damage;
            totalDamage = shipDamage + shipBullet.damage;   // OnEnable ran before this was called
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.gameObject.layer == LayerMask.NameToLayer("Player")) return;
            Vector3 point = collision.GetContact(0).point;
            IShipDamageable ship = collision.gameObject.GetComponent<IShipDamageable>();
            if (ship != null && ship.IsAlive)
            {
                ship.TakeDamage(totalDamage);
                ShipEvents.RaiseCannonballImpact(point, ImpactSurface.Ship);
                RemoveMe();
                return;
            }
            // Anything else solid (a wall, rock, cliff or the shore) ends the shot with a puff
            // instead of letting the ball roll on. A ship that is already sunk is not a hit.
            if (ship == null)
            {
                ShipEvents.RaiseCannonballImpact(point, ImpactSurface.Land);
                RemoveMe();
            }
        }
    }
}

