using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.Core.Order;
using Hackathon26Win07.Game.Core.Random;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    public sealed class DishBalanceTests
    {
        // 2品の切替前後とも同じ5品を両試験に渡す。欠落や片方だけの移行は許さない。
        static string[] ProductionDishIds()
        {
            var ids = ReadProductionCore().Dishes.Select(d => d.Id).ToArray();
            var current = new[] { "fried_rice", "keema_curry", "kimchi_fried_rice", "mapo_tofu", "hamburg_steak" };
            var revised = new[] { "fried_rice", "ketchup_rice", "pancake", "mapo_tofu", "hamburg_steak" };
            if (!ids.SequenceEqual(current) && !ids.SequenceEqual(revised))
                throw new InvalidDataException($"本番5品のIDと順序を確認してください: {string.Join(", ", ids)}");
            return ids;
        }

        [TestCaseSource(nameof(ProductionDishIds))]
        [Category("W35-02")]
        public void ProductionDishCanBeDeliveredAtFullQualityBeforeTimeout(string id)
        {
            // 本番の調整値のうち、抽選だけをメモリ上で固定する。妨害なし、左右各1口。
            var rules = SingleDishRules(id);
            var dish = rules.Dishes[id];
            var game = CreateGame(rules).Game;
            for (long tick = 1; tick < FirstPickupTick(rules); tick++)
                game.Step(default);
            game.Step(new InputFrame(new PotInput(default, true), default));
            Assert.That(game.Current.Order.DishId, Is.EqualTo(id));
            Assert.That(game.Current.Pot.HasOrder, Is.True);

            // 鍋と火を重ねて右へ移動し、各工程の適温の中央を狙う。完成する Tick に納品する。
            long required = dish.Steps.Sum(step => step.RequiredTicks);
            Assert.That(required, Is.LessThanOrEqualTo(dish.TimeLimitTicks), id);
            var right = new Vector2F(1, 0);
            for (long tick = 1; tick <= required; tick++)
            {
                float power = TargetPower(rules, game.Current.Order);
                game.Step(new InputFrame(new PotInput(right, tick == required), new FireInput(right, power, 0)));
            }

            var stats = game.Current.Statistics;
            Assert.That(stats.SuccessCount, Is.EqualTo(1));
            Assert.That(stats.FailureCount, Is.Zero);
            Assert.That(stats.AverageQuality, Is.EqualTo(1f));
            Assert.That(stats.Score, Is.Positive.And.EqualTo(dish.BaseScore));
            TestContext.WriteLine($"{id}: {required}/{dish.TimeLimitTicks} Tick, {stats.Score} 点");
        }

        const int DelayTicks = GameRules.TicksPerSecond / 2;

        [TestCaseSource(nameof(ProductionDishIds))]
        [Category("W35-02")]
        public void TurningOffHeatPreservesScoreDuringDelayedDelivery(string id)
        {
            var rules = SingleDishRules(id);
            var dish = rules.Dishes[id];
            long required = dish.Steps.Sum(step => step.RequiredTicks);
            long elapsed = required + dish.Steps.Count * DelayTicks;
            var off = RunWithDelay(rules, 1001, keepHeating: false, singleDish: id);
            var hot = RunWithDelay(rules, 1001, keepHeating: true, singleDish: id);
            Assert.That(off.HeldTicks, Is.EqualTo(elapsed));
            Assert.That(hot.HeldTicks, Is.EqualTo(elapsed));
            Assert.That(off.Score, Is.EqualTo(dish.BaseScore));
            decimal graceTicks = required * (ReadProductionCore().Overcook.GracePct - 100m) / 100m;
            decimal lostTicks = System.Math.Max(0m, DelayTicks - graceTicks);
            decimal expected = decimal.Round(dish.BaseScore * (required - lostTicks) / required,
                System.MidpointRounding.AwayFromZero);
            Assert.That(hot.Score, Is.Positive.And.EqualTo((int)expected));
            Assert.That(off.Score, Is.GreaterThanOrEqualTo(hot.Score), $"{id}: 消火した方が損をしない");
            double seconds = (double)elapsed / GameRules.TicksPerSecond;
            TestContext.WriteLine($"{id}: 受取から納品 {elapsed} Tick、残り {dish.TimeLimitTicks - elapsed} Tick、" +
                $"消火 / 加熱 {off.Score} / {hot.Score} 点、{off.Score / seconds:F2} / {hot.Score / seconds:F2} 点/秒");
        }

        // 0.5秒の遅延は猶予内に収まる料理があるため、各料理の猶予を超えた遅延で全5品の加熱継続減点と消火の優位を確かめる（#397 K01）。
        [TestCaseSource(nameof(ProductionDishIds))]
        [Category("W35-02")]
        public void OvercookPastGraceReducesScoreForEveryProductionDish(string id)
        {
            var rules = SingleDishRules(id);
            var dish = rules.Dishes[id];
            long required = dish.Steps.Sum(step => step.RequiredTicks);
            decimal graceTicks = required * (ReadProductionCore().Overcook.GracePct - 100m) / 100m;
            int overcookDelay = (int)System.Math.Ceiling(graceTicks) + DelayTicks;
            long stepWait = (dish.Steps.Count - 1) * DelayTicks;
            long elapsed = required + stepWait + overcookDelay;
            Assert.That(elapsed, Is.LessThan(dish.TimeLimitTicks), $"{id}: 制限時間内に猶予超過を検証できる前提");

            var off = RunWithDelay(rules, 1001, keepHeating: false, singleDish: id, completionDelayTicks: overcookDelay);
            var hot = RunWithDelay(rules, 1001, keepHeating: true, singleDish: id, completionDelayTicks: overcookDelay);
            Assert.That(off.HeldTicks, Is.EqualTo(elapsed));
            Assert.That(hot.HeldTicks, Is.EqualTo(elapsed));
            Assert.That(off.Score, Is.EqualTo(dish.BaseScore), $"{id}: 消火すれば猶予超過後も満点");
            decimal lostTicks = overcookDelay - graceTicks;
            decimal expected = decimal.Round(dish.BaseScore * (required - lostTicks) / required,
                System.MidpointRounding.AwayFromZero);
            Assert.That(hot.Score, Is.Positive.And.EqualTo((int)expected), $"{id}: 猶予超過分の減点が計算どおり");
            Assert.That(hot.Score, Is.LessThan(off.Score), $"{id}: 加熱を続けると消火より必ず減点される");
            TestContext.WriteLine($"{id}: 猶予 {graceTicks:F1} Tick、超過遅延 {overcookDelay} Tick、" +
                $"消火 / 加熱 {off.Score} / {hot.Score} 点");
        }

        [Test, Category("W35-03")]
        public void CompareDelayedDeliveryAcrossProductionSessions()
        {
            var rules = RulesBuilder.Build(ReadProductionCore(), "normal");
            Assert.That(rules.RandomEventPolicyId, Is.EqualTo("normal"));
            const int count = 30;
            long off = 0, hot = 0;
            int wins = 0, losses = 0;
            var trials = new List<(int Seed, bool KeepHeating)>();
            TestContext.WriteLine("W35,seed,heating,ticks,score,success,failed,reasons,bugs,mixed,warnings");
            // 同じ Seed でも途中の注文や妨害は変わるため、30組の集計で仕様不変条件（消火が損をしない）を検証する。
            // 具体的な基準値比較は出力ログ（W35 集計）を用いてバランス調整時に確認し、調整のたびに共通 CI を落とさない（#397 K01）。
            foreach (int seed in Enumerable.Range(1001, count))
            {
                var stopped = RunWithDelay(rules, seed, keepHeating: false);
                var heated = RunWithDelay(rules, seed, keepHeating: true);
                trials.Add(stopped.Trial);
                trials.Add(heated.Trial);
                TestContext.WriteLine($"Seed {seed}: 消火 {stopped.Score} 点、加熱 {heated.Score} 点");
                off += stopped.Score;
                hot += heated.Score;
                if (stopped.Score > heated.Score) wins++;
                else if (stopped.Score < heated.Score) losses++;
            }
            var expected = Enumerable.Range(1001, count).SelectMany(seed => new[] { (seed, false), (seed, true) });
            Assert.That(trials, Is.EqualTo(expected), "各 Seed を消火・加熱の順で1回ずつ比較します。");
            TestContext.WriteLine($"消火 / 加熱の合計 {off} / {hot} 点、差 {off - hot} 点");
            double meanDifference = (double)(off - hot) / count;
            TestContext.WriteLine($"消火 / 加熱の平均 {(double)off / count:F2} / {(double)hot / count:F2} 点、" +
                $"消火が上回った回数 {wins}/{count}、下回った回数 {losses}/{count}、点差の平均 {meanDifference:F2}");
            Assert.That(off, Is.GreaterThanOrEqualTo(hot), "消火した方が加熱継続より損をしない（30組の合計得点）");
            Assert.That(meanDifference, Is.GreaterThanOrEqualTo(0d), "消火と加熱継続の平均点差が負にならない");
            Assert.That(wins, Is.GreaterThanOrEqualTo(losses), "消火が上回る営業が下回る営業を下回らない");
        }

        // 第2工程の冒頭は0.5秒消火して待ち、完成後は completionDelayTicks 待つ。完成後だけ消火の有無を変える。
        static (int Score, long HeldTicks, (int Seed, bool KeepHeating) Trial) RunWithDelay(
            GameRules rules, int seed, bool keepHeating, string singleDish = null, int completionDelayTicks = DelayTicks)
        {
            var (game, actualSeed) = CreateGame(rules, seed);
            // 集計のラベルだけが変わり、実際の営業が同じ Seed に固定されていないかを初回注文で照合する。
            var first = OrderDispatcher.Next(rules, 0, default, 1, null, new RandomState((uint)seed));
            Assert.That(game.Current.Order.DishId, Is.EqualTo(first.DishId), $"Seed {seed}");
            var observedBugs = new HashSet<int>();
            var failures = new List<DishFailureReason>();
            int mixed = 0, falls = 0;
            long pickup = 0;
            int secondStep = 0, afterCompletion = 0;
            float power = 0;
            for (long tick = 1; tick <= rules.DurationTicks; tick++)
            {
                var state = game.Current;
                bool held = state.Pot.HasOrder;
                if (!held)
                {
                    power = 0;
                    secondStep = afterCompletion = 0;
                }
                else if (state.Order.Progress >= 1)
                {
                    afterCompletion++;
                    if (!keepHeating || afterCompletion > completionDelayTicks) power = 0;
                }
                else
                {
                    if (state.Order.StepIndex == 1) secondStep++;
                    power = state.Order.StepIndex == 0 || secondStep > DelayTicks
                        ? TargetPower(rules, state.Order)
                        : 0;
                }

                var move = new Vector2F(held ? 1 : -1, 0);
                bool interact = !held || afterCompletion >= completionDelayTicks;
                var result = game.Step(new InputFrame(new PotInput(move, interact), new FireInput(move, power, 0)));
                var next = result.State;
                ObserveBugs(result, observedBugs);
                foreach (var e in result.Events)
                {
                    if (e is BugMixedIn) mixed++;
                    if (e is FallingWarned) falls++;
                    if (e is DishFailed failed) failures.Add(failed.Reason);
                }
                if (!held && next.Pot.HasOrder) pickup = tick;
                if (singleDish != null && held && !next.Pot.HasOrder)
                {
                    Assert.That(state.Order.DishId, Is.EqualTo(singleDish));
                    Assert.That(next.Statistics.SuccessCount, Is.EqualTo(1));
                    return (next.Statistics.Score, tick - pickup, (actualSeed, keepHeating));
                }
            }
            Assert.That(singleDish, Is.Null, "制限内に1品を納品できませんでした。");
            var stats = game.Current.Statistics;
            Assert.That(stats.PlayedTicks, Is.EqualTo(180 * GameRules.TicksPerSecond));
            Assert.That(stats.SuccessCount, Is.Positive, $"Seed {seed}");
            Assert.That(stats.FailureCount, Is.EqualTo(failures.Count), $"Seed {seed}");
            TestContext.WriteLine($"W35,{actualSeed},{keepHeating},{stats.PlayedTicks},{stats.Score}," +
                $"{stats.SuccessCount},{stats.FailureCount},{string.Join("|", failures)},{observedBugs.Count},{mixed},{falls}");
            return (stats.Score, 0, (actualSeed, keepHeating));
        }

        [Test, Category("W35-03")]
        public void RecordFullSessionWithProductionDifficulty()
        {
            var rules = RulesBuilder.Build(ReadProductionCore(), "normal");
            Assert.That(rules.RandomEventPolicyId, Is.EqualTo("normal"));
            var game = CreateGame(rules).Game;
            var observedBugs = new HashSet<int>();
            var failures = new List<DishFailureReason>();
            int falls = 0;

            // 比較用の操作方針。受取後は右へ運び、完成の次の Tick から火を消して納品を試みる。
            // 妨害は避けず、次の注文を待つ間に左へ戻る。
            for (long i = 0; i < rules.DurationTicks; i++)
            {
                var state = game.Current;
                bool held = state.Pot.HasOrder;
                bool cook = held && state.Order.Progress < 1;
                var move = new Vector2F(held ? 1 : -1, 0);
                float power = cook ? TargetPower(rules, state.Order) : 0;
                var result = game.Step(new InputFrame(new PotInput(move, !cook), new FireInput(move, power, 0)));
                ObserveBugs(result, observedBugs);
                foreach (var e in result.Events)
                {
                    if (e is FallingWarned) falls++;
                    if (e is DishFailed failed) failures.Add(failed.Reason);
                }
            }

            var stats = game.Current.Statistics;
            TestContext.WriteLine($"Seed 75: 成功 {stats.SuccessCount}、失敗 {stats.FailureCount}" +
                $"（{string.Join(", ", failures)}）、{stats.Score} 点、観測した虫 {observedBugs.Count}、落下予告 {falls}");
            Assert.That(stats.PlayedTicks, Is.EqualTo(180 * GameRules.TicksPerSecond));
            Assert.That(stats.SuccessCount, Is.Positive);
            Assert.That(stats.FailureCount, Is.EqualTo(failures.Count));
            Assert.That(observedBugs.Count, Is.Positive, "Seed 75 で虫を観測できません。");
            Assert.That(falls, Is.Positive, "Seed 75 で落下予告を確認できません。");
        }

        [Test, Category("W35-03")]
        public void ProductionDifficultyDropsAtTheFailureThreshold()
        {
            var rules = RulesBuilder.Build(ReadProductionCore(), "normal");
            var history = new OrderHistory();
            for (int i = 1; i < rules.Difficulty.FailureThreshold; i++)
                history = history.Record(0, false);
            double AtMidpoint(OrderHistory h) =>
                Difficulty.Level(rules.Difficulty, rules.DurationTicks / 2, rules.DurationTicks, h);
            double before = AtMidpoint(history);
            double after = AtMidpoint(history.Record(0, false));
            TestContext.WriteLine($"営業中間点、{rules.Difficulty.FailureThreshold} 連続失敗: {before} → {after}");
            Assert.That(after, Is.LessThan(before));
        }

        // 公開状態または接触イベントに現れた個体を一度だけ数える。
        // 納品後も残る虫は同じ ID で追う。
        static void ObserveBugs(TransitionResult result, HashSet<int> observed)
        {
            foreach (var hazard in result.State.Hazards)
                if (hazard.Kind == HazardKinds.Bug) observed.Add(hazard.Id);
            foreach (var e in result.Events)
            {
                if (e is BugBurned burned) observed.Add(burned.BugId);
                if (e is BugMixedIn mixed) observed.Add(mixed.BugId);
            }
        }

        [Test, Category("W35-03")]
        public void DeliveryPreservesTheNewBugWarning()
        {
            // 営業開始と同時に1匹目、調理完了時に2匹目を抽選。直後の納品をまたぐ予告を確認する。
            var core = ReadProductionCore();
            foreach (var pair in core.Difficulty.Dishes)
                pair.Value.Early = pair.Value.Late = pair.Key == "fried_rice" ? 1 : 0;
            core.Difficulty.EarlyBugChancePct = core.Difficulty.LateBugChancePct = 100;
            core.Difficulty.EarlyFallChancePct = core.Difficulty.LateFallChancePct = 0;
            core.Bug.SpawnIntervalSec = core.Dishes.Single(d => d.Id == "fried_rice").Steps.Single().RequiredSec;
            var rules = RulesBuilder.Build(core, "normal");
            long required = rules.Dishes["fried_rice"].Steps.Single().RequiredTicks;

            // 受取入力がなくても最初の予告が出る。同じ Seed で、1匹目は納品前後に接触しない。
            var waiting = CreateGame(rules).Game.Step(default).State;
            Assert.That(waiting.Pot.HasOrder, Is.False);
            var initial = waiting.Hazards.Single(h => h.Kind == HazardKinds.Bug);
            Assert.That(initial.State, Is.EqualTo(HazardStates.Warning));

            int WarningAfterCompletion(bool deliver)
            {
                var game = CreateGame(rules).Game;
                var observed = new HashSet<int>();
                Assert.That(FirstPickupTick(rules), Is.EqualTo(1));
                var pickup = game.Step(new InputFrame(new PotInput(default, true), default));
                Assert.That(pickup.State.Pot.HasOrder, Is.True);
                ObserveBugs(pickup, observed);
                Assert.That(observed, Has.Count.EqualTo(1));
                var right = new Vector2F(1, 0);
                for (long tick = 0; tick < required; tick++)
                {
                    float power = TargetPower(rules, game.Current.Order);
                    ObserveBugs(game.Step(new InputFrame(new PotInput(right, false),
                        new FireInput(right, power, 0))), observed);
                }
                Assert.That(observed, Has.Count.EqualTo(2));
                var moving = game.Current.Hazards.Single(h =>
                    h.Kind == HazardKinds.Bug && h.State == HazardStates.Moving);
                Assert.That(moving.Id, Is.EqualTo(initial.Id));
                Assert.That(moving.RemainingTicks, Is.GreaterThan(1));
                var warning = game.Current.Hazards.Single(h =>
                    h.Kind == HazardKinds.Bug && h.State == HazardStates.Warning);
                var last = game.Step(new InputFrame(new PotInput(right, deliver), new FireInput(right, 0, 0)));
                Assert.That(last.State.Statistics.SuccessCount, Is.EqualTo(deliver ? 1 : 0));
                ObserveBugs(last, observed);
                Assert.That(observed, Has.Count.EqualTo(2));
                Assert.That(last.State.Hazards.Count(h => h.Kind == HazardKinds.Bug &&
                    h.Id == warning.Id && h.State == HazardStates.Warning &&
                    h.RemainingTicks == warning.RemainingTicks - 1), Is.EqualTo(1),
                    $"納品操作={deliver} の後に虫 {warning.Id} の予告が1 Tick 進んでいません。");
                var active = last.State.Hazards.Where(h =>
                    h.Kind == HazardKinds.Bug && h.State == HazardStates.Moving).ToArray();
                Assert.That(active, Has.Length.EqualTo(1), $"納品操作={deliver} の後に移動中の虫が残りません。");
                var retained = active.Single();
                Assert.That(retained.Id, Is.EqualTo(moving.Id));
                Assert.That(retained.RemainingTicks, Is.EqualTo(moving.RemainingTicks - 1));
                TestContext.WriteLine($"納品={deliver} 虫 {moving.Id} {moving.RemainingTicks}→{retained.RemainingTicks}, " +
                    $"予告 {warning.Id} {warning.RemainingTicks}→{warning.RemainingTicks - 1}");
                return warning.Id;
            }

            Assert.That(WarningAfterCompletion(true), Is.EqualTo(WarningAfterCompletion(false)));
        }

        [Test, Category("W35-03")]
        public void ConsecutiveTimeoutsAffectTheNextOrderInGame()
        {
            // Seed 1 は閾値到達後の注文が補正の有無で分かれる。妨害を止め、注文だけが乱数を消費する。
            const int seed = 1;
            var rules = RulesBuilder.Build(ReadProductionCore(), "none");
            var game = CreateGame(rules, seed).Game;
            var random = new RandomState(seed);
            var history = new OrderHistory();
            var pickup = new InputFrame(new PotInput(default, true), default);
            for (int i = 0; i < rules.Difficulty.FailureThreshold; i++)
            {
                var current = OrderDispatcher.Next(rules, game.Current.Statistics.PlayedTicks,
                    history, 1, i == 0 ? null : 0, random);
                Assert.That(game.Current.Order.DishId, Is.EqualTo(current.DishId));
                random = current.Next;
                var customer = game.Current.Customer.CustomerId;
                var failures = new List<DishFailureReason>();
                while (game.Current.Customer.CustomerId == customer &&
                    game.Current.Statistics.PlayedTicks < rules.DurationTicks)
                {
                    var result = game.Step(pickup);
                    foreach (var e in result.Events)
                        if (e is DishFailed failed) failures.Add(failed.Reason);
                }
                Assert.That(failures, Has.Count.EqualTo(1));
                Assert.That(failures[0], Is.EqualTo(DishFailureReason.TimeUp));
                Assert.That(game.Current.Statistics.PlayedTicks, Is.LessThan(rules.DurationTicks));
                Assert.That(game.Current.Statistics.FailureCount, Is.EqualTo(i + 1));
                history = history.Record(0, false);
            }

            long tick = game.Current.Statistics.PlayedTicks;
            var withFailures = OrderDispatcher.Next(rules, tick, history, 1, 0, random);
            var withoutFailures = OrderDispatcher.Next(rules, tick, default, 1, 0, random);
            Assert.That(withFailures.DishId, Is.Not.EqualTo(withoutFailures.DishId),
                "補正の有無を識別できる Seed を選び直してください。");
            Assert.That(game.Current.Order.DishId, Is.EqualTo(withFailures.DishId));
        }

        static CoreData ReadProductionCore()
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "C06", ContentFiles.Balance);
            return ContentData.Parse<BalanceData>(ContentFiles.Balance, File.ReadAllBytes(path)).Core;
        }

        static float TargetPower(GameRules rules, OrderState order)
        {
            float target = (order.MinTemperature + order.MaxTemperature) / 2;
            return (target - rules.AmbientTemperature) / (rules.MaximumTemperature - rules.AmbientTemperature);
        }

        static GameRules SingleDishRules(string id)
        {
            var core = ReadProductionCore();
            Assert.That(core.Difficulty.Dishes.ContainsKey(id), Is.True, $"抽選の重みがありません: {id}");
            foreach (var pair in core.Difficulty.Dishes)
                pair.Value.Early = pair.Value.Late = pair.Key == id ? 1 : 0;
            return RulesBuilder.Build(core, "none");
        }

        // 開店前に注文が届く構成では営業の最初の Tick で受け取れる。
        static long FirstPickupTick(GameRules rules) =>
            rules.OpeningTicks > 0 ? 1 : rules.Difficulty.ArrivalTicks;

        static (GameSimulation Game, int Seed) CreateGame(GameRules rules, int seed = 75)
        {
            // Movement.Step は方向を正規化するため、同じ入力で重ね続けられるのは同速の場合だけ。
            Assert.That(rules.FireSpeedPerTick, Is.EqualTo(rules.PotSpeedPerTick),
                "比較用操作は鍋と火が同速であることを前提とします。");
            float width = rules.BoardWidth;
            float depth = rules.BoardDepth;
            var start = new Vec2(0.5f, depth / 2);
            var layout = new LayoutRule(
                new[] { new Vec2(0, 0), new Vec2(width, 0), new Vec2(width, depth), new Vec2(0, depth) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = start, [SpawnIds.Fire] = start },
                new[] { new Vec2(0, depth / 2), new Vec2(width, depth / 2) });
            var circle = HitShape.Circle(0.5f);
            // 以前の比較と同じ半径で氷と油を個別に渡す。実シーンの判定形状は用いない。
            var shapes = new HitShapeSet(
                pot: circle, fire: circle, bug: circle, ice: circle, oil: circle, port: circle);
            var game = new GameSimulation(rules, shapes, layout, seed);
            // 開店の合図は営業180秒に含まれない。
            for (long tick = 0; tick < rules.OpeningTicks; tick++)
                game.Step(default);
            Assert.That(game.Current.OpeningTicks, Is.Zero);
            Assert.That(game.Current.Statistics.PlayedTicks, Is.Zero);
            return (game, seed);
        }
    }
}
