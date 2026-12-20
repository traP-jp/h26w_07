using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hackathon26Win07.Start
{
    // 設定画面の PopFeedback と同じ反応を、操作方法の閉じるボタンに付ける。
    [RequireComponent(typeof(Button), typeof(CanvasGroup))]
    sealed class HowToPlayButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        Button button;
        CanvasGroup group;
        Image ring;
        RectTransform[] raised;
        Vector2[] rest;
        float drop;
        bool hover, pressed, focused, focusByPointer, lastInteractable;

        // パネルを初めて表示する前に、押し下げる部品の位置を一度だけ記録する。影は固定。
        internal void Initialize(Image ring, float drop, params RectTransform[] raised)
        {
            button = GetComponent<Button>();
            group = GetComponent<CanvasGroup>();
            this.ring = ring;
            this.drop = drop;
            this.raised = raised;
            rest = new Vector2[raised.Length];
            for (int i = 0; i < raised.Length; i++) rest[i] = raised[i].anchoredPosition;
            ring.gameObject.SetActive(false);
        }

        void OnEnable() => Apply();

        void Update()
        {
            if (button.IsInteractable() != lastInteractable) Apply();
        }

        void OnDisable()
        {
            hover = pressed = focused = focusByPointer = false;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hover = true;
            // 押したまま外に出て戻った場合にだけ、再び押した形にする。
            pressed = eventData.pointerPress == gameObject;
            Apply();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hover = pressed = false;
            Apply();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            pressed = true;
            Apply();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            Apply();
        }

        public void OnSelect(BaseEventData eventData)
        {
            focused = true;
            focusByPointer = eventData is PointerEventData;
            Apply();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            focused = false;
            Apply();
        }

        void Apply()
        {
            bool active = button.IsInteractable();
            lastInteractable = active;
            bool down = active && pressed;
            float scale = !active ? 1f : down ? 0.96f : hover ? 1.055f : 1f;
            transform.localScale = new Vector3(scale, scale, 1f);
            var offset = down ? Vector2.down * drop : Vector2.zero;
            for (int i = 0; i < raised.Length; i++) raised[i].anchoredPosition = rest[i] + offset;
            group.alpha = active ? 1f : 0.6f;
            ring.gameObject.SetActive(active && focused && !focusByPointer);
        }
    }
}
