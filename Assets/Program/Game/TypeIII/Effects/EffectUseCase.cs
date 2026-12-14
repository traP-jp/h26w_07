using System;
using System.Collections.Generic;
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
        // 事象の型 → 要求。事象型を Core に足したら、EffectKind とここに対応を足す（必要なら EffectRequest に項目も）。
        // Handler は変えなくてよい
        readonly Dictionary<Type, Func<GameEvent, IReadOnlyList<EffectRequest>>> _table =
            new Dictionary<Type, Func<GameEvent, IReadOnlyList<EffectRequest>>>();

        public EffectUseCase(PresentationCatalog catalog)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));

            // 1匹ごとに、その虫の地点で焼却の演出と SE。同じ Tick の複数匹もそれぞれ出す
            // 論理座標は Vector2F の Y を Z として読む（D03 §4）。BugBurned.LogicalPosition が入ったらそちらに替える
            Map<BugBurned>(e => One(new EffectRequest(EffectKind.BugBurned, e.Tick, e.BugId,
                new Vec2(e.Position.X, e.Position.Y), EffectSeIds.BugBurned)));
            Map<DeliverySucceeded>(e => One(new EffectRequest(EffectKind.DeliverySucceeded, e.Tick, null, null,
                EffectSeIds.DeliverySucceeded)));
            // 残り（#123 の対応表。事象型が Core に入ったら足す）
            // OrderArrived・DishPickedUp・FallingWarned・IceHit・BugMixedIn・StepAdvanced: 各1件の演出と SE
            // OilHitFire: 命中地点で炎上と炎上音
            // DishCompleted: 完成の演出と完成音。同じ Tick の DeliverySucceeded は受信順のまま後に続く
            // DishFailed: 失敗の演出。理由が油なら SE なし（炎上音だけにする）、ほかは失敗音
        }

        // 1件の事象を、受け手がそのまま順に再生する要求の列にする。対応表にない事象は要求にしない
        public IReadOnlyList<EffectRequest> Translate(GameEvent gameEvent)
        {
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
