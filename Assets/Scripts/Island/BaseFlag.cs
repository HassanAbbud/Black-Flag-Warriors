using System.Collections;
using Ahoy.Core;
using UnityEngine;

namespace Ahoy.Island
{
    // W11.1: a base's flag shows who holds it: red while the monsters do, blue once the village
    // (the good guys) has taken it, red again if it falls back.
    [RequireComponent(typeof(Renderer))]
    public sealed class BaseFlag : MonoBehaviour
    {
        [Tooltip("The location this flag stands for.")]
        [SerializeField] private int locationId;
        [SerializeField] private Material enemyFlag;
        [SerializeField] private Material conqueredFlag;

        private Renderer cloth;

        private void Awake()
        {
            cloth = GetComponent<Renderer>();
            Debug.Assert(locationId > 0 && enemyFlag != null && conqueredFlag != null, "BaseFlag needs a location id and both materials", this);
        }

        private void OnEnable() => BattleEvents.LocationChanged += OnLocationChanged;
        private void OnDisable() => BattleEvents.LocationChanged -= OnLocationChanged;

        // One frame in, so the battle has set every location's starting holder.
        private IEnumerator Start()
        {
            yield return null;
            Show(BattleContext.Progress.TryGetLocation(locationId, out BattleLocationStatus status) ? status.Holder : Faction.Monsters);
        }

        private void OnLocationChanged(int id, Faction holder)
        {
            if (id == locationId) Show(holder);
        }

        private void Show(Faction holder) => cloth.sharedMaterial = holder == Faction.Village ? conqueredFlag : enemyFlag;
    }
}
