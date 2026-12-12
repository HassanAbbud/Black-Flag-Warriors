using UnityEngine;

namespace Ahoy.Ships
{
    // Type Object: how the sea camera follows the ship it is on (Black Flag style, W8.5).
    [CreateAssetMenu(menuName = "Ahoy/Ships/Ship Camera", fileName = "CAM_ShipTopDown")]
    public sealed class ShipCameraDef : ScriptableObject
    {
        [Tooltip("Degrees the camera looks down when it has not been moved.")]
        [Range(0f, 90f)] public float pitch = 18f;
        [Tooltip("Lowest and highest pitch the right stick or mouse can reach, degrees.")]
        public Vector2 pitchLimits = new Vector2(5f, 60f);
        [Tooltip("Metres from the ship to the camera.")]
        public float distance = 26f;
        [Tooltip("Metres above the ship's pivot the camera looks at.")]
        public float lookHeight = 5f;
        [Tooltip("Metres in front of the ship the camera aims at, so more of the sea ahead is on screen.")]
        public float lookAhead = 6f;
        [Tooltip("Degrees the camera tilts up from the ship after it is placed. Same camera position, but the view aims higher, so more sea ahead is on screen. 0 = centred on the look point.")]
        [Range(0f, 45f)] public float aimUpAngle = 6f;
        [Tooltip("How quickly the camera catches up with the ship. Higher = tighter.")]
        public float followSharpness = 6f;

        [Header("Looking around")]
        [Tooltip("Degrees per pixel of mouse movement.")]
        public float mouseSensitivity = 0.12f;
        [Tooltip("Degrees per second at full right-stick deflection.")]
        public float stickSpeed = 150f;
        [Tooltip("Swing back behind the ship by itself once looking stops. Off: the view stays where it was left.")]
        public bool autoRecenter = false;
        [Tooltip("Seconds after the last look input before the camera swings back behind the ship (only with Auto Recenter).")]
        public float recenterDelay = 2.5f;

        [Header("Heading")]
        [Tooltip("How quickly the camera swings round behind the ship as it turns, or back after looking around. Higher = tighter.")]
        public float yawSharpness = 3f;
    }
}
