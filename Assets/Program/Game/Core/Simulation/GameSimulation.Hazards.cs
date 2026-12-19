using System.Collections.Generic;
using Hackathon26Win07.Game.Core.Board;
using Hackathon26Win07.Game.Core.Cooking;
using Hackathon26Win07.Game.Core.Order;

namespace Hackathon26Win07.Game.Core
{
    public sealed partial class GameSimulation
    {
        // 営業を通して持つもの。虫（予告中を含む）と虫の抽選の時刻は、皿が終わっても消さない。
        readonly List<BugState> bugs = new List<BugState>();
        long nextBug = 1;
        long? lastBug;
        int hazardId;
        // 皿とともに消えるもの。落下物は受取の次の Tick から、皿を持っている間だけ抽選する。
        readonly List<FallingWarning> warnings = new List<FallingWarning>();
        IceEffects effects;
        long nextFall;

        // held は Tick 開始時に皿があるか。
        void DrawHazards(long tick, bool held, List<GameEvent> events)
        {
            bool tryBug = tick == nextBug;
            bool tryFall = held && tick == nextFall;
            if (!tryBug && !tryFall) return;
            var rule = rules.Difficulty;
            // 虫・落下・落下種別を先に決め、出現する個体だけ虫→落下の順で座標を引く。
            var choice = OrderDispatcher.DrawHazards(rules, tick, history, tryBug, tryFall, random);
            random = choice.Next;
            if (tryBug) nextBug = tick + rules.Bug.SpawnIntervalTicks;
            if (tryFall) nextFall = tick + rule.FallIntervalTicks;

            if (choice.Bug)
            {
                var point = BoardDispatcher.ChooseBugPosition(rules, layout.Ports, random);
                random = point.Next;
                // 口を避けた地点が決まらなければ、この回は出さない。ID も進めない。
                if (point.Position is Vec2 position &&
                    BoardDispatcher.SpawnBug(hazardId + 1, position, tick, lastBug, rules.Bug) is BugState bug)
                {
                    hazardId++;
                    bugs.Add(bug);
                    lastBug = tick;
                }
            }
            if (choice.Fall is FallingKind kind)
            {
                var point = BoardDispatcher.ChooseFallPosition(rules, kind, layout, shapes, random);
                random = point.Next;
                // 同じ種類は同時に1つまで（仕様書 10.2）。着地する Tick もここではまだ予告中なので落とさない。
                // 形が移動可能範囲に収まる地点がないときも落とさない。
                // 乱数の消費を変えないよう、座標を引いた後に調べる。落とさない回は ID も進めない。
                if (point.Position is Vec2 position && !IsWarned(kind))
                {
                    var warning = BoardDispatcher.Warn(++hazardId, kind, position, tick, rule.WarningTicks);
                    warnings.Add(warning);
                    events.Add(new FallingWarned(tick, warning.Id, FallName(kind), warning.Position));
                }
            }
        }

        bool IsWarned(FallingKind kind)
        {
            for (int i = 0; i < warnings.Count; ++i)
                if (warnings[i].Kind == kind) return true;
            return false;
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

        // 皿を持っていなければ、鍋に触れた虫は混入せずに動き続ける。焼却は皿の有無によらない。
        int MoveBugs(long tick, BoardResult board, float effectivePower, bool held, List<GameEvent> events)
        {
            int mixed = 0;
            int retained = 0;
            for (int i = 0; i < bugs.Count; ++i)
            {
                var bug = bugs[i];
                var moved = BoardDispatcher.UpdateBug(bug, tick, board, shapes, rules, random);
                random = moved.Next;
                if (!(moved.Contact is BugContact contact)) continue;

                var outcome = CookingDispatcher.ResolveBug(bug.Id, contact.TouchesPot && held,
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

        void ClearPlateHazards()
        {
            effects = default;
            nextFall = 0;
            warnings.Clear();
        }

        static string FallName(FallingKind kind) => kind == FallingKind.Ice ? HazardKinds.Ice : HazardKinds.Oil;

        IEnumerable<HazardState> PublishHazards(long tick)
        {
            foreach (var bug in bugs)
            {
                // 残り Tick は、予告中なら出現まで、出現した後は退場まで。
                long remaining = bug.ExitTick - tick;
                yield return BoardDispatcher.IsBugWarned(bug, tick, rules.Bug)
                    ? new HazardState(bug.Id, HazardKinds.Bug, bug.Position, HazardStates.Warning,
                        remaining - rules.Bug.LifetimeTicks)
                    : new HazardState(bug.Id, HazardKinds.Bug, bug.Position, HazardStates.Moving, remaining);
            }
            foreach (var item in warnings)
                yield return new HazardState(item.Id, FallName(item.Kind),
                    item.Position, HazardStates.Warning, item.ImpactTick - tick);
        }
    }
}
