using Ahoy.Core;
using UnityEngine;

[CreateAssetMenu(menuName = "Quest/QuestData")]
public class QuestData : ScriptableObject
{
    public string questId;
    public string title;
    [TextArea] public string description;

    public Faction targetFaction;     
    public int requiredAmount; 

    [Tooltip("W8.2: if set, the quest is won only when this location falls to the village (a portal: when its boss is beaten). "
           + "Kills of Target Faction still fill the bar up to Required Amount, but never complete it.")]
    public int locationId;

    [Tooltip("Optional. A second line under the description, counted 0/1 until the location's boss is beaten "
           + "(e.g. \"Defeat the boss\"). Only for a quest with a Location Id.")]
    public string bossLine;
}