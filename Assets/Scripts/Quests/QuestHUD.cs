using UnityEngine;

// W8.4: shows only the next mission, one at a time. Pirate look from PirateGUI.
public class QuestHUD : MonoBehaviour
{
    [Tooltip("Optional. Drag a TTF/OTF font here for a custom look.")]
    [SerializeField] private Font font;
    [SerializeField] private float width = 300f;
    [SerializeField] private float margin = 15f;
    [SerializeField] private int minimapHeight = 450;

    private GUIStyle headerStyle, titleStyle, detailStyle, countStyle;
    private QuestProgress shown;
    private int shownCurrent = -1;
    private string detailText, countText;   // rebuilt only when the quest or its count changes

    private void InitStyles()
    {
        if (headerStyle != null) return;
        headerStyle = PirateGUI.Label(font, TextAnchor.MiddleLeft, FontStyle.Bold, PirateGUI.Gold);
        titleStyle = PirateGUI.Label(font, TextAnchor.MiddleLeft, FontStyle.Bold, PirateGUI.Parchment);
        detailStyle = PirateGUI.Label(font, TextAnchor.MiddleLeft, FontStyle.Normal, PirateGUI.ParchmentDim);
        countStyle = PirateGUI.Label(font, TextAnchor.MiddleRight, FontStyle.Bold, PirateGUI.Gold);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;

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

        int required = Mathf.Max(1, next.data.requiredAmount);
        if (next != shown || next.current != shownCurrent)
        {
            shown = next;
            shownCurrent = next.current;
            detailText = next.data.description;
            countText = $"{next.current}/{required}";
        }

        // Second line: the boss of the mission's location, 0/1 (a completed quest is not shown).
        bool bossRow = next.data.locationId != 0 && !string.IsNullOrEmpty(next.data.bossLine);

        float s = PirateGUI.Scale;
        float w = width * s, h = (bossRow ? 136f : 112f) * s, pad = 16f * s;
        Rect box = new Rect(Screen.width - w - margin * s, (minimapHeight + margin) * s, w, h);   // scaled like the minimap canvas
        float x = box.x + pad, inner = box.width - pad * 2f;

        headerStyle.fontSize = Mathf.RoundToInt(13f * s);
        titleStyle.fontSize = Mathf.RoundToInt(20f * s);
        detailStyle.fontSize = Mathf.RoundToInt(14f * s);
        countStyle.fontSize = Mathf.RoundToInt(15f * s);

        GUI.Box(box, GUIContent.none, PirateGUI.Panel);

        GUI.Label(new Rect(x, box.y + 9f * s, inner, 20f * s), "NEXT MISSION", headerStyle);
        PirateGUI.Fill(new Rect(x, box.y + 32f * s, inner, 1.5f * s), new Color(1f, 1f, 1f, 0.45f) * PirateGUI.Gold);
        GUI.Label(new Rect(x, box.y + 38f * s, inner, 26f * s), next.data.title, titleStyle);

        // progress bar
        Rect bar = new Rect(x, box.y + 70f * s, inner, 8f * s);
        PirateGUI.Fill(bar, new Color(0f, 0f, 0f, 0.5f));
        bar.width = inner * Mathf.Clamp01(next.current / (float)required);
        PirateGUI.Fill(bar, PirateGUI.Gold);

        GUI.Label(new Rect(x, box.y + 82f * s, inner - 60f * s, 22f * s), detailText, detailStyle);
        GUI.Label(new Rect(x + inner - 60f * s, box.y + 82f * s, 60f * s, 22f * s), countText, countStyle);
        if (bossRow)
        {
            GUI.Label(new Rect(x, box.y + 106f * s, inner - 60f * s, 22f * s), next.data.bossLine, detailStyle);
            GUI.Label(new Rect(x + inner - 60f * s, box.y + 106f * s, 60f * s, 22f * s), "0/1", countStyle);
        }
    }
}
