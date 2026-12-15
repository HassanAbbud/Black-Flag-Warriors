using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ahoy.UI
{
    public class PausePanel : BasePanel
    {
        public Button btnResume;
        public Button btnSettings;
        public Button btnQuit;

        private CursorLockMode previousLockMode;
        private bool previousCursorVisible;
        private PlayerInput playerInput;
        private PlayerInput[] playerInputs;

        public override void Init()
        {
            btnResume.onClick.AddListener(() => {
                UImanager.Instance.HidePanel<PausePanel>();
                Time.timeScale = 1f;
            });

            btnSettings.onClick.AddListener(() => UImanager.Instance.ShowPanel<SettingsPanel>());

            btnQuit.onClick.AddListener(() => {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            });
        }

        private void OnEnable()
        {
            previousLockMode = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // pause game input
            playerInputs = FindObjectsByType<PlayerInput>();
            playerInput = null;
            foreach (var input in playerInputs)
            {
                if (input.tag == "Player")
                {
                    playerInput = input;
                    break;
                }
            }
            if (playerInput != null) playerInput.DeactivateInput();
        }

        private void OnDestroy()
        {
            Cursor.lockState = previousLockMode;
            Cursor.visible = previousCursorVisible;

            // let player input reactivate after one frame to avoid input being consumed by the panel's buttons
            if (playerInput != null)
                playerInput.StartCoroutine(ReactivateNextFrame(playerInput));
        }

        private static IEnumerator ReactivateNextFrame(PlayerInput input)
        {
            // activate input after one frame to avoid input being consumed by the panel's buttons
            yield return new WaitForEndOfFrame();
            if (input != null) input.ActivateInput();
        }
    }
}