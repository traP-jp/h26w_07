using System;
using Hackathon26Win07.Contracts.Game;
using R3;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeI
{
    // 操作の案内（W87）が読む入力の様子。GameInputView の生の値から作り、営業へ渡す入力（GameInputPresenter）には関わらない。
    public sealed class InputActivity : IInputActivityReader, IDisposable
    {
        // 最後に操作と数えた位置からこの幅を超えて動いたら、つまみの操作とする。
        // 静止中の揺れ（D08 の判定で ±0.01、全幅 0.005 以下）で案内が消え続けないようにする。
        public const float KnobNoise = 0.02f;

        readonly ReactiveProperty<bool> potMoving = new ReactiveProperty<bool>(false);
        readonly ReactiveProperty<bool> fireMoving = new ReactiveProperty<bool>(false);
        readonly ReactiveProperty<bool> knobConnected = new ReactiveProperty<bool>(false);
        readonly Subject<Unit> powerOperated = new Subject<Unit>();
        readonly CompositeDisposable subscriptions = new CompositeDisposable();

        // 最後に操作と数えた位置。位置が無い間は null で、次に届いた位置は基準にするだけで操作に数えない。
        float? countedKnob;

        public InputActivity(GameInputView view)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            view.PotMoved.Subscribe(move => potMoving.Value = move != Vector2.zero).AddTo(subscriptions);
            view.FireMoved.Subscribe(move => fireMoving.Value = move != Vector2.zero).AddTo(subscriptions);
            view.KnobChanged.Subscribe(OnKnob).AddTo(subscriptions);
            view.WheelTurned.Subscribe(OnWheel).AddTo(subscriptions);
        }

        public ReadOnlyReactiveProperty<bool> PotMoving => potMoving;
        public ReadOnlyReactiveProperty<bool> FireMoving => fireMoving;
        public ReadOnlyReactiveProperty<bool> KnobConnected => knobConnected;
        public Observable<Unit> PowerOperated => powerOperated;

        public void Dispose()
        {
            subscriptions.Dispose();
            potMoving.Dispose();
            fireMoving.Dispose();
            knobConnected.Dispose();
            powerOperated.Dispose();
        }

        void OnKnob(float? position)
        {
            if (!position.HasValue)
            {
                countedKnob = null;
                knobConnected.Value = false;
                return;
            }
            if (float.IsNaN(position.Value)) return;

            float value = Mathf.Clamp01(position.Value);
            knobConnected.Value = true;
            if (!countedKnob.HasValue)
            {
                countedKnob = value;
                return;
            }
            // 直前の値と比べると、ゆっくり回したときに数えられない。
            if (Mathf.Abs(value - countedKnob.Value) <= KnobNoise) return;
            countedKnob = value;
            powerOperated.OnNext(Unit.Default);
        }

        void OnWheel(float notches)
        {
            if (notches == 0f || float.IsNaN(notches) || float.IsInfinity(notches)) return;
            powerOperated.OnNext(Unit.Default);
        }
    }
}
