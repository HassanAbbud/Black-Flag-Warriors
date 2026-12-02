using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace Ahoy.Presentation
{
    // The button names every prompt shows, for the device the player last pressed a button on:
    // Xbox names after a pad press, keyboard and mouse names after a key or click.
    public static class ControlGlyphs
    {
        public enum Control { Move, Look, Light, Heavy, Dodge, Guard, LockOn, SwitchTarget, Interact, Bomb, Sail, Fire, Harpoon, Map }

        static readonly string[] Pad = { "Left Stick", "Right Stick", "X", "Y", "A", "LT", "RS", "Flick RS", "D-Pad Up", "B", "Left Stick", "RT", "RB", "View" };
        static readonly string[] Keys = { "WASD", "Mouse", "LMB", "RMB", "Space", "Shift", "Q", "Flick Mouse", "E", "B", "WASD", "LMB", "RMB", "M" };

        static IDisposable listener;

        public static bool UsingGamepad { get; private set; }

        public static string Key(Control c) => (UsingGamepad ? Pad : Keys)[(int)c];

        // Replaces {Light}, {LockOn} ... in a text with the current device's button names.
        public static string Fill(string text)
        {
            for (int i = 0; i < Pad.Length; i++)
                text = text.Replace("{" + (Control)i + "}", Key((Control)i));
            return text;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            Debug.Assert(Pad.Length == Enum.GetValues(typeof(Control)).Length && Keys.Length == Pad.Length, "ControlGlyphs: one name per control and device");
            listener?.Dispose();
            UsingGamepad = Gamepad.current != null;   // a connected pad is the likely controller until a key says otherwise
            listener = InputSystem.onAnyButtonPress.Call(control => UsingGamepad = control.device is Gamepad);
        }
    }
}
