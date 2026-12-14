using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.Session;
using NUnit.Framework;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class InputBufferTests
    {
        private IObjectResolver _scope;
        private IInputSessionWriter _writer;
        private IInputSessionReader _reader;

        [SetUp]
        public void SetUp()
        {
            var builder = new ContainerBuilder();
            builder.RegisterSession();
            _scope = builder.Build();
            _writer = _scope.Resolve<IInputSessionWriter>();
            _reader = _scope.Resolve<IInputSessionReader>();
        }

        [TearDown]
        public void TearDown() => _scope.Dispose();

        [Test(Description = "W10-01 営業ごとに入力状態が独立する")]
        public void SeparatesInputByScope()
        {
            _writer.PressInteract();
            _writer.SetPowerTarget(1f);

            using var other = _scope.CreateScope();
            var reader = other.Resolve<IInputSessionReader>();
            Assert.That(reader, Is.SameAs(other.Resolve<IInputSessionWriter>()));
            Assert.That(reader, Is.Not.SameAs(_reader));
            Assert.That(reader.TryTake(out var idle), Is.True);
            Assert.That(idle.Pot.Interact, Is.False);
            Assert.That(idle.Fire.PowerTarget, Is.Null);

            var pending = Take();
            Assert.That(pending.Pot.Interact, Is.True);
            Assert.That(pending.Fire.PowerTarget, Is.EqualTo(1f));
        }

        [Test(Description = "W10-01 無操作、2人分の最新方向、差分累積と押下の消費")]
        public void TakesBothPlayersInputsAndConsumesTransientsOnce()
        {
            Assert.That(_reader, Is.SameAs(_writer));

            var idle = Take();
            AssertMove(idle.Pot.Move, 0f, 0f);
            AssertMove(idle.Fire.Move, 0f, 0f);
            Assert.That(idle.Fire.PowerTarget, Is.Null);
            Assert.That(idle.Fire.PowerDelta, Is.Zero);
            Assert.That(idle.Pot.Interact, Is.False);

            _writer.SetPotMove(new Vector2F(1f, 0f));
            _writer.SetFireMove(new Vector2F(0f, -1f));
            _writer.AddPowerDelta(0.03f);
            _writer.PressInteract();
            _writer.SetPotMove(new Vector2F(0f, 1f));
            _writer.SetFireMove(new Vector2F(-1f, 0f));
            _writer.AddPowerDelta(-0.01f);
            _writer.PressInteract();

            var first = Take();
            AssertMove(first.Pot.Move, 0f, 1f);
            AssertMove(first.Fire.Move, -1f, 0f);
            Assert.That(first.Fire.PowerTarget, Is.Null);
            Assert.That(first.Fire.PowerDelta, Is.EqualTo(0.02f).Within(0.000001f));
            Assert.That(first.Pot.Interact, Is.True);

            var second = Take();
            AssertMove(second.Pot.Move, 0f, 1f);
            AssertMove(second.Fire.Move, -1f, 0f);
            Assert.That(second.Fire.PowerTarget, Is.Null);
            Assert.That(second.Fire.PowerDelta, Is.Zero);
            Assert.That(second.Pot.Interact, Is.False);
        }

        [Test(Description = "W10-01 火力の差分を切り詰めず、方向変更・不正値の拒否で未消費入力を失わない")]
        public void PreservesUnclampedDeltaAndEdgeUntilTake()
        {
            _writer.PressInteract();
            _writer.AddPowerDelta(2f);
            _writer.AddPowerDelta(-0.5f);
            _writer.SetPotMove(new Vector2F(1f, 0f));
            _writer.SetFireMove(new Vector2F(0f, 1f));

            Assert.Throws<ArgumentOutOfRangeException>(() => _writer.SetPowerTarget(-0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => _writer.AddPowerDelta(float.NaN));
            var frame = Take();
            Assert.That(frame.Pot.Interact, Is.True);
            Assert.That(frame.Fire.PowerDelta, Is.EqualTo(1.5f));
        }

        [Test(Description = "W10-02 絶対指定0の保持と指定解除後の新しい差分")]
        public void KeepsZeroTargetUntilCleared()
        {
            _writer.AddPowerDelta(0.2f);
            _writer.SetPowerTarget(0f);
            _writer.AddPowerDelta(0.1f);

            var first = Take();
            Assert.That(first.Fire.PowerTarget, Is.EqualTo(0f));
            Assert.That(first.Fire.PowerDelta, Is.Zero);
            var second = Take();
            Assert.That(second.Fire.PowerTarget, Is.EqualTo(0f));
            Assert.That(second.Fire.PowerDelta, Is.Zero);

            _writer.SetPowerTarget(null);
            _writer.AddPowerDelta(-0.1f);
            var afterRelease = Take();
            Assert.That(afterRelease.Fire.PowerTarget, Is.Null);
            Assert.That(afterRelease.Fire.PowerDelta, Is.EqualTo(-0.1f));
        }

        [Test(Description = "W10-02 同じTickで指定を開始して解除しても古い差分が戻らない")]
        public void DropsDeltasWhenTargetIsSetAndClearedBeforeAnyTake()
        {
            _writer.AddPowerDelta(0.2f);
            _writer.SetPowerTarget(0f);
            _writer.AddPowerDelta(0.1f);
            _writer.SetPowerTarget(null);
            _writer.AddPowerDelta(-0.1f);

            var frame = Take();
            Assert.That(frame.Fire.PowerTarget, Is.Null);
            Assert.That(frame.Fire.PowerDelta, Is.EqualTo(-0.1f));
        }

        [Test(Description = "W10-03 停止中に更新した両方の方向と指定0.7を再開時に取得")]
        public void ResumesWithLatestMovesAndPowerTarget()
        {
            _writer.SetPotMove(new Vector2F(1f, 0f));
            _writer.SetFireMove(new Vector2F(-1f, 0f));
            _writer.AddPowerDelta(0.2f);
            _writer.PressInteract();
            _reader.Suspend();

            _writer.SetPotMove(new Vector2F(0f, 1f));
            _writer.SetFireMove(new Vector2F(0f, -1f));
            _writer.AddPowerDelta(0.3f);
            _writer.PressInteract();
            _writer.SetPowerTarget(0.7f);
            _reader.Resume();

            var frame = Take();
            AssertMove(frame.Pot.Move, 0f, 1f);
            AssertMove(frame.Fire.Move, 0f, -1f);
            Assert.That(frame.Fire.PowerTarget, Is.EqualTo(0.7f));
            Assert.That(frame.Fire.PowerDelta, Is.Zero);
            Assert.That(frame.Pot.Interact, Is.False);
        }

        [Test(Description = "W10-03 絶対指定のない状態で停止前と停止中の差分・押下を破棄し、再開後の入力を受け付ける")]
        public void DropsTransientsAcrossSuspension()
        {
            _writer.AddPowerDelta(0.2f);
            _writer.PressInteract();
            _reader.Suspend();
            _writer.AddPowerDelta(0.3f);
            _writer.PressInteract();
            _reader.Resume();

            var resumed = Take();
            Assert.That(resumed.Fire.PowerTarget, Is.Null);
            Assert.That(resumed.Fire.PowerDelta, Is.Zero);
            Assert.That(resumed.Pot.Interact, Is.False);

            _writer.AddPowerDelta(-0.1f);
            _writer.PressInteract();
            var next = Take();
            Assert.That(next.Fire.PowerDelta, Is.EqualTo(-0.1f));
            Assert.That(next.Pot.Interact, Is.True);
        }

        [Test(Description = "W10-03 停止中のつまみ切断で指定解除を保持し、ホイール差分を破棄")]
        public void KeepsPowerTargetClearedAfterDisconnectWhileSuspended()
        {
            _writer.SetPowerTarget(0.7f);
            _reader.Suspend();
            _writer.SetPowerTarget(null);
            _writer.AddPowerDelta(0.3f);
            _reader.Resume();

            var frame = Take();
            Assert.That(frame.Fire.PowerTarget, Is.Null);
            Assert.That(frame.Fire.PowerDelta, Is.Zero);
        }

        [Test(Description = "W10-04 停止中の取得失敗で最新の入力状態を失わない")]
        public void SuspendedTakeFailsAndRetainsLatestState()
        {
            _reader.Suspend();
            _writer.SetPotMove(new Vector2F(-1f, 0f));
            _writer.SetFireMove(new Vector2F(0f, 1f));
            _writer.SetPowerTarget(0f);
            Assert.That(_reader.TryTake(out _), Is.False);
            Assert.That(_reader.TryTake(out _), Is.False);
            _reader.Resume();

            var frame = Take();
            AssertMove(frame.Pot.Move, -1f, 0f);
            AssertMove(frame.Fire.Move, 0f, 1f);
            Assert.That(frame.Fire.PowerTarget, Is.EqualTo(0f));
            Assert.That(frame.Fire.PowerDelta, Is.Zero);
            Assert.That(frame.Pot.Interact, Is.False);
        }

        private InputFrame Take()
        {
            Assert.That(_reader.TryTake(out var frame), Is.True);
            return frame;
        }

        private static void AssertMove(Vector2F move, float x, float y)
        {
            Assert.That(move.X, Is.EqualTo(x));
            Assert.That(move.Y, Is.EqualTo(y));
        }
    }
}
