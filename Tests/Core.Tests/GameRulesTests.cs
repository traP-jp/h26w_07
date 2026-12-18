using System.Collections.Generic;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class GameRulesTests
    {
        [TestCase(0)]
        [TestCase(-1)]
        public void StepRuleRejectsNonPositiveRequiredTicks(long requiredTicks)
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new StepRule("fry", requiredTicks, 120f, 145f));
        }

        [Test, Category("W38-02")]
        public void RuleCollectionsDoNotExposeOrRetainMutableSourceData()
        {
            var steps = new[] { new StepRule("fry", 120, 120f, 145f) };
            var dishes = new List<DishRule> { new DishRule("fried_rice", 100, 480, steps) };
            var flames = new[] { new FlameStageRule(0f, false), new FlameStageRule(0.75f, true) };
            var rules = new GameRules(120, "normal", 12, 6, 0.1f, 0.05f, 20, 250, 4, dishes,
                flames, 90, 0.5f, 1.25f, 0.75m, 2, new BugRule(120, 90, 0.05f));

            steps[0] = default;
            dishes.Clear();
            flames[1] = default;

            var dish = rules.Dishes["fried_rice"];
            Assert.That(dish.BaseScore, Is.EqualTo(100));
            Assert.That(dish.Steps[0].Id, Is.EqualTo("fry"));
            Assert.That(dish.Steps[0].RequiredTicks, Is.EqualTo(120));
            Assert.That(rules.FlameStages[1].MinPower, Is.EqualTo(0.75f));
            Assert.That(rules.FlameStages[1].BurnsBugs, Is.True);
            Assert.That(rules.BugPenalty, Is.EqualTo(0.75m));
            Assert.That(rules.Dishes, Is.Not.InstanceOf<IDictionary<string, DishRule>>());
            Assert.That(dish.Steps, Is.Not.InstanceOf<IList<StepRule>>());
            Assert.That(rules.FlameStages, Is.Not.InstanceOf<IList<FlameStageRule>>());
        }

        [Test, Category("C03-08")]
        public void OvercookGraceDefaultsToCompletion()
        {
            var steps = new[] { new StepRule("fry", 120, 120f, 145f) };
            var dishes = new List<DishRule> { new DishRule("fried_rice", 100, 480, steps) };
            var flames = new[] { new FlameStageRule(0f, false), new FlameStageRule(0.75f, true) };
            var withDefault = new GameRules(120, "normal", 12, 6, 0.1f, 0.05f, 20, 250, 4, dishes,
                flames, 90, 0.5f, 1.25f, 0.75m, 2, new BugRule(120, 90, 0.05f));
            Assert.That(withDefault.OvercookGrace, Is.EqualTo(1f));
            Assert.That(new GameRules(120, "normal", 12, 6).OvercookGrace, Is.EqualTo(1f));
            var graced = new GameRules(120, "normal", 12, 6, 0.1f, 0.05f, 20, 250, 4, dishes,
                flames, 90, 0.5f, 1.5f, 0.75m, 2, new BugRule(120, 90, 0.05f), null, 1.15f);
            Assert.That(graced.OvercookGrace, Is.EqualTo(1.15f));
        }

        [TestCase(0.99f)]
        [TestCase(0f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [Category("C03-08")]
        public void OvercookGraceMustBeFiniteAndAtLeastCompletion(float grace)
        {
            var steps = new[] { new StepRule("fry", 120, 120f, 145f) };
            var dishes = new List<DishRule> { new DishRule("fried_rice", 100, 480, steps) };
            var flames = new[] { new FlameStageRule(0f, false), new FlameStageRule(0.75f, true) };
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new GameRules(120, "normal", 12, 6,
                0.1f, 0.05f, 20, 250, 4, dishes, flames, 90, 0.5f, 1.5f, 0.75m, 2,
                new BugRule(120, 90, 0.05f), null, grace));
        }

        [Test, Category("C02-07")]
        public void CookingToleranceDefaultsToNone()
        {
            var steps = new[] { new StepRule("fry", 120, 120f, 145f) };
            var dishes = new List<DishRule> { new DishRule("fried_rice", 100, 480, steps) };
            var flames = new[] { new FlameStageRule(0f, false), new FlameStageRule(0.75f, true) };
            var withDefault = new GameRules(120, "normal", 12, 6, 0.1f, 0.05f, 20, 250, 4, dishes,
                flames, 90, 0.5f, 1.25f, 0.75m, 2, new BugRule(120, 90, 0.05f));
            AssertTolerance(withDefault.CookingTolerance, 0f, 0m, 0f);
            AssertTolerance(new GameRules(120, "normal", 12, 6).CookingTolerance, 0f, 0m, 0f);
            var tolerant = new GameRules(120, "normal", 12, 6, 0.1f, 0.05f, 20, 250, 4, dishes,
                flames, 90, 0.5f, 1.25f, 0.75m, 2, new BugRule(120, 90, 0.05f), null, 1f,
                new CookingToleranceRule(15f, 0.5m, 10f));
            AssertTolerance(tolerant.CookingTolerance, 15f, 0.5m, 10f);

            static void AssertTolerance(CookingToleranceRule rule, float low, decimal speed, float high)
            {
                Assert.That(rule.LowTemperature, Is.EqualTo(low));
                Assert.That(rule.LowSpeed, Is.EqualTo(speed));
                Assert.That(rule.HighTemperature, Is.EqualTo(high));
            }
        }

        [Test, Category("C02-07")]
        public void CookingToleranceRejectsInvalidValues()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new CookingToleranceRule(-0.1f, 0m, 0f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new CookingToleranceRule(float.NaN, 0m, 0f));
            Assert.Throws<System.ArgumentOutOfRangeException>(
                () => new CookingToleranceRule(float.PositiveInfinity, 0m, 0f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new CookingToleranceRule(0f, -0.01m, 0f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new CookingToleranceRule(0f, 1.01m, 0f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new CookingToleranceRule(0f, 0m, -0.1f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new CookingToleranceRule(0f, 0m, float.NaN));
            Assert.DoesNotThrow(() => new CookingToleranceRule(0f, 1m, 0f));
            Assert.DoesNotThrow(() => new CookingToleranceRule(100f, 0m, 100f));
        }
    }
}
