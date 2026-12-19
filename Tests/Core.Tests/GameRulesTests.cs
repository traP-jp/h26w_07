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

        [Test, Category("D05-2")]
        public void FullDepthOfEachKindDefaultsToFalse()
        {
            static (bool Ice, bool Oil) FullDepth(GameRules rules) => (rules.IceFullDepth, rules.OilFullDepth);
            var steps = new[] { new StepRule("fry", 120, 120f, 145f) };
            var dishes = new List<DishRule> { new DishRule("fried_rice", 100, 480, steps) };
            var flames = new[] { new FlameStageRule(0f, false), new FlameStageRule(0.75f, true) };
            Assert.That(FullDepth(new GameRules(120, "normal", 12, 6)), Is.EqualTo((false, false)));
            Assert.That(FullDepth(new GameRules(120, "normal", 12, 6, 0.1f, 0.05f, 20, 250, 4, dishes,
                flames, 90, 0.5f, 1.25f, 0.75m, 2, new BugRule(120, 90, 0.05f), null, 1.15f)), Is.EqualTo((false, false)));
            Assert.That(FullDepth(new GameRules(120, "normal", 12, 6, 0.1f, 0.05f, 20, 250, 4, dishes,
                flames, 90, 0.5f, 1.25f, 0.75m, 2, new BugRule(120, 90, 0.05f), null, 1.15f,
                iceFullDepth: true)), Is.EqualTo((true, false)));
            Assert.That(FullDepth(new GameRules(120, "normal", 12, 6, 0.1f, 0.05f, 20, 250, 4, dishes,
                flames, 90, 0.5f, 1.25f, 0.75m, 2, new BugRule(120, 90, 0.05f), null, 1.15f,
                oilFullDepth: true)), Is.EqualTo((false, true)));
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

        [Test, Category("W56")]
        public void OpeningDefaultsToZeroAndCannotBeNegative()
        {
            var steps = new[] { new StepRule("fry", 120, 120f, 145f) };
            var dishes = new List<DishRule> { new DishRule("fried_rice", 100, 480, steps) };
            var flames = new[] { new FlameStageRule(0f, false), new FlameStageRule(0.75f, true) };
            GameRules Create(long opening) => new GameRules(120, "normal", 12, 6, 0.1f, 0.05f, 20, 250, 4, dishes,
                flames, 90, 0.5f, 1.25f, 0.75m, 2, new BugRule(120, 90, 0.05f), openingTicks: opening);

            Assert.That(new GameRules(120, "normal", 12, 6).OpeningTicks, Is.Zero);
            Assert.That(new GameRules(120, "normal", 12, 6, 0.1f, 0.05f, 20, 250, 4, dishes,
                flames, 90, 0.5f, 1.25f, 0.75m, 2, new BugRule(120, 90, 0.05f)).OpeningTicks, Is.Zero);
            Assert.That((Create(0).OpeningTicks, Create(150).OpeningTicks), Is.EqualTo((0L, 150L)));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Create(-1));
        }

        [Test, Category("W52")]
        public void BugRuleDefaultsAndRejectsInvalidValues()
        {
            var rule = new BugRule(120, 90, 0.05f);
            Assert.That((rule.WarningTicks, rule.PortClearance), Is.EqualTo((0L, 0f)));
            var full = new BugRule(120, 90, 0.05f, warningTicks: 60, portClearance: 1.5f);
            Assert.That((full.SpawnIntervalTicks, full.LifetimeTicks, full.SpeedPerTick), Is.EqualTo((120L, 90L, 0.05f)));
            Assert.That((full.WarningTicks, full.PortClearance), Is.EqualTo((60L, 1.5f)));

            Assert.Throws<System.ArgumentOutOfRangeException>(() => new BugRule(120, 90, 0.05f, warningTicks: -1));
            foreach (float clearance in new[] { -0.1f, float.NaN, float.PositiveInfinity })
                Assert.Throws<System.ArgumentOutOfRangeException>(
                    () => new BugRule(120, 90, 0.05f, portClearance: clearance), $"{clearance}");
        }
    }
}
