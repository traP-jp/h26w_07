using Hackathon26Win07.Game.Core.Board;
using Hackathon26Win07.Game.Core.Cooking;
using Hackathon26Win07.Game.Core.Order;
using Hackathon26Win07.Game.Core.Random;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class FallingTests
    {
        private static readonly Vec2 Target = new Vec2(2, 2);
        private static readonly Vec2 Away = new Vec2(7, 2);
        private static readonly HitShape Circle = HitShape.Circle(0.5f);
        private static readonly HitShapeSet Shapes = new HitShapeSet(Circle, Circle, Circle, Circle, Circle, Circle);
        private static readonly IceRule Ice = new IceRule(0.5f, 2, 30, 3);

        private static GameRules Board(float width, float depth, bool iceFullDepth = false, bool oilFullDepth = false) =>
            new GameRules(120, "normal", width, depth, 0, 0, 0, 0, 0,
                System.Array.Empty<DishRule>(), System.Array.Empty<FlameStageRule>(), 0, 0, 0, 0, 0, default,
                iceFullDepth: iceFullDepth, oilFullDepth: oilFullDepth);

        [TestCase(0UL, 12f, 6f, 3f, true)]
        [TestCase(1UL, 10f, 7f, 3.5f, true)]
        [TestCase(12345UL, 1f, 1f, 0.5f, true)]
        [TestCase(0UL, 12f, 6f, 3f, false)]
        [TestCase(1UL, 10f, 7f, 3.5f, false)]
        [TestCase(12345UL, 1f, 1f, 0.5f, false)]
        [Category("C07-08")]
        public void FullDepthOfOneKindKeepsTheSameDrawsAndCentersOnlyThatKind(ulong seed, float width, float depth,
            float center, bool ice)
        {
            // どの種類でも左右・奥行きの2回を引く。奥行きいっぱいの帯にする種類だけ、引いた奥行きを捨てて中央に替える。
            var rules = Board(width, depth, iceFullDepth: ice, oilFullDepth: !ice);
            var centered = ice ? FallingKind.Ice : FallingKind.Oil;
            var free = ice ? FallingKind.Oil : FallingKind.Ice;
            var random = new RandomState(seed);
            for (int i = 0; i < 200; ++i)
            {
                var drawn = BoardDispatcher.ChoosePosition(rules, random);
                var band = BoardDispatcher.ChooseFallPosition(rules, centered, random);
                Assert.That(band.Position, Is.EqualTo(new Vec2(drawn.Position.X, center)), $"{i}回目");
                Assert.That(band.Next.State, Is.EqualTo(drawn.Next.State), $"{i}回目");
                var other = BoardDispatcher.ChooseFallPosition(rules, free, random);
                Assert.That(other.Position, Is.EqualTo(drawn.Position), $"{i}回目");
                Assert.That(other.Next.State, Is.EqualTo(drawn.Next.State), $"{i}回目");
                random = drawn.Next;
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        [Category("W35")]
        public void FullDepthOffReturnsExactlyTheChosenPosition(bool oil)
        {
            var rules = Board(12f, 6f);
            var kind = oil ? FallingKind.Oil : FallingKind.Ice;
            var random = new RandomState(42);
            for (int i = 0; i < 200; ++i)
            {
                var fall = BoardDispatcher.ChooseFallPosition(rules, kind, random);
                var chosen = BoardDispatcher.ChoosePosition(rules, random);
                Assert.That(fall.Position, Is.EqualTo(chosen.Position), $"{i}回目");
                Assert.That(fall.Next.State, Is.EqualTo(chosen.Next.State), $"{i}回目");
                random = chosen.Next;
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        [Category("C05-01")]
        public void IceAndOilLandWithTheirOwnShapes(bool swapped)
        {
            // 落下地点から左右に 2 離れた鍋と火は、帯（幅 4）だけが届く。
            var band = HitShape.Box(new Vec2(4, 6));
            var shapes = new HitShapeSet(Circle, Circle, Circle, swapped ? Circle : band, swapped ? band : Circle, Circle);
            var target = new Vec2(4, 2);
            (bool Fire, bool Pot) Land(FallingKind kind)
            {
                var result = BoardDispatcher.AdvanceFall(HazardMotion.Schedule(1, kind, Target, 0, 1), 1,
                    target, target, shapes);
                return (result.HitFire, result.HitPot);
            }

            Assert.That(Land(FallingKind.Ice), Is.EqualTo(swapped ? (false, false) : (true, true)), "氷");
            // 油は火だけに当たり、形が届いても鍋には当たらない。
            Assert.That(Land(FallingKind.Oil), Is.EqualTo(swapped ? (true, false) : (false, false)), "油");
        }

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
