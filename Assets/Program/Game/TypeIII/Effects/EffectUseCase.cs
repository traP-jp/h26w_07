using System;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.TypeIII
{
    // 事象と公開状態から、演出・SE の要求と調理ループの条件を作る（W17）。前の状態を持たない純粋な変換。
    // 「状態が移ったときだけ」の判定と購読の寿命は EffectHandler が持つ。
    // 演出と音の選び方は #123（D03 §4、D04 §6）に従う。ゲームルールは計算し直さず、Core が公開した値を使う。
    public sealed class EffectUseCase
    {
        static readonly IReadOnlyList<EffectRequest> None = Array.Empty<EffectRequest>();

        readonly PresentationCatalog _catalog;
        readonly ReactionSlots _reactions;
        // 事象の型 → 要求。事象型を Core に足したら、EffectKind とここに対応を足す（必要なら EffectRequest に項目も）。
        // Handler は変えなくてよい
        readonly Dictionary<Type, Func<GameEvent, IReadOnlyList<EffectRequest>>> _table =
            new Dictionary<Type, Func<GameEvent, IReadOnlyList<EffectRequest>>>();

        public EffectUseCase(PresentationCatalog catalog)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _reactions = new ReactionSlots(catalog.Rules);

            // 1匹ごとに、その虫の地点で焼却の演出と SE。同じ Tick の複数匹もそれぞれ出す
            Map<BugBurned>(e => One(new EffectRequest(EffectKind.BugBurned, e.Tick, e.BugId,
                e.LogicalPosition, EffectSeIds.BugBurned)));
            Map<OrderArrived>(e => One(new EffectRequest(EffectKind.OrderArrived, e.Tick, null, null, AudioIds.OrderArrived,
                dishId: e.DishId, portIndex: e.PickupPortIndex)));
            Map<DishPickedUp>(e => One(new EffectRequest(EffectKind.DishPickedUp, e.Tick, null, null, AudioIds.DishPickedUp,
                dishId: e.DishId, portIndex: e.PickupPortIndex)));
            Map<FallingWarned>(e => One(new EffectRequest(EffectKind.FallingWarned, e.Tick, e.HazardId, e.Position,
                AudioIds.FallingWarned, hazardKind: e.Kind)));
            Map<IceHit>(e => One(new EffectRequest(EffectKind.IceHit, e.Tick, e.HazardId, e.Position, AudioIds.IceHit,
                hitFire: e.HitFire, hitPot: e.HitPot)));
            Map<OilHitFire>(e => One(new EffectRequest(EffectKind.OilHitFire, e.Tick, e.HazardId, e.Position, AudioIds.OilHitFire)));
            Map<BugMixedIn>(e => One(new EffectRequest(EffectKind.BugMixedIn, e.Tick, e.BugId, e.Position, AudioIds.BugMixedIn)));
            Map<StepAdvanced>(e => One(new EffectRequest(EffectKind.StepAdvanced, e.Tick, null, null, AudioIds.StepAdvanced,
                dishId: e.DishId, stepIndex: e.StepIndex)));
            Map<DishCompleted>(e => One(new EffectRequest(EffectKind.DishCompleted, e.Tick, null, e.PotPosition,
                AudioIds.DishCompleted, dishId: e.DishId)));
            Map<DishFailed>(e => One(new EffectRequest(EffectKind.DishFailed, e.Tick, null, e.PotPosition,
                e.Reason == DishFailureReason.Oil ? null : AudioIds.DishFailed,
                dishId: e.DishId, failureReason: e.Reason)));
        }

        // 1件の事象を、受け手がそのまま順に再生する要求の列にする。対応表にない事象は要求にしない
        public IReadOnlyList<EffectRequest> Translate(GameEvent gameEvent) => Translate(gameEvent, default);

        // held は納品・失敗の直前に鍋が保持していた皿。bugMixed は、held にまだ入っていない同じ Tick の混入
        internal IReadOnlyList<EffectRequest> Translate(GameEvent gameEvent, OrderState held, bool bugMixed = false)
        {
            if (gameEvent is DeliverySucceeded delivery)
            {
                // 反応が 0 Tick だと公開状態に客の反応が残らないので、事象の品質と直前の皿から段を決める。
                // 虫が混入した皿は、得点があっても客が怒る（仕様書 11.2）
                var reaction = bugMixed || held.Bugs > 0
                    ? ReactionKind.Angry
                    : ReactionKinds.FromSlot(_reactions.SlotFor(ReactionIds.Success, delivery.Quality));
                return One(new EffectRequest(EffectKind.DeliverySucceeded, delivery.Tick, null, null,
                    EffectSeIds.DeliverySucceeded, dishId: held.DishId,
                    portIndex: held.DishId == null ? null : held.DeliveryPortIndex, reaction: reaction));
            }
            if (gameEvent != null && _table.TryGetValue(gameEvent.GetType(), out var translate))
            {
                return translate(gameEvent);
            }
            return None;
        }

        // 鍋に皿があり、焦げ割合がしきい値を超えているか。HUD の焦げ警告の表情（W15）と同じ基準
        public bool IsNearBurn(WorldState world)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }
            return world.Pot.HasOrder && world.Order.DishId != null
                && world.Order.BurnRatio > _catalog.Rules.NearBurnSmokeThreshold;
        }

        public EffectRequest NearBurnWarning(WorldState world)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }
            return new EffectRequest(EffectKind.NearBurnWarning, null, null, world.Pot.Position,
                EffectSeIds.NearBurnWarning);
        }

        // 調理音を鳴らす間か（#123）。営業中で、鍋の皿が加熱されて進み、まだ完成していない。
        // 営業状態は同じ World の Status で見る（D03：Status は Core が確定した WorldState に由来する）。
        // 別に届く Status と組み合わせると、World → Status の配信の間で古い Status と新しい World を混ぜてしまう
        public bool IsCooking(WorldState world)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }
            return world.Status == GameStatus.Running && world.Pot.HasOrder && world.Order.Heating
                && world.Order.Progress < 1f;
        }

        void Map<TEvent>(Func<TEvent, IReadOnlyList<EffectRequest>> translate) where TEvent : GameEvent
        {
            _table.Add(typeof(TEvent), e => translate((TEvent)e));
        }

        static IReadOnlyList<EffectRequest> One(EffectRequest request)
        {
            return new[] { request };
        }
    }
}
