using System;
using System.Collections;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using NUnit.Framework;
using R3;
using UnityEngine.TestTools;
using VContainer;
using Time = UnityEngine.Time;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class FixedTickDriverPlayModeTests
    {
        [UnityTest]
        public IEnumerator W11_03_ResumesWithLatestStateAndNoCatchUp()
        {
            const double period = 1d / GameRules.TicksPerSecond;
            var input = new RecordingReader { PowerTarget = 0.25f };
            using var scope = BuildScope(input);
            var control = scope.Resolve<IGameControl>();
            var driver = scope.Resolve<FixedTickDriver>();
            var output = scope.Resolve<IGameOutput>();
            Assert.That(control, Is.SameAs(driver));
            var history = new List<GameStatus>();
            using var subscription = output.Status.Subscribe(history.Add);
            Assert.That(history, Is.EqualTo(new[] { GameStatus.Running }));

            // VContainerのPostStartと実際のPlayerLoopで停止操作を処理する。
            control.Request(ControlRequest.Pause);
            for (int i = 0; i < 10 && output.Status.CurrentValue != GameStatus.Paused; i++)
                yield return null;
            Assert.That(input.Suspended, Is.True);
            input.PowerTarget = 0.75f;
            driver.Advance(6 * period);
            yield return null;
            Assert.That(input.Reads, Is.Zero);

            // 再開フレームの経過時間も停止中のもの。次の周期だけを進める。
            control.Request(ControlRequest.Resume);
            driver.Advance(3 * period);
            Assert.That(history, Is.EqualTo(new[] { GameStatus.Running, GameStatus.Paused, GameStatus.Running }));
            Assert.That(input.Suspended, Is.False);
            Assert.That(input.Reads, Is.Zero);
            driver.Advance(period);
            Assert.That(input.Reads, Is.EqualTo(1));
            Assert.That(output.World.CurrentValue.Statistics.PlayedTicks, Is.EqualTo(1));
            Assert.That(output.World.CurrentValue.Fire.Power, Is.EqualTo(0.75f));
        }

        [UnityTest]
        public IEnumerator W11_03_PlayerLoopPublishesFirstTickAfterResume()
        {
            var input = new RecordingReader { PowerTarget = 0.25f };
            using var scope = BuildScope(input);
            var control = scope.Resolve<IGameControl>();
            var output = scope.Resolve<IGameOutput>();
            control.Request(ControlRequest.Pause);
            for (int i = 0; i < 10 && output.Status.CurrentValue != GameStatus.Paused; i++)
                yield return null;
            Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Paused));
            Assert.That(input.Reads, Is.Zero);

            WorldState first = null;
            using var subscription = output.World.Subscribe(state =>
            {
                if (state.Statistics.PlayedTicks == 1) first = state;
            });
            input.PowerTarget = 0.75f;
            control.Request(ControlRequest.Resume);
            double deadline = UnityEngine.Time.realtimeSinceStartupAsDouble + 3;
            while (first == null && UnityEngine.Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;

            Assert.That(first, Is.Not.Null, "再開後の最初の通常更新が届きませんでした。");
            Assert.That(first.Status, Is.EqualTo(GameStatus.Running));
            Assert.That(first.Fire.Power, Is.EqualTo(0.75f));
        }

        [UnityTest]
        public IEnumerator W11_03_DisplayTimeScaleDoesNotControlBusinessTicks()
        {
            var previous = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                yield return null;
                var input = new RecordingReader();
                using var scope = BuildScope(input);
                var control = scope.Resolve<IGameControl>();
                var output = scope.Resolve<IGameOutput>();
                double deadline = Time.realtimeSinceStartupAsDouble + 3;
                while (input.Reads == 0 && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;

                Assert.That(input.Reads, Is.Positive);
                int beforePause = input.Reads;
                control.Request(ControlRequest.Pause);
                yield return null;
                yield return null;
                Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Paused));
                Assert.That(input.Reads, Is.EqualTo(beforePause));

                control.Request(ControlRequest.Resume);
                deadline = Time.realtimeSinceStartupAsDouble + 3;
                while (input.Reads == beforePause && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Running));
                Assert.That(input.Reads, Is.GreaterThan(beforePause));
            }
            finally
            {
                Time.timeScale = previous;
            }
        }

        static IObjectResolver BuildScope(RecordingReader input)
        {
            var builder = new ContainerBuilder();
            var shape = HitShape.Circle(0.5f);
            builder.RegisterInstance(new HitShapeSet(shape, shape, shape, shape, shape, shape));
            builder.RegisterInstance(new LayoutRule(
                new[] { new Vec2(0, 0), new Vec2(16, 0), new Vec2(16, 6), new Vec2(0, 6) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(6, 3), [SpawnIds.Fire] = new Vec2(10, 3) },
                new[] { new Vec2(0, 3), new Vec2(16, 3) }));
            builder.RegisterInstance<IGameRulesProvider>(new FixedRules());
            builder.RegisterInstance<IInputSessionReader>(input);
            builder.RegisterInstance<IGameResultSink>(new UnexpectedResult());
            builder.RegisterTypeII(Guid.NewGuid(), seed: 1);
            return builder.Build();
        }

        sealed class RecordingReader : IInputSessionReader
        {
            public int Reads;
            public bool Suspended;
            public float PowerTarget;

            public bool TryTake(out InputFrame frame)
            {
                Reads++;
                frame = new InputFrame(default, new FireInput(default, PowerTarget, 0f));
                return !Suspended;
            }

            public void Suspend() => Suspended = true;
            public void Resume() => Suspended = false;
        }

        sealed class FixedRules : IGameRulesProvider
        {
            // 低速なフレームでも、実時間3秒の観測中に営業を終わらせない。
            public GameRules GetRules() => new GameRules(10 * GameRules.TicksPerSecond, "none", 16, 6);
        }

        sealed class UnexpectedResult : IGameResultSink
        {
            public void Submit(GameOutcome outcome) => Assert.Fail("停止中の時間で営業が終了しました。");
        }
    }
}
