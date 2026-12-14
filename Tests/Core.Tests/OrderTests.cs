using System.Collections.Generic;
using Hackathon26Win07.Game.Core.Board;
using Hackathon26Win07.Game.Core.Cooking;
using Hackathon26Win07.Game.Core.Order;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class OrderTests
    {
        private static OrderResult Tick(OrderProgress order, bool contact = true, bool interact = true,
            long heated = 100, int bugs = 0, DishFailure failure = DishFailure.None,
            ScoreTotals totals = default, long reaction = 2)
            => OrderDispatcher.Step(new OrderInput(order, totals, contact, interact,
                new DishUpdate(heated, 0, bugs, failure)), 2, 100, 100, 0.25m, reaction);

        private static OrderProgress Received => Tick(OrderProgress.Waiting(0)).Order;

        [TestCase(0, true, true, true)]
        [TestCase(2, true, true, false)]
        [TestCase(0, false, true, false)]
        [TestCase(0, true, false, false)]
        [Category("C03-01")]
        public void PickupRequiresArrivalSpecifiedPortAndPress(int delay, bool contact, bool press, bool expected)
        {
            var next = Tick(OrderProgress.Waiting(delay), contact, press);
            Assert.That(next.Order.Dish.HasValue, Is.EqualTo(expected));
            Assert.That(next.Order.Dish?.RemainingTicks, Is.EqualTo(expected ? 2L : (long?)null));
            Assert.That(next.Completed, Is.Null);
        }

        [Test, Category("C03-01")]
        public void PickupStartsAFreshDeadlineAfterWaitingWithoutUsingThePressTwice()
        {
            var order = OrderProgress.Waiting(2);
            for (int i = 0; i < 8; ++i)
            {
                order = Tick(order, interact: false).Order;
                Assert.That(order.Dish, Is.Null);
            }
            var received = Tick(order, bugs: 2, failure: DishFailure.Burn);
            Assert.That(received.Order.Dish.Value.RemainingTicks, Is.EqualTo(2));
            Assert.That(received.Order.Dish.Value.HeatedTicks, Is.Zero);
            Assert.That(received.Order.Dish.Value.BurnPoints, Is.Zero);
            Assert.That(received.Order.Dish.Value.Bugs, Is.Zero);
            Assert.That(received.Completed, Is.Null);
        }

        [TestCase(false, Category = "C03-01")]
        [TestCase(true, Category = "C03-02")]
        public void TouchingOnlyTheOtherPortDoesNotInteract(bool holding)
        {
            var area = new[] { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 8), new Vec2(0, 8) };
            var ports = new[] { new Vec2(1, 2), new Vec2(9, 2) };
            var layout = new LayoutRule(area, new Dictionary<string, Vec2>(), ports);
            var shape = HitShape.Circle(0.5f);
            var hitShapes = new HitShapeSet(shape, shape, shape, shape, shape);
            var board = BoardDispatcher.Step(new BoardInput(ports[0], ports[1], default, default, 1),
                layout, hitShapes, 0, 0);
            var result = Tick(holding ? Received : OrderProgress.Waiting(0), board.TouchesSpecifiedPort);
            Assert.That(result.Order.Dish.HasValue, Is.EqualTo(holding));
            Assert.That(result.Completed, Is.Null);
        }

        [TestCase(true, true, true, true)]
        [TestCase(false, true, true, false)]
        [TestCase(true, false, true, false)]
        [TestCase(true, true, false, false)]
        [Category("C03-02")]
        public void DeliveryRequiresDishSpecifiedPortAndPress(bool held, bool contact, bool press, bool delivered)
        {
            var next = Tick(held ? Received : OrderProgress.Waiting(0), contact, press);
            Assert.That(next.Completed.HasValue, Is.EqualTo(delivered));
            Assert.That(next.Totals.SuccessCount, Is.EqualTo(delivered ? 1 : 0));
        }

        [TestCase(0, 0)]
        [TestCase(99, 99)]
        [TestCase(100, 100)]
        [TestCase(101, 99)]
        [TestCase(250, 0)]
        [Category("C03-03")]
        public void QualityPeaksAtCompletionAndNeverGoesNegative(long ticks, int score)
        {
            var result = Tick(Received, heated: ticks).Completed.Value;
            Assert.That(result.Score, Is.EqualTo(score));
            Assert.That(result.Quality, Is.EqualTo(score / 100m));
            Assert.That(result.Failure, Is.EqualTo(score == 0 ? DishFailure.ZeroScore : DishFailure.None));
        }

        [TestCase(0)]
        [TestCase(5)]
        [Category("C03-03")]
        public void BurnBelowTheLimitDoesNotChangeQuality(int burn)
        {
            var steps = new[] { new StepRule("one", 100, 120, 160) };
            var cooked = CookingProgress.Advance(steps, 99, burn, 140, 6, 0, 1.2f);
            Assert.That(cooked.Failure, Is.EqualTo(CookingFailure.None));
            var update = new DishUpdate(cooked.HeatedTicks, cooked.BurnPoints, 0, DishFailure.None);
            var result = OrderDispatcher.Step(new OrderInput(Received, default, true, true, update),
                2, 100, 100, 0.25m, 2);
            Assert.That(result.Completed.Value.Quality, Is.EqualTo(1m));
        }

        [TestCase(824, 82)]
        [TestCase(825, 83)]
        [TestCase(826, 83)]
        [TestCase(1175, 83)]
        [Category("C03-04")]
        public void RoundEachDishHalfUp(int ticks, int points)
        {
            var dish = Scoring.Deliver(100, ticks, 1000, 0, 0);
            Assert.That(dish.Score, Is.EqualTo(points));
            var totals = Scoring.Add(Scoring.Add(default, dish), dish);
            Assert.That(totals.Score, Is.EqualTo(2 * points));
        }

        [Test, Category("C03-04")]
        public void FractionalPercentPenaltyKeepsHalfPointAndClampsMultipleBugs()
        {
            var dish = Scoring.Deliver(500, 60, 60, 1, 0.091m);
            Assert.That(dish.Quality, Is.EqualTo(0.909m));
            Assert.That(dish.Score, Is.EqualTo(455));
            var ruined = Scoring.Deliver(500, 60, 60, 3, 0.4m);
            Assert.That(ruined.Score, Is.Zero);
            Assert.That(ruined.Quality, Is.Zero);
        }

        [Test, Category("C03-06")]
        public void ReactionKeepsSuccessWithoutScoringTwiceAndTheNextDishStartsClean()
        {
            var success = Tick(Received, heated: 80);
            var reaction = Tick(success.Order, totals: success.Totals);
            Assert.That(reaction.Order.Result.Value.Quality, Is.EqualTo(0.8m));
            Assert.That(reaction.Order.Dish, Is.Null);
            Assert.That(reaction.Completed, Is.Null);
            var next = Tick(reaction.Order, totals: reaction.Totals);
            var pickup = Tick(next.Order, totals: next.Totals);
            Assert.That(pickup.Order.Dish.Value.HeatedTicks, Is.Zero);
            var second = Tick(pickup.Order, heated: 80, totals: pickup.Totals);
            Assert.That(second.Totals.Score, Is.EqualTo(160));
            Assert.That(second.Totals.SuccessCount, Is.EqualTo(2));
            Assert.That(second.Totals.AverageQuality, Is.EqualTo(0.8f));
        }

        [Test, Category("C03-01")]
        public void FoodCanBePickedUpOnTheArrivalTick()
        {
            var arriving = Tick(OrderProgress.Waiting(2));
            Assert.That(arriving.Order.UntilArrival, Is.EqualTo(1));
            Assert.That(arriving.Order.Dish, Is.Null);
            var pickup = Tick(arriving.Order);
            Assert.That(pickup.Order.Dish.Value.RemainingTicks, Is.EqualTo(2));
        }

        [TestCase(49, 0)]
        [TestCase(50, 1)]
        [Category("C03-05")]
        public void ClassifyAfterRounding(int ticks, int points)
        {
            var dish = Scoring.Deliver(1, ticks, 100, 0, 0);
            var totals = Scoring.Add(default, dish);
            Assert.That(dish.Score, Is.EqualTo(points));
            Assert.That(totals.SuccessCount, Is.EqualTo(points));
            Assert.That(totals.FailureCount, Is.EqualTo(1 - points));
            Assert.That(totals.AverageQuality, Is.EqualTo(points == 0 ? 0f : 0.5f));
        }

        [Test, Category("C03-06")]
        public void NoCompletedOrdersHaveNoAverage() => Assert.That(default(ScoreTotals).AverageQuality, Is.Null);

        [TestCase(false, 0f)]
        [TestCase(true, 0.4f)]
        [Category("C03-06")]
        public void FailureIsIncludedWithZeroQuality(bool addSuccess, float average)
        {
            var totals = addSuccess ? Scoring.Add(default, Scoring.Deliver(100, 80, 100, 0, 0)) : default;
            totals = Scoring.Add(totals, new DishResult(DishFailure.Timeout));
            Assert.That(totals.FailureCount, Is.EqualTo(1));
            Assert.That(totals.AverageQuality, Is.EqualTo(average));
        }

        [Test, Category("C03-07")]
        public void TimeoutClearsDishAndCountsOnceThenMovesToNextCustomer()
        {
            var before = Tick(Received, interact: false);
            Assert.That(before.Order.Dish.Value.RemainingTicks, Is.EqualTo(1));
            Assert.That(before.Completed, Is.Null);
            var timeout = Tick(before.Order, interact: false);
            Assert.That(timeout.Order.Dish, Is.Null);
            Assert.That(timeout.Completed.Value.Failure, Is.EqualTo(DishFailure.Timeout));
            Assert.That(timeout.Totals.FailureCount, Is.EqualTo(1));
            Assert.That(timeout.Totals.Score, Is.Zero);
            Assert.That(timeout.Order.ReactionRemainingTicks, Is.EqualTo(2));

            var reacting = Tick(timeout.Order, totals: timeout.Totals);
            Assert.That(reacting.Order.Result.Value.Failure, Is.EqualTo(DishFailure.Timeout));
            Assert.That(reacting.Completed, Is.Null);
            Assert.That(reacting.Totals.FailureCount, Is.EqualTo(1));
            var next = Tick(reacting.Order, totals: reacting.Totals);
            Assert.That(next.NeedsNextOrder, Is.True);
            Assert.That(next.Order.Result, Is.Null);
            Assert.That(next.Order.Dish, Is.Null);
            Assert.That(next.Totals.FailureCount, Is.EqualTo(1));
        }

        [Test, Category("C03-07")]
        public void ValidDeliveryWithNewBugWinsOverDeadlineAndZeroReactionDoesNotDelay()
        {
            var before = Tick(Received, interact: false);
            var end = Tick(before.Order, bugs: 1, reaction: 0);
            Assert.That(end.Completed.Value.Score, Is.EqualTo(75));
            Assert.That(end.Totals.SuccessCount, Is.EqualTo(1));
            Assert.That(end.Totals.FailureCount, Is.Zero);
            Assert.That(end.NeedsNextOrder, Is.True);
            Assert.That(end.Order.Result, Is.Null);
        }

        [Test, Category("C03-07")]
        public void ForcedFailurePrecedesDeliveryAndTimeout()
        {
            var before = Tick(Received, interact: false);
            var end = Tick(before.Order, failure: DishFailure.Burn);
            Assert.That(end.Completed.Value.Failure, Is.EqualTo(DishFailure.Burn));
            Assert.That(end.Totals.SuccessCount, Is.Zero);
            Assert.That(end.Totals.FailureCount, Is.EqualTo(1));
        }
    }
}
