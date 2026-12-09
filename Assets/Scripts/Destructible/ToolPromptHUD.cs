using Ahoy.Core;
using Ahoy.Ships;
using UnityEngine;
using Ahoy.Presentation;
using Control = Ahoy.Presentation.ControlGlyphs.Control;
using PlayMode = Ahoy.Core.PlayMode;

// W8.2: near a bomb wall on foot, or a harpoon wall at sea, says which button opens it or which
// mission gives the tool. Also shows a banner when a tool is obtained. Pirate look from PirateGUI.
public sealed class ToolPromptHUD : MonoBehaviour
{
    [SerializeField] private PlayModeSwitcher switcher;
    [SerializeField] private ToolUnlocks unlocks;
    [SerializeField] private Transform zahim;
    [SerializeField] private Transform ship;
    [Tooltip("Optional. Drag a TTF/OTF font here for a custom look.")]
    [SerializeField] private Font font;
    [SerializeField] private float bottomMargin = 190f;
    [SerializeField] private float bannerSeconds = 5f;
    [SerializeField] private float fadeSpeed = 6f;
    [SerializeField] private AudioClip unlockSound;

    private float alpha;
    private string key, text;
    private string bannerTitle, bannerText;
    private float bannerUntil;
    private GUIStyle labelStyle, titleStyle;

    private void Awake()
    {
        Debug.Assert(switcher != null && unlocks != null && zahim != null && ship != null, "ToolPromptHUD: assign Switcher, Unlocks, Zahim and Ship", this);
    }

    private void OnEnable() => unlocks.Unlocked += OnUnlocked;
    private void OnDisable() => unlocks.Unlocked -= OnUnlocked;

    private void OnUnlocked(ToolType tool)
    {
        bool bomb = tool == ToolType.Bomb;
        ShowBanner(bomb ? "BOMBS OBTAINED" : "HARPOON OBTAINED",
                   bomb ? $"On foot, press {Key(Control.Bomb)} near cracked rocks" : $"At sea, press {Key(Control.Harpoon)} near a barricade");
        Sfx.Play(unlockSound, Camera.main != null ? Camera.main.transform.position : transform.position);
    }

    private static string Key(Control c) => ControlGlyphs.Key(c);

    // A big centred message for a few seconds: a tool obtained, or new missions from an elder.
    public void ShowBanner(string title, string text)
    {
        bannerTitle = title;
        bannerText = text;
        bannerUntil = Time.unscaledTime + bannerSeconds;
    }

    private void Update()
    {
        bool atSea = switcher.Mode == PlayMode.Ship;
        ToolType tool = atSea ? ToolType.Harpoon : ToolType.Bomb;
        ToolWall wall = ToolWall.Nearest(tool, atSea ? ship.position : zahim.position);
        bool show = wall != null && (atSea || zahim.gameObject.activeInHierarchy);
        alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
        if (!show) return;

        if (ToolUnlocks.Has(tool))
        {
            key = Key(atSea ? Control.Harpoon : Control.Bomb);
            text = atSea ? "Fire the harpoon" : "Place a bomb";
        }
        else
        {
            key = null;
            text = atSea ? "A harpoon could pull this down. The north Elder has one."
                         : "Cracked rocks. The village Elder has bombs.";
        }
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (labelStyle == null)
        {
            labelStyle = PirateGUI.Label(font, TextAnchor.MiddleLeft, FontStyle.Bold, PirateGUI.Parchment);
            titleStyle = PirateGUI.Label(font, TextAnchor.MiddleCenter, FontStyle.Bold, PirateGUI.Gold);
        }
        float s = Screen.height / 1080f;
        if (Time.unscaledTime < bannerUntil) DrawBanner(s);
        if (alpha > 0.01f) DrawPrompt(s);
    }

    private void DrawPrompt(float s)
    {
        float keyW = key == null ? 0f : Mathf.Max(38f, 16f * key.Length) * s;
        float w = (key == null ? 520f : 300f) * s + keyW, h = 60f * s;
        Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height - bottomMargin * s - h, w, h);
        labelStyle.fontSize = Mathf.RoundToInt(22f * s);

        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.Box(box, GUIContent.none, PirateGUI.Panel);
        float x = box.x + 14f * s;
        if (key != null)
        {
            GUIStyle keyStyle = PirateGUI.KeyCap;
            keyStyle.fontSize = Mathf.RoundToInt(20f * s);
            if (font != null) keyStyle.font = font;
            GUI.Box(new Rect(x, box.y + (h - 38f * s) * 0.5f, keyW, 38f * s), key, keyStyle);
            x += keyW + 14f * s;
        }
        GUI.Label(new Rect(x, box.y, box.xMax - x - 10f * s, h), text, labelStyle);
        GUI.color = old;
    }

    private void DrawBanner(float s)
    {
        float w = 560f * s, h = 96f * s;
        Rect box = new Rect((Screen.width - w) * 0.5f, 370f * s, w, h);   // under the mission arrow
        titleStyle.fontSize = Mathf.RoundToInt(30f * s);
        labelStyle.fontSize = Mathf.RoundToInt(20f * s);
        labelStyle.alignment = TextAnchor.MiddleCenter;
        GUI.Box(box, GUIContent.none, PirateGUI.Panel);
        GUI.Label(new Rect(box.x, box.y + 8f * s, w, 44f * s), bannerTitle, titleStyle);
        GUI.Label(new Rect(box.x, box.y + 50f * s, w, 36f * s), bannerText, labelStyle);
        labelStyle.alignment = TextAnchor.MiddleLeft;
    }
}
