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

        private void Awake()
        {
            rigidbody = GetComponent<Rigidbody>();
        }

        // Start is called once before the first execution of Update after the MonoBehaviour is created
        void OnEnable()
        {
            Invoke("RemoveMe", shipBullet.lifetime);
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
            CancelInvoke(nameof(RemoveMe));   // returned on a hit: don't let the lifetime timer return it again once reused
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

