using Ahoy.UI;
using UnityEngine;
using UnityEngine.InputSystem;

public class PauseInput : MonoBehaviour
{
    [SerializeField]
    private InputAction pauseAction = new InputAction("Pause", InputActionType.Button);

    private void Awake()
    {
        pauseAction.AddBinding("<Keyboard>/escape");
        pauseAction.AddBinding("<Gamepad>/start");
    }

    private void OnEnable()
    {
        pauseAction.performed += OnPause;
        pauseAction.Enable();
    }

    private void OnDisable()
    {
        pauseAction.performed -= OnPause;
        pauseAction.Disable();
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
    }

    private void OnPause(InputAction.CallbackContext ctx)
    {
        if (UImanager.Instance == null) return;

        if (UImanager.Instance.IsPanelShown<PausePanel>())
        {
            UImanager.Instance.HidePanel<PausePanel>();
            Time.timeScale = 1f;
        }
        else
        {
            UImanager.Instance.ShowPanel<PausePanel>();
            Time.timeScale = 0f;
        }
    }
}