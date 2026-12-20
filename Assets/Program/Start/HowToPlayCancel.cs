using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hackathon26Win07.Start
{
    [RequireComponent(typeof(Button))]
    sealed class HowToPlayCancel : MonoBehaviour, ICancelHandler
    {
        public void OnCancel(BaseEventData eventData)
        {
            var button = GetComponent<Button>();
            if (!button.IsInteractable()) return;
            eventData.Use();
            button.onClick.Invoke();
        }
    }
}
