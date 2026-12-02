using UnityEngine;
using PlayMode = Ahoy.Core.PlayMode;

namespace Ahoy.Ships
{
    // W8.4: tells the player when a port is close enough to switch between Zahim and the ship (R39).
    // Drawn in the pirate look from PirateGUI, so it needs no Canvas. Fades in and out.
    public sealed class PortPromptHUD : MonoBehaviour
    {
        [SerializeField] private PlayModeSwitcher switcher;
        [Tooltip("Optional. Drag a TTF/OTF font here for a custom look.")]
        [SerializeField] private Font font;
        [SerializeField] private string boardText = "Set sail";
        [SerializeField] private string landText = "Disembark";
        [SerializeField] private float bottomMargin = 110f;
        [SerializeField] private float fadeSpeed = 6f;

        private float alpha;
        private string text;
        private GUIStyle labelStyle;

        private void Update()
        {
            bool show = switcher.CanSwitch;
            alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
            if (show) text = switcher.Mode == PlayMode.OnFoot ? boardText : landText;
        }

        private void OnGUI()
        {
            if (alpha <= 0.01f || Event.current.type != EventType.Repaint) return;

            if (labelStyle == null)
                labelStyle = PirateGUI.Label(font, TextAnchor.MiddleLeft, FontStyle.Bold, PirateGUI.Parchment);

            float s = Screen.height / 1080f;
            float keyW = (Ahoy.Presentation.ControlGlyphs.UsingGamepad ? 110f : 38f) * s;   // "D-Pad Up" needs room
            float w = 212f * s + keyW, h = 60f * s;
            Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height - bottomMargin * s - h, w, h);
            Rect key = new Rect(box.x + 12f * s, box.y + (h - 38f * s) * 0.5f, keyW, 38f * s);

            labelStyle.fontSize = Mathf.RoundToInt(24f * s);
            GUIStyle keyStyle = PirateGUI.KeyCap;
            keyStyle.fontSize = Mathf.RoundToInt(22f * s);
            if (font != null) keyStyle.font = font;

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Box(box, GUIContent.none, PirateGUI.Panel);
            GUI.Box(key, Ahoy.Presentation.ControlGlyphs.Key(Ahoy.Presentation.ControlGlyphs.Control.Interact), keyStyle);
            GUI.Label(new Rect(key.xMax + 14f * s, box.y, box.xMax - key.xMax - 20f * s, h), text, labelStyle);
            GUI.color = old;
        }
    }
}
