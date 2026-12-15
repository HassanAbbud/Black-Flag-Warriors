using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ahoy.UI
{
    public class PanelFocus : MonoBehaviour
    {
        [SerializeField] private Selectable firstSelected;

        private GameObject lastSelected;

        private void OnEnable()
        {
            StartCoroutine(SelectFirst());
        }

        private IEnumerator SelectFirst()
        {
            // wait for one frame to ensure that the EventSystem has processed the OnEnable event
            yield return null;
            if (EventSystem.current != null && firstSelected != null)
            {
                EventSystem.current.SetSelectedGameObject(firstSelected.gameObject);
            }
        }

        private void Update()
        {
            var es = EventSystem.current;
            if (es == null) return;

            GameObject current = es.currentSelectedGameObject;

            if (current != null)
            {
                // only record the last selected object if it is a child of this panel
                if (current.transform.IsChildOf(transform)) lastSelected = current;
            }
            else if (IsTopPanel() && lastSelected != null && lastSelected.activeInHierarchy)
            {
                // mouse clicked on empty space, or selected item lost after upper panel closed, automatically find it back
                es.SetSelectedGameObject(lastSelected);
            }
        }

        // only the top panel can regain focus, otherwise it will interfere with the upper panel's focus
        private bool IsTopPanel()
        {
            return transform.GetSiblingIndex() == transform.parent.childCount - 1;
        }
    }
}