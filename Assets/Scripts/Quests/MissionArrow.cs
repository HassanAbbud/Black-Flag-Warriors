using System;
using System.Collections.Generic;
using Ahoy.Ships;
using UnityEngine;
using PlayMode = Ahoy.Core.PlayMode;

// W11.1: points at the one next step, never at something far behind water. The step is:
//   a mission in progress -> its objective; none -> the elder who has missions or a reward ready.
// Then, if that is across the sea: on foot -> the nearest dock to board; at sea -> the dock on
// that island closest to it (or the barricade shutting it). The minimap flashes the same step.
public class MissionArrow : MonoBehaviour
{
    [Serializable]
    private struct Target
    {
        public QuestData quest;
        public Transform where;
    }

    [SerializeField] private Target[] targets = new Target[0];
    [SerializeField] private ElderGiver[] elders = new ElderGiver[0];
    [SerializeField] private PlayModeSwitcher switcher;
    [SerializeField] private Transform zahim;
    [SerializeField] private Transform ship;
    [SerializeField] private GuideIslands islands;
    [Tooltip("Optional. Drag a TTF/OTF font here for a custom look.")]
    [SerializeField] private Font font;
    [Tooltip("Closer than this, in metres, the arrow hides: the player has arrived.")]
    [SerializeField] private float arriveDistance = 20f;
    [Tooltip("Opacity of the wood panel behind the arrow and its text. 1 = solid, 0 = gone.")]
    [Range(0f, 1f)] [SerializeField] private float panelOpacity = 0.5f;

    private Texture2D arrow;
    private GUIStyle labelStyle;
    private Transform target;
    private string title, subtitle;
    private float distance;
    private MinimapMarker flashing;
    private readonly Dictionary<Transform, MinimapMarker> markerOf = new Dictionary<Transform, MinimapMarker>();

    private void Awake()
    {
        Debug.Assert(switcher != null && zahim != null && ship != null && islands != null, "MissionArrow: assign Switcher, Zahim, Ship and Islands", this);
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
        Transform goal = Objective(out string goalTitle);
        string stepTitle = goalTitle;
        Transform step = goal != null ? Route(goal, ref stepTitle) : null;
        Flash(step);
        target = null;
        if (step == null || Camera.main == null) return;
        Vector3 d = step.position - (switcher.Mode == PlayMode.Ship ? ship.position : zahim.position);
        d.y = 0f;
        distance = d.magnitude;
        if (distance < arriveDistance) return;
        target = step;
        title = stepTitle;
        subtitle = stepTitle == goalTitle ? null : goalTitle.StartsWith("Mission") ? "for " + goalTitle : "then " + goalTitle.ToLower();   // "Board your ship" / "for Mission 5: ..."
    }

    // The mission in progress, else the elder with something to give.
    private Transform Objective(out string label)
    {
        var qm = QuestManager.Instance;
        if (qm != null)
            foreach (var q in qm.ActiveQuests)
            {
                if (q.completed) continue;
                foreach (var t in targets)
                    if (t.quest == q.data && t.where != null) { label = q.data.title; return t.where; }
            }
        foreach (var e in elders)
            if (e != null && e.HasSomethingFor()) { label = "Talk to the Elder"; return e.transform; }
        label = null;
        return null;
    }

    // Straight there when it is on the same land (or the sea while sailing), else via a dock.
    private Transform Route(Transform goal, ref string label)
    {
        int goalIsland = islands.IslandAt(goal.position);
        bool atSea = switcher.Mode == PlayMode.Ship;
        if (!atSea)
        {
            int here = islands.IslandAt(zahim.position);
            if (goalIsland != 0 && goalIsland == here) return goal;
            Port board = NearestPort(here, zahim.position, true);
            if (board == null) return goal;
            label = "Board your ship";
            return board.Landing;
        }
        if (goalIsland == 0) return goal;   // a sea target: sail straight there
        Port land = NearestPort(goalIsland, goal.position, true);
        if (land != null) { label = "Land at the dock"; return land.Berth; }
        Port shut = NearestPort(goalIsland, goal.position, false);
        if (shut != null && shut.Blocker != null) { label = "Harpoon the barricade"; return shut.Blocker.transform; }
        return goal;
    }

    private Port NearestPort(int island, Vector3 near, bool open)
    {
        Port best = null;
        float bestSqr = float.MaxValue;
        foreach (Port p in switcher.Ports)
        {
            if (p == null || p.Open != open || islands.IslandAt(p.Landing.position) != island) continue;
            float sqr = (p.Landing.position - near).sqrMagnitude;
            if (sqr < bestSqr) { bestSqr = sqr; best = p; }
        }
        return best;
    }

    // The minimap flashes the same step: its own marker, or the nearest one beside it (a dock's).
    private void Flash(Transform step)
    {
        MinimapMarker m = step != null ? MarkerFor(step) : null;
        if (m == flashing) return;
        MinimapController.ClearGuides();
        if (flashing != null) flashing.isGuideTarget = false;
        flashing = m;
        if (m == null) return;
        m.guideOrder = -1000;
        MinimapController.RegisterGuide(m);
    }

    private MinimapMarker MarkerFor(Transform step)
    {
        if (markerOf.TryGetValue(step, out MinimapMarker found) && found != null) return found;
        found = step.GetComponentInParent<MinimapMarker>();
        if (found == null)
        {
            float best = 30f * 30f;
            foreach (MinimapMarker m in FindObjectsByType<MinimapMarker>(FindObjectsSortMode.None))
            {
                if (m.type == MarkerType.Enemy || m.type == MarkerType.Ally || m.type == MarkerType.Player || m.type == MarkerType.PlayerShip) continue;
                float sqr = (m.transform.position - step.position).sqrMagnitude;
                if (sqr < best) { best = sqr; found = m; }
            }
        }
        markerOf[step] = found;
        return found;
    }

    private void OnGUI()
    {
        if (target == null || Event.current.type != EventType.Repaint) return;
        if (labelStyle == null) labelStyle = PirateGUI.Label(font, TextAnchor.MiddleCenter, FontStyle.Bold, PirateGUI.Parchment);

        Transform cam = Camera.main.transform;
        Vector3 fwd = cam.forward; fwd.y = 0f;
        Vector3 to = target.position - cam.position; to.y = 0f;
        float angle = Vector3.SignedAngle(fwd, to, Vector3.up);   // 0 = straight ahead

        float s = PirateGUI.Scale;
        float size = 54f * s;
        Vector2 centre = new Vector2(Screen.width * 0.5f, 270f * s);   // below the progress bar and the location panel
        float h = subtitle == null ? 116f : 140f;
        Rect box = new Rect(centre.x - 210f * s, centre.y - 42f * s, 420f * s, h * s);
        Color oldColor = GUI.color;
        GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, oldColor.a * panelOpacity);
        GUI.Box(box, GUIContent.none, PirateGUI.Panel);   // only the panel is faded; arrow and text stay solid
        GUI.color = oldColor;

        Matrix4x4 old = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, centre);
        GUI.color = PirateGUI.Gold;
        GUI.DrawTexture(new Rect(centre.x - size * 0.5f, centre.y - size * 0.5f, size, size), arrow);
        GUI.color = oldColor;
        GUI.matrix = old;

        labelStyle.fontSize = Mathf.RoundToInt(18f * s);
        GUI.Label(new Rect(box.x, centre.y + 26f * s, box.width, 24f * s), $"{title}  -  {distance:F0} m", labelStyle);
        if (subtitle == null) return;
        labelStyle.fontSize = Mathf.RoundToInt(15f * s);
        GUI.Label(new Rect(box.x, centre.y + 50f * s, box.width, 22f * s), subtitle, labelStyle);
    }
}
