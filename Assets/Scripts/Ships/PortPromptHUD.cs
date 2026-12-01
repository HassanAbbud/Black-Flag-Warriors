using TMPro;
using UnityEngine;
using PlayMode = Ahoy.Core.PlayMode;

namespace Ahoy.Ships
{
    // W8.4: tells the player when a port is close enough to switch between Zahim and the ship (R39).
    // Reads PlayModeSwitcher.CanSwitch; touches the text only when the prompt or the mode changes.
    public sealed class PortPromptHUD : MonoBehaviour
    {
        [SerializeField] private PlayModeSwitcher switcher;
        [Tooltip("The panel to show and hide.")]
        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text label;
        [SerializeField] private string boardText = "[E]  Set sail";
        [SerializeField] private string landText = "[E]  Disembark";

        private bool shown;
        private PlayMode shownMode;

        private void Start()
        {
            root.SetActive(false);
        }

        private void Update()
        {
            bool show = switcher.CanSwitch;
            PlayMode mode = switcher.Mode;

            if (show && (!shown || mode != shownMode))
                label.text = mode == PlayMode.OnFoot ? boardText : landText;

            if (show != shown) root.SetActive(show);
            shown = show;
            shownMode = mode;
        }
    }
}
