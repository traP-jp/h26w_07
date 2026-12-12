using Hackathon26Win07.Game.Core.Board;
using Hackathon26Win07.Game.Core.Cooking;
using Hackathon26Win07.Game.Core.Order;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class FallingTests
    {
        private static readonly Vec2 Target = new Vec2(2, 2);
        private static readonly Vec2 Away = new Vec2(7, 2);
        private static readonly HitShape Circle = HitShape.Circle(0.5f);
        private static readonly HitShapeSet Shapes = new HitShapeSet(Circle, Circle, Circle, Circle, Circle);
        private static readonly IceRule Ice = new IceRule(0.5f, 2, 30, 3);

        [TestCase(0)]
        [TestCase(-1)]
        [Category("C05-01")]
        public void ScheduleRequiresPositiveWarningTime(long ticks)
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                HazardMotion.Schedule(1, FallingKind.Ice, Target, 0, ticks));
        }

        [Test, Category("C05-02")]
        public void AOneTickEffectOnlyChangesTheImpactTick()
        {
            var rule = new IceRule(0.5f, 1, 30, 1);
            var hit = Heating.AdvanceIce(default, true, true, rule);
            Assert.That(Heating.EffectivePower(0.8f, hit, rule), Is.EqualTo(0.4f));
            Assert.That(Heating.Cool(100, hit, rule), Is.EqualTo(70));
            var after = Heating.AdvanceIce(hit, false, false, rule);
            Assert.That(Heating.EffectivePower(0.8f, after, rule), Is.EqualTo(0.8f));
            Assert.That(Heating.Cool(180, after, rule), Is.EqualTo(180));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        [Category("C05-01")]
        public void FixedWarningChecksOnlyTheImpactPositionsAndExpiresEvenOnMiss(bool oil, bool hit)
        {
            var kind = oil ? FallingKind.Oil : FallingKind.Ice;
            var warning = HazardMotion.Schedule(17, kind, Target, 10, 120);
            var early = BoardDispatcher.AdvanceFall(warning, 129, Target, Target, Shapes);
            Assert.That(early.Pending.Value.Position, Is.EqualTo(Target));
            Assert.That(early.Pending.Value.Id, Is.EqualTo(17));
            Assert.That(early.Pending.Value.Kind, Is.EqualTo(kind));
            Assert.That(early.Pending.Value.ImpactTick, Is.EqualTo(130));
            Assert.That(early.HitFire || early.HitPot, Is.False);

            // 火と鍋は予告地点から移動。円の境界同士の接触も有効。
            var position = hit ? new Vec2(3, 2) : Away;
            var end = BoardDispatcher.AdvanceFall(early.Pending.Value, 130, position, position, Shapes);
            Assert.That(end.Pending, Is.Null);
            Assert.That(end.HitFire, Is.EqualTo(hit));
            Assert.That(end.HitPot, Is.EqualTo(!oil && hit));
        }

        [Test, Category("C05-01")]
        public void WarningCanBeDodgedByOneAndHitTheOtherAfterMoving()
        {
            var ice = HazardMotion.Schedule(3, FallingKind.Ice, Target, 0, 2);
            var first = BoardDispatcher.AdvanceFall(ice, 1, Target, Away, Shapes);
            var ended = BoardDispatcher.AdvanceFall(first.Pending.Value, 2, Away, Target, Shapes);
            Assert.That(ended.HitFire, Is.True);
            Assert.That(ended.HitPot, Is.False);
        }

        private static HeatResult Heat(IceEffects previous = default, bool fire = false, bool pot = false)
        {
            var input = new HeatInput(Target, Target, 0.8f, previous, fire, pot);
            return CookingDispatcher.Heat(input, Ice, 20, 220, 5);
        }

        [TestCase(true, false, 0.4f, 100f)]
        [TestCase(false, true, 0.8f, 150f)]
        [TestCase(true, true, 0.4f, 70f)]
        [TestCase(false, false, 0.8f, 180f)]
        [Category("C05-02")]
        public void BothHitsActOnImpactWithoutChangingSetPower(bool fire, bool pot, float power, float temperature)
        {
            var result = Heat(fire: fire, pot: pot);
            Assert.That(result.SetPower, Is.EqualTo(0.8f));
            Assert.That(result.EffectivePower, Is.EqualTo(power));
            Assert.That(result.Temperature, Is.EqualTo(temperature).Within(0.0001f));
        }

        [Test, Category("C05-03")]
        public void CoolingRefreshesWithoutStackingOrExtendingFirePenalty()
        {
            var first = Heat(fire: true, pot: true);
            var second = Heat(first.Effects, pot: true);
            Assert.That(second.Temperature, Is.EqualTo(70).Within(0.0001f));
            var third = Heat(second.Effects);
            Assert.That(third.Temperature, Is.EqualTo(150).Within(0.0001f));
            Assert.That(third.EffectivePower, Is.EqualTo(0.8f));
            var fourth = Heat(third.Effects);
            Assert.That(fourth.Temperature, Is.EqualTo(150).Within(0.0001f));
            var fifth = Heat(fourth.Effects);
            Assert.That(fifth.Temperature, Is.EqualTo(180).Within(0.0001f));
        }

        [Test, Category("C05-03")]
        public void CoolingUsesCurrentBaseTemperatureAfterMovingAway()
        {
            var cooled = Heat(pot: true);
            var input = new HeatInput(Target, Away, 0.3f, cooled.Effects, false, false);
            var result = CookingDispatcher.Heat(input, Ice, 20, 220, 5);
            Assert.That(result.Temperature, Is.EqualTo(-10f));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Category("C05-04")]
        public void RepeatedAbsoluteTargetsNeverCompoundTheMultiplier(bool refresh)
        {
            var effects = default(IceEffects);
            float setting = 0.1f;
            for (int i = 0; i < 4; ++i)
            {
                setting = Heating.UpdateSetPower(setting, new FireInput(default, 0.8f, 0));
                var input = new HeatInput(Target, Target, setting, effects, i == 0 || (i == 1 && refresh), false);
                var result = CookingDispatcher.Heat(input, Ice, 20, 220, 5);
                Assert.That(result.SetPower, Is.EqualTo(0.8f));
                Assert.That(result.EffectivePower, Is.EqualTo(i < (refresh ? 3 : 2) ? 0.4f : 0.8f));
                setting = result.SetPower;
                effects = result.Effects;
            }
        }

        [TestCase(true, false, false)]
        [TestCase(false, true, true)]
        [TestCase(true, true, true)]
        [TestCase(false, false, false)]
        [Category("C05-05")]
        public void OnlyOilTouchingFireForcesFailureEvenOnAValidDelivery(bool pot, bool fire, bool failed)
        {
            var oil = HazardMotion.Schedule(9, FallingKind.Oil, Target, 20, 120);
            var landed = BoardDispatcher.AdvanceFall(oil, 140, pot ? Target : Away, fire ? Target : Away, Shapes);
            var ignited = HazardResolution.IgnitesOil(oil.Kind, landed.HitFire);
            Assert.That(ignited, Is.EqualTo(failed));
            Assert.That(HazardResolution.IgnitesOil(FallingKind.Ice, landed.HitFire), Is.False);

            var held = OrderManagement.AwaitPickup(0, true, true, 1);
            var update = new DishUpdate(10, 0, 0, ignited ? DishFailure.Oil : DishFailure.None);
            var input = new OrderInput(held, default, true, true, update);
            var order = OrderDispatcher.Step(input, 1, 10, 100, 0, 2);
            Assert.That(order.Completed.Value.Score, Is.EqualTo(failed ? 0 : 100));
            Assert.That(order.Completed.Value.Failure, Is.EqualTo(failed ? DishFailure.Oil : DishFailure.None));
        }
    }
}
