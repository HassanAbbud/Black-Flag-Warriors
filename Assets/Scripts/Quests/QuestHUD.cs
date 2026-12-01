using UnityEngine;

// W8.4: shows only the next mission, one at a time, so the HUD stays quiet.
public class QuestHUD : MonoBehaviour
{
    [SerializeField] private float width = 280f;
    [SerializeField] private float margin = 15f;
    [SerializeField] private float lineHeight = 22f;
    [SerializeField] private int minimapHeight = 450;

    private GUIStyle titleStyle, questStyle;
    private QuestProgress shown;
    private int shownCurrent = -1;
    private string progressText;   // rebuilt only when the quest or its count changes

    private void InitStyles()
    {
        if (titleStyle != null) return;

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.yellow }
        };
        questStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            wordWrap = true,
            normal = { textColor = Color.white }
        };
    }

    private void OnGUI()
    {
        var qm = QuestManager.Instance;
        if (qm == null) return;

        // The first quest not yet completed is the next mission.
        QuestProgress next = null;
        var list = qm.ActiveQuests;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].completed) continue;
            next = list[i];
            break;
        }
        if (next == null) return;

        InitStyles();

        if (next != shown || next.current != shownCurrent)
        {
            shown = next;
            shownCurrent = next.current;
            progressText = $"{next.data.description}  {next.current}/{next.data.requiredAmount}";
        }

        float height = 40f + lineHeight * 2.2f;
        Rect window = new Rect(Screen.width - width - margin, minimapHeight + margin, width, height);

        GUI.Box(window, GUIContent.none);

        GUILayout.BeginArea(new Rect(window.x + 10, window.y + 8, window.width - 20, window.height - 16));
        GUILayout.Label("Next mission", titleStyle);
        GUILayout.Label(next.data.title, questStyle);
        GUILayout.Label(progressText, questStyle);
        GUILayout.EndArea();
    }
}
