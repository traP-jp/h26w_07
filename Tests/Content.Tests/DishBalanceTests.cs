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
        [TestCase("fried_rice")]
        [TestCase("keema_curry")]
        [TestCase("kimchi_fried_rice")]
        [TestCase("mapo_tofu")]
        [TestCase("hamburg_steak")]
        [Category("W35-02")]
        public void ProductionDishCanBeDeliveredAtFullQualityBeforeTimeout(string id)
        {
            // 本番の調整値のうち、抽選だけをメモリ上で固定する。妨害なし、左右各1口。
            var rules = SingleDishRules(id);
            var dish = rules.Dishes[id];
            var game = CreateGame(rules).Game;
            for (long tick = 1; tick < rules.Difficulty.ArrivalTicks; tick++)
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

        [TestCase("fried_rice")]
        [TestCase("keema_curry")]
        [TestCase("kimchi_fried_rice")]
        [TestCase("mapo_tofu")]
        [TestCase("hamburg_steak")]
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
            decimal expected = decimal.Round((decimal)dish.BaseScore * (required - DelayTicks) / required,
                System.MidpointRounding.AwayFromZero);
            Assert.That(hot.Score, Is.Positive.And.EqualTo((int)expected));
            double seconds = (double)elapsed / GameRules.TicksPerSecond;
            TestContext.WriteLine($"{id}: 受取から納品 {elapsed} Tick、残り {dish.TimeLimitTicks - elapsed} Tick、" +
                $"消火 / 加熱 {off.Score} / {hot.Score} 点、{off.Score / seconds:F2} / {hot.Score / seconds:F2} 点/秒");
        }

        [Test, Category("W35-03")]
        public void CompareDelayedDeliveryAcrossProductionSessions()
        {
            var rules = RulesBuilder.Build(ReadProductionCore(), "normal");
            Assert.That(rules.RandomEventPolicyId, Is.EqualTo("normal"));
            const int count = 30;
            int off = 0, hot = 0, wins = 0;
            var trials = new List<(int Seed, bool KeepHeating)>();
            // 途中の注文や妨害も変わるため、得点差と勝ち数は調整用の記録に留める。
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
            }
            var expected = Enumerable.Range(1001, count).SelectMany(seed => new[] { (seed, false), (seed, true) });
            Assert.That(trials, Is.EqualTo(expected), "各 Seed を消火・加熱の順で1回ずつ比較します。");
            TestContext.WriteLine($"消火 / 加熱の平均 {(double)off / count:F2} / {(double)hot / count:F2} 点、" +
                $"消火が上回った回数 {wins}/{count}");
        }

        // 第2工程の冒頭と完成後に各0.5秒待つ。完成後だけ消火の有無を変える。
        static (int Score, long HeldTicks, (int Seed, bool KeepHeating) Trial) RunWithDelay(
            GameRules rules, int seed, bool keepHeating, string singleDish = null)
        {
            var (game, actualSeed) = CreateGame(rules, seed);
            // 集計のラベルだけが変わり、実際の営業が同じ Seed に固定されていないかを初回注文で照合する。
            var first = OrderDispatcher.Next(rules, 0, default, 1, null, new RandomState((uint)seed));
            Assert.That(game.Current.Order.DishId, Is.EqualTo(first.DishId), $"Seed {seed}");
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
                    if (!keepHeating || afterCompletion > DelayTicks) power = 0;
                }
                else
                {
                    if (state.Order.StepIndex == 1) secondStep++;
                    if (state.Order.StepIndex == 0 || secondStep > DelayTicks)
                        power = TargetPower(rules, state.Order);
                }

                var move = new Vector2F(held ? 1 : -1, 0);
                bool interact = !held || afterCompletion >= DelayTicks;
                var next = game.Step(new InputFrame(new PotInput(move, interact), new FireInput(move, power, 0))).State;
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
            return (stats.Score, 0, (actualSeed, keepHeating));
        }

        [Test, Category("W35-03")]
        public void RecordFullSessionWithProductionDifficulty()
        {
            var rules = RulesBuilder.Build(ReadProductionCore(), "normal");
            Assert.That(rules.RandomEventPolicyId, Is.EqualTo("normal"));
            var game = CreateGame(rules).Game;
            var bugs = new HashSet<int>();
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
                foreach (var hazard in result.State.Hazards)
                    if (hazard.Kind == HazardKinds.Bug) bugs.Add(hazard.Id);
                foreach (var e in result.Events)
                {
                    // 出現した Tick に消えた虫も数える。
                    if (e is BugBurned burned) bugs.Add(burned.BugId);
                    if (e is BugMixedIn mixed) bugs.Add(mixed.BugId);
                    if (e is FallingWarned) falls++;
                    if (e is DishFailed failed) failures.Add(failed.Reason);
                }
            }

            var stats = game.Current.Statistics;
            TestContext.WriteLine($"Seed 75: 成功 {stats.SuccessCount}、失敗 {stats.FailureCount}" +
                $"（{string.Join(", ", failures)}）、{stats.Score} 点、虫 {bugs.Count}、落下予告 {falls}");
            Assert.That(stats.PlayedTicks, Is.EqualTo(180 * GameRules.TicksPerSecond));
            Assert.That(stats.SuccessCount, Is.Positive);
            Assert.That(stats.FailureCount, Is.EqualTo(failures.Count));
            Assert.That(bugs.Count, Is.Positive, "Seed 75 で虫の出現を確認できません。");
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
            foreach (var pair in core.Difficulty.Dishes)
                pair.Value.Early = pair.Value.Late = pair.Key == id ? 1 : 0;
            return RulesBuilder.Build(core, "none");
        }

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
            var shapes = new HitShapeSet(circle, circle, circle, circle, circle);
            return (new GameSimulation(rules, shapes, layout, seed), seed);
        }
    }
}
