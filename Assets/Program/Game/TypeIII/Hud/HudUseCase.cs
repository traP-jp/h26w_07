using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.TypeIII
{
    // 公開状態（WorldState）から HUD の表示値を作る（W15）。
    // 公開状態にない焦げの失敗理由だけは、反応中に限り Handler が補う。
    // 温度・火力・進捗・残り時間・成績は Core が公開した値をそのまま使い、ゲームルールを計算し直さない（D05-4、#121）。
    public sealed class HudUseCase
    {
        readonly PresentationCatalog _catalog;
        readonly CustomerSequence _customers;

        // customers を省くと客を出さない
        public HudUseCase(PresentationCatalog catalog, CustomerSequence customers = null)
        {
            _customers = customers;
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public HudDisplay Build(WorldState world, bool burntReaction = false)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }
            var rules = _catalog.Rules;
            var pot = world.Pot;
            var fire = world.Fire;
            var order = world.Order;
            // 客の反応中は、メニューカード・指定口の強調・皿の残り時間を出さない（仕様書 12.1 の表）
            var activeOrder = order.DishId != null && world.Customer.ReactionId == null;
            // 納品の成功（1点以上）は、客の反応の種類ではなく品質で見分ける。
            // 虫が混入すると客は怒るが、得点があれば納品は成功（仕様書 3・11.2・12.2）。0点と失敗の品質は必ず 0
            var scoredDelivery = world.Customer.ReactionId != null && world.Customer.Quality > 0f;

            return new HudDisplay(
                world.RemainingTicks,
                world.Statistics.Score,
                pot.Temperature,
                rules.ThermometerMinTemp,
                rules.ThermometerMaxTemp,
                activeOrder,
                activeOrder ? order.MinTemperature : 0f,
                activeOrder ? order.MaxTemperature : 0f,
                burntReaction ? PotFace.Burnt : Face(pot, order, scoredDelivery),
                fire.Power,
                fire.EffectivePower,
                fire.Chilled,
                fire.FlameStage,
                _catalog.BugBurnThreshold,
                activeOrder ? Card(pot, order) : null,
                // 指定口の案内期間（食材到着から客の反応まで）。盤面側の矢印の出し分けは BoardUseCase が決める
                activeOrder && order.Arrived,
                order.PickupPortIndex,
                order.DeliveryPortIndex,
                world.Customer.ReactionId,
                world.Customer.ReactionId != null ? world.Customer.Quality : null,
                // 品質が残っているのに怒られたときだけ、混入した虫を評価に添える。
                // 失敗時は焦げや時間切れと混入を取り違えないようにする。
                showMixedBug: world.Customer.ReactionId == ReactionIds.Angry &&
                    world.Customer.Quality > 0f && order.Bugs > 0,
                reactionRemainingTicks: world.Customer.ReactionRemainingTicks,
                beforeOpening: world.OpeningTicks > 0,
                customerId: _customers?.For(world.Customer.CustomerId));
        }

        MenuCardDisplay Card(PotState pot, OrderState order)
        {
            var steps = order.Steps;
            var rows = new StepRowDisplay[steps.Count];
            for (var i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                rows[i] = new StepRowDisplay(step.StepId, Name(order.DishId + "." + step.StepId, step.StepId),
                    step.Heat, Math.Min(Math.Max(step.Progress, 0f), 1f), i == order.StepIndex);
            }
            return new MenuCardDisplay(order.DishId, Name(order.DishId, order.DishId), rows, order.StepIndex,
                // 受け取った Tick から Core の残り時間を出す。受取 Tick は初期値のまま
                pot.HasOrder ? order.RemainingTicks : (long?)null,
                CookState(order));
        }

        // 料理全体の進捗で決める。盤面の完成の絵（W13）と同じ基準
        DishCookState CookState(OrderState order)
        {
            if (order.Progress > _catalog.Rules.OverheatDisplayThreshold)
            {
                return DishCookState.Overheated;
            }
            return order.Progress >= 1f ? DishCookState.Completed : DishCookState.Cooking;
        }

        // 焦げ警告→完成→通常 の優先順（#123）。焦げ割合がしきい値を超えている間だけ警告にする。
        // 鍋に皿がないときは前の皿の警告を残さない
        PotFace Face(PotState pot, OrderState order, bool scoredDelivery)
        {
            if (!pot.HasOrder || order.DishId == null)
            {
                // 納品後は鍋が空でも、得点のある納品への反応が終わるまで温度計で喜ぶ。
                return scoredDelivery ? PotFace.Completed : PotFace.Normal;
            }
            if (order.BurnRatio > _catalog.Rules.NearBurnSmokeThreshold)
            {
                return PotFace.NearBurnWarning;
            }
            return order.Progress >= 1f ? PotFace.Completed : PotFace.Normal;
        }

        // 名前が未登録なら ID を出す。欠落の検出は制作データの検証が担う
        string Name(string key, string fallback)
        {
            return key != null && _catalog.Names.TryGetValue(key, out var name) ? name : fallback;
        }
    }
}
