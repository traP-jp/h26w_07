using System;
using System.IO;
using System.Text.Json;
using Hackathon26Win07.Game.Core.Order;
using Hackathon26Win07.Game.Core.Random;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class DifficultyTests
    {
        private static readonly DishWeight[] Weights =
        {
            new DishWeight("easy", 8, 2), new DishWeight("hard", 2, 8)
        };
        private static readonly DifficultyRule Rules = new DifficultyRule(Weights,
            0.75f, 0.25f, 2, 0.3f, 0.1f, 0.35f, 0.05f, 0.25f, 0.25f, 0.25f,
            180, 120, 30, new IceRule(0.5f, 120, 30, 120));

        [Test, Category("C06-05")]
        public void GameRulesRejectUnknownDishBeforeTheFirstDraw()
        {
            // 抽選候補は easy と hard。先頭の候補だけが定義済みでも構築時に検出する。
            var easy = new DishRule("easy", 100, 480, new[] { new StepRule("fry", 120, 120, 145) });
            var error = Assert.Throws<ArgumentException>(() => new GameRules(
                600, "normal", 12, 6, 0.1f, 0.05f, 20, 250, 4, new[] { easy },
                new[] { new FlameStageRule(0f, false) }, 90, 0.5f, 1.25f, 0.75m, 2,
                new BugRule(120, 90, 0.05f), Rules));

            Assert.That(error.ParamName, Is.EqualTo("difficulty"));
            Assert.That(error.Message, Does.Contain("hard"));
        }

        [Test, Category("C06-01")]
        public void ProductionDishesFollowTheFiveSpecifiedRecipesInAscendingScoreOrder()
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "balance.json");
            using var data = JsonDocument.Parse(File.ReadAllBytes(path));
            var dishes = data.RootElement.GetProperty("core").GetProperty("dishes");
            var ids = new[] { "fried_rice", "keema_curry", "kimchi_fried_rice", "mapo_tofu", "hamburg_steak" };
            var heat = new[] { "mid", "mid low", "mid high", "low high", "high low" };
            Assert.That(dishes.GetArrayLength(), Is.EqualTo(5));
            int last = 0;
            for (int i = 0; i < ids.Length; ++i)
            {
                var dish = dishes[i];
                Assert.That(dish.GetProperty("id").GetString(), Is.EqualTo(ids[i]));
                var steps = dish.GetProperty("steps");
                string[] expected = heat[i].Split(' ');
                Assert.That(steps.GetArrayLength(), Is.EqualTo(expected.Length));
                for (int j = 0; j < expected.Length; ++j)
                    Assert.That(steps[j].GetProperty("heat").GetString(), Is.EqualTo(expected[j]));
                int points = dish.GetProperty("baseScore").GetInt32();
                Assert.That(points, Is.GreaterThan(last));
                last = points;
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [Category("C06-02")]
        public void ExcludePreviousDeliveryAndCurrentPickup(int previous)
        {
            foreach (uint seed in new[] { 0u, 1u, 2u, 42u, 830u, uint.MaxValue })
            {
                var order = Difficulty.SelectOrder(Rules, 0.5, 3, previous, new RandomState(seed));
                Assert.That(order.PickupRow, Is.InRange(0, 2));
                Assert.That(order.PickupRow, Is.Not.EqualTo(previous));
                Assert.That(order.DeliveryRow, Is.InRange(0, 2));
                Assert.That(order.DeliveryRow, Is.Not.EqualTo(order.PickupRow));
            }
        }

        [Test, Category("C06-02")]
        public void SinglePortFixtureConsumesTheSameThreeDraws()
        {
            var only = Difficulty.SelectOrder(Rules, 0, 1, 0, default);
            var three = Difficulty.SelectOrder(Rules, 0, 3, null, default);
            Assert.That(only.PickupRow, Is.Zero);
            Assert.That(only.DeliveryRow, Is.Zero);
            Assert.That(only.Next.State, Is.EqualTo(three.Next.State));
            Assert.That(three.Next.State, Is.EqualTo(0xdaa66d2c7ddf743fUL));
            Assert.That(three.DishId, Is.EqualTo("hard"));
        }

        [Test, Category("C06-03")]
        public void FailurePenaltyAppliesAtTheThresholdAndSuccessClearsTheStreak()
        {
            var once = default(OrderHistory).Record(0m, false);
            var twice = once.Record(0m, false);
            Assert.That(Difficulty.Level(Rules, 80, 100, once), Is.EqualTo(0.6));
            Assert.That(Difficulty.Level(Rules, 80, 100, twice), Is.EqualTo(0.3));
            Assert.That(Difficulty.Level(Rules, 1, 100, twice), Is.Zero);
            var recovered = twice.Record(0.8m, true);
            Assert.That(recovered.ConsecutiveFailures, Is.Zero);
            Assert.That(Difficulty.Level(Rules, 80, 100, recovered), Is.EqualTo(0.8));
            Assert.That(Difficulty.Level(Rules, 40, 100, recovered), Is.EqualTo(0.5));
            Assert.That(Difficulty.Level(Rules, 100, 100, recovered.Record(1m, true)), Is.EqualTo(1));
        }

        [Test, Category("C06-04")]
        public void SplitMix64ReturnsKnownDrawsWithoutChangingTheInput()
        {
            var initial = new RandomState(0);
            var first = initial.Draw();
            var repeat = initial.Draw();
            Assert.That(initial.State, Is.Zero);
            Assert.That(first.Sample, Is.EqualTo(repeat.Sample));
            Assert.That(first.Next.State, Is.EqualTo(repeat.Next.State));
            Assert.That(first.Next.State, Is.EqualTo(0x9e3779b97f4a7c15UL));
            Assert.That(first.Sample, Is.EqualTo(0.8833108082136426d));
            Assert.That(first.Next.Draw().Sample, Is.EqualTo(0.43152799704850997d));
            Assert.That(new RandomState(ulong.MaxValue).Draw().Sample, Is.InRange(0d, Math.BitDecrement(1d)));
        }

        [TestCase(0d, 0.8d, 0.1d, 0.05d)]
        [TestCase(0.5d, 0.5d, 0.225d, 0.15d)]
        [TestCase(1d, 0.2d, 0.35d, 0.25d)]
        [Category("C06-05")]
        public void WeightsAndSpawnIntervalsAreHalfOpen(double level, double dish, double bug, double fall)
        {
            Assert.That(Difficulty.ChooseDish(Weights, level, Math.BitDecrement(dish)), Is.EqualTo("easy"));
            Assert.That(Difficulty.ChooseDish(Weights, level, dish), Is.EqualTo("hard"));
            Assert.That(Difficulty.SpawnBug(Rules, level, Math.BitDecrement(bug)), Is.True);
            Assert.That(Difficulty.SpawnBug(Rules, level, bug), Is.False);
            Assert.That(Difficulty.SpawnFall(Rules, level, Math.BitDecrement(fall)), Is.True);
            Assert.That(Difficulty.SpawnFall(Rules, level, fall), Is.False);
        }

        [TestCase(0d, "easy", false)]
        [TestCase(1d, "hard", true)]
        [Category("C06-05")]
        public void SameSamplesProduceDifferentSelectionsAtDifferentLevels(double level, string dish, bool spawn)
        {
            Assert.That(Difficulty.ChooseDish(Weights, level, 0.5), Is.EqualTo(dish));
            Assert.That(Difficulty.SpawnBug(Rules, level, 0.2), Is.EqualTo(spawn));
            Assert.That(Difficulty.SpawnFall(Rules, level, 0.2), Is.EqualTo(spawn));
        }

        [Test, Category("C06-05")]
        public void ZeroWeightDishDoesNotGetTheEndpoint()
        {
            var weights = new[] { new DishWeight("a", 0, 1), new DishWeight("b", 1, 0) };
            Assert.That(Difficulty.ChooseDish(weights, 0, 0), Is.EqualTo("b"));
            Assert.That(Difficulty.ChooseDish(weights, 1, Math.BitDecrement(1d)), Is.EqualTo("a"));
        }
    }
}
