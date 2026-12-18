using System;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeI;
using NUnit.Framework;
using R3;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class GameInputHandlerTests
    {
        [Test(Description = "W08-01")]
        public void DirectionsAndInteractReachOnlyTheirOwnInputs()
        {
            using var game = new RecordingGame();
            var right = new Vector2F(1, 0);
            var back = new Vector2F(0, 1);

            game.Handler.OnPotMove(right);
            game.Handler.OnFireMove(back);
            game.Handler.OnInteract();

            Assert.That(game.PotMoves, Is.EqualTo(new[] { right }));
            Assert.That(game.FireMoves, Is.EqualTo(new[] { back }));
            Assert.That(game.Interactions, Is.EqualTo(1));
            Assert.That(game.WriteCount, Is.EqualTo(3));
            Assert.That(game.Requests, Is.Empty);
        }

        [Test(Description = "W08-02")]
        public void ZeroKnobPositionSuppressesWheelUntilDisconnectWithoutReplayingDeltas()
        {
            using var game = new RecordingGame();
            game.Sensitivity.Value = 2f;
            game.Handler.OnWheel(0.05f);
            Assert.That(game.Deltas, Is.EqualTo(new[] { 0.10f }));
            Assert.That(game.Targets, Is.Empty);

            game.Handler.OnKnobPosition(0f);
            game.Handler.OnWheel(0.05f);
            Assert.That(game.Targets, Is.EqualTo(new float?[] { 0f }));
            Assert.That(game.Deltas, Has.Count.EqualTo(1));

            game.Handler.OnKnobPosition(null);
            Assert.That(game.Targets, Is.EqualTo(new float?[] { 0f, null }));
            Assert.That(game.Deltas, Has.Count.EqualTo(1));
            game.Handler.OnWheel(-0.05f);
            Assert.That(game.Deltas, Is.EqualTo(new[] { 0.10f, -0.10f }));
            Assert.That(game.Requests, Is.Empty);
        }

        [Test(Description = "W08-02")]
        public void RejectedKnobPositionKeepsPreviousInputSource()
        {
            using var game = new RecordingGame();
            Assert.Throws<ArgumentOutOfRangeException>(() => game.Handler.OnKnobPosition(float.NaN));
            game.Handler.OnWheel(0.05f);
            Assert.That(game.Deltas, Is.EqualTo(new[] { 0.05f }));

            game.Handler.OnKnobPosition(0.5f);
            Assert.Throws<ArgumentOutOfRangeException>(() => game.Handler.OnKnobPosition(1.1f));
            game.Handler.OnWheel(-0.05f);
            Assert.That(game.Deltas, Has.Count.EqualTo(1));
            Assert.That(game.Targets, Is.EqualTo(new float?[] { 0.5f }));
        }

        [Test(Description = "W08-02")]
        public void WheelUsesLatestSensitivityWithoutClampingIndividualDeltas()
        {
            using var game = new RecordingGame();
            game.Handler.OnWheel(0.05f);
            game.Sensitivity.Value = 2f;
            game.Handler.OnWheel(0.05f);
            game.Handler.OnWheel(0.75f);
            game.Handler.OnWheel(-0.75f);
            Assert.That(game.Deltas, Is.EqualTo(new[] { 0.05f, 0.10f, 1.5f, -1.5f }));
        }

        [Test(Description = "W08-01 / W08-02")]
        public void PausedMovementAndReconnectedKnobStillReportCurrentState()
        {
            using var game = new RecordingGame();
            game.Sensitivity.Value = 2f;
            game.Handler.OnKnobPosition(1f);
            game.State.Value = GameStatus.Paused;
            game.Handler.OnPotMove(default);
            game.Handler.OnFireMove(new Vector2F(-1, 0));
            game.Handler.OnKnobPosition(null);
            game.Handler.OnKnobPosition(0.30f);
            game.State.Value = GameStatus.Running;
            game.Handler.OnWheel(0.05f);

            Assert.That(game.PotMoves, Is.EqualTo(new[] { default(Vector2F) }));
            Assert.That(game.FireMoves, Is.EqualTo(new[] { new Vector2F(-1, 0) }));
            Assert.That(game.Targets, Is.EqualTo(new float?[] { 1f, null, 0.30f }));
            Assert.That(game.Deltas, Is.Empty);
            Assert.That(game.Requests, Is.Empty);
        }

        [Test(Description = "W08-03")]
        public void TogglePauseUsesPublishedStatusAndNeverWritesNormalInput()
        {
            using var game = new RecordingGame();
            game.Handler.OnTogglePause();
            Assert.That(game.Requests, Is.EqualTo(new[] { ControlRequest.Pause }));
            Assert.That(game.WriteCount, Is.Zero);

            game.State.Value = GameStatus.Paused;
            game.Handler.OnTogglePause();
            Assert.That(game.Requests, Is.EqualTo(new[] { ControlRequest.Pause, ControlRequest.Resume }));
            game.State.Value = GameStatus.Finished;
            game.Handler.OnTogglePause();
            Assert.That(game.Requests, Has.Count.EqualTo(2));
            Assert.That(game.WriteCount, Is.Zero);
        }

        [Test]
        public void FinishedIgnoresMovementInteractKnobAndWheel()
        {
            using var game = new RecordingGame();
            game.State.Value = GameStatus.Finished;
            game.Handler.OnPotMove(new Vector2F(1, 0));
            game.Handler.OnFireMove(new Vector2F(0, -1));
            game.Handler.OnInteract();
            game.Handler.OnWheel(0.25f);
            game.Handler.OnKnobPosition(0.8f);
            game.Handler.OnKnobPosition(null);
            Assert.That(game.WriteCount, Is.Zero);
        }

        internal sealed class RecordingGame : IInputSessionWriter, ISettingsReader, IGameStatusReader, IGameControl, ISettingsScreen, IDisposable
        {
            public readonly ReactiveProperty<float> Sensitivity = new(1f);
            public readonly ReactiveProperty<GameStatus> State = new(GameStatus.Running);
            public readonly List<Vector2F> PotMoves = new();
            public readonly List<Vector2F> FireMoves = new();
            public readonly List<float?> Targets = new();
            public readonly List<float> Deltas = new();
            public readonly List<ControlRequest> Requests = new();
            public int Interactions { get; private set; }
            public int WriteCount => PotMoves.Count + FireMoves.Count + Targets.Count + Deltas.Count + Interactions;

            public IGameInputHandler Handler { get; }
            public ReadOnlyReactiveProperty<float> WheelSensitivity => Sensitivity;
            public ReadOnlyReactiveProperty<float> BgmVolume => throw new NotSupportedException();
            public ReadOnlyReactiveProperty<float> SeVolume => throw new NotSupportedException();
            public ReadOnlyReactiveProperty<GameStatus> Status => State;

            readonly ReactiveProperty<bool> open = new ReactiveProperty<bool>(false);
            public ReadOnlyReactiveProperty<bool> IsOpen => open;
            public void Open() => open.Value = true;

            public RecordingGame()
            {
                Handler = new GameInputHandler(new GameInputUseCase(this, this), this, this, this);
            }

            public void SetPotMove(Vector2F move) => PotMoves.Add(move);
            public void SetFireMove(Vector2F move) => FireMoves.Add(move);
            public void PressInteract() => Interactions++;
            // Session と同じ公開型で範囲外の絶対指定を拒否する。
            public void SetPowerTarget(float? target) => Targets.Add(new FireInput(default, target, 0f).PowerTarget);
            public void AddPowerDelta(float delta) => Deltas.Add(delta);
            public void Request(ControlRequest request) => Requests.Add(request);
            public void Exit() => throw new NotSupportedException();

            public void Dispose()
            {
                open.Dispose();
                Sensitivity.Dispose();
                State.Dispose();
            }
        }
    }
}
