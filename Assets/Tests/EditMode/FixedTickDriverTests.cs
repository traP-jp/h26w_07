using System;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using NUnit.Framework;
using R3;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class FixedTickDriverTests
    {
        const double Period = 1d / GameRules.TicksPerSecond;
        RecordingReader input;
        RecordingSink sink;
        GameOutput output;
        FixedTickDriver driver;

        [SetUp]
        public void SetUp()
        {
            var simulation = GameOutputTests.CreateSimulation(3);
            input = new RecordingReader();
            sink = new RecordingSink();
            output = new GameOutput(simulation.Current, Guid.NewGuid(), sink);
            driver = new FixedTickDriver(simulation, input, output);
        }

        [TearDown]
        public void TearDown()
        {
            driver.Dispose();
            output.Dispose();
        }

        [Test]
        public void W11_01_OnlySuccessfulReadsAdvanceTheClockAfterStartup()
        {
            driver.Advance(Period);
            Assert.That(input.Reads, Is.Zero);
            var ticks = new List<long>();
            using var subscription = output.World.Subscribe(state => ticks.Add(state.Statistics.PlayedTicks));
            Assert.That(ticks, Is.EqualTo(new long[] { 0 }));
            driver.PostStart();
            input.Available = false;
            driver.Advance(Period);
            Assert.That(input.Reads, Is.EqualTo(1));
            Assert.That(ticks, Is.EqualTo(new long[] { 0 }));
            input.Available = true;
            driver.Advance(Period / 2);
            Assert.That(input.Reads, Is.EqualTo(1));
            driver.Advance(Period / 2);
            Assert.That(ticks, Is.EqualTo(new long[] { 0, 1 }));
            for (int i = 0; i < 10; i++) input.PressInteract();
            driver.Advance(0);
            Assert.That(input.Reads, Is.EqualTo(2));
            Assert.That(ticks, Is.EqualTo(new long[] { 0, 1 }));
        }

        [TestCase(0.049f, 2)]
        [TestCase(0.050f, 3)]
        [TestCase(0.075f, 3)]
        public void W11_03_OnlyCarriesTheFractionWithinTheFrameLimit(float seconds, int expectedReads)
        {
            // 60Hz で上限は3周期。入力未到着にして、営業終了による取得停止を避ける。
            const float limit = 0.05f;
            input.Available = false;
            driver.PostStart();
            driver.AdvanceFrame(seconds, limit);
            Assert.That(input.Reads, Is.EqualTo(expectedReads));

            // 上限直前の端数は残す。超過した1.5周期は次のフレームに回さない。
            driver.AdvanceFrame((float)(0.75 * Period), limit);
            Assert.That(input.Reads, Is.EqualTo(3));
            driver.AdvanceFrame((float)(0.25 * Period), limit);
            Assert.That(input.Reads, Is.EqualTo(expectedReads + 1));
        }

        [TestCase(double.MaxValue)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NaN)]
        [TestCase(-1d)]
        public void W11_01_RejectsInvalidFrameTimeBeforeReadingInput(double seconds)
        {
            driver.PostStart();
            input.Available = false;
            Assert.Throws<ArgumentOutOfRangeException>(() => driver.Advance(seconds));
            Assert.That(input.Reads, Is.Zero);
            driver.Advance(Period);
            Assert.That(input.Reads, Is.EqualTo(1));
        }

        [Test]
        public void W11_02_PrioritizesPreTickPauseAndPublishesControlsInOrderWithoutElapsedTime()
        {
            var statuses = new List<GameStatus>();
            using var subscription = output.Status.Subscribe(status => statuses.Add(status));
            driver.PostStart();
            driver.Request(ControlRequest.Pause);
            driver.Advance(Period);
            Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Paused));
            Assert.That(input.Suspended, Is.True);
            driver.Request(ControlRequest.Resume);
            driver.Request(ControlRequest.Pause);
            driver.Advance(0);
            Assert.That(statuses, Is.EqualTo(new[] {
                GameStatus.Running, GameStatus.Paused, GameStatus.Running, GameStatus.Paused }));
            Assert.That(input.Reads, Is.Zero);
            Assert.That(output.World.CurrentValue.Statistics.PlayedTicks, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void W33_05_OnlyResumeAfterClosingSettingsSurvivesPublication(bool resumeAfterClose)
        {
            driver.PostStart();
            using var subscription = output.Status.Subscribe(status =>
            {
                if (status != GameStatus.Paused) return;
                driver.SetResumeBlocked(true);
                driver.Request(ControlRequest.Resume);
                driver.SetResumeBlocked(false);
                if (resumeAfterClose) driver.Request(ControlRequest.Resume);
            });

            driver.Request(ControlRequest.Pause);
            driver.Request(ControlRequest.Resume);
            driver.Advance(Period);
            Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Paused));
            Assert.That(input.Suspended, Is.True);
            driver.Advance(Period);
            Assert.That(output.Status.CurrentValue, Is.EqualTo(resumeAfterClose ? GameStatus.Running : GameStatus.Paused));
            Assert.That(input.Suspended, Is.EqualTo(!resumeAfterClose));
            Assert.That(input.Reads, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void W11_02_PauseDuringReadOrPublicationFinishesExactlyOneTick(bool duringRead)
        {
            driver.PostStart();
            if (duringRead) input.OnRead = () => driver.Request(ControlRequest.Pause);
            var history = new List<GameStatus>();
            using var subscription = output.World.Subscribe(state =>
            {
                history.Add(state.Status);
                if (state.Status != GameStatus.Running || state.Statistics.PlayedTicks == 0) return;
                if (!duringRead) driver.Request(ControlRequest.Pause);
                driver.Advance(Period); // 配信中に次の状態遷移を割り込ませない。
            });
            driver.Advance(3 * Period);
            Assert.That(history, Is.EqualTo(new[] { GameStatus.Running, GameStatus.Running, GameStatus.Paused }));
            Assert.That(input.Reads, Is.EqualTo(1));
            Assert.That(output.World.CurrentValue.Statistics.PlayedTicks, Is.EqualTo(1));
            Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Paused));
            Assert.That(input.Suspended, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void W11_02_RedundantResumeDoesNotDeferRemainingTicks(bool duringRead)
        {
            driver.PostStart();
            if (duringRead)
            {
                input.OnRead = () =>
                {
                    if (input.Reads == 1) driver.Request(ControlRequest.Resume);
                };
            }
            else driver.Request(ControlRequest.Resume);

            driver.Advance(3 * Period);
            Assert.That(input.Reads, Is.EqualTo(3));
            Assert.That(sink.Count, Is.EqualTo(1));
            driver.Advance(0);
            Assert.That(input.Reads, Is.EqualTo(3));
            Assert.That(sink.Count, Is.EqualTo(1));
        }

        [Test]
        public void W11_04_StopsBeforeSubmittingTheFinalResult()
        {
            bool stoppedAtSubmit = false;
            sink.OnSubmit = () =>
            {
                stoppedAtSubmit = input.Suspended && output.Status.CurrentValue == GameStatus.Finished;
                driver.Request(ControlRequest.Resume);
            };
            driver.PostStart();
            driver.Advance(5 * Period);
            Assert.That(stoppedAtSubmit, Is.True);
            driver.Request(ControlRequest.Resume);
            driver.Advance(Period);
            driver.Advance(Period);
            Assert.That(input.Reads, Is.EqualTo(3));
            Assert.That(input.Suspended, Is.True);
            Assert.That(output.World.CurrentValue.Statistics.PlayedTicks, Is.EqualTo(3));
            Assert.That(sink.Count, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void W11_04_ExitAndDisposalStopInputAndDropQueuedControls(bool dispose)
        {
            driver.PostStart();
            driver.Advance(Period);
            driver.Request(ControlRequest.Pause);
            if (dispose) driver.Dispose();
            else driver.Exit();
            driver.Request(ControlRequest.Resume);
            driver.Advance(4 * Period);
            Assert.That(input.Suspended, Is.True);
            Assert.That(input.Reads, Is.EqualTo(1));
            Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Running));
            Assert.That(sink.Count, Is.Zero);
        }

        sealed class RecordingReader : IInputSessionReader
        {
            public bool Available = true;
            public int Reads;
            public bool Suspended;
            public Action OnRead;
            bool pressed;

            public void PressInteract() => pressed = true;

            public bool TryTake(out InputFrame frame)
            {
                Reads++;
                OnRead?.Invoke();
                frame = new InputFrame(new PotInput(default, pressed), default);
                if (Available) pressed = false;
                return Available;
            }

            public void Suspend() => Suspended = true;
            public void Resume() => Suspended = false;
        }

        sealed class RecordingSink : IGameResultSink
        {
            public int Count;
            public Action OnSubmit;

            public void Submit(GameOutcome outcome)
            {
                Count++;
                OnSubmit?.Invoke();
            }
        }
    }
}
