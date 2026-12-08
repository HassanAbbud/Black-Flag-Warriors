using Ahoy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ahoy.Ships
{
    // W8.2: the harpoon, used only from the ship (it replaces the boomerang). RB or right click
    // shoots a rope to the closest harpoon wall in reach; when it lands the wall is pulled down.
    // Listed in PlayModeSwitcher's ship drivers, so it is enabled only at sea.
    [RequireComponent(typeof(LineRenderer))]
    public sealed class PlayerShipHarpoon : MonoBehaviour
    {
        [Tooltip("Seconds the rope takes to reach the wall.")]
        [SerializeField] private float flightTime = 0.4f;
        [Tooltip("Where the rope leaves the ship, above its pivot.")]
        [SerializeField] private float launchHeight = 4f;
        [SerializeField] private AudioClip fireSound;

        private InputAction fire;
        private LineRenderer rope;
        private ToolWall target;
        private float flown;

        private void Awake()
        {
            rope = GetComponent<LineRenderer>();
            rope.positionCount = 2;
            rope.useWorldSpace = true;
            rope.enabled = false;
            fire = new InputAction("Harpoon", InputActionType.Button);
            fire.AddBinding("<Gamepad>/rightShoulder");
            fire.AddBinding("<Mouse>/rightButton");
        }

        private void OnEnable() => fire.Enable();

        private void OnDisable()
        {
            fire.Disable();
            rope.enabled = false;
            target = null;
        }

        private void OnDestroy() => fire.Dispose();

        private void Update()
        {
            Vector3 from = transform.position + Vector3.up * launchHeight;
            if (target != null)
            {
                flown += Time.deltaTime;
                Vector3 to = target.transform.position + Vector3.up * 2f;
                rope.SetPosition(0, from);
                rope.SetPosition(1, Vector3.Lerp(from, to, flown / flightTime));
                if (flown < flightTime) return;
                target.Break();
                target = null;
                rope.enabled = false;
                return;
            }

            if (!fire.WasPressedThisFrame() || !ToolUnlocks.Has(ToolType.Harpoon)) return;
            target = ToolWall.Nearest(ToolType.Harpoon, transform.position);
            if (target == null) return;
            flown = 0f;
            Sfx.Play(fireSound, from);
            rope.SetPosition(0, from);
            rope.SetPosition(1, from);
            rope.enabled = true;
        }
    }
}
