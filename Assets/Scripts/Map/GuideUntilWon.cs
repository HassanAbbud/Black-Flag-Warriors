using Ahoy.Core;
using UnityEngine;

// Takes a minimap guide marker off the guide queue once its location falls to the village.
// PortalCamp does this for land portals; sea portals and strongholds (bosses) need this instead.
[RequireComponent(typeof(MinimapMarker))]
public sealed class GuideUntilWon : MonoBehaviour
{
    [Tooltip("The location this marker guides to.")]
    [SerializeField] private int locationId;

    private MinimapMarker marker;

    private void Awake()
    {
        marker = GetComponent<MinimapMarker>();
        Debug.Assert(locationId > 0, "GuideUntilWon needs the location id", this);
    }

    private void OnEnable() => BattleEvents.LocationChanged += OnLocationChanged;
    private void OnDisable() => BattleEvents.LocationChanged -= OnLocationChanged;

    private void OnLocationChanged(int id, Faction holder)
    {
        if (id == locationId && holder == Faction.Village) MinimapController.UnregisterGuide(marker);
    }
}
