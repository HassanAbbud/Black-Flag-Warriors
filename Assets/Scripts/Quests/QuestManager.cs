using Ahoy.Core;
using System;
using System.Collections.Generic;
using UnityEngine;

public class QuestProgress
{
    public QuestData data;
    public int current;
    public bool completed;
}

public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance { get; private set; }

    private readonly List<QuestProgress> activeQuests = new();
    public IReadOnlyList<QuestProgress> ActiveQuests => activeQuests; // for onGUI display

    public event Action<QuestProgress> OnQuestUpdated;   // for UI 
    public event Action<QuestProgress> OnQuestCompleted;

    [Tooltip("Missions accepted at the start, in the order the Next Mission box shows them. No NPC needs to be talked to.")]
    [SerializeField] private QuestData[] autoAccepted = new QuestData[0];

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
    }

    // Start, not Awake: the battle must be set up for StartQuest to see locations already won.
    private void Start()
    {
        foreach (QuestData q in autoAccepted) StartQuest(q);
    }

    private void OnEnable()
    {
        GameEvents.OnTargetDestroyed += HandleTargetDestroyed;
        BattleEvents.LocationChanged += HandleLocationChanged;
    }

    private void OnDisable()
    {
        GameEvents.OnTargetDestroyed -= HandleTargetDestroyed;
        BattleEvents.LocationChanged -= HandleLocationChanged;
    }

    public void StartQuest(QuestData data)
    {
        var q = new QuestProgress { data = data };
        activeQuests.Add(q);
        Debug.Log($"accept mission：{data.title}");
        // W8.2: a location quest already won before the elder gave it counts at once.
        if (data.locationId != 0 && BattleContext.Progress.TryGetLocation(data.locationId, out BattleLocationStatus status)
            && status.Holder == Faction.Village)
            Complete(q);
    }

    // W8.2: an elder's mission is won when its location falls to the village.
    private void HandleLocationChanged(int locationId, Faction holder)
    {
        if (holder != Faction.Village) return;
        foreach (var q in activeQuests)
            if (!q.completed && q.data.locationId == locationId) Complete(q);
    }

    private void Complete(QuestProgress q)
    {
        q.current = Mathf.Max(1, q.data.requiredAmount);
        q.completed = true;
        OnQuestUpdated?.Invoke(q);
        OnQuestCompleted?.Invoke(q);
        BattleEvents.RaiseQuestCompleted(q.data.questId);   // score on the game-over screen
    }

    private void HandleTargetDestroyed(Faction targetFaction)
    {
        foreach (var q in activeQuests)
        {
            if (q.completed || q.data.targetFaction != targetFaction) continue;

            // A location quest only shows its kills: it ends when the location is won (its boss
            // beaten), not when the count is reached. A full bar means the boss is out.
            if (q.data.locationId != 0)
            {
                if (q.data.requiredAmount <= 1 || q.current >= q.data.requiredAmount) continue;
                q.current++;
                OnQuestUpdated?.Invoke(q);
                continue;
            }

            q.current++;
            OnQuestUpdated?.Invoke(q);

            if (q.current >= q.data.requiredAmount)
            {
                q.completed = true;
                OnQuestCompleted?.Invoke(q);
                BattleEvents.RaiseQuestCompleted(q.data.questId);   // score on the game-over screen
            }
        }
    }
}