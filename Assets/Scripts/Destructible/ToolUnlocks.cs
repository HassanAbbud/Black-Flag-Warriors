using System;
using Ahoy.Core;
using UnityEngine;

// W8.2: which tools Zahim has. The elder's rewards arrive the moment their mission is won:
// bombs when mission 4 falls to the village, the harpoon when mission 7 does.
public sealed class ToolUnlocks : MonoBehaviour
{
    [Tooltip("The location whose capture gives the bombs.")]
    [SerializeField] private int bombMission = 4;
    [Tooltip("The location whose capture gives the harpoon.")]
    [SerializeField] private int harpoonMission = 7;

    private static ToolUnlocks current;
    private bool bombs, harpoon;

    // Observer: the HUD shows the reward banner (Code Patterns 2.5).
    public event Action<ToolType> Unlocked;

    public int BombMission => bombMission;
    public int HarpoonMission => harpoonMission;

    public static bool Has(ToolType tool) =>
        current != null && (tool == ToolType.Bomb ? current.bombs : tool == ToolType.Harpoon && current.harpoon);

    private void OnEnable()
    {
        Debug.Assert(current == null || current == this, "ToolUnlocks: only one per scene", this);
        current = this;
        BattleEvents.LocationChanged += OnLocationChanged;
    }

    private void OnDisable()
    {
        BattleEvents.LocationChanged -= OnLocationChanged;
        if (current == this) current = null;
    }

    private void OnLocationChanged(int locationId, Faction holder)
    {
        if (holder != Faction.Village) return;
        if (locationId == bombMission && !bombs) Give(ref bombs, ToolType.Bomb);
        if (locationId == harpoonMission && !harpoon) Give(ref harpoon, ToolType.Harpoon);
    }

    private void Give(ref bool flag, ToolType tool)
    {
        flag = true;
        Debug.Log($"ToolUnlocks: {tool} obtained", this);
        Unlocked?.Invoke(tool);
    }
}
