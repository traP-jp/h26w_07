using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hackathon26Win07.Settings
{
    // ボタンの反応。動きは2種類ある。
    // ・カプセルのボタン（lifts）：選ぶ（載せる・キーボードなどのフォーカス）と持ち上がって呼吸し、押すと沈んで面と文字が 85% の明るさになる。枠の色は変えない。
    // ・スライダーのつまみと右上の ×：載せると大きく、押すと小さくなり、フォーカスは枠の形で示す。時間をかけず、その場で見た目を決める。
    public sealed class PopFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        // カプセルの動きの値。長さは Canvas の単位（Figma の 2 倍）。Package ごとに同じ値を1つずつ置く（Package どうしは参照しない）
        const float SelectedScale = 1.05f;
        const float SelectedLift = 12f;
        const float PressedDrop = 12f;
        // 選択中に影が伸びる量と、押したときの影の幅
        const float SelectedShadowGrowth = 8f;
        const float PressedShadow = 4f;
        const float LiftSeconds = 0.18f;
        const float ReturnSeconds = 0.12f;
        // OutBack の行き過ぎ。1 で、動く量の約 3.7%
        const float Overshoot = 1f;
        const float BreathSeconds = 1.2f;
        const float BreathAmount = 0.015f;
        // 押している間の明るさ（面は選択中の面の 85%、文字はその文字の色の 85%、W86・W88）。RGB にだけ掛け、透明度は変えず、白は混ぜない
        const float PressedBrightness = 0.85f;

        enum State
        {
            Normal,
            Selected,
            Pressed,
            Disabled
        }

        // カプセルの姿勢。Shadow は、拡大する前の影の幅（真下へのずれ）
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
        // 大きさを変える部品（スライダーのつまみ、または × の全体）。カプセルは当たり判定を動かさないので、使わない
        [SerializeField] RectTransform body;
        // カプセルの真下にずれる影
        [SerializeField] RectTransform shadow;
        // カプセルの、影のほかに動かす部品（縁・面・文字・印）
        [SerializeField] RectTransform[] raised;
        // フォーカスの枠。なければ出さない
        [SerializeField] Image ring;
        [SerializeField] int ringRadius;
        [SerializeField] int ringThickness = 10;
        [SerializeField] float hoverScale = 1.055f;
        [SerializeField] float pressScale = 0.96f;

        [Header("カプセル")]
        // 選ぶと持ち上がって呼吸する動きにする
        [SerializeField] bool lifts;
        [SerializeField] Image face;
        // 選択中の面の色（ふだんの色を少し明るくしたもの）
        [SerializeField] Color selectedFace = Color.white;
        // 押している間に面と同じ割合で暗くする文字と印（キャプション・⚠）
        [SerializeField] Graphic[] labels;

        Vector2[] raisedRest;
        float shadowRest;
        Color faceRest;
        Color[] labelsRest;
        CanvasGroup group;
        Sprite ringSprite;
        bool built;
        bool hover;
        bool pressed;
        bool focused;
        bool focusByPointer;
        bool lastInteractable = true;
        State state;
        Pose current;
        Tween move, breath;

        void Awake()
        {
            if (body == null) body = (RectTransform)transform;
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
            if (lifts)
            {
                raisedRest = new Vector2[raised.Length];
                for (int i = 0; i < raised.Length; i++) raisedRest[i] = raised[i].anchoredPosition;
                shadowRest = -shadow.anchoredPosition.y;
                faceRest = face.color;
                labelsRest = new Color[labels.Length];
                for (int i = 0; i < labels.Length; i++) labelsRest[i] = labels[i].color;
            }
            built = true;
            Apply(true);
        }

        void Update()
        {
            bool now = control == null || control.IsInteractable();
            if (now == lastInteractable) return;
            lastInteractable = now;
            Apply(false);
        }

        void OnDisable()
        {
            hover = pressed = focused = focusByPointer = false;
            if (built) Apply(true);
        }

        void OnDestroy()
        {
            KillTweens();
            if (ringSprite == null) return;
            var texture = ringSprite.texture;
            Destroy(ringSprite);
            Destroy(texture);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hover = true;
            // このボタンを押したまま戻ったときは押した形のまま。ほかの物を押したまま載ったときは押した形にしない
            pressed = eventData.pointerPress == gameObject;
            Apply(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            // 押したまま外れても、離す（OnPointerUp）までは押した見た目を保つ
            hover = false;
            Apply(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            pressed = true;
            Apply(false);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            Apply(false);
        }

        public void OnSelect(BaseEventData eventData)
        {
            // クリックで選ばれたときは選択中の見た目にしない。キーボード・ゲームパッドで選んだときだけ。
            // すでにキーボードなどで選ばれている間に押されても（Button が押すたびに、ポインターつきで選び直す）、選び方は変えない
            focusByPointer = eventData is PointerEventData && (!focused || focusByPointer);
            focused = true;
            Apply(false);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            focused = false;
            focusByPointer = false;
            Apply(false);
        }

        // snap は、動かさずにその場で決める（最初と、画面を閉じたとき）
        void Apply(bool snap)
        {
            bool active = control == null || control.IsInteractable();
            group.alpha = active ? 1f : 0.6f;
            if (lifts)
            {
                Refresh(active, snap);
                return;
            }
            float scale = !active ? 1f : pressed ? pressScale : hover ? hoverScale : 1f;
            body.localScale = new Vector3(scale, scale, 1f);
            if (ring != null) ring.gameObject.SetActive(active && focused && !focusByPointer);
        }

        // ---- カプセル ----

        Pose PoseOf(State value)
        {
            switch (value)
            {
                case State.Selected: return new Pose(SelectedScale, SelectedLift, shadowRest + SelectedShadowGrowth);
                case State.Pressed: return new Pose(1f, -PressedDrop, PressedShadow);
                default: return new Pose(1f, 0f, shadowRest);
            }
        }

        void Refresh(bool active, bool snap)
        {
            // 優先は 押せない > 押している > 選択中 > ふだん
            var next = !active ? State.Disabled : pressed ? State.Pressed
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

        // 色は動きを待たず、状態が替わったその場で決める。押している間は、選択中の面と文字の色を 85% の明るさにする（ホバーや選択の有無によらない）
        void Paint(State next)
        {
            face.color = next == State.Selected ? selectedFace : next == State.Pressed ? Dimmed(selectedFace) : faceRest;
            for (int i = 0; i < labels.Length; i++)
                labels[i].color = next == State.Pressed ? Dimmed(labelsRest[i]) : labelsRest[i];
        }

        static Color Dimmed(Color color) =>
            new Color(color.r * PressedBrightness, color.g * PressedBrightness, color.b * PressedBrightness, color.a);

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

        // 部品をボタンの中心から同じ倍率で広げ、まとめて持ち上げる。当たり判定を持つボタン自身は動かさない
        void Place()
        {
            var scale = new Vector3(current.Scale, current.Scale, 1f);
            for (int i = 0; i < raised.Length; i++)
            {
                raised[i].localScale = scale;
                raised[i].anchoredPosition = raisedRest[i] * current.Scale + new Vector2(0f, current.Lift);
            }
            shadow.localScale = scale;
            shadow.anchoredPosition = new Vector2(0f, current.Lift - current.Shadow * current.Scale);
        }
    }
}
