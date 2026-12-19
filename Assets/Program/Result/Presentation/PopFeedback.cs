using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Result
{
    // 通常のカプセルのボタンの反応。載せると大きく、押すと小さくなる。見た目は状態（通常・選択中・押下・無効）ごとに
    // Figma「v2 カプセル統一」の値（CapsuleArt.StyleOf）へ替える。選択中の別枠の光は出さず、選択中の見た目にそろえる。
    // 時間をかけず、イベントを受けたその場で見た目を決める（0〜1コマで反応する）。
    public sealed class PopFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] Selectable control;
        // 大きさを変える部品（ボタン全体）
        [SerializeField] RectTransform body;
        // 真下にずれる影。無効のときは消す
        [SerializeField] Image shadow;
        [SerializeField] Image face;
        [SerializeField] GradientTint faceTint;
        // 斜めの縞。無効のときは消す
        [SerializeField] RawImage stripes;
        // 面の上に重ねる枠（外形は変えず、内側へ太る）
        [SerializeField] Image border;
        [SerializeField] TMP_Text label;
        [SerializeField] float hoverScale = 1.055f;
        [SerializeField] float pressScale = 0.96f;

        readonly List<Object> generated = new List<Object>();
        readonly Dictionary<int, Sprite> borders = new Dictionary<int, Sprite>();
        bool hover;
        bool pressed;
        bool focused;
        bool focusByPointer;
        bool lastInteractable = true;
        bool built;

        // いまの状態と、そのときの見た目の値（試験が読む）
        internal CapsuleState State { get; private set; }
        internal CapsuleStyle Style { get; private set; }

        void Awake()
        {
            if (body == null) body = (RectTransform)transform;
            Build();
            Apply();
        }

        void Build()
        {
            var capsule = Keep(ScreenSprites.RoundedRect(CapsuleArt.Radius, RoundedCorners.All));
            shadow.sprite = face.sprite = capsule;
            shadow.type = face.type = Image.Type.Sliced;
            shadow.color = CapsuleArt.Shadow;
            // 面は白のまま、頂点の色で横のグラデーションにする
            face.color = Color.white;
            foreach (var state in new[] { CapsuleState.Normal, CapsuleState.Focus, CapsuleState.Pressed, CapsuleState.Disabled })
            {
                int width = CapsuleArt.StyleOf(state).BorderWidth;
                if (!borders.ContainsKey(width)) borders[width] = Keep(ScreenSprites.Ring(CapsuleArt.Radius, width));
            }
            border.type = Image.Type.Sliced;
            stripes.texture = Keep(CapsuleArt.Stripes());
            built = true;
        }

        T Keep<T>(T asset) where T : Object
        {
            generated.Add(asset);
            if (asset is Sprite sprite) generated.Add(sprite.texture);
            return asset;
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
            if (built) Apply();
        }

        void OnDestroy()
        {
            foreach (var asset in generated)
            {
                if (asset == null) continue;
                if (Application.isPlaying) Destroy(asset);
                else DestroyImmediate(asset);
            }
            generated.Clear();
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
            // クリックで選ばれたときは選択中の見た目にしない。キーボード・ゲームパッドで選んだときだけ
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

            State = !active ? CapsuleState.Disabled : down ? CapsuleState.Pressed
                : focused && !focusByPointer ? CapsuleState.Focus : CapsuleState.Normal;
            var style = Style = CapsuleArt.StyleOf(State);
            faceTint.SetColors(style.FaceStart, style.FaceEnd);
            stripes.color = new Color(1f, 1f, 1f, style.StripeAlpha);
            stripes.enabled = style.StripeAlpha > 0f;
            border.sprite = borders[style.BorderWidth];
            border.color = style.Border;
            shadow.enabled = style.ShadowOffset > 0;
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -style.ShadowOffset);
            label.color = style.Label;
        }
    }
}
