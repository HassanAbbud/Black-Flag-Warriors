using UnityEngine;
using UnityEngine.InputSystem;

namespace Ahoy.Ships
{
    // Follow camera for the sea, Black Flag style (W8.5): sits behind the ship and swings round as
    // A/D turn it. The right stick or mouse (Look) orbits it around the ship, and the cannon aims
    // where it looks. With the def's autoRecenter on, it drifts back behind the stern a few seconds
    // after the last look input; off, the view stays where it was left.
    public sealed class CameraController : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private ShipCameraDef def;
        [Tooltip("The ship's PlayerInput; its Look action moves the camera.")]
        [SerializeField] private PlayerInput lookInput;

        private float currentYaw;
        private float lookYaw;     // orbit added by the player, degrees from behind the ship
        private float lookPitch;   // pitch added by the player
        private float lastLookAt = float.NegativeInfinity;
        // Whose heading the camera swings round to: the ship root that steers, never a child
        // (cannon, aim arrow) that turns with the aim.
        private Transform headingSource;
        private InputAction look;

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            ResolveHeadingSource();
            SnapToTarget();
        }

        private void Start()
        {
            ResolveHeadingSource();
            SnapToTarget();
        }

        // At sea the mouse steers the view, so it is captured like on foot.
        private void OnEnable()
        {
            Cursor.lockState = CursorLockMode.Locked;
            lookYaw = lookPitch = 0f;
            if (lookInput != null) look = lookInput.actions["Look"];
        }

        private void OnDisable() => Cursor.lockState = CursorLockMode.None;

        private void ResolveHeadingSource()
        {
            if (target == null)
            {
                headingSource = null;
                return;
            }
            ShipController ship = target.GetComponentInParent<ShipController>();
            if (ship == null)
                ship = target.GetComponentInChildren<ShipController>();
            headingSource = ship != null ? ship.transform : target;
        }

        // LateUpdate: after the ship has moved this frame, so the camera never lags a frame behind.
        private void LateUpdate()
        {
            if (target == null || def == null)
                return;
            float dt = Time.deltaTime;
            ReadLook(dt);

            // Frame-rate independent smoothing: the same catch-up feel at 30 or 144 fps.
            float yawT = 1f - Mathf.Exp(-def.yawSharpness * dt);
            currentYaw = Mathf.LerpAngle(currentYaw, HeadingYaw() + lookYaw, yawT);

            Quaternion rotation = Quaternion.Euler(Pitch, currentYaw, 0f);
            Vector3 wanted = DesiredPosition(rotation);
            float t = 1f - Mathf.Exp(-def.followSharpness * dt);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, wanted, t), AimRotation());
        }

        // Mouse sends a delta per frame, the stick a held value.
        private void ReadLook(float dt)
        {
            Vector2 turn = Vector2.zero;
            if (look != null && look.enabled)
            {
                Vector2 value = look.ReadValue<Vector2>();
                turn = look.activeControl?.device is Pointer ? value * def.mouseSensitivity : value * (def.stickSpeed * dt);
            }
            if (turn.sqrMagnitude > 0f)
            {
                lastLookAt = Time.time;
                lookYaw = Mathf.Repeat(lookYaw + turn.x + 180f, 360f) - 180f;
                lookPitch -= turn.y;
            }
            else if (def.autoRecenter && Time.time - lastLookAt > def.recenterDelay)
            {
                float back = 1f - Mathf.Exp(-def.yawSharpness * dt);
                lookYaw = Mathf.Lerp(lookYaw, 0f, back);
                lookPitch = Mathf.Lerp(lookPitch, 0f, back);
            }
            lookPitch = Mathf.Clamp(def.pitch + lookPitch, def.pitchLimits.x, def.pitchLimits.y) - def.pitch;
        }

        private float Pitch => def.pitch + lookPitch;

        private void SnapToTarget()
        {
            if (target == null || def == null)
                return;
            currentYaw = HeadingYaw() + lookYaw;
            Quaternion rotation = Quaternion.Euler(Pitch, currentYaw, 0f);
            transform.SetPositionAndRotation(DesiredPosition(rotation), AimRotation());
        }

        // Where the camera faces: pitch places it, then aimUpAngle tilts the view up from there.
        private Quaternion AimRotation()
        {
            return Quaternion.Euler(Pitch - def.aimUpAngle, currentYaw, 0f);
        }

        private float HeadingYaw()
        {
            Transform source = headingSource != null ? headingSource : target;
            return source.eulerAngles.y;
        }

        private Vector3 DesiredPosition(Quaternion rotation)
        {
            Vector3 flatForward = Quaternion.Euler(0f, currentYaw, 0f) * Vector3.forward;
            Vector3 lookAt = target.position + Vector3.up * def.lookHeight + flatForward * def.lookAhead;
            return lookAt - rotation * Vector3.forward * def.distance;
        }
    }
}
