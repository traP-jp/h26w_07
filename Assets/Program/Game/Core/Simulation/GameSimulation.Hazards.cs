using System.Collections.Generic;
using Hackathon26Win07.Game.Core.Board;
using Hackathon26Win07.Game.Core.Cooking;
using Hackathon26Win07.Game.Core.Order;

namespace Hackathon26Win07.Game.Core
{
    public sealed partial class GameSimulation
    {
        // 皿単位の作業領域。IDと乱数状態だけは次の注文にも引き継ぐ。
        readonly List<BugState> bugs = new List<BugState>();
        readonly List<FallingWarning> warnings = new List<FallingWarning>();
        IceEffects effects;
        long nextBug, nextFall;
        long? lastBug;
        int hazardId;

        void DrawHazards(long tick, List<GameEvent> events)
        {
            bool tryBug = tick == nextBug;
            bool tryFall = tick == nextFall;
            if (!tryBug && !tryFall) return;
            var rule = rules.Difficulty;
            // 虫・落下・落下種別を先に決め、出現する個体だけ虫→落下の順で座標を引く。
            var choice = OrderDispatcher.DrawHazards(rules, tick, history, tryBug, tryFall, random);
            random = choice.Next;
            if (tryBug) nextBug = tick + rules.Bug.SpawnIntervalTicks;
            if (tryFall) nextFall = tick + rule.FallIntervalTicks;

            if (choice.Bug)
            {
                var point = BoardDispatcher.ChoosePosition(rules, random);
                random = point.Next;
                if (BoardDispatcher.SpawnBug(++hazardId, point.Position, tick, lastBug, rules.Bug) is BugState bug)
                {
                    bugs.Add(bug);
                    lastBug = tick;
                }
            }
            if (choice.Fall is FallingKind kind)
            {
                var point = BoardDispatcher.ChooseFallPosition(rules, random);
                random = point.Next;
                var warning = BoardDispatcher.Warn(++hazardId, kind, point.Position, tick, rule.WarningTicks);
                warnings.Add(warning);
                events.Add(new FallingWarned(tick, warning.Id, FallName(kind), warning.Position));
            }
        }

        (bool Fire, bool Pot, bool Oil) DropWarnings(BoardResult board, long tick, List<GameEvent> events)
        {
            bool fire = false, pot = false, oil = false;
            for (int i = warnings.Count - 1; i >= 0; --i)
            {
                var warning = warnings[i];
                var fall = BoardDispatcher.AdvanceFall(warning, tick, board.PotPosition, board.FirePosition, shapes);
                if (fall.Pending.HasValue) continue;
                warnings.RemoveAt(i);
                if (warning.Kind == FallingKind.Ice)
                {
                    if (fall.HitFire || fall.HitPot)
                        events.Add(new IceHit(tick, warning.Id, warning.Position, fall.HitFire, fall.HitPot));
                    fire |= fall.HitFire;
                    pot |= fall.HitPot;
                }
                else if (CookingDispatcher.IgnitesOil(warning.Kind, fall.HitFire))
                {
                    events.Add(new OilHitFire(tick, warning.Id, warning.Position));
                    oil = true;
                }
            }
            return (fire, pot, oil);
        }

        int MoveBugs(long tick, BoardResult board, float effectivePower, List<GameEvent> events)
        {
            int mixed = 0;
            int retained = 0;
            for (int i = 0; i < bugs.Count; ++i)
            {
                var bug = bugs[i];
                var moved = BoardDispatcher.UpdateBug(bug, tick, board, shapes, rules, random);
                random = moved.Next;
                if (!(moved.Contact is BugContact contact)) continue;

                var outcome = CookingDispatcher.ResolveBug(bug.Id, contact.TouchesPot,
                    contact.TouchesFire, effectivePower, rules);
                if (outcome.Burned)
                {
                    var point = contact.Bug.Position;
                    events.Add(new BugBurned(tick, bug.Id, new Vector2F(point.X, point.Z)));
                }
                else if (outcome.MixedCount > 0)
                    events.Add(new BugMixedIn(tick, bug.Id, contact.Bug.Position));
                mixed += outcome.MixedCount;
                if (outcome.RemovedId != bug.Id) bugs[retained++] = contact.Bug;
            }
            bugs.RemoveRange(retained, bugs.Count - retained);
            return mixed;
        }

        void ClearHazards()
        {
            effects = default;
            nextBug = nextFall = 0;
            lastBug = null;
            bugs.Clear();
            warnings.Clear();
        }

        static string FallName(FallingKind kind) => kind == FallingKind.Ice ? HazardKinds.Ice : HazardKinds.Oil;

        IEnumerable<HazardState> PublishHazards(long tick)
        {
            foreach (var bug in bugs)
                yield return new HazardState(bug.Id, HazardKinds.Bug, bug.Position,
                    HazardStates.Moving, bug.ExitTick - tick);
            foreach (var item in warnings)
                yield return new HazardState(item.Id, FallName(item.Kind),
                    item.Position, HazardStates.Warning, item.ImpactTick - tick);
        }
    }
}
