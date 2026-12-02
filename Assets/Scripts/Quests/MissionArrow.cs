using System;
using UnityEngine;

// Points the player at the next mission: an arrow at the top of the screen that turns with the
// camera, with the mission name and distance. Pirate look from PirateGUI. Hidden once there.
public class MissionArrow : MonoBehaviour
{
    [Serializable]
    private struct Target
    {
        public QuestData quest;
        public Transform where;
    }

    [SerializeField] private Target[] targets = new Target[0];
    [Tooltip("Optional. Drag a TTF/OTF font here for a custom look.")]
    [SerializeField] private Font font;
    [Tooltip("Closer than this, in metres, the arrow hides: the player has arrived.")]
    [SerializeField] private float arriveDistance = 25f;

    private Texture2D arrow;
    private GUIStyle labelStyle;
    private Transform target;
    private string title;
    private float distance;

    private void Awake()
    {
        // A filled triangle pointing up, built once.
        const int n = 64;
        arrow = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float half = (n - 1 - y) * 0.5f * 0.8f;   // wide at the bottom, a point at the top
                bool inside = Mathf.Abs(x - n * 0.5f) <= half && y > 4;
                arrow.SetPixel(x, y, inside ? Color.white : Color.clear);
            }
        arrow.Apply();
    }

    private void OnDestroy() => Destroy(arrow);

    private void Update()
    {
        target = null;
        var qm = QuestManager.Instance;
        Camera cam = Camera.main;
        if (qm == null || cam == null) return;

        // Same rule as the Next Mission box: the first quest not yet done.
        QuestData next = null;
        foreach (var q in qm.ActiveQuests)
            if (!q.completed) { next = q.data; break; }
        if (next == null) return;

        foreach (var t in targets)
            if (t.quest == next) { target = t.where; break; }
        if (target == null) return;

        Vector3 d = target.position - cam.transform.position;
        d.y = 0f;
        distance = d.magnitude;
        if (distance < arriveDistance) { target = null; return; }
        title = next.title;
    }

    private void OnGUI()
    {
        if (target == null || Event.current.type != EventType.Repaint) return;
        if (labelStyle == null) labelStyle = PirateGUI.Label(font, TextAnchor.MiddleCenter, FontStyle.Bold, PirateGUI.Parchment);

        Transform cam = Camera.main.transform;
        Vector3 fwd = cam.forward; fwd.y = 0f;
        Vector3 to = target.position - cam.position; to.y = 0f;
        float angle = Vector3.SignedAngle(fwd, to, Vector3.up);   // 0 = straight ahead

        float s = Screen.height / 1080f;
        float size = 54f * s;
        Vector2 centre = new Vector2(Screen.width * 0.5f, 270f * s);   // below the progress bar and the location panel
        Rect box = new Rect(centre.x - 190f * s, centre.y - 42f * s, 380f * s, 116f * s);
        GUI.Box(box, GUIContent.none, PirateGUI.Panel);

        Matrix4x4 old = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, centre);
        Color oldColor = GUI.color;
        GUI.color = PirateGUI.Gold;
        GUI.DrawTexture(new Rect(centre.x - size * 0.5f, centre.y - size * 0.5f, size, size), arrow);
        GUI.color = oldColor;
        GUI.matrix = old;

        labelStyle.fontSize = Mathf.RoundToInt(18f * s);
        GUI.Label(new Rect(box.x, centre.y + 26f * s, box.width, 24f * s), $"{title}  -  {distance:F0} m", labelStyle);
    }
}
