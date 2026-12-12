using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using NUnit.Framework;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class InputBufferTests
    {
        [Test(Description = "W10-01 無操作、2人分の最新方向、差分累積と押下の消費")]
        public void TakesBothPlayersInputsAndConsumesTransientsOnce()
        {
            using var scope = BuildSessionScope();
            var writer = scope.Resolve<IInputSessionWriter>();
            var reader = scope.Resolve<IInputSessionReader>();
            Assert.That(reader, Is.SameAs(writer));

            var idle = Take(reader);
            AssertMove(idle.Pot.Move, 0f, 0f);
            AssertMove(idle.Fire.Move, 0f, 0f);
            Assert.That(idle.Fire.PowerTarget, Is.Null);
            Assert.That(idle.Fire.PowerDelta, Is.Zero);
            Assert.That(idle.Pot.Interact, Is.False);

            writer.SetPotMove(new Vector2F(1f, 0f));
            writer.SetFireMove(new Vector2F(0f, -1f));
            writer.SetPotMove(new Vector2F(0f, 1f));
            writer.SetFireMove(new Vector2F(-1f, 0f));
            writer.AddPowerDelta(0.03f);
            writer.AddPowerDelta(-0.01f);
            writer.PressInteract();
            writer.PressInteract();

            var first = Take(reader);
            AssertMove(first.Pot.Move, 0f, 1f);
            AssertMove(first.Fire.Move, -1f, 0f);
            Assert.That(first.Fire.PowerTarget, Is.Null);
            Assert.That(first.Fire.PowerDelta, Is.EqualTo(0.02f).Within(0.000001f));
            Assert.That(first.Pot.Interact, Is.True);

            var second = Take(reader);
            AssertMove(second.Pot.Move, 0f, 1f);
            AssertMove(second.Fire.Move, -1f, 0f);
            Assert.That(second.Fire.PowerTarget, Is.Null);
            Assert.That(second.Fire.PowerDelta, Is.Zero);
            Assert.That(second.Pot.Interact, Is.False);
        }

        [Test(Description = "W10-02 絶対指定0の保持と指定解除後の新しい差分")]
        public void KeepsZeroTargetUntilCleared()
        {
            using var scope = BuildSessionScope();
            var writer = scope.Resolve<IInputSessionWriter>();
            var reader = scope.Resolve<IInputSessionReader>();

            writer.AddPowerDelta(0.2f);
            writer.SetPowerTarget(0f);
            writer.AddPowerDelta(0.1f);

            var first = Take(reader);
            Assert.That(first.Fire.PowerTarget, Is.EqualTo(0f));
            Assert.That(first.Fire.PowerDelta, Is.Zero);
            var second = Take(reader);
            Assert.That(second.Fire.PowerTarget, Is.EqualTo(0f));
            Assert.That(second.Fire.PowerDelta, Is.Zero);

            writer.SetPowerTarget(null);
            writer.AddPowerDelta(-0.1f);
            var afterRelease = Take(reader);
            Assert.That(afterRelease.Fire.PowerTarget, Is.Null);
            Assert.That(afterRelease.Fire.PowerDelta, Is.EqualTo(-0.1f));
        }

        [Test(Description = "W10-02 同じTickで指定を開始して解除しても古い差分が戻らない")]
        public void DropsDeltasWhenTargetIsSetAndClearedBeforeAnyTake()
        {
            using var scope = BuildSessionScope();
            var writer = scope.Resolve<IInputSessionWriter>();
            var reader = scope.Resolve<IInputSessionReader>();

            writer.AddPowerDelta(0.2f);
            writer.SetPowerTarget(0f);
            writer.AddPowerDelta(0.1f);
            writer.SetPowerTarget(null);
            writer.AddPowerDelta(-0.1f);

            var frame = Take(reader);
            Assert.That(frame.Fire.PowerTarget, Is.Null);
            Assert.That(frame.Fire.PowerDelta, Is.EqualTo(-0.1f));
        }

        [Test(Description = "W10-03 停止中に更新した両方の方向と指定0.7を再開時に取得")]
        public void ResumesWithLatestMovesAndPowerTarget()
        {
            using var scope = BuildSessionScope();
            var writer = scope.Resolve<IInputSessionWriter>();
            var reader = scope.Resolve<IInputSessionReader>();

            writer.SetPotMove(new Vector2F(1f, 0f));
            writer.SetFireMove(new Vector2F(-1f, 0f));
            writer.AddPowerDelta(0.2f);
            writer.PressInteract();
            reader.Suspend();

            writer.SetPotMove(new Vector2F(0f, 1f));
            writer.SetFireMove(new Vector2F(0f, -1f));
            writer.AddPowerDelta(0.3f);
            writer.PressInteract();
            writer.SetPowerTarget(0.7f);
            reader.Resume();

            var frame = Take(reader);
            AssertMove(frame.Pot.Move, 0f, 1f);
            AssertMove(frame.Fire.Move, 0f, -1f);
            Assert.That(frame.Fire.PowerTarget, Is.EqualTo(0.7f));
            Assert.That(frame.Fire.PowerDelta, Is.Zero);
            Assert.That(frame.Pot.Interact, Is.False);
        }

        [Test(Description = "W10-03 絶対指定のない状態で停止前と停止中の差分・押下を破棄し、再開後の入力を受け付ける")]
        public void DropsTransientsAcrossSuspension()
        {
            using var scope = BuildSessionScope();
            var writer = scope.Resolve<IInputSessionWriter>();
            var reader = scope.Resolve<IInputSessionReader>();

            writer.AddPowerDelta(0.2f);
            writer.PressInteract();
            reader.Suspend();
            writer.AddPowerDelta(0.3f);
            writer.PressInteract();
            reader.Resume();

            var resumed = Take(reader);
            Assert.That(resumed.Fire.PowerTarget, Is.Null);
            Assert.That(resumed.Fire.PowerDelta, Is.Zero);
            Assert.That(resumed.Pot.Interact, Is.False);

            writer.AddPowerDelta(-0.1f);
            writer.PressInteract();
            var next = Take(reader);
            Assert.That(next.Fire.PowerDelta, Is.EqualTo(-0.1f));
            Assert.That(next.Pot.Interact, Is.True);
        }

        [Test(Description = "W10-03 停止中のつまみ切断で指定解除を保持し、ホイール差分を破棄")]
        public void KeepsPowerTargetClearedAfterDisconnectWhileSuspended()
        {
            using var scope = BuildSessionScope();
            var writer = scope.Resolve<IInputSessionWriter>();
            var reader = scope.Resolve<IInputSessionReader>();

            writer.SetPowerTarget(0.7f);
            reader.Suspend();
            writer.SetPowerTarget(null);
            writer.AddPowerDelta(0.3f);
            reader.Resume();

            var frame = Take(reader);
            Assert.That(frame.Fire.PowerTarget, Is.Null);
            Assert.That(frame.Fire.PowerDelta, Is.Zero);
        }

        [Test(Description = "W10-04 停止中の取得失敗で最新の入力状態を失わない")]
        public void SuspendedTakeFailsAndRetainsLatestState()
        {
            using var scope = BuildSessionScope();
            var writer = scope.Resolve<IInputSessionWriter>();
            var reader = scope.Resolve<IInputSessionReader>();

            reader.Suspend();
            writer.SetPotMove(new Vector2F(-1f, 0f));
            writer.SetFireMove(new Vector2F(0f, 1f));
            writer.SetPowerTarget(0f);
            Assert.That(reader.TryTake(out _), Is.False);
            Assert.That(reader.TryTake(out _), Is.False);
            reader.Resume();

            var frame = Take(reader);
            AssertMove(frame.Pot.Move, -1f, 0f);
            AssertMove(frame.Fire.Move, 0f, 1f);
            Assert.That(frame.Fire.PowerTarget, Is.EqualTo(0f));
            Assert.That(frame.Fire.PowerDelta, Is.Zero);
            Assert.That(frame.Pot.Interact, Is.False);
        }

        private static IObjectResolver BuildSessionScope()
        {
            // Session の登録入口を呼び、入力の検証には既存の契約を使う。
            var registration = Type.GetType(
                "Hackathon26Win07.Game.Session.GameSession, Hackathon26Win07.Game.Session",
                throwOnError: true);
            var registerSession = registration.GetMethod("RegisterSession", new[] { typeof(IContainerBuilder) });
            Assert.That(registerSession, Is.Not.Null);

            var builder = new ContainerBuilder();
            registerSession.Invoke(null, new object[] { builder });
            return builder.Build();
        }

        private static InputFrame Take(IInputSessionReader reader)
        {
            Assert.That(reader.TryTake(out var frame), Is.True);
            return frame;
        }

        private static void AssertMove(Vector2F move, float x, float y)
        {
            Assert.That(move.X, Is.EqualTo(x));
            Assert.That(move.Y, Is.EqualTo(y));
        }
    }
}
