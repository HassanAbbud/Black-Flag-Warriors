using System.Collections.Generic;
using Ahoy.Core;
using Ahoy.Player;
using Ahoy.Presentation;
using Ahoy.Ships;
using UnityEngine;
using Control = Ahoy.Presentation.ControlGlyphs.Control;
using PlayMode = Ahoy.Core.PlayMode;

// The buttons that matter right now, bottom right, named for the keyboard or the Xbox pad
// (whichever was pressed last): attacks on foot, lock-on near a boss, bombs once owned, sailing
// at sea. While locked on, brackets mark the target so it is clear the camera is focused on it.
public sealed class ControlHintsHUD : MonoBehaviour
{
    [SerializeField] private PlayModeSwitcher switcher;
    [SerializeField] private LockOn lockOn;
    [Tooltip("Optional. Drag a TTF/OTF font here for a custom look.")]
    [SerializeField] private Font font;
    [SerializeField] private float margin = 20f;
    [Tooltip("Seconds between checks for a monster worth locking on to.")]
    [SerializeField] private float lockCheckInterval = 0.25f;

    private readonly List<(string key, string label, bool highlight)> rows = new List<(string, string, bool)>();
    private GUIStyle labelStyle, headerStyle;
    private static readonly (float, float)[] Corners = { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) };
    private bool canLock;
    private float nextLockCheck;

    private void Awake()
    {
        Debug.Assert(switcher != null && lockOn != null, "ControlHintsHUD: assign Switcher and Lock On", this);
    }

    private void Update()
    {
        rows.Clear();
        if (switcher.Mode == PlayMode.Ship)
        {
            rows.Add((Key(Control.Sail), "Sail and steer", false));
            rows.Add((Key(Control.Look), "Camera", false));
            rows.Add((Key(Control.Fire), "Fire cannon", false));
            if (ToolUnlocks.Has(ToolType.Harpoon)) rows.Add((Key(Control.Harpoon), "Harpoon", false));
            rows.Add((Key(Control.Map), "Map", false));
            return;
        }

        if (!lockOn.isActiveAndEnabled) return;   // Zahim is off (dead or on the ship)
        if (Time.unscaledTime >= nextLockCheck)
        {
            nextLockCheck = Time.unscaledTime + lockCheckInterval;
            canLock = lockOn.CanLock();
        }
        if (lockOn.HasTarget)
        {
            rows.Add((Key(Control.LockOn), "Release lock", true));
            rows.Add((Key(Control.SwitchTarget), "Switch target", false));
        }
        else if (canLock)
        {
            rows.Add((Key(Control.LockOn), "Lock on to boss", true));
        }
        rows.Add((Key(Control.Light), "Light attack", false));
        rows.Add((Key(Control.Heavy), "Strong attack", false));
        rows.Add((Key(Control.Dodge), "Dodge", false));
        rows.Add((Key(Control.Guard), "Guard", false));
        if (ToolUnlocks.Has(ToolType.Bomb)) rows.Add((Key(Control.Bomb), "Bomb", false));
        rows.Add((Key(Control.Map), "Map", false));
    }

    private static string Key(Control c) => ControlGlyphs.Key(c);

    private void OnGUI()
    {
        if (rows.Count == 0 || Event.current.type != EventType.Repaint) return;
        if (labelStyle == null)
        {
            labelStyle = PirateGUI.Label(font, TextAnchor.MiddleLeft, FontStyle.Bold, PirateGUI.Parchment);
            headerStyle = PirateGUI.Label(font, TextAnchor.MiddleCenter, FontStyle.Bold, PirateGUI.Gold);
        }
        float s = Screen.height / 1080f;
        bool locked = switcher.Mode == PlayMode.OnFoot && lockOn.HasTarget;
        if (locked) DrawLockMarker(s);

        float rowH = 40f * s, keyW = 120f * s, w = 330f * s, pad = 10f * s;
        float header = locked ? 30f * s : 0f;
        float h = rows.Count * rowH + pad * 2f + header;
        Rect box = new Rect(Screen.width - w - margin * s, Screen.height - h - margin * s, w, h);
        GUI.Box(box, GUIContent.none, PirateGUI.Panel);

        labelStyle.fontSize = Mathf.RoundToInt(20f * s);
        GUIStyle keyStyle = PirateGUI.KeyCap;
        keyStyle.fontSize = Mathf.RoundToInt(18f * s);
        if (font != null) keyStyle.font = font;

        float y = box.y + pad;
        if (locked)
        {
            headerStyle.fontSize = Mathf.RoundToInt(18f * s);
            GUI.Label(new Rect(box.x, y, w, header), "LOCKED ON", headerStyle);
            y += header;
        }
        foreach (var (key, label, highlight) in rows)
        {
            GUI.Box(new Rect(box.x + pad, y + 3f * s, keyW, rowH - 6f * s), key, keyStyle);
            labelStyle.normal.textColor = highlight ? PirateGUI.Gold : PirateGUI.Parchment;
            GUI.Label(new Rect(box.x + pad * 2f + keyW, y, w - keyW - pad * 3f, rowH), label, labelStyle);
            y += rowH;
        }
        labelStyle.normal.textColor = PirateGUI.Parchment;
    }

    // Four gold corners round the locked target's middle, so the focus is plain to see.
    private void DrawLockMarker(float s)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 world = lockOn.Target.position + Vector3.up * Mathf.Max(1f, lockOn.TargetHeight * 0.5f);
        Vector3 p = cam.WorldToScreenPoint(world);
        if (p.z <= 0f) return;
        Vector2 c = new Vector2(p.x, Screen.height - p.y);
        float r = 46f * s, len = 18f * s, t = 4f * s;
        Color gold = PirateGUI.Gold;
        foreach (var (dx, dy) in Corners)
        {
            float x = c.x + dx * r, y = c.y + dy * r;
            PirateGUI.Fill(new Rect(dx < 0 ? x : x - len, y - t * 0.5f, len, t), gold);
            PirateGUI.Fill(new Rect(x - t * 0.5f, dy < 0 ? y : y - len, t, len), gold);
        }
    }
}
