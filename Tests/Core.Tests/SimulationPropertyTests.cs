using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class SimulationPropertyTests
    {
        private static IEnumerable<TestCaseData> Cases()
        {
            foreach (string id in new[] { "PBT-01", "PBT-02", "PBT-03", "PBT-04" })
            foreach (var (world, input, skip) in new[] { (0, 71, false), (39, 517, false),
                (-1, 902, false), (42, 1873, true) })
                yield return new TestCaseData(id, world, input, skip).SetCategory(id)
                    .SetName($"{id}_World{world}_Input{input}");
        }

        // 短い営業でも複数の注文と妨害を通せるよう、広い適温と短い抽選間隔を使う。
        private static GameRules CreateRules()
        {
            var dishes = new[]
            {
                new DishRule("rice", 100, 70, new[] { new StepRule("fry", 30, 0, 220) }),
                new DishRule("curry", 160, 70, new[] { new StepRule("fry", 14, 0, 220),
                    new StepRule("simmer", 18, 0, 220) })
            };
            var stages = new[] { new FlameStageRule(0, false), new FlameStageRule(0.25f, false),
                new FlameStageRule(0.5f, false), new FlameStageRule(0.75f, true) };
            var difficulty = new DifficultyRule(new[] { new DishWeight("rice", 3, 1), new DishWeight("curry", 1, 3) },
                0.75f, 0.25f, 2, 0.3f, 0.6f, 0.9f, 0.5f, 0.9f, 0.25f, 0.25f,
                10, 5, 2, new IceRule(0.5f, 4, 15, 6));
            return new GameRules(180, "normal", 12, 6, 0.5f, 0.5f, 25, 220, 6, dishes, stages,
                10, 0.5f, 1.8f, 0.1m, 3, new BugRule(8, 14, 0.2f, warningTicks: 3, portClearance: 1f), difficulty);
        }

        private static LayoutRule CreateLayout() => new LayoutRule(
            new[] { new Vec2(0.5f, 0.5f), new Vec2(11.5f, 0.5f), new Vec2(11.5f, 5.5f), new Vec2(0.5f, 5.5f) },
            new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(5, 3), [SpawnIds.Fire] = new Vec2(7, 3) },
            new[] { new Vec2(0, 5), new Vec2(0, 3), new Vec2(0, 1),
                new Vec2(12, 5), new Vec2(12, 3), new Vec2(12, 1) });

        private readonly struct Command
        {
            public long Tick { get; }
            public ControlRequest? Control { get; }
            public InputFrame Frame { get; }

            public Command(long tick, InputFrame frame = default, ControlRequest? control = null)
            {
                Tick = tick;
                Control = control;
                Frame = frame;
            }

            public TransitionResult Run(GameSimulation game) =>
                Control is ControlRequest request ? game.Apply(request) : game.Step(Frame);
        }

        private static InputFrame NextFrame(WorldState state, LayoutRule layout, System.Random input, bool skipDelivery = false)
        {
            // 指定口へ向かう途中の寄り道・操作時刻・火力は、世界の乱数を使わずに変える。
            var target = layout.Ports[state.Pot.HasOrder ? state.Order.DeliveryPortIndex : state.Order.PickupPortIndex];
            float dx = target.X - state.Pot.Position.X;
            float dz = target.Z - state.Pot.Position.Z;
            var move = dz != 0 ? new Vector2F(0, Math.Sign(dz)) : new Vector2F(Math.Sign(dx), 0);
            if (input.Next(7) == 0)
                move = input.Next(2) == 0 ? default : new Vector2F(0, input.Next(2) == 0 ? -1 : 1);
            bool interact = !skipDelivery && Math.Abs(dx) <= 1 && dz == 0 && input.Next(4) != 0;
            var fire = new Vector2F(input.Next(-1, 2), input.Next(-1, 2));
            float? targetPower = input.Next(2) == 0 ? input.Next(11) / 10f : (float?)null;
            return new InputFrame(new PotInput(move, interact), new FireInput(fire, targetPower, input.Next(-3, 4) / 10f));
        }

        // 1皿目に成功し、別列を指定された2皿目は納品しない。3皿目は1皿目の納品列を再利用できる。
        [TestCase(15, 1, 0)]
        [TestCase(13, 2, 1)]
        public void NextPickupExcludesFailedOrdersDeliveryRow(int worldSeed, int firstRow, int failedRow)
        {
            var rules = CreateRules();
            var layout = CreateLayout();
            var circle = HitShape.Circle(0.5f);
            var shapes = new HitShapeSet(circle, circle, HitShape.Circle(0.2f), circle, circle, HitShape.Circle(0.25f));
            var game = new GameSimulation(rules, shapes, layout, worldSeed);
            var input = new System.Random(1873);
            int rows = layout.Ports.Count / 2;
            // 停止・再開なし。2皿目の確定後は入力せず、客の反応が終わり次の食材が届くまで待つ。
            for (int tick = 1; tick < rules.DurationTicks; tick++)
            {
                var before = game.Current;
                bool skip = before.Statistics.SuccessCount == 1 && before.Pot.HasOrder;
                var after = game.Step(before.Statistics.FailureCount == 0
                    ? NextFrame(before, layout, input, skip) : default).State;
                if (after.Statistics.SuccessCount > before.Statistics.SuccessCount)
                    Assert.That(before.Order.DeliveryPortIndex - rows, Is.EqualTo(firstRow));
                if (after.Statistics.FailureCount > before.Statistics.FailureCount)
                {
                    Assert.That(skip, Is.True);
                    Assert.That(before.Order.DeliveryPortIndex - rows, Is.EqualTo(failedRow));
                }
                if (after.Statistics.FailureCount == 0 || !after.Order.Arrived) continue;
                Assert.That(after.Statistics.SuccessCount, Is.EqualTo(1));
                Assert.That(after.Statistics.FailureCount, Is.EqualTo(1));
                Assert.That(after.Order.PickupPortIndex, Is.Not.EqualTo(failedRow));
                Assert.That(after.Order.PickupPortIndex, Is.EqualTo(firstRow));
                return;
            }
            Assert.Fail("3皿目の食材が到着しなかった");
        }

        [TestCaseSource(nameof(Cases))]
        public void CheckWholeSession(string id, int worldSeed, int inputSeed, bool skipSecondDelivery)
        {
            var input = new System.Random(inputSeed);
            var rules = CreateRules();
            var layout = CreateLayout();
            var circle = HitShape.Circle(0.5f);
            var shapes = new HitShapeSet(circle, circle, HitShape.Circle(0.2f), circle, circle, HitShape.Circle(0.25f));
            var commands = new List<Command>();
            var snapshots = new List<string>();
            int pickups = 0, completions = 0, results = 0;
            bool pending = false, heated = false, sawHazard = false;
            int index = -1;
            long tick = 0;
            try
            {
                var game = new GameSimulation(rules, shapes, layout, worldSeed);
                var initial = JsonSerializer.Serialize(game.Current);
                if (id == "PBT-01") CheckBoard(game.Current);
                void Send(Command command)
                {
                    index = commands.Count;
                    commands.Add(command);
                    var before = game.Current;
                    var change = command.Run(game);
                    var after = change.State;
                    bool pickedUp = !before.Pot.HasOrder && after.Pot.HasOrder;
                    int completed = after.Statistics.SuccessCount - before.Statistics.SuccessCount +
                        after.Statistics.FailureCount - before.Statistics.FailureCount;
                    if (pickedUp) pickups++;
                    completions += completed;
                    if (change.Result != null) results++;
                    heated |= after.Pot.HasOrder && after.Order.Progress > 0;
                    sawHazard |= after.Hazards.Count > 0;
                    switch (id)
                    {
                        case "PBT-01":
                            CheckBoard(after);
                            break;
                        case "PBT-02":
                            CheckOrder(before, after, completed, pickedUp, ref pending);
                            break;
                        case "PBT-03":
                            CheckClock(command, before.Status, change, rules.DurationTicks);
                            break;
                        case "PBT-04":
                            snapshots.Add(Snapshot(change));
                            break;
                    }
                }

                int firstPause = input.Next(16, 26);
                while (tick < rules.DurationTicks)
                {
                    if (tick == firstPause || input.Next(40) == 0)
                    {
                        Send(new Command(tick, control: ControlRequest.Pause));
                        Send(new Command(tick, NextFrame(game.Current, layout, input)));
                        Send(new Command(tick, control: ControlRequest.Resume));
                    }
                    tick++;
                    // 1系列では2皿目だけ納品を見送り、成功数と失敗数の両方を動かす。
                    bool skip = skipSecondDelivery && pickups == 2 && game.Current.Pot.HasOrder;
                    Send(new Command(tick, NextFrame(game.Current, layout, input, skip)));
                }
                Send(new Command(tick, control: ControlRequest.Resume));
                Send(new Command(tick));
                TestContext.WriteLine($"受取 {pickups} 回、確定 {completions} 回、成功 {game.Current.Statistics.SuccessCount} 回、終了結果 {results} 件");
                Assert.That(pickups, Is.Positive);
                Assert.That(heated, Is.True, "受取後の加熱");
                Assert.That(sawHazard, Is.True, "妨害の出現");
                Assert.That(completions, Is.Positive);
                Assert.That(game.Current.Statistics.SuccessCount, Is.Positive);
                if (skipSecondDelivery) Assert.That(game.Current.Statistics.FailureCount, Is.Positive);
                Assert.That(game.Current.Status, Is.EqualTo(GameStatus.Finished));
                Assert.That(results, Is.EqualTo(1));

                if (id != "PBT-04") return;
                tick = 0;
                index = -1;
                var replay = new GameSimulation(rules, shapes, layout, worldSeed);
                Assert.That(JsonSerializer.Serialize(replay.Current), Is.EqualTo(initial));
                for (index = 0; index < commands.Count; index++)
                {
                    tick = commands[index].Tick;
                    Assert.That(Snapshot(commands[index].Run(replay)), Is.EqualTo(snapshots[index]));
                }
            }
            catch (Exception)
            {
                var file = Path.Combine(TestContext.CurrentContext.TestDirectory, $"{id}-{worldSeed}-{inputSeed}.json");
                File.WriteAllText(file, JsonSerializer.Serialize(new
                {
                    id, worldSeed, inputSeed, skipSecondDelivery, rules, layout, shapes,
                    failedTick = tick, commandIndex = index, commands
                }));
                TestContext.AddTestAttachment(file, "最初の失敗時の初期条件と入力・制御要求列");
                TestContext.Error.WriteLine($"{id} worldSeed={worldSeed} inputSeed={inputSeed} tick={tick} index={index} {file}");
                throw;
            }
        }

        private static void CheckBoard(WorldState state)
        {
            void CheckPosition(Vec2 position)
            {
                Assert.That(float.IsFinite(position.X) && float.IsFinite(position.Z), Is.True);
                Assert.That(position.X, Is.InRange(0.5f, 11.5f));
                Assert.That(position.Z, Is.InRange(0.5f, 5.5f));
            }
            CheckPosition(state.Pot.Position);
            CheckPosition(state.Fire.Position);
            Assert.That(float.IsFinite(state.Pot.Temperature), Is.True);
            Assert.That(float.IsFinite(state.Fire.Power) && float.IsFinite(state.Fire.EffectivePower), Is.True);
            Assert.That(state.Fire.Power, Is.InRange(0f, 1f));
            Assert.That(state.Fire.EffectivePower, Is.InRange(0f, 1f));
            foreach (var hazard in state.Hazards)
                Assert.That(float.IsFinite(hazard.Position.X) && float.IsFinite(hazard.Position.Z), Is.True);
        }

        private static void CheckOrder(WorldState before, WorldState after, int completed, bool pickedUp, ref bool pending)
        {
            var previous = before.Statistics;
            var current = after.Statistics;
            Assert.That(current.Score, Is.GreaterThanOrEqualTo(previous.Score));
            Assert.That(current.SuccessCount, Is.GreaterThanOrEqualTo(previous.SuccessCount));
            Assert.That(current.FailureCount, Is.GreaterThanOrEqualTo(previous.FailureCount));
            Assert.That(completed, Is.InRange(0, 1));
            if (completed == 1)
            {
                Assert.That(pending && before.Pot.HasOrder, Is.True, "受取前または同じ皿の再確定");
                pending = false;
            }
            if (pickedUp)
            {
                Assert.That(pending, Is.False);
                pending = true;
            }
        }

        private static void CheckClock(Command command, GameStatus before, TransitionResult change, long duration)
        {
            var after = change.State;
            Assert.That(after.Statistics.PlayedTicks, Is.EqualTo(command.Tick));
            Assert.That(after.RemainingTicks, Is.EqualTo(duration - command.Tick));
            var expected = command.Tick == duration ? GameStatus.Finished : command.Control switch
            {
                ControlRequest.Pause => GameStatus.Paused,
                ControlRequest.Resume => GameStatus.Running,
                _ => before
            };
            Assert.That(after.Status, Is.EqualTo(expected));
            Assert.That(change.Result != null, Is.EqualTo(before != GameStatus.Finished && expected == GameStatus.Finished));
        }

        // 事象の基底型には Tick しかないため、各派生型のデータも順序を保ったまま写し取る。
        private static string Snapshot(TransitionResult change) => JsonSerializer.Serialize(new
        {
            change.State,
            Events = change.Events.Select(e => new { Type = e.GetType().FullName, Data = (object)e }),
            change.Result
        });
    }
}
