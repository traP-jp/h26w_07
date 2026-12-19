using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hackathon26Win07.Settings
{
    // ボタンの反応。載せると大きく、押すと小さくなって影が縮み、フォーカスは枠の形で示す。
    // 時間をかけず、イベントを受けたその場で見た目を決める（0〜1コマで反応する）。
    public sealed class PopFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] Selectable control;
        // 大きさを変える部品（ボタン全体、またはスライダーのつまみ）
        [SerializeField] RectTransform body;
        // 押すと影が縮む。なければ動かさない
        [SerializeField] RectTransform shadow;
        // 押すと下へ下がる部品（縁・面・文字・枠）
        [SerializeField] RectTransform[] raised;
        // フォーカスの枠。なければ出さない
        [SerializeField] Image ring;
        [SerializeField] int ringRadius;
        [SerializeField] int ringThickness = 10;
        [SerializeField] float hoverScale = 1.055f;
        [SerializeField] float pressScale = 0.96f;
        // 押したときに面が下がる量（Canvas の単位）
        [SerializeField] float drop = 10.4f;
        // 押したときに影が上がる量。面が下がる分より小さく、影の見える幅が縮む
        [SerializeField] float shadowLift = 2.3f;

        Vector2[] raisedRest;
        Vector2 shadowRest;
        CanvasGroup group;
        Sprite ringSprite;
        bool hover;
        bool pressed;
        bool focused;
        bool focusByPointer;
        bool lastInteractable = true;

        void Awake()
        {
            if (body == null) body = (RectTransform)transform;
            raisedRest = new Vector2[raised.Length];
            for (int i = 0; i < raised.Length; i++) raisedRest[i] = raised[i].anchoredPosition;
            if (shadow != null) shadowRest = shadow.anchoredPosition;
            // 押せない間は薄くする（色の切り替えは使わない）
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            if (ring != null)
            {
                if (ringRadius > 0)
                {
                    ringSprite = ScreenSprites.Ring(ringRadius, ringThickness);
                    ring.sprite = ringSprite;
                    ring.type = Image.Type.Sliced;
                }
                ring.raycastTarget = false;
                ring.gameObject.SetActive(false);
            }
            Apply();
        }

        void Update()
        {
            bool now = control == null || control.IsInteractable();
            if (now == lastInteractable) return;
            lastInteractable = now;
            Apply();
        }

        void OnDisable()
        {
            hover = pressed = focused = false;
            if (body != null && group != null) Apply();
        }

        void OnDestroy()
        {
            if (ringSprite == null) return;
            var texture = ringSprite.texture;
            Destroy(ringSprite);
            Destroy(texture);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hover = true;
            // 押したまま出入りしたときは、戻ったところで押した形に戻す
            pressed = eventData.pointerPress == gameObject;
            Apply();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hover = false;
            pressed = false;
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
            // クリックで選ばれたときは枠を出さない。キーボード・ゲームパッドで選んだときだけ出す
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
            bool active = control == null || control.IsInteractable();
            bool down = active && pressed;
            float scale = !active ? 1f : down ? pressScale : hover ? hoverScale : 1f;
            body.localScale = new Vector3(scale, scale, 1f);
            float lowered = down ? drop : 0f;
            for (int i = 0; i < raised.Length; i++) raised[i].anchoredPosition = raisedRest[i] + new Vector2(0f, -lowered);
            if (shadow != null) shadow.anchoredPosition = shadowRest + new Vector2(0f, down ? shadowLift : 0f);
            group.alpha = active ? 1f : 0.6f;
            if (ring != null) ring.gameObject.SetActive(active && focused && !focusByPointer);
        }
    }
}
