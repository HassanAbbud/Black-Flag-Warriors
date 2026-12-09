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
            InputSystem.onAfterUpdate -= Poll;
            InputSystem.onAfterUpdate += Poll;
        }

        // Button presses alone miss a player who only steers: sailing is all sticks and triggers.
        // A pushed stick or trigger means the pad; the mouse moving means keyboard and mouse.
        static void Poll()
        {
            Gamepad pad = Gamepad.current;
            if (pad != null && (pad.leftStick.ReadValue().sqrMagnitude > 0.25f || pad.rightStick.ReadValue().sqrMagnitude > 0.25f
                                || pad.leftTrigger.ReadValue() > 0.5f || pad.rightTrigger.ReadValue() > 0.5f))
                UsingGamepad = true;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.delta.ReadValue().sqrMagnitude > 25f)
                UsingGamepad = false;
        }
    }
}
