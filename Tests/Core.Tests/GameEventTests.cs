using System;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    // W43：#123（D03 §4）の事象の型。公開コンストラクタで渡した値をそのまま読めること。
    public sealed class GameEventTests
    {
        [Test]
        public void W43_01_OrderEventsKeepDishAndPickupPort()
        {
            var arrived = new OrderArrived(3, "dish.a", 1);
            var picked = new DishPickedUp(4, "dish.b", 2);

            Assert.That(arrived, Is.InstanceOf<GameEvent>());
            Assert.That(arrived.Tick, Is.EqualTo(3));
            Assert.That(arrived.DishId, Is.EqualTo("dish.a"));
            Assert.That(arrived.PickupPortIndex, Is.EqualTo(1));
            Assert.That(picked.Tick, Is.EqualTo(4));
            Assert.That(picked.DishId, Is.EqualTo("dish.b"));
            Assert.That(picked.PickupPortIndex, Is.EqualTo(2));
        }

        [Test]
        public void W43_01_HazardEventsKeepIdKindPositionAndHitFlags()
        {
            var warned = new FallingWarned(5, 7, "ice", new Vec2(1.5f, 2.5f));
            var ice = new IceHit(6, 8, new Vec2(3, 4), true, false);
            var iceOnPot = new IceHit(6, 9, new Vec2(5, 6), false, true);
            var oil = new OilHitFire(7, 10, new Vec2(-1, -2));

            Assert.That(warned.Tick, Is.EqualTo(5));
            Assert.That(warned.HazardId, Is.EqualTo(7));
            Assert.That(warned.Kind, Is.EqualTo("ice"));
            Assert.That(warned.Position.X, Is.EqualTo(1.5f));
            Assert.That(warned.Position.Z, Is.EqualTo(2.5f));

            Assert.That(ice.Tick, Is.EqualTo(6));
            Assert.That(ice.HazardId, Is.EqualTo(8));
            Assert.That(ice.Position.X, Is.EqualTo(3));
            Assert.That(ice.Position.Z, Is.EqualTo(4));
            Assert.That(ice.HitFire, Is.True);
            Assert.That(ice.HitPot, Is.False);
            Assert.That(iceOnPot.HitFire, Is.False);
            Assert.That(iceOnPot.HitPot, Is.True);

            Assert.That(oil.Tick, Is.EqualTo(7));
            Assert.That(oil.HazardId, Is.EqualTo(10));
            Assert.That(oil.Position.X, Is.EqualTo(-1));
            Assert.That(oil.Position.Z, Is.EqualTo(-2));
        }

        [Test]
        public void W43_01_BugMixedInKeepsBugIdAndLogicalPosition()
        {
            var mixed = new BugMixedIn(8, 11, new Vec2(0.25f, 0.75f));

            Assert.That(mixed.Tick, Is.EqualTo(8));
            Assert.That(mixed.BugId, Is.EqualTo(11));
            Assert.That(mixed.Position.X, Is.EqualTo(0.25f));
            Assert.That(mixed.Position.Z, Is.EqualTo(0.75f));
        }

        [Test]
        public void W43_01_DishProgressEventsKeepDishStepAndPotPosition()
        {
            var advanced = new StepAdvanced(9, "dish.a", 0);
            var advancedLater = new StepAdvanced(10, "dish.a", 2);
            var completed = new DishCompleted(11, "dish.a", new Vec2(2, 3));

            Assert.That(advanced.Tick, Is.EqualTo(9));
            Assert.That(advanced.DishId, Is.EqualTo("dish.a"));
            Assert.That(advanced.StepIndex, Is.EqualTo(0));
            Assert.That(advancedLater.StepIndex, Is.EqualTo(2));
            Assert.That(completed.Tick, Is.EqualTo(11));
            Assert.That(completed.DishId, Is.EqualTo("dish.a"));
            Assert.That(completed.PotPosition.X, Is.EqualTo(2));
            Assert.That(completed.PotPosition.Z, Is.EqualTo(3));
        }

        [Test]
        public void W43_01_DishFailedKeepsDishPotPositionAndEachReason()
        {
            var reasons = new[] {
                DishFailureReason.Oil, DishFailureReason.Burn, DishFailureReason.Overcook,
                DishFailureReason.ZeroScore, DishFailureReason.TimeUp
            };

            Assert.That(reasons, Is.Unique);
            Assert.That(Enum.GetValues(typeof(DishFailureReason)), Is.EquivalentTo(reasons));
            foreach (var reason in reasons)
            {
                var failed = new DishFailed(12, "dish.c", new Vec2(4, 5), reason);
                Assert.That(failed.Tick, Is.EqualTo(12));
                Assert.That(failed.DishId, Is.EqualTo("dish.c"));
                Assert.That(failed.PotPosition.X, Is.EqualTo(4));
                Assert.That(failed.PotPosition.Z, Is.EqualTo(5));
                Assert.That(failed.Reason, Is.EqualTo(reason));
            }
        }

        [Test]
        public void W43_01_NewEventsAreSealedGameEventsWithoutSetters()
        {
            var types = new[] {
                typeof(OrderArrived), typeof(DishPickedUp), typeof(FallingWarned), typeof(IceHit),
                typeof(OilHitFire), typeof(BugMixedIn), typeof(StepAdvanced), typeof(DishCompleted),
                typeof(DishFailed), typeof(ShopOpened)
            };

            foreach (var type in types)
            {
                Assert.That(type.IsSealed, Is.True, type.Name);
                Assert.That(type.BaseType, Is.EqualTo(typeof(GameEvent)), type.Name);
                foreach (var property in type.GetProperties())
                    Assert.That(property.CanWrite, Is.False, type.Name + "." + property.Name);
            }
        }

        [Test]
        public void W43_02_BugBurnedReadsVectorYAsLogicalZWithoutChangingPosition()
        {
            var burned = new BugBurned(13, 14, new Vector2F(1.25f, -3.5f));

            Assert.That(burned.Tick, Is.EqualTo(13));
            Assert.That(burned.BugId, Is.EqualTo(14));
            Assert.That(burned.Position.X, Is.EqualTo(1.25f));
            Assert.That(burned.Position.Y, Is.EqualTo(-3.5f));
            Assert.That(burned.LogicalPosition.X, Is.EqualTo(1.25f));
            Assert.That(burned.LogicalPosition.Z, Is.EqualTo(-3.5f));
        }
    }
}
