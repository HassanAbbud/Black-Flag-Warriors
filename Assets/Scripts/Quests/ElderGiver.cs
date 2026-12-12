using System;
using Ahoy.Core;
using UnityEngine;

// W11.1: an elder hands out missions in batches and pays a reward when a batch is done, as in the
// level design (Elder Mission 1: 3 & 4 -> bombs; Elder Mission 2: 5 & 6; Elder Mission 3: 7 ->
// harpoon). Walk up to talk: he gives the next batch, or the reward for a finished one and then
// the next batch at once. MissionArrow reads HasSomethingFor to send the player back to him.
[RequireComponent(typeof(Collider))]
public sealed class ElderGiver : MonoBehaviour
{
    [Serializable]
    public struct Batch
    {
        public QuestData[] quests;
        [Tooltip("Given when every quest of this batch is done and the player comes back.")]
        public bool hasReward;
        public ToolType reward;
    }

    [SerializeField] private Batch[] batches = new Batch[0];
    [Tooltip("Optional. This elder has nothing to give until that elder's batches are all finished.")]
    [SerializeField] private ElderGiver after;
    [SerializeField] private ToolUnlocks unlocks;
    [SerializeField] private ToolPromptHUD banner;
    [SerializeField] private string playerTag = "Player";

    private int given;      // batches handed out
    private int rewarded;   // batches whose reward was paid (or that had none)

    public bool AllDone => rewarded >= batches.Length;

    private void Awake()
    {
        Debug.Assert(unlocks != null && banner != null, "ElderGiver needs ToolUnlocks and the banner HUD", this);
        Debug.Assert(GetComponent<Collider>().isTrigger, "ElderGiver's collider must be a trigger", this);
        foreach (Batch b in batches)
            foreach (QuestData q in b.quests) Debug.Assert(q != null, "ElderGiver: an empty mission slot", this);
    }

    // True when talking to him now gives something: a reward ready, or a new batch.
    public bool HasSomethingFor()
    {
        if (AllDone || (after != null && !after.AllDone)) return false;
        if (rewarded < given) return BatchComplete(rewarded);
        return given < batches.Length;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag) || (after != null && !after.AllDone)) return;
        // Pay every finished batch first, then hand out the next one.
        while (rewarded < given && BatchComplete(rewarded))
        {
            if (batches[rewarded].hasReward) unlocks.Grant(batches[rewarded].reward);
            rewarded++;
        }
        if (rewarded == given && given < batches.Length)
        {
            foreach (QuestData q in batches[given].quests) QuestManager.Instance.StartQuest(q);
            banner.ShowBanner("NEW MISSIONS", string.Join("  /  ", Array.ConvertAll(batches[given].quests, q => q.title)));
            given++;
        }
    }

    private bool BatchComplete(int index)
    {
        foreach (QuestData q in batches[index].quests)
        {
            bool done = false;
            foreach (var p in QuestManager.Instance.ActiveQuests)
                if (p.data == q && p.completed) { done = true; break; }
            if (!done) return false;
        }
        return true;
    }
}
