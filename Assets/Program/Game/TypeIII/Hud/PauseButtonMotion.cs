using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // 停止メニューのカプセルのボタンの反応（W85b、#218）。選ぶ（載せる・キーボードなどのフォーカス）と持ち上がって呼吸し、
    // 押すと沈んで面・縞・文字が 85% の明るさになる。状態の決まりは設定画面（W85・W86・W92）と同じ。
    // 当たり判定を持つボタン自身は動かさず、影・面の絵・文字の子だけを同じ姿勢で動かす。
    // 絵は PauseMenuView が作って持つ。この部品は差し替えるだけで、破棄しない。
    internal sealed class PauseButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        // 動きの値。長さは Canvas の単位（Figma の 2 倍）。Package ごとに同じ値を1つずつ置く（Package どうしは参照しない）
        const float SelectedScale = 1.05f;
        const float SelectedLift = 12f;
        const float PressedDrop = 12f;
        // 右下へずらす影の長さ。無効のときは影を出さない
        const float NormalShadow = 16f;
        const float SelectedShadow = 24f;
        const float PressedShadow = 4f;
        const float LiftSeconds = 0.18f;
        const float ReturnSeconds = 0.12f;
        // OutBack の行き過ぎ。1 で、動く量の約 3.7%
        const float Overshoot = 1f;
        const float BreathSeconds = 1.2f;
        const float BreathAmount = 0.015f;

        // 文字の色は #3A22A6（Prefab と同じ）。押している間はその 85%。使えない間は Figma の無効の文字色 #918BB5
        static readonly Color LabelInk = new Color(0x3A / 255f, 0x22 / 255f, 0xA6 / 255f, 1f);
        static readonly Color LabelDisabled = new Color(0x91 / 255f, 0x8B / 255f, 0xB5 / 255f, 1f);

        enum State
        {
            Normal,
            Selected,
            Pressed,
            Disabled
        }

        // ボタンの姿勢。Shadow は、拡大する前の影の長さ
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

        Button control;
        Image art, shadow;
        TMP_Text label;
        SpriteState sprites;
        Sprite normal;
        bool hover;
        bool pressed;
        bool focused;
        bool focusByPointer;
        State state;
        Pose current;
        Tween move, breath;

        // View が絵を作る（作り直す）たびに呼ぶ。ボタンが非表示のままでも呼べるように、Awake には頼らない。
        // 見え方はここで決めるので、uGUI の絵の切り替え（クリックで選んだままにも選択中の絵を出す）は使わない。
        internal void Init(Sprite normalSprite, Sprite shadowSprite)
        {
            control = GetComponent<Button>();
            art = control.image;
            shadow = transform.Find("Shadow").GetComponent<Image>();
            label = GetComponentInChildren<TMP_Text>(true);
            control.transition = Selectable.Transition.None;
            sprites = control.spriteState;
            normal = normalSprite;
            shadow.sprite = shadowSprite;
            Refresh(true);
        }

        // 押せるかどうかを変えた直後に呼んで、次のフレームを待たずに見た目を合わせる
        internal void Sync()
        {
            if (control != null) Refresh(false);
        }

        // 入力の状態を忘れて、その場で決め直す（画面を閉じた・設定を開いた）
        internal void Release()
        {
            hover = pressed = focused = focusByPointer = false;
            if (control != null) Refresh(true);
        }

        // 押せるかどうかの変化は通知が無いので、毎フレーム見る
        void Update()
        {
            if (control != null && control.IsInteractable() == (state == State.Disabled)) Refresh(false);
        }

        void OnDisable() => Release();

        void OnDestroy() => KillTweens();

        public void OnPointerEnter(PointerEventData eventData)
        {
            hover = true;
            // このボタンを押したまま戻ったときは押した形のまま。ほかの物を押したまま載ったときは押した形にしない
            pressed = eventData.pointerPress == gameObject;
            Sync();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            // 押したまま外れても、離す（OnPointerUp）までは押した見た目を保つ
            hover = false;
            Sync();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            pressed = true;
            Sync();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            Sync();
        }

        public void OnSelect(BaseEventData eventData)
        {
            // クリックで選ばれたときは選択中の見た目にしない。キーボード・ゲームパッド・コードで選んだときだけ。
            // すでにそう選ばれている間に押されても（Button が押すたびに、ポインターつきで選び直す）、選び方は変えない
            focusByPointer = eventData is PointerEventData && (!focused || focusByPointer);
            focused = true;
            Sync();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            focused = false;
            focusByPointer = false;
            Sync();
        }

        Pose PoseOf(State value)
        {
            switch (value)
            {
                case State.Selected: return new Pose(SelectedScale, SelectedLift, SelectedShadow);
                case State.Pressed: return new Pose(1f, -PressedDrop, PressedShadow);
                case State.Disabled: return new Pose(1f, 0f, 0f);
                default: return new Pose(1f, 0f, NormalShadow);
            }
        }

        // snap は、動かさずにその場で決める（最初と、画面を閉じたとき）
        void Refresh(bool snap)
        {
            // 優先は 押せない > 押している > 選択中 > ふだん
            var next = !control.IsInteractable() ? State.Disabled : pressed ? State.Pressed
                : hover || (focused && !focusByPointer) ? State.Selected : State.Normal;
            // 状態が変わらないイベント（載せている間のフォーカスなど）では、動きを作り直さない
            if (next == state && !snap) return;
            var before = state;
            state = next;
            Paint(next);
            var goal = PoseOf(next);
            if (snap || next == State.Pressed || next == State.Disabled) Snap(goal);
            else if (next == State.Selected) MoveTo(goal, before == State.Pressed ? ReturnSeconds : LiftSeconds, Ease.OutBack);
            else if (before == State.Disabled) Snap(goal);
            else MoveTo(goal, ReturnSeconds, Ease.OutCubic);
        }

        // 絵と文字の色は動きを待たず、状態が替わったその場で決める
        void Paint(State next)
        {
            art.sprite = next == State.Selected ? sprites.selectedSprite
                : next == State.Pressed ? sprites.pressedSprite
                : next == State.Disabled ? sprites.disabledSprite : normal;
            label.color = next == State.Disabled ? LabelDisabled
                : next == State.Pressed ? PauseMenuArt.Dimmed(LabelInk) : LabelInk;
            shadow.enabled = next != State.Disabled;
        }

        // 今見えている姿勢（呼吸の分も含む）から、goal へ動かす。営業を止めている間（timeScale 0）も動く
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
                    if (state == State.Selected) StartBreath();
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

        // どの部品もボタンの中心に置いてあるので、同じ倍率と持ち上がりでまとまって動く。影だけは右下へずらす
        void Place()
        {
            var scale = new Vector3(current.Scale, current.Scale, 1f);
            var lift = new Vector2(0f, current.Lift);
            art.rectTransform.localScale = label.rectTransform.localScale = shadow.rectTransform.localScale = scale;
            art.rectTransform.anchoredPosition = label.rectTransform.anchoredPosition = lift;
            float offset = current.Shadow * current.Scale;
            shadow.rectTransform.anchoredPosition = lift + new Vector2(offset, -offset);
        }
    }
}
