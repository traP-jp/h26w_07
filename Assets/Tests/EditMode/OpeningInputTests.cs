using System;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.Session;
using Hackathon26Win07.Game.TypeII;
using NUnit.Framework;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    // W56：開店前の入力の扱い（仕様書 12.3）を、実物の Session と Driver と Core で確かめる。
    [Category("W56")]
    public sealed class OpeningInputTests
    {
        const double Period = 1d / GameRules.TicksPerSecond;
        const int Opening = 3;

        IObjectResolver _scope;
        IInputSessionWriter _writer;
        GameOutput _output;
        FixedTickDriver _driver;

        // 口の判定が広く、最初の注文は開店前から届いているので、押下が残っていれば開店した次の Tick で受け取ってしまう
        [SetUp]
        public void SetUp()
        {
            var dish = new DishRule("rice", 100, 60, new[] { new StepRule("fry", 10, 20, 220) });
            var rules = new GameRules(60, "none", 10, 10, 1, 1, 20, 220, 5, new[] { dish },
                new[] { new FlameStageRule(0, false), new FlameStageRule(0.75f, true) }, 60, 1, 2, 0.25m, 2,
                new BugRule(60, 10, 0.1f), openingTicks: Opening);
            var small = HitShape.Circle(0.25f);
            var simulation = new GameSimulation(rules,
                new HitShapeSet(small, small, small, small, small, HitShape.Circle(12)),
                new LayoutRule(new[] { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10), new Vec2(0, 10) },
                    new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(5, 5), [SpawnIds.Fire] = new Vec2(6, 5) },
                    new[] { new Vec2(0, 5), new Vec2(10, 5) }), 1);

            var builder = new ContainerBuilder();
            builder.RegisterSession();
            _scope = builder.Build();
            _writer = _scope.Resolve<IInputSessionWriter>();
            _output = new GameOutput(simulation.Current, Guid.NewGuid(), new NoSink());
            _driver = new FixedTickDriver(simulation, _scope.Resolve<IInputSessionReader>(), _output);
            _driver.PostStart();
        }

        [TearDown]
        public void TearDown()
        {
            _driver.Dispose();
            _output.Dispose();
            _scope.Dispose();
        }

        sealed class NoSink : IGameResultSink
        {
            public void Submit(GameOutcome outcome) { }
        }

        WorldState World => _output.World.CurrentValue;

        void PlayOpening(Action<int> input)
        {
            for (int i = 0; i < Opening; i++)
            {
                input(i);
                _driver.Advance(Period);
                Assert.That(World.OpeningTicks, Is.EqualTo(Opening - 1 - i));
                Assert.That(World.Statistics.PlayedTicks, Is.Zero);
                Assert.That(World.Pot.Position, Is.EqualTo(new Vec2(5, 5)));
                Assert.That(World.Fire.Position, Is.EqualTo(new Vec2(6, 5)));
                Assert.That(World.Fire.Power, Is.Zero);
                Assert.That(World.Order.Arrived, Is.True);
                Assert.That(World.Pot.HasOrder, Is.False);
            }
        }

        [Test, Description("W56-02")]
        public void HeldMoveAndLatestKnobApplyOnTheFirstBusinessTickButPressesDuringOpeningDoNot()
        {
            PlayOpening(i =>
            {
                _writer.PressInteract();
                _writer.SetPotMove(new Vector2F(1, 0));
                _writer.SetFireMove(new Vector2F(0, 1));
                _writer.SetPowerTarget(i == 0 ? 0.3f : 0.7f);
            });

            _driver.Advance(Period);
            Assert.That(World.Statistics.PlayedTicks, Is.EqualTo(1));
            Assert.That(World.Order.Arrived, Is.True);
            Assert.That(World.Pot.Position, Is.EqualTo(new Vec2(6, 5)), "押しっぱなしの移動");
            Assert.That(World.Fire.Position, Is.EqualTo(new Vec2(6, 6)), "押しっぱなしの移動");
            Assert.That(World.Fire.Power, Is.EqualTo(0.7f), "つまみの最新の位置");
            Assert.That(World.Pot.HasOrder, Is.False, "開店前に押した受け取り");

            _writer.PressInteract();
            _driver.Advance(Period);
            Assert.That(World.Pot.HasOrder, Is.True, "開店してから押した受け取りは効く");
        }

        [Test, Description("W56-02")]
        public void WheelTurnsDuringOpeningAreDiscarded()
        {
            PlayOpening(_ => _writer.AddPowerDelta(0.2f));
            _driver.Advance(Period);
            Assert.That(World.Fire.Power, Is.Zero);
            _writer.AddPowerDelta(0.2f);
            _driver.Advance(Period);
            Assert.That(World.Fire.Power, Is.EqualTo(0.2f).Within(0.0001f));
        }
    }
}
