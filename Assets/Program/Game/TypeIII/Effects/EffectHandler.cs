using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;

namespace Hackathon26Win07.Game.TypeIII
{
    // 演出・SE の要求と調理ループの状態を、演出の Presenter（W18）へ渡す口。
    // 購読者は演出の Presenter 1人を想定する。通知を受けた中で、同期に IGameOutput を再配信しない。
    // 購読者が2人以上いて入れ子で値が変わると、後の購読者に古い値が最後に届く（R3 の Subject・ReactiveProperty の性質）
    public interface IEffectHandler
    {
        // 一度だけ出す演出と SE の要求。購読した後に起きた分だけ届き、過去の要求は保持も再送もしない
        Observable<EffectRequest> Effects { get; }
        // 調理音（EffectSeIds.CookingLoop）を鳴らす間は true。値が変わったときだけ届く（購読時は今の値が1回届く）。
        // 一時停止・営業終了では false が届くが、Handler の Dispose（途中退出・Game Scope の破棄）では false を流さず
        // OnCompleted だけが届く。受け手は自分の破棄（または OnCompleted）でも StopLoopSe を呼ぶ
        ReadOnlyReactiveProperty<bool> CookingLoop { get; }
    }

    // IGameOutput を購読し、事象を受信順に演出の要求へ変え、公開状態の変化から焦げ警告と調理ループを決める（W17）。
    // 購読は Game Scope の寿命に合わせ、Dispose でまとめて解除する。
    public sealed class EffectHandler : IEffectHandler, IDisposable
    {
        readonly EffectUseCase _useCase;
        readonly Subject<EffectRequest> _effects = new Subject<EffectRequest>();
        readonly ReactiveProperty<bool> _cookingLoop;
        readonly CompositeDisposable _subscriptions = new CompositeDisposable();
        WorldState _world;
        GameStatus _status;
        bool _nearBurn;

        public EffectHandler(IGameOutput output, EffectUseCase useCase)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }
            _useCase = useCase ?? throw new ArgumentNullException(nameof(useCase));

            // 購読を始めた時点の状態を基準にする。すでに焦げ警告の状態でも、初めての購読では鳴らさない
            _world = output.World.CurrentValue;
            _status = output.Status.CurrentValue;
            _nearBurn = _useCase.IsNearBurn(_world);
            _cookingLoop = new ReactiveProperty<bool>(_useCase.IsCooking(_world, _status));

            output.World.Subscribe(OnWorld).AddTo(_subscriptions);
            output.Status.Subscribe(OnStatus).AddTo(_subscriptions);
            output.Events.Subscribe(OnEvent).AddTo(_subscriptions);
        }

        public Observable<EffectRequest> Effects => _effects;
        public ReadOnlyReactiveProperty<bool> CookingLoop => _cookingLoop;

        public void Dispose()
        {
            // 先に購読を解除してから、Presenter へ渡している流れを閉じる
            _subscriptions.Dispose();
            _effects.Dispose();
            _cookingLoop.Dispose();
        }

        void OnWorld(WorldState world)
        {
            _world = world;
            // 超えていない状態から超えた状態に移ったときだけ鳴らす。同じ状態の再通知では鳴らさない。
            // 皿がなくなれば超えていない状態に戻るので、次の皿に持ち越さない
            // 前の状態を先に更新してから知らせる。受け手が同期で公開状態を再配信しても二重に鳴らさない
            var wasNearBurn = _nearBurn;
            _nearBurn = _useCase.IsNearBurn(world);
            if (_nearBurn && !wasNearBurn)
            {
                _effects.OnNext(_useCase.NearBurnWarning(world));
            }
            UpdateCookingLoop();
        }

        void OnStatus(GameStatus status)
        {
            _status = status;
            UpdateCookingLoop();
        }

        // 同じ Tick の事象もまとめずに、受信順に1件ずつ変える
        void OnEvent(GameEvent gameEvent)
        {
            foreach (var request in _useCase.Translate(gameEvent))
            {
                _effects.OnNext(request);
            }
        }

        // ReactiveProperty は同じ値を通知しないので、開始・停止は条件が変わったときに1回ずつ届く
        void UpdateCookingLoop()
        {
            _cookingLoop.Value = _useCase.IsCooking(_world, _status);
        }
    }
}
