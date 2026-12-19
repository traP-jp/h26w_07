using System.Collections.Generic;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class DisplayContractTests
    {
        [Test, Category("W42-A-01")]
        public void DisplayIdsKeepTheirExistingSpelling()
        {
            Assert.That(HazardKinds.Bug, Is.EqualTo("bug"));
            Assert.That(HazardKinds.Ice, Is.EqualTo("ice"));
            Assert.That(HazardKinds.Oil, Is.EqualTo("oil"));
            Assert.That(HazardStates.Moving, Is.EqualTo("moving"));
            Assert.That(HazardStates.Warning, Is.EqualTo("warning"));
            Assert.That(ReactionIds.Success, Is.EqualTo("success"));
            Assert.That(ReactionIds.Angry, Is.EqualTo("angry"));
        }

        [Test, Category("W42-A-01")]
        public void OriginalConstructorsKeepValuesAndDefaultOnlyTheNewFields()
        {
            var position = new Vec2(2, 3);
            var fire = new FireState(position, 0.75f, 0.25f);
            Assert.That(fire.Position, Is.EqualTo(position));
            Assert.That(fire.Power, Is.EqualTo(0.75f));
            Assert.That(fire.EffectivePower, Is.EqualTo(0.25f));
            Assert.That(fire.FlameStage, Is.Zero);
            Assert.That(fire.Chilled, Is.False);

            var order = new OrderState("fried_rice", "fry", 0.6f, 110, 140, 78, 1, 4);
            Assert.That(order.DishId, Is.EqualTo("fried_rice"));
            Assert.That(order.StepId, Is.EqualTo("fry"));
            Assert.That(order.Progress, Is.EqualTo(0.6f));
            Assert.That(order.MinTemperature, Is.EqualTo(110));
            Assert.That(order.MaxTemperature, Is.EqualTo(140));
            Assert.That(order.RemainingTicks, Is.EqualTo(78));
            Assert.That(order.PickupPortIndex, Is.EqualTo(1));
            Assert.That(order.DeliveryPortIndex, Is.EqualTo(4));
            Assert.That(order.Arrived, Is.False);
            Assert.That(order.BurnPoints, Is.Zero);
            Assert.That(order.Bugs, Is.Zero);
            Assert.That(order.StepIndex, Is.Zero);
            Assert.That(order.Steps, Is.Empty);
            Assert.That(default(OrderState).Steps, Is.Empty);
            Assert.That(default(StepState).Heat, Is.EqualTo(HeatLevel.Low));
            Assert.That(order.BurnRatio, Is.Zero);
            Assert.That(order.Heating, Is.False);

            var customer = new CustomerState("regular", "angry", 9);
            Assert.That(customer.CustomerId, Is.EqualTo("regular"));
            Assert.That(customer.ReactionId, Is.EqualTo(ReactionIds.Angry));
            Assert.That(customer.ReactionRemainingTicks, Is.EqualTo(9));
            Assert.That(customer.Quality, Is.Null);
            var hazard = new HazardState(7, "bug", position, "moving");
            Assert.That(hazard.Id, Is.EqualTo(7));
            Assert.That(hazard.Kind, Is.EqualTo(HazardKinds.Bug));
            Assert.That(hazard.Position, Is.EqualTo(position));
            Assert.That(hazard.State, Is.EqualTo(HazardStates.Moving));
            Assert.That(hazard.RemainingTicks, Is.Zero);

            var statistics = new GameStatistics(0, 0, 0, null, 0);
            var world = new WorldState(GameStatus.Running, statistics, 10, default, default, default, default,
                new HazardState[0]);
            Assert.That(world.OpeningTicks, Is.Zero);
            Assert.That(new WorldState(GameStatus.Running, statistics, 10, default, default, default, default,
                new HazardState[0], openingTicks: 3).OpeningTicks, Is.EqualTo(3));
        }

        [Test, Category("W42-A-02")]
        public void OrderCopiesStepsInOrderWithoutClampingTheFinalStep()
        {
            var steps = new List<StepState>
            {
                new StepState("fry", HeatLevel.High, 1),
                new StepState("simmer", HeatLevel.Low, 1.125f)
            };
            var order = new OrderState("keema_curry", "simmer", 1.0875f, 70, 90, 42, 2, 3,
                true, 1.25m, 2, 0.25f, 1, steps, true);
            steps.Reverse();
            steps.Clear();

            Assert.That(order.Steps, Is.TypeOf<SnapshotList<StepState>>());
            Assert.That(order.Steps, Has.Count.EqualTo(2));
            Assert.That(order.Steps[0].StepId, Is.EqualTo("fry"));
            Assert.That(order.Steps[0].Heat, Is.EqualTo(HeatLevel.High));
            Assert.That(order.Steps[0].Progress, Is.EqualTo(1));
            Assert.That(order.Steps[1].StepId, Is.EqualTo("simmer"));
            Assert.That(order.Steps[1].Heat, Is.EqualTo(HeatLevel.Low));
            Assert.That(order.Steps[1].Progress, Is.EqualTo(1.125f));
            Assert.That(order.Progress, Is.EqualTo(1.0875f));
        }
    }
}
