using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Result
{
    // 通常のカプセルのボタンの反応。選ぶ（載せる・キーボードなどのフォーカス）と持ち上がって呼吸し、押すと沈む。
    // 色・縞・枠は状態（通常・選択中・押下・無効）ごとの値（CapsuleArt.StyleOf）へ、イベントを受けたその場で替える。
    // 当たり判定を持つボタン自身は動かさず、影・面・縞・枠・文字だけを同じ姿勢で動かす（動きで載せた・外れたが繰り返されないように）。
    public sealed class PopFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        // 動きの値。長さは Canvas の単位（Figma の 2 倍）。Package ごとに同じ値を1つずつ置く（Package どうしは参照しない）
        const float SelectedScale = 1.05f;
        const float SelectedLift = 12f;
        const float PressedDrop = 12f;
        const float LiftSeconds = 0.18f;
        const float ReturnSeconds = 0.12f;
        // OutBack の行き過ぎ。1 で、動く量の約 3.7%
        const float Overshoot = 1f;
        const float BreathSeconds = 1.2f;
        const float BreathAmount = 0.015f;

        // ボタンの姿勢。Shadow は、拡大する前の影の幅（真下へのずれ）
        struct Pose
        {
            public float Scale, Lift, Shadow;

            public Pose(float scale, float lift, float shadow)
            {
                Scale = scale;
                Lift = lift;
                Shadow = shadow;
            }
        }

        [SerializeField] Selectable control;
        // 真下にずれる影。無効のときは消す
        [SerializeField] Image shadow;
        [SerializeField] Image face;
        [SerializeField] GradientTint faceTint;
        // 斜めの縞。無効のときは消す
        [SerializeField] RawImage stripes;
        // 面の上に重ねる枠（外形は変えず、内側に描く）
        [SerializeField] Image border;
        [SerializeField] TMP_Text label;

        readonly List<Object> generated = new List<Object>();
        readonly Dictionary<int, Sprite> borders = new Dictionary<int, Sprite>();
        bool hover;
        bool pressed;
        bool focused;
        bool focusByPointer;
        bool lastInteractable = true;
        bool built;
        Pose current;
        Tween move, breath;

        // いまの状態と、そのときの見た目の値（試験が読む）
        internal CapsuleState State { get; private set; }
        internal CapsuleStyle Style { get; private set; }

        void Awake()
        {
            Build();
            Refresh(true);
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
            Refresh(false);
        }

        void OnDisable()
        {
            hover = pressed = focused = focusByPointer = false;
            if (built) Refresh(true);
        }

        void OnDestroy()
        {
            KillTweens();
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
            // このボタンを押したまま戻ったときは押した形のまま。ほかの物を押したまま載ったときは押した形にしない
            pressed = eventData.pointerPress == gameObject;
            Refresh(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            // 押したまま外れても、離す（OnPointerUp）までは押した見た目を保つ
            hover = false;
            Refresh(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            pressed = true;
            Refresh(false);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            Refresh(false);
        }

        public void OnSelect(BaseEventData eventData)
        {
            // クリックで選ばれたときは選択中の見た目にしない。キーボード・ゲームパッドで選んだときだけ。
            // すでにキーボードなどで選ばれている間に押されても（Button が押すたびに、ポインターつきで選び直す）、選び方は変えない
            focusByPointer = eventData is PointerEventData && (!focused || focusByPointer);
            focused = true;
            Refresh(false);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            focused = false;
            focusByPointer = false;
            Refresh(false);
        }

        static Pose PoseOf(CapsuleState state)
        {
            float width = CapsuleArt.StyleOf(state).ShadowOffset;
            switch (state)
            {
                case CapsuleState.Focus: return new Pose(SelectedScale, SelectedLift, width);
                case CapsuleState.Pressed: return new Pose(1f, -PressedDrop, width);
                default: return new Pose(1f, 0f, width);
            }
        }

        // snap は、動かさずにその場で決める（最初と、画面を閉じたとき）
        void Refresh(bool snap)
        {
            bool active = control == null || control.IsInteractable();
            var next = !active ? CapsuleState.Disabled : pressed ? CapsuleState.Pressed
                : hover || (focused && !focusByPointer) ? CapsuleState.Focus : CapsuleState.Normal;
            // 状態が変わらないイベント（載せている間のフォーカスなど）では、動きを作り直さない
            if (next == State && !snap) return;
            var before = State;
            State = next;
            Paint(CapsuleArt.StyleOf(next));
            var goal = PoseOf(next);
            if (snap || next == CapsuleState.Pressed || next == CapsuleState.Disabled) Snap(goal);
            else if (next == CapsuleState.Focus)
                MoveTo(goal, before == CapsuleState.Pressed ? ReturnSeconds : LiftSeconds, Ease.OutBack);
            else if (before == CapsuleState.Disabled) Snap(goal);
            else MoveTo(goal, ReturnSeconds, Ease.OutCubic);
        }

        void Paint(CapsuleStyle style)
        {
            Style = style;
            faceTint.SetColors(style.FaceStart, style.FaceEnd);
            // 縞は白の濃さ（不透明度）を変えずに、押している間だけ白を面と同じ割合で暗くする
            stripes.color = new Color(style.StripeBrightness, style.StripeBrightness, style.StripeBrightness, style.StripeAlpha);
            stripes.enabled = style.StripeAlpha > 0f;
            border.sprite = borders[style.BorderWidth];
            border.color = style.Border;
            shadow.enabled = style.ShadowOffset > 0;
            label.color = style.Label;
        }

        // 今見えている姿勢（呼吸の分も含む）から、goal へ動かす
        void MoveTo(Pose goal, float seconds, Ease ease)
        {
            KillTweens();
            var from = current;
            move = DOTween.To(p =>
                {
                    current = new Pose(Mathf.LerpUnclamped(from.Scale, goal.Scale, p),
                        Mathf.LerpUnclamped(from.Lift, goal.Lift, p), Mathf.LerpUnclamped(from.Shadow, goal.Shadow, p));
                    Place();
                }, 0f, 1f, seconds)
                .SetEase(ease, Overshoot).SetUpdate(true).SetTarget(this)
                .OnComplete(() =>
                {
                    move = null;
                    current = goal;
                    Place();
                    if (State == CapsuleState.Focus) StartBreath();
                });
        }

        void Snap(Pose goal)
        {
            KillTweens();
            current = goal;
            Place();
        }

        void StartBreath()
        {
            breath = DOTween.To(p =>
                {
                    current.Scale = SelectedScale * (1f + BreathAmount * Mathf.Sin(2f * Mathf.PI * p));
                    Place();
                }, 0f, 1f, BreathSeconds)
                .SetEase(Ease.Linear).SetLoops(-1, LoopType.Restart).SetUpdate(true).SetTarget(this);
        }

        void KillTweens()
        {
            move?.Kill();
            breath?.Kill();
            move = breath = null;
        }

        // どの部品もボタンの中心に置いてあるので、同じ倍率と持ち上がりでまとまって動く
        void Place()
        {
            Place(face.rectTransform, 0f);
            Place(stripes.rectTransform, 0f);
            Place(border.rectTransform, 0f);
            Place(label.rectTransform, 0f);
            Place(shadow.rectTransform, current.Shadow * current.Scale);
        }

        void Place(RectTransform part, float below)
        {
            part.localScale = new Vector3(current.Scale, current.Scale, 1f);
            part.anchoredPosition = new Vector2(0f, current.Lift - below);
        }
    }
}
