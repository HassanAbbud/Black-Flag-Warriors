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

    [Tooltip("W8.2: if set, the quest is won when this location falls to the village; Target Faction and Required Amount are then ignored.")]
    public int locationId;
}