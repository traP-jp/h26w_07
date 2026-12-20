using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hackathon26Win07.Start
{
    // タイトルのカプセルボタンの動き。選ぶ（ポインターを乗せる・フォーカス）と持ち上がって、ゆっくり呼吸する。
    // 押すとその場で沈み、文字は押している間だけ 85% の暗さにする（面と縞の暗さは、押下の絵が持つ。W86）。
    // 面の絵は Button の SpriteSwap が替え、ここでは位置・大きさ・影・文字の色だけを動かす。
    // 当たり判定を持つボタン自身は動かさず、直接の子（影・面・文字）だけを動かす（動きでポインターの出入りが繰り返されないように）。
    // Package ごとに同じ値と動きを1つずつ置く（Package どうしは参照しない）。
    [RequireComponent(typeof(RectTransform))]
    sealed class TitleButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        // 長さは Canvas の単位（Figma の2倍）。
        const float SelectedScale = 1.05f;
        const float SelectedLift = 12f;
        const float PressedDrop = 12f;
        const float LiftSeconds = 0.18f;
        const float ReturnSeconds = 0.12f;
        // OutBack の行き過ぎ。1 で、動く量の約 3.7%。
        const float Overshoot = 1f;
        const float BreathSeconds = 1.2f;
        const float BreathAmount = 0.015f;

        // ボタンの姿勢。Shadow は、拡大する前の影の幅（真下へのずれ）。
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

        // StartView が実行時に作る影。ボタンを複製しても参照が付いてくるよう、シリアライズする。
        [SerializeField] Image shadow;

        Selectable control;
        bool hovered, selected, pressed, covered;
        CapsuleState state;
        // StartView の Awake から Bind が先に呼ばれることがあるので、初めからふだんの姿勢にしておく。
        Pose current = PoseOf(CapsuleState.Normal);
        Tween move, breath;

        static Pose PoseOf(CapsuleState state)
        {
            float width = TitleArt.Look(state).Shadow;
            switch (state)
            {
                case CapsuleState.Focus: return new Pose(SelectedScale, SelectedLift, width);
                case CapsuleState.Pressed: return new Pose(1f, -PressedDrop, width);
                default: return new Pose(1f, 0f, width);
            }
        }

        float shadowOffsetX;

        internal void Bind(Image shadowImage, float offsetX)
        {
            shadow = shadowImage;
            shadowOffsetX = offsetX;
            Place();
        }

        // 設定を上に重ねている間は、見た目を変えずに呼吸だけ止める。入力はフラグだけ覚え、戻すときに状態を決め直す。
        internal void SetCovered(bool value)
        {
            if (covered == value) return;
            covered = value;
            if (covered)
            {
                // 移動の途中なら最後まで動かす（終わっても呼吸は始めない）。
                if (breath != null) MoveTo(PoseOf(CapsuleState.Focus), ReturnSeconds, Ease.OutCubic);
                return;
            }
            Refresh(false);
            if (state == CapsuleState.Focus && move == null && breath == null) StartBreath();
        }

        public void OnPointerEnter(PointerEventData eventData) => Set(ref hovered, true);
        public void OnPointerExit(PointerEventData eventData) => Set(ref hovered, false);

        // 絵（SpriteSwap）が替わるのは左ボタンだけなので、位置もそろえる。
        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Set(ref pressed, true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Set(ref pressed, false);
        }

        public void OnSelect(BaseEventData eventData) => Set(ref selected, true);
        public void OnDeselect(BaseEventData eventData) => Set(ref selected, false);

        void Set(ref bool flag, bool value)
        {
            flag = value;
            Refresh(false);
        }

        // 表示し直したときに入力の状態を残さず、ふだんの姿から始める。
        void OnEnable() => Refresh(true);

        // 押せるかどうかの変化は通知が無いので、毎フレーム見る。
        void Update() => Refresh(false);

        void OnDisable()
        {
            hovered = selected = pressed = false;
            Refresh(true);
        }

        void OnDestroy() => KillTweens();

        // 優先は 無効 > 押下 > 選択中 > ふだん。設定を重ねている間の「押せない」は、無効の見た目にしない。
        CapsuleState Decide()
        {
            if (control == null) control = GetComponent<Selectable>();
            if (!covered && control != null && !control.IsInteractable()) return CapsuleState.Disabled;
            return pressed ? CapsuleState.Pressed : hovered || selected ? CapsuleState.Focus : CapsuleState.Normal;
        }

        void Refresh(bool snap)
        {
            if (covered && !snap) return;
            var next = Decide();
            // 状態が変わらないイベント（ホバー中のフォーカスなど）では、動きを作り直さない。
            if (next == state && !snap) return;
            var before = state;
            state = next;
            PaintLabels();
            var goal = PoseOf(next);
            if (snap || next == CapsuleState.Pressed || next == CapsuleState.Disabled) Snap(goal);
            else if (next == CapsuleState.Focus)
                MoveTo(goal, before == CapsuleState.Pressed ? ReturnSeconds : LiftSeconds, Ease.OutBack);
            else if (before == CapsuleState.Disabled) Snap(goal);
            else MoveTo(goal, ReturnSeconds, Ease.OutCubic);
        }

        // 文字の色は状態で決め、動きを待たずにその場で替える（面の絵の SpriteSwap と同じ時点）。
        // 文字は後から足されるので、毎回たどる。
        void PaintLabels()
        {
            var color = TitleArt.LabelColor(state);
            for (int i = 0; i < transform.childCount; i++)
                if (transform.GetChild(i).TryGetComponent<TMP_Text>(out var label)) label.color = color;
        }

        // 今見えている姿勢（呼吸の分も含む）から、goal へ動かす。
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
                    if (state == CapsuleState.Focus && !covered) StartBreath();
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

        // 子はどれもボタンの中心に置いてあるので、同じ倍率と持ち上がりでまとまって動く。文字は後から足されるので、毎回たどる。
        void Place()
        {
            var shadowRect = shadow != null ? shadow.rectTransform : null;
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = (RectTransform)transform.GetChild(i);
                float below = child == shadowRect ? current.Shadow * current.Scale : 0f;
                child.localScale = new Vector3(current.Scale, current.Scale, 1f);
                child.anchoredPosition = new Vector2(child == shadowRect ? shadowOffsetX : 0f, current.Lift - below);
            }
            if (shadow != null) shadow.enabled = state != CapsuleState.Disabled;
        }
    }
}
