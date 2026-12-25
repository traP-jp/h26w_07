using System;
using System.Collections.Generic;
using Hackathon26Win07.Game.Core.Board;
using Hackathon26Win07.Game.Core.Cooking;
using Hackathon26Win07.Game.Core.Order;

namespace Hackathon26Win07.Game.Core
{
    // Trial-only route. No business clock, random spawns, order rotation or result.
    public sealed partial class GameSimulation
    {
        public PracticeLesson Lesson { get; private set; }

        public void BeginPractice(PracticeLesson lesson)
        {
            if (lesson == null) throw new ArgumentNullException(nameof(lesson));
            if (Lesson != null || layout.Ports.Count != 6) throw new InvalidOperationException();
            if (!rules.Dishes.TryGetValue("hamburg_steak", out recipe) || recipe.Steps.Count != 2)
                throw new InvalidOperationException("Missing practice dish hamburg_steak");
            // 予告を置けない・逃げられない配置は入場時に検出して無限待ちを防ぐ（B3）。
            EnsureWarningEscapable(WarningAt(Current.Pot.Position, true), true);
            EnsureWarningEscapable(WarningAt(Current.Fire.Position, false), false);
            pickup = 1;
            delivery = 5;
            step = 0;
            requiredTicks = recipe.Steps[0].RequiredTicks + recipe.Steps[1].RequiredTicks;
            order = OrderProgress.Waiting(0);
            Lesson = lesson;
            Current = Publish(GameStatus.Running, Current.Statistics, Current.Pot, Current.Fire);
        }

        void EnsureWarningEscapable(Vec2 warning, bool ice)
        {
            var shape = ice ? shapes.Ice : shapes.Oil;
            bool potCanEscape = !ice;
            bool fireCanEscape = false;
            foreach (var vertex in layout.MovableArea)
            {
                if (!potCanEscape && !Geometry.Overlaps(warning, shape, vertex, shapes.Pot))
                    potCanEscape = true;
                if (!fireCanEscape && !Geometry.Overlaps(warning, shape, vertex, shapes.Fire))
                    fireCanEscape = true;
            }
            if (!potCanEscape || !fireCanEscape)
                throw new InvalidOperationException("Missing practice warning escape area");
        }

        // For a full-depth band choose the nearest valid strip. For oil cover the
        // fire's footprint. A single owned warning is advanced on the board clock.
        Vec2 WarningAt(Vec2 target, bool ice)
        {
            var shape = ice ? shapes.Ice : shapes.Oil;
            Vec2? best = null;
            double error = double.MaxValue;
            for (int z = 0; z <= (ice ? 0 : 20); z++)
            for (int x = 0; x <= 40; x++)
            {
                var pos = Geometry.PlaceInside(layout.MovableArea, shape, ice, x / 40d, z / 20d);
                if (!pos.HasValue) continue;
                double d = PracticeLesson.Distance(target, pos.Value);
                if (d >= error) continue;
                best = pos;
                error = d;
            }
            return best ?? throw new InvalidOperationException("Missing practice warning area");
        }

        void SpawnTrial(int n, long tick, List<GameEvent> events)
        {
            var pot = Current.Pot.Position;
            var fire = Current.Fire.Position;
            if (n == 10)
            {
                // The still preview replaces the translucent spawn warning.
                Vec2 best = default;
                double score = -1;
                for (int x = 2; x <= 10; x += 2)
                for (int z = 1; z <= 5; z += 2)
                {
                    var v = new Vec2(x, z);
                    var distance = Math.Min(PracticeLesson.Distance(pot, v), PracticeLesson.Distance(fire, v));
                    if (distance > score) { best = v; score = distance; }
                }
                bugs.Add(new BugState(++hazardId, best, checked(tick + rules.Bug.LifetimeTicks)));
                return;
            }
            bool ice = n == 11;
            var kind = ice ? FallingKind.Ice : FallingKind.Oil;
            var point = WarningAt(ice ? pot : fire, ice);
            var warning = BoardDispatcher.Warn(++hazardId, kind, point, tick, rules.Difficulty.WarningTicks);
            warnings.Add(warning);
            events.Add(new FallingWarned(tick, hazardId, FallName(kind), point));
            Lesson.Impact = point;
        }

        public TransitionResult PracticeTick(InputFrame raw, bool available)
        {
            if (Lesson == null) throw new InvalidOperationException();
            if (Current.Status != GameStatus.Running) return null;
            bool live = Lesson.LiveCoaching;
            bool retrying = Lesson.Phase == PracticePhase.Retry;
            bool simulate = Lesson.Accept(Current, raw, available);
            int n = Lesson.Number;
            if (!simulate && !(live && available))
            {
                // Publish the actual object once with a frozen board clock. The first
                // action tick continues from the same ID, position and lifetime.
                if ((Lesson.Previewing || retrying && Lesson.Phase == PracticePhase.Action)
                    && bugs.Count == 0 && warnings.Count == 0)
                {
                    var preview = new List<GameEvent>();
                    SpawnTrial(n, Current.Statistics.PlayedTicks, preview);
                    Current = Publish(Current.Status, Current.Statistics, Current.Pot, Current.Fire);
                    return new TransitionResult(Current, preview);
                }
                return null;
            }
            var input = Lesson.Filter(raw);
            long tick = Current.Statistics.PlayedTicks + 1;
            var events = new List<GameEvent>();
            var board = BoardDispatcher.Step(new BoardInput(Current.Pot.Position, Current.Fire.Position,
                input.Pot.Move, input.Fire.Move, order.Dish.HasValue ? delivery : pickup),
                layout, shapes, rules.PotSpeedPerTick, rules.FireSpeedPerTick);
            Lesson.TouchesSpecifiedPort = board.TouchesSpecifiedPort;
            float power = CookingDispatcher.ChangePower(Current.Fire.Power, input.Fire);
            var heat = CookingDispatcher.Heat(new HeatInput(board.PotPosition, board.FirePosition,
                power, default, false, false), rules.Difficulty.Ice, rules.AmbientTemperature,
                rules.MaximumTemperature, rules.HeatingRange);
            bool heating = false;
            var point = board.PotPosition;
            bool ok = false;
            bool retry = false;
            switch (n)
            {
                case 2: ok = Lesson.Moved(board.PotPosition); break;
                case 3: point = board.FirePosition; ok = Lesson.Moved(point); break;
                case 4: point = board.FirePosition; ok = Lesson.Changed(power); break;
                case 6:
                    point = layout.Ports[pickup];
                    order = OrderManagement.AwaitPickup(0, board.TouchesSpecifiedPort, input.Pot.Interact, recipe.TimeLimitTicks);
                    ok = order.Dish.HasValue;
                    if (ok) events.Add(new DishPickedUp(tick, recipe.Id, pickup));
                    break;
                case 8: case 9: case 13:
                    var plate = order.Dish.Value;
                    // W51 の許容幅は営業専用。練習は適温の両端を含み、帯外では端数も進めない。
                    var cooked = CookingDispatcher.Advance(recipe, plate.HeatedTicks, plate.HeatCredit,
                        plate.BurnPoints, heat.Temperature, rules, default);
                    long first = recipe.Steps[0].RequiredTicks;
                    decimal target = n == 8 ? first : n == 9 ? first + recipe.Steps[1].RequiredTicks / 2m : requiredTicks;
                    decimal amount = Math.Min(target, cooked.HeatedTicks + cooked.HeatCredit);
                    var update = new DishUpdate((long)amount, Math.Min(rules.BurnLimitTicks, cooked.BurnPoints),
                        0, DishFailure.None, amount - (long)amount);
                    order = OrderProgress.Holding(new DishState(plate.RemainingTicks, update));
                    ok = amount == target;
                    // S08 の焦げ説明と S09 後の妨害練習に加熱表示・調理音を持ち越さない。
                    heating = cooked.Heated && !(ok && (n == 8 || n == 9));
                    if (ok && n == 8) events.Add(new StepAdvanced(tick, recipe.Id, ++step));
                    if (ok && n == 13) events.Add(new DishCompleted(tick, recipe.Id, point));
                    break;
                case 10:
                    MoveBugs(tick, board, power, true, events);
                    foreach (var e in events)
                        if (e is BugBurned burned && burned.BugId == hazardId)
                        { ok = true; point = burned.LogicalPosition; }
                    retry = !ok && bugs.Count == 0;
                    break;
                case 11: case 12:
                    var warning = warnings[0];
                    var fall = BoardDispatcher.AdvanceFall(warning, tick, board.PotPosition, board.FirePosition, shapes);
                    if (!fall.Pending.HasValue)
                    {
                        warnings.Clear();
                        point = warning.Position;
                        bool escaped = n == 11 ? !fall.HitFire && !fall.HitPot : !fall.HitFire;
                        ok = warning.Id == hazardId && escaped &&
                            Lesson.MovedFromWarning(board.PotPosition, board.FirePosition);
                        retry = !ok;
                    }
                    break;
                case 14:
                    point = layout.Ports[delivery];
                    ok = input.Pot.Interact && board.TouchesSpecifiedPort && order.Dish?.HeatedTicks == requiredTicks;
                    if (ok)
                    {
                        // 更新前の納品口で達成。結果や得点は記録せず、通知はこの Tick だけ。
                        events.Add(new DeliverySucceeded(tick, 0, 1f));
                        order = OrderProgress.Waiting(0);
                        recipe = null;
                    }
                    break;
            }
            Current = Publish(GameStatus.Running, new GameStatistics(0, 0, 0, null, tick),
                new PotState(board.PotPosition, order.Dish.HasValue, heat.Temperature),
                new FireState(board.FirePosition, power, power, CookingDispatcher.FlameStage(power, rules), false), heating);
            if (ok || retry) Lesson.Resolve(ok, point);
            return new TransitionResult(Current, events);
        }
    }
}
