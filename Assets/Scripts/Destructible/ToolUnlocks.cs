using System;
using Ahoy.Core;
using UnityEngine;

// W8.2 / W11.1: which tools Zahim has. The elders hand them over as mission rewards: the village
// elder gives the bombs, the north elder the harpoon (ElderGiver calls Grant).
public sealed class ToolUnlocks : MonoBehaviour
{
    private static ToolUnlocks current;
    private bool bombs, harpoon;

    // Observer: the HUD shows the reward banner (Code Patterns 2.5).
    public event Action<ToolType> Unlocked;

    public static bool Has(ToolType tool) =>
        current != null && (tool == ToolType.Bomb ? current.bombs : tool == ToolType.Harpoon && current.harpoon);

    private void OnEnable()
    {
        Debug.Assert(current == null || current == this, "ToolUnlocks: only one per scene", this);
        current = this;
    }

    private void OnDisable()
    {
        if (current == this) current = null;
    }

    public void Grant(ToolType tool)
    {
        Debug.Assert(tool == ToolType.Bomb || tool == ToolType.Harpoon, "ToolUnlocks: only bombs and the harpoon", this);
        if (Has(tool)) return;
        if (tool == ToolType.Bomb) bombs = true; else harpoon = true;
        Debug.Log($"ToolUnlocks: {tool} obtained", this);
        Unlocked?.Invoke(tool);
    }
}
