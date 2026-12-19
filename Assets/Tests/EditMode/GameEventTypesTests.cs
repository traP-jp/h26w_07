using System;
using System.Collections.Generic;
using Hackathon26Win07.Game.Core;
using NUnit.Framework;
using R3;

namespace Hackathon26Win07.Tests.EditMode
{
    // W43-03：Core の外から公開コンストラクタだけで事象列を作り、
    // IGameOutput.Events と同じ Observable<GameEvent> に流して型ごとに受け取れること。
    public sealed class GameEventTypesTests
    {
        [Test]
        public void W43_03_EventsBuiltOutsideCoreFlowThroughObservableAndDispatchByType()
        {
            var pot = new Vec2(2, 3);
            var sequence = new GameEvent[] {
                new ShopOpened(0),
                new OrderArrived(1, "dish.a", 0),
                new DishPickedUp(1, "dish.a", 0),
                new FallingWarned(2, 5, "ice", new Vec2(1, 1)),
                new IceHit(3, 5, new Vec2(1, 1), true, true),
                new OilHitFire(3, 6, new Vec2(0, 2)),
                new BugBurned(4, 7, new Vector2F(4, 5)),
                new BugMixedIn(4, 8, new Vec2(2, 3)),
                new StepAdvanced(5, "dish.a", 1),
                new DishCompleted(6, "dish.a", pot),
                new DeliverySucceeded(6, 120, 0.8f),
                new DishFailed(7, "dish.b", pot, DishFailureReason.Oil)
            };
            using var subject = new Subject<GameEvent>();
            var received = new List<GameEvent>();
            var dispatched = new List<string>();

            using var subscription = SubscribeByType(subject, received, dispatched);
            foreach (var e in sequence)
                subject.OnNext(e);

            Assert.That(received, Is.EqualTo(sequence));
            Assert.That(dispatched, Is.EqualTo(new[] {
                "opened 0",
                "arrived dish.a 0",
                "picked dish.a 0",
                "warned 5 ice 1,1",
                "ice 5 fire=True pot=True",
                "oil 6 0,2",
                "burned 7 4,5",
                "mixed 8 2,3",
                "step dish.a 1",
                "completed dish.a 2,3",
                "delivered 120",
                "failed dish.b Oil 2,3"
            }));
        }

        // IGameOutput.Events と同じ型で受け取る。
        private static IDisposable SubscribeByType(Observable<GameEvent> events, List<GameEvent> received,
            List<string> dispatched)
        {
            return events.Subscribe(e =>
            {
                received.Add(e);
                dispatched.Add(Describe(e));
            });
        }

        private static string Describe(GameEvent e)
        {
            switch (e)
            {
                case ShopOpened o: return $"opened {o.Tick}";
                case OrderArrived a: return $"arrived {a.DishId} {a.PickupPortIndex}";
                case DishPickedUp p: return $"picked {p.DishId} {p.PickupPortIndex}";
                case FallingWarned w: return $"warned {w.HazardId} {w.Kind} {At(w.Position)}";
                case IceHit i: return $"ice {i.HazardId} fire={i.HitFire} pot={i.HitPot}";
                case OilHitFire h: return $"oil {h.HazardId} {At(h.Position)}";
                case BugBurned b: return $"burned {b.BugId} {At(b.LogicalPosition)}";
                case BugMixedIn m: return $"mixed {m.BugId} {At(m.Position)}";
                case StepAdvanced s: return $"step {s.DishId} {s.StepIndex}";
                case DishCompleted c: return $"completed {c.DishId} {At(c.PotPosition)}";
                case DeliverySucceeded d: return $"delivered {d.Score}";
                case DishFailed f: return $"failed {f.DishId} {f.Reason} {At(f.PotPosition)}";
                default: return "unknown";
            }
        }

        private static string At(Vec2 position)
        {
            return FormattableString.Invariant($"{position.X},{position.Z}");
        }
    }
}
