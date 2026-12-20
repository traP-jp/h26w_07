using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hackathon26Win07.Start
{
    // 操作方法の「閉じる」と × はポインターでのみ拡大・縮小し、選択だけでは等倍を保つ。
    [RequireComponent(typeof(Button), typeof(CanvasGroup))]
    sealed class HowToPlayButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        Button button;
        CanvasGroup group;
        RectTransform visual;
        RectTransform[] raised;
        Vector2[] rest;
        float drop;
        bool hover, pressed, lastInteractable;

        // パネルを初めて表示する前に、押し下げる部品の位置を一度だけ記録する。影は固定。
        internal void Initialize(RectTransform visual, float drop, params RectTransform[] raised)
        {
            button = GetComponent<Button>();
            group = GetComponent<CanvasGroup>();
            this.visual = visual;
            this.drop = drop;
            this.raised = raised;
            rest = new Vector2[raised.Length];
            for (int i = 0; i < raised.Length; i++) rest[i] = raised[i].anchoredPosition;
        }

        void OnEnable() => Apply();

        void Update()
        {
            if (button.IsInteractable() != lastInteractable) Apply();
        }

        void OnDisable()
        {
            hover = pressed = false;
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

        void Apply()
        {
            bool active = button.IsInteractable();
            lastInteractable = active;
            bool down = active && pressed;
            float scale = !active ? 1f : down ? 0.96f : hover ? 1.055f : 1f;
            // 解放時のレイキャストが押下点を外れないよう、透明な判定は固定する。
            visual.localScale = new Vector3(scale, scale, 1f);
            var offset = down ? Vector2.down * drop : Vector2.zero;
            for (int i = 0; i < raised.Length; i++) raised[i].anchoredPosition = rest[i] + offset;
            group.alpha = active ? 1f : 0.6f;
        }
    }
}
