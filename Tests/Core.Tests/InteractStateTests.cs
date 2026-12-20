using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    // W87：今 Interact を押せば受け取り・納品が受け付けられるか（WorldState.CanInteract）。
    [Category("W87")]
    public sealed class InteractStateTests
    {
        static readonly Vec2[] Ports =
        {
            new Vec2(0, 8), new Vec2(0, 5), new Vec2(0, 2),
            new Vec2(10, 8), new Vec2(10, 5), new Vec2(10, 2)
        };

        // 鍋は1 Tick に1ユニット動き、口からちょうど1ユニットまでを接触とする。口どうしは3ユニット以上離れている。
        // wide なら、鍋がどこにいてもすべての口に触れる。
        static GameSimulation Create(int duration = 600, int arrival = 1, int reaction = 5, long opening = 0,
            bool wide = false, float hazard = 0, int limit = 300, int required = 100, int seed = 0)
        {
            var dishes = new[] { "rice", "curry" }.Select(id =>
                new DishRule(id, 100, limit, new[] { new StepRule("fry", required, 100, 180) })).ToArray();
            var difficulty = new DifficultyRule(dishes.Select(d => new DishWeight(d.Id, 1, 1)).ToArray(),
                0.75f, 0.25f, 2, 0.3f, hazard, hazard, hazard, hazard, 0.5f, 0.5f, 9, 3, arrival,
                new IceRule(0.5f, 5, 30, 5));
            var flames = new[] { new FlameStageRule(0, false), new FlameStageRule(0.75f, true) };
            var rules = new GameRules(duration, "normal", 10, 10, 1, 1, 20, 220, 5, dishes, flames, 30, 1, 2, 0.25m,
                reaction, new BugRule(8, 20, 0.2f), difficulty, openingTicks: opening);
            var small = HitShape.Circle(0.5f);
            var shapes = new HitShapeSet(small, small, small, small, small, wide ? HitShape.Circle(20) : small);
            var layout = new LayoutRule(
                new[] { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10), new Vec2(0, 10) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(5, 5), [SpawnIds.Fire] = new Vec2(5, 5) }, Ports);
            return new GameSimulation(rules, shapes, layout, seed);
        }

        static TransitionResult Tick(GameSimulation game, float x = 0, float z = 0, bool press = false, float? power = null) =>
            game.Step(new InputFrame(new PotInput(new Vector2F(x, z), press), new FireInput(default, power, 0)));

        static void WalkTo(GameSimulation game, Vec2 target)
        {
            for (int i = 0; i < 40; i++)
            {
                var pot = game.Current.Pot.Position;
                if (pot.X == target.X && pot.Z == target.Z) return;
                // 途中でほかの口に触れないよう、左右の真ん中で奥行きを合わせる
                if (pot.Z != target.Z && pot.X != 5) Tick(game, Math.Sign(5 - pot.X));
                else if (pot.Z != target.Z) Tick(game, z: Math.Sign(target.Z - pot.Z));
                else Tick(game, Math.Sign(target.X - pot.X));
            }
            Assert.Fail("口に着かない");
        }

        static void AssertOnlyTouchingPortAccepts(GameSimulation game, int specified)
        {
            for (int i = 0; i < Ports.Length; i++)
            {
                WalkTo(game, Ports[i]);
                Assert.That(game.Current.CanInteract, Is.EqualTo(i == specified), $"口 {i}（指定は {specified}）");
            }
        }

        [Test]
        public void CanInteractIsFalseUntilTheNextTickCanPickUp()
        {
            var game = Create(arrival: 12);
            WalkTo(game, Ports[game.Current.Order.PickupPortIndex]);
            Assert.That(game.Current.Statistics.PlayedTicks, Is.LessThan(10));
            while (game.Current.Statistics.PlayedTicks < 10)
            {
                Tick(game);
                Assert.That(game.Current.CanInteract, Is.False, $"Tick {game.Current.Statistics.PlayedTicks}");
            }
            // 注文は Tick 12 で届き、同じ Tick から受け取れる
            var ready = Tick(game).State;
            Assert.That((ready.Order.Arrived, ready.CanInteract), Is.EqualTo((false, true)));
            var picked = Tick(game, press: true);
            Assert.That(picked.Events.OfType<DishPickedUp>().Count(), Is.EqualTo(1));
        }

        [Test]
        public void CanInteractFollowsContactWithThePickupPort()
        {
            var game = Create();
            Assert.That(game.Current.CanInteract, Is.False, "口から離れている");
            int pickup = game.Current.Order.PickupPortIndex;
            WalkTo(game, Ports[pickup]);
            Assert.That(game.Current.CanInteract, Is.True);
            Assert.That(Tick(game, 1).State.CanInteract, Is.True, "ちょうど触れている");
            Assert.That(Tick(game, 1).State.CanInteract, Is.False, "離れた Tick");
            Assert.That(Tick(game, -1).State.CanInteract, Is.True, "触れた Tick");
            AssertOnlyTouchingPortAccepts(game, pickup);
        }

        [Test]
        public void CanInteractSwitchesToTheDeliveryPortAfterPickup()
        {
            var game = Create();
            WalkTo(game, Ports[game.Current.Order.PickupPortIndex]);
            var picked = Tick(game, press: true).State;
            Assert.That((picked.Pot.HasOrder, picked.CanInteract), Is.EqualTo((true, false)), "受け取った Tick");
            AssertOnlyTouchingPortAccepts(game, picked.Order.DeliveryPortIndex);
            Assert.That(game.Current.Pot.HasOrder, Is.True);
            Assert.That(game.Current.Order.Progress, Is.LessThan(1f), "調理の途中");
        }

        [Test]
        public void CanInteractIsFalseWhileCustomerReacts()
        {
            var game = Create(arrival: 3, reaction: 5, wide: true);
            Assert.That(Tick(game).State.CanInteract, Is.False);
            Assert.That(Tick(game).State.CanInteract, Is.True);
            Assert.That(Tick(game, press: true).State.CanInteract, Is.True, "どの口にも触れているので、受け取ればすぐ納品できる");
            var delivered = Tick(game, press: true);
            Assert.That(delivered.Events.OfType<DishFailed>().Single().Reason, Is.EqualTo(DishFailureReason.ZeroScore));
            int reacting = 0;
            for (; game.Current.Customer.ReactionId != null; Tick(game), reacting++)
                Assert.That(game.Current.CanInteract, Is.False, $"反応の {reacting} Tick 目");
            Assert.That(reacting, Is.EqualTo(5));
            Assert.That(game.Current.CanInteract, Is.False, "次の注文はまだ届かない");
            Tick(game);
            Assert.That(Tick(game).State.CanInteract, Is.True);
        }

        [Test]
        public void CanInteractIsFalseBeforeOpeningPausedAndFinished()
        {
            var game = Create(duration: 2, opening: 3, wide: true);
            Assert.That(game.Current.CanInteract, Is.False);
            Assert.That(Tick(game).State.CanInteract, Is.False, "開店前は届いていても受け取れない");
            Assert.That(game.Apply(ControlRequest.Pause).State.CanInteract, Is.False);
            Assert.That(game.Apply(ControlRequest.Resume).State.CanInteract, Is.False);
            Tick(game);
            Assert.That(Tick(game).State.CanInteract, Is.False);
            var opened = Tick(game).State;
            Assert.That((opened.OpeningTicks, opened.CanInteract), Is.EqualTo((0L, true)));

            Assert.That(game.Apply(ControlRequest.Pause).State.CanInteract, Is.False);
            Assert.That(Tick(game, press: true).State.CanInteract, Is.False);
            Assert.That(game.Apply(ControlRequest.Resume).State.CanInteract, Is.True, "再開で戻る");
            Assert.That(Tick(game).State.CanInteract, Is.True);
            var finished = Tick(game).State;
            Assert.That((finished.Status, finished.CanInteract), Is.EqualTo((GameStatus.Finished, false)));
        }

        [Test]
        public void CanInteractMatchesTheNextTickResult()
        {
            int pickups = 0, deliveries = 0, refusals = 0;
            foreach (int seed in new[] { 1, 26, 407, 5301 })
            {
                var input = new System.Random(seed);
                var game = Create(duration: 6000, arrival: 4, reaction: 3, hazard: 0.4f, limit: 90, required: 10, seed: seed);
                while (game.Current.Status == GameStatus.Running)
                {
                    // 指定口へ向かいながら、ときどき寄り道する
                    var state = game.Current;
                    var target = Ports[state.Pot.HasOrder ? state.Order.DeliveryPortIndex : state.Order.PickupPortIndex];
                    float x = Math.Sign(target.X - state.Pot.Position.X), z = Math.Sign(target.Z - state.Pot.Position.Z);
                    if (input.Next(3) == 0) (x, z) = (input.Next(3) - 1, input.Next(3) - 1);
                    Tick(game, x, z, power: (float)input.NextDouble());
                    if (game.Current.Status != GameStatus.Running) break;

                    bool expected = game.Current.CanInteract;
                    var events = Tick(game, press: true).Events;
                    var failure = events.OfType<DishFailed>().FirstOrDefault();
                    // 同じ Tick の強制失敗は納品より優先され、公開値では予測しない
                    if (failure != null && failure.Reason != DishFailureReason.ZeroScore &&
                        failure.Reason != DishFailureReason.TimeUp) continue;
                    bool picked = events.OfType<DishPickedUp>().Any();
                    bool delivered = events.OfType<DeliverySucceeded>().Any() ||
                        failure?.Reason == DishFailureReason.ZeroScore;
                    Assert.That(picked || delivered, Is.EqualTo(expected),
                        $"seed {seed}、Tick {game.Current.Statistics.PlayedTicks}");
                    if (picked) pickups++;
                    else if (delivered) deliveries++;
                    else refusals++;
                }
            }
            Assert.That(pickups, Is.Positive);
            Assert.That(deliveries, Is.Positive);
            Assert.That(refusals, Is.Positive);
        }
    }
}
