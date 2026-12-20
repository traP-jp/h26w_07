using System;
using System.Collections.Generic;
using System.Globalization;
using Hackathon26Win07.Game.Core.Board;
using Hackathon26Win07.Game.Core.Cooking;
using Hackathon26Win07.Game.Core.Order;
using Hackathon26Win07.Game.Core.Random;

namespace Hackathon26Win07.Game.Core
{
    public sealed partial class GameSimulation
    {
        readonly GameRules rules;
        readonly HitShapeSet shapes;
        readonly LayoutRule layout;
        RandomState random;
        OrderHistory history;
        ScoreTotals totals;
        OrderProgress order;
        DishRule recipe;
        long requiredTicks;
        int pickup, delivery, step, customerNumber;
        string customer;

        public WorldState Current { get; private set; }

        public GameSimulation(GameRules rules, HitShapeSet hitShapes, LayoutRule layout, int seed)
        {
            long duration = rules?.DurationTicks ?? throw new ArgumentNullException(nameof(rules));
            var spawns = layout?.Spawns ?? throw new ArgumentNullException(nameof(layout));
            shapes = hitShapes ?? throw new ArgumentNullException(nameof(hitShapes));
            this.rules = rules;
            this.layout = layout;
            random = new RandomState(unchecked((uint)seed));

            if (rules.Dishes.Count != 0)
            {
                if (layout.Ports.Count != 2 && layout.Ports.Count != 6)
                    throw new ArgumentException("左右各1口または各3口の配置が必要です。", nameof(layout));
                CheckScoreRange(rules);
                BeginOrder(0, null);
                Current = Publish(GameStatus.Running, new GameStatistics(0, 0, 0, null, 0),
                    new PotState(spawns[SpawnIds.Pot], false, rules.AmbientTemperature),
                    new FireState(spawns[SpawnIds.Fire], 0, 0), openingTicks: rules.OpeningTicks);
                return;
            }

            Current = new WorldState(GameStatus.Running, new GameStatistics(0, 0, 0, null, 0), duration,
                new PotState(spawns[SpawnIds.Pot], false, 0),
                new FireState(spawns[SpawnIds.Fire], 0, 0),
                default, default, Array.Empty<HazardState>(), rules.OpeningTicks);
        }

        public TransitionResult Step(InputFrame input)
        {
            if (Current.Status != GameStatus.Running)
                return new TransitionResult(Current, Array.Empty<GameEvent>());
            if (Current.OpeningTicks > 0) return AdvanceOpening();

            // 料理定義のない旧4引数のルールは、B10の既存配線・回帰試験専用。
            return recipe == null ? StepWithoutRecipes(input) : AdvanceBusiness(input);
        }

        // 開店前（仕様書 12.3）。入力は見ずに捨て、開店までの残りだけを減らす。通常 Tick に数えず、乱数も引かない。
        // 最初の注文は開店前の最初の Tick で届いた状態にする。受け取りは開店後の通常 Tick から。
        TransitionResult AdvanceOpening()
        {
            long opening = Current.OpeningTicks - 1;
            long tick = Current.Statistics.PlayedTicks;
            var events = new List<GameEvent>();
            // 同じ Tick になるときは、開店を到着より先に記録する（D03 4章）。
            if (opening == 0) events.Add(new ShopOpened(tick));
            if (recipe == null)
            {
                Current = new WorldState(Current.Status, Current.Statistics, Current.RemainingTicks,
                    Current.Pot, Current.Fire, Current.Order, Current.Customer, Current.Hazards, opening);
                return new TransitionResult(Current, events);
            }
            if (order.UntilArrival > 0)
            {
                order = OrderProgress.Waiting(0);
                events.Add(new OrderArrived(tick, recipe.Id, pickup));
            }
            Current = Publish(Current.Status, Current.Statistics, Current.Pot, Current.Fire, openingTicks: opening);
            return new TransitionResult(Current, events);
        }

        TransitionResult AdvanceBusiness(InputFrame input)
        {
            long tick = Current.Statistics.PlayedTicks + 1;
            bool held = order.Dish.HasValue;
            var move = new BoardInput(Current.Pot.Position, Current.Fire.Position, input.Pot.Move,
                input.Fire.Move, held ? delivery : pickup);
            var board = BoardDispatcher.Step(move, layout, shapes, rules.PotSpeedPerTick, rules.FireSpeedPerTick);
            float setting = CookingDispatcher.ChangePower(Current.Fire.Power, input.Fire);
            var ice = rules.Difficulty?.Ice ?? default;
            bool hitFire = false, hitPot = false, oil = false;
            var events = new List<GameEvent>();

            // 虫は皿の有無によらず、毎 Tick 抽選の時刻を見る。
            // 受取Tickにはまだ皿がない。落下物・効果・調理は次の通常Tickから始める。
            if (rules.Difficulty != null && rules.RandomEventPolicyId != "none")
            {
                DrawHazards(tick, held, events);
                if (held) (hitFire, hitPot, oil) = DropWarnings(board, tick, events);
            }
            HeatResult Heat(IceEffects previous, bool fire, bool pot) => CookingDispatcher.Heat(
                new HeatInput(board.PotPosition, board.FirePosition, setting, previous, fire, pot),
                ice, rules.AmbientTemperature, rules.MaximumTemperature, rules.HeatingRange);

            var heat = Heat(effects, hitFire, hitPot);
            effects = heat.Effects;
            int mixed = MoveBugs(tick, board, heat.EffectivePower, held, events);
            bool heating = false;
            DishUpdate update = default;
            if (order.Dish is DishState plate)
            {
                var cooked = CookingDispatcher.Advance(recipe, plate.HeatedTicks, plate.HeatCredit, plate.BurnPoints,
                    heat.Temperature, rules);
                if (step != cooked.StepIndex)
                    events.Add(new StepAdvanced(tick, recipe.Id, cooked.StepIndex));
                if (plate.HeatedTicks < requiredTicks && cooked.HeatedTicks >= requiredTicks)
                    events.Add(new DishCompleted(tick, recipe.Id, board.PotPosition));
                // 低温の許容幅で端数だけ進んだ Tick も調理中にする（調理音を途切れさせない）。
                heating = cooked.Heated;
                step = cooked.StepIndex;
                var reason = oil ? DishFailure.Oil : cooked.Failure switch
                {
                    CookingFailure.Burn => DishFailure.Burn,
                    CookingFailure.Overcook => DishFailure.Overcook,
                    _ => DishFailure.None
                };
                update = new DishUpdate(cooked.HeatedTicks, cooked.BurnPoints, plate.Bugs + mixed, reason,
                    cooked.HeatCredit);
            }

            var inputOrder = new OrderInput(order, totals, board.TouchesSpecifiedPort, input.Pot.Interact, update);
            var result = OrderDispatcher.Step(inputOrder, recipe.TimeLimitTicks, requiredTicks,
                recipe.BaseScore, rules.BugPenalty, rules.CustomerReactionTicks, rules.OvercookGrace);
            // 同じTickで受け取っても、到着を先に一度だけ記録する。
            // 到着と受取は虫の焼却より前の判定なので、先頭に入れる。皿のないTickにそれまでにある事象は焼却だけ。
            int head = 0;
            if (order.UntilArrival > 0 && result.Order.UntilArrival == 0)
                events.Insert(head++, new OrderArrived(tick, recipe.Id, pickup));
            if (!held && result.Order.Dish.HasValue)
            {
                events.Insert(head, new DishPickedUp(tick, recipe.Id, pickup));
                nextFall = tick + 1;
            }
            if (result.Completed is DishResult completed)
            {
                history = history.Record(completed.Quality, completed.Score > 0);
                if (completed.Score > 0)
                    events.Add(new DeliverySucceeded(tick, completed.Score, (float)completed.Quality));
                else
                    events.Add(new DishFailed(tick, recipe.Id, board.PotPosition, FailureReason(completed.Failure)));
                ClearPlateHazards();
                heat = Heat(default, false, false);
            }

            // 反応が0Tickの場合も、元の皿の事象をすべて記録してから注文を切り替える。
            order = result.Order;
            totals = result.Totals;
            bool finished = tick == rules.DurationTicks;
            if (result.NeedsNextOrder)
            {
                if (finished) recipe = null;
                else BeginOrder(tick, delivery - layout.Ports.Count / 2);
            }

            var stats = new GameStatistics(totals.Score, totals.SuccessCount, totals.FailureCount,
                totals.AverageQuality, tick);
            Current = Publish(finished ? GameStatus.Finished : GameStatus.Running, stats,
                new PotState(board.PotPosition, order.Dish.HasValue, heat.Temperature),
                new FireState(board.FirePosition, setting, heat.EffectivePower,
                    CookingDispatcher.FlameStage(heat.EffectivePower, rules), heat.Effects.FireRemaining > 0),
                heating && order.Dish.HasValue);
            return new TransitionResult(Current, events, finished ? new GameResult(stats) : null);
        }

        static DishFailureReason FailureReason(DishFailure failure) => failure switch
        {
            DishFailure.Oil => DishFailureReason.Oil,
            DishFailure.Burn => DishFailureReason.Burn,
            DishFailure.Overcook => DishFailureReason.Overcook,
            DishFailure.ZeroScore => DishFailureReason.ZeroScore,
            DishFailure.Timeout => DishFailureReason.TimeUp,
            _ => throw new ArgumentOutOfRangeException(nameof(failure))
        };

        // 公開得点は int。極端な長時間・高得点設定で営業の途中に加算があふれるのを防ぐ。
        static void CheckScoreRange(GameRules rules)
        {
            decimal arrival = rules.Difficulty?.ArrivalTicks ?? 1;
            decimal reaction = Math.Min(rules.DurationTicks, rules.CustomerReactionTicks);
            // 開店前があると、営業の最初の注文は開店した時にはもう届いている（仕様書 12.3）。最初の皿だけ、その分早く受け取れる。
            decimal early = rules.OpeningTicks > 0 ? arrival - 1 : 0m;
            foreach (var dish in rules.Dishes.Values)
            {
                decimal heating = dish.Steps[0].RequiredTicks;
                if (dish.Steps.Count == 2) heating += dish.Steps[1].RequiredTicks;
                // 期限が先なら完成時の満点には届かない。丸めで増える量は1皿あたり高々0.5点。
                decimal attainable = Math.Min(heating, dish.TimeLimitTicks);
                decimal maxPoints = dish.BaseScore * attainable / heating;
                decimal perTick = maxPoints / (arrival + attainable + reaction) +
                    0.5m / (arrival + 1 + reaction);
                if (perTick * (rules.DurationTicks + reaction + early) > int.MaxValue)
                    throw new ArgumentOutOfRangeException(nameof(rules), "営業時間と基礎点の組合せが得点の範囲を超えます。");
            }
        }

        void BeginOrder(long tick, int? previousDelivery)
        {
            int rows = layout.Ports.Count / 2;
            var selection = OrderDispatcher.Next(rules, tick, history, rows, previousDelivery, random);
            random = selection.Next;
            recipe = rules.Dishes[selection.DishId];
            pickup = selection.PickupRow;
            delivery = rows + selection.DeliveryRow;
            order = OrderProgress.Waiting(rules.Difficulty?.ArrivalTicks ?? 1);
            customer = (++customerNumber).ToString(CultureInfo.InvariantCulture);
            step = 0;
            requiredTicks = recipe.Steps[0].RequiredTicks;
            if (recipe.Steps.Count == 2) requiredTicks += recipe.Steps[1].RequiredTicks;
        }

        WorldState Publish(GameStatus status, GameStatistics stats, PotState pot, FireState fire,
            bool heating = false, long openingTicks = 0)
        {
            if (recipe == null)
                return new WorldState(status, stats, 0, pot, fire, default, default,
                    PublishHazards(stats.PlayedTicks), openingTicks);
            var phase = recipe.Steps[step];
            var dish = order.Dish;
            var result = order.Result;
            long heated = dish?.HeatedTicks ?? 0;
            decimal burn = dish?.BurnPoints ?? 0;
            var steps = new StepState[recipe.Steps.Count];
            long remaining = heated;
            for (int i = 0; i < steps.Length; i++)
            {
                var rule = recipe.Steps[i];
                // 最終工程だけは超過分をそのまま残す。
                long ticks = i == steps.Length - 1 ? remaining : Math.Min(remaining, rule.RequiredTicks);
                steps[i] = new StepState(rule.Id, rule.Heat, (float)ticks / rule.RequiredTicks);
                remaining -= ticks;
            }
            // The practice checkpoint can split a heating tick on odd-duration recipes.
            float amount = heated;
            if (Lesson != null && dish.HasValue)
            {
                float fraction = (float)dish.Value.HeatCredit;
                amount += fraction;
                steps[step] = new StepState(phase.Id, phase.Heat, steps[step].Progress + fraction / phase.RequiredTicks);
            }
            var item = new OrderState(recipe.Id, phase.Id, amount / requiredTicks,
                phase.MinTemperature, phase.MaxTemperature, dish?.RemainingTicks ?? 0, pickup, delivery,
                order.UntilArrival == 0 && !result.HasValue, burn, dish?.Bugs ?? result?.Bugs ?? 0,
                burn == 0 ? 0f : (float)(burn / rules.BurnLimitTicks), step, steps, heating);
            string reaction = result.HasValue
                ? (result.Value.Score == 0 || result.Value.Bugs > 0 ? ReactionIds.Angry : ReactionIds.Success)
                : null;
            var guest = new CustomerState(customer, reaction, order.ReactionRemainingTicks, (float?)result?.Quality);
            return new WorldState(status, stats, rules.DurationTicks - stats.PlayedTicks, pot, fire,
                item, guest, PublishHazards(stats.PlayedTicks), openingTicks,
                CanInteract(status, pot.Position, openingTicks));
        }

        // 次の通常 Tick で Interact が受け付けられるか。条件は OrderManagement の AwaitPickup・Decide に合わせる。
        // 受け取った Tick では指定の口が納品口に替わるので、Tick の途中の接触ではなく、処理した後の注文と鍋の位置で調べる。
        bool CanInteract(GameStatus status, Vec2 pot, long openingTicks)
        {
            if (status != GameStatus.Running || openingTicks > 0 || recipe == null || order.Result.HasValue) return false;
            bool held = order.Dish.HasValue;
            if (!held && order.UntilArrival > 1) return false;
            return Geometry.Overlaps(pot, shapes.Pot, layout.Ports[held ? delivery : pickup], shapes.Port);
        }

        TransitionResult StepWithoutRecipes(InputFrame input)
        {
            var previous = Current.Statistics;
            long tick = previous.PlayedTicks + 1;
            bool delivered = input.Pot.Interact && previous.SuccessCount == 0;
            var stats = delivered
                ? new GameStatistics(100, 1, 0, 1f, tick)
                : new GameStatistics(previous.Score, previous.SuccessCount, 0, previous.AverageQuality, tick);
            var events = delivered
                ? new GameEvent[] { new DeliverySucceeded(tick, stats.Score, 1f) }
                : Array.Empty<GameEvent>();

            float power = Math.Clamp(input.Fire.PowerTarget ?? (Current.Fire.Power + input.Fire.PowerDelta), 0f, 1f);
            long remaining = Current.RemainingTicks - 1;
            var status = remaining == 0 ? GameStatus.Finished : GameStatus.Running;
            Current = new WorldState(status, stats, remaining, Current.Pot,
                new FireState(Current.Fire.Position, power, power), Current.Order, Current.Customer, Current.Hazards);
            return new TransitionResult(Current, events, remaining == 0 ? new GameResult(stats) : null);
        }

        public TransitionResult Apply(ControlRequest request)
        {
            if (Current.Status != GameStatus.Finished)
            {
                var status = request switch
                {
                    ControlRequest.Pause => GameStatus.Paused,
                    ControlRequest.Resume => GameStatus.Running,
                    _ => throw new ArgumentOutOfRangeException(nameof(request))
                };
                if (status != Current.Status)
                {
                    // 開店前に再開したら、開店前を最初からやり直す（仕様書 12.3）。開店した後は 0 のまま。
                    long opening = status == GameStatus.Running && Current.OpeningTicks > 0
                        ? rules.OpeningTicks : Current.OpeningTicks;
                    Current = new WorldState(status, Current.Statistics, Current.RemainingTicks,
                        Current.Pot, Current.Fire, Current.Order, Current.Customer, Current.Hazards, opening,
                        CanInteract(status, Current.Pot.Position, opening));
                }
            }
            return new TransitionResult(Current, Array.Empty<GameEvent>());
        }
    }
}
