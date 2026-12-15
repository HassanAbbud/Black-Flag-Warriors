using Ahoy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ahoy.Player
{
    // Orbit-follow camera. Lives on Zahim so it receives Look from PlayerInput; drives the
    // scene camera assigned in cameraTransform. While LockOn has a target (R52) the camera
    // swings to keep it in front and ignores look input, which LockOn reads as flicks.
    // Once he is dead it ignores input and slowly circles him for the game-over screen.
    public sealed class PlayerCamera : MonoBehaviour
    {
        const string MouseScheme = "Keyboard&Mouse";

        [SerializeField] BalanceConfig balance;
        [SerializeField] PlayerInput playerInput;
        [SerializeField] LockOn lockOn;
        [Tooltip("Found on this object when left empty.")]
        [SerializeField] PlayerMotor motor;
        [Tooltip("The scene camera to drive. Wire it on the scene instance, not on the prefab.")]
        [SerializeField] Transform cameraTransform;
        [SerializeField] bool lockCursor = true;

        float yaw;
        float pitch;
        Vector2 stick;
        Vector2 mouseDelta;
        bool recentering;
        float lockPullBack;   // extra distance while locked on to a big boss
        Vector3 pivot;          // smoothed follow point
        int blockMask;          // what the camera may not pass through: scenery, not people

        public Quaternion YawRotation => Quaternion.Euler(0f, yaw, 0f);

        // Swing behind him (guard). Any look input takes control back.
        public void RecenterBehind() => recentering = true;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            yaw = transform.eulerAngles.y;
            pitch = balance.cameraDefaultPitch;
            pivot = PivotPosition;
            blockMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Water", "Player", "Ignore Raycast", "Monster", "UI");
        }

        void OnEnable()
        {
            if (lockCursor) Cursor.lockState = CursorLockMode.Locked;
            pivot = PivotPosition;   // after a teleport or stepping off the ship: no swoop
        }

        void OnDisable()
        {
            if (lockCursor) Cursor.lockState = CursorLockMode.None;
        }

        // Mouse sends a delta per event; the stick sends a held value.
        void OnLook(InputValue value)
        {
            Vector2 look = value.Get<Vector2>();
            if (playerInput != null && playerInput.currentControlScheme == MouseScheme) mouseDelta += look;
            else stick = new Vector2(Curve(look.x), Curve(look.y));
        }

        // Finer aim near the centre of the stick, full speed at the edge.
        float Curve(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), balance.cameraStickExponent);

        Vector3 PivotPosition => transform.position + Vector3.up * balance.cameraPivotHeight;

        void LateUpdate()
        {
            if (Time.timeScale == 0f)
            {
                mouseDelta = Vector2.zero;
                return;
            }

            float dt = Time.deltaTime;
            Vector2 turn = mouseDelta * balance.cameraMouseSensitivity + stick * (balance.cameraStickSpeed * dt);
            mouseDelta = Vector2.zero;

            if (motor != null && motor.IsDead)
            {
                recentering = false;
                yaw += balance.cameraDeathSpinSpeed * dt;
                pitch = Mathf.Lerp(pitch, balance.cameraDeathPitch, 1f - Mathf.Exp(-balance.cameraDeathPitchSharpness * dt));
            }
            else if (lockOn != null && lockOn.HasTarget)
            {
                recentering = false;

                // Aim high on a big boss so its head, and the weak-point diamond above it, stay in view.
                float aimHeight = Mathf.Max(balance.lockOnTargetHeight, lockOn.TargetHeight * 0.8f);
                Vector3 toTarget = lockOn.Target.position + Vector3.up * aimHeight - PivotPosition;
                float flat = new Vector2(toTarget.x, toTarget.z).magnitude;
                float k = 1f - Mathf.Exp(-balance.lockOnSmoothing * dt); // frame-rate independent smoothing
                lockPullBack = Mathf.Lerp(lockPullBack, Mathf.Min(lockOn.TargetHeight * 0.5f, balance.lockOnMaxPullBack), k);
                if (flat > 0.1f)
                {
                    float desiredYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
                    float lookUp = Mathf.Atan2(toTarget.y, flat + balance.cameraDistance) * Mathf.Rad2Deg;
                    yaw = Mathf.LerpAngle(yaw, desiredYaw, k);
                    pitch = Mathf.Lerp(pitch, Mathf.Clamp(balance.lockOnPitch - lookUp, balance.lockOnMinPitch, balance.lockOnPitch), k);
                }
            }
            else
            {
                lockPullBack = Mathf.Lerp(lockPullBack, 0f, 1f - Mathf.Exp(-balance.lockOnSmoothing * dt));
                if (turn.sqrMagnitude > 0f) recentering = false;
                if (recentering)
                {
                    yaw = Mathf.MoveTowardsAngle(yaw, transform.eulerAngles.y, balance.cameraRecenterSpeed * dt);
                    recentering = Mathf.DeltaAngle(yaw, transform.eulerAngles.y) != 0f;
                }

                yaw += turn.x;
                pitch = Mathf.Clamp(pitch - turn.y, balance.cameraPitchLimits.x, balance.cameraPitchLimits.y);
            }

            if (cameraTransform == null) return;

            pivot = Vector3.Lerp(pivot, PivotPosition, 1f - Mathf.Exp(-balance.cameraFollowSharpness * dt));
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rotation * Vector3.back;
            // Pulled in front of rocks and walls instead of looking through them.
            float wanted = balance.cameraDistance + lockPullBack;
            float distance = Physics.SphereCast(pivot, balance.cameraCollisionRadius, back, out RaycastHit hit,
                                                wanted, blockMask, QueryTriggerInteraction.Ignore)
                ? hit.distance
                : wanted;
            cameraTransform.SetPositionAndRotation(pivot + back * distance, rotation);
        }
    }
}
