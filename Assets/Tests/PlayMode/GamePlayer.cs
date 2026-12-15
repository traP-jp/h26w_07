using System;
using System.Linq;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using NUnit.Framework;
using UnityEngine;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    // 本番の Game Scope の入力と Driver だけを使い、営業を1 Tick ずつ進める（W30）。
    // Core・World・事象は書き換えない。虫と氷の位置は営業ごとに変わるので、プレイヤーと同じ操作で鍋と火を運ぶ。
    internal sealed class GamePlayer
    {
        const float Tolerance = 0.06f; // 1 Tick の移動量は0.1

        readonly FixedTickDriver driver;
        readonly IInputSessionWriter writer;
        readonly IGameOutput output;
        readonly LayoutRule layout;
        readonly HitShapeSet shapes;

        internal GamePlayer(IObjectResolver game)
        {
            driver = game.Resolve<FixedTickDriver>();
            writer = game.Resolve<IInputSessionWriter>();
            output = game.Resolve<IGameOutput>();
            layout = game.Resolve<LayoutRule>();
            shapes = game.Resolve<HitShapeSet>();
        }

        internal WorldState World => output.World.CurrentValue;

        internal void Tick()
        {
            long before = World.Statistics.PlayedTicks;
            driver.Advance(1d / GameRules.TicksPerSecond);
            Assert.That(World.Statistics.PlayedTicks, Is.EqualTo(before + 1), "営業が1 Tick だけ進みません。");
        }

        internal void Advance(Func<bool> done, int limit, string message)
        {
            for (int i = 0; i < limit && !done(); i++) Tick();
            Assert.That(done(), Is.True, message);
        }

        internal void MovePot(float x, float z) => Move(() => World.Pot.Position, writer.SetPotMove, x, z, "鍋");

        internal void MoveFire(float x, float z) => Move(() => World.Fire.Position, writer.SetFireMove, x, z, "火");

        internal void SetPower(float power) => writer.SetPowerTarget(power);

        internal void PickUp()
        {
            Advance(() => World.Order.Arrived, 120, "注文が届きません。");
            var port = layout.Ports[World.Order.PickupPortIndex];
            MovePot(port.X, port.Z);
            writer.PressInteract();
            Advance(() => World.Pot.HasOrder, 3, "料理を受け取れません。");
        }

        internal void Deliver()
        {
            int Served() => World.Statistics.SuccessCount + World.Statistics.FailureCount;
            int before = Served();
            var port = layout.Ports[World.Order.DeliveryPortIndex];
            MovePot(port.X, port.Z);
            writer.PressInteract();
            Advance(() => Served() == before + 1, 3, "料理を納品できません。");
        }

        internal void RunUntilRemaining(long ticks) => Advance(() => World.RemainingTicks <= ticks,
            (int)Math.Max(0, World.RemainingTicks - ticks), $"営業の残りが {ticks} Tick になりません。");

        internal HazardState? Find(string kind)
        {
            foreach (var hazard in World.Hazards)
                if (hazard.Kind == kind) return hazard;
            return null;
        }

        internal bool FireTouches(HazardState bug) =>
            HitShape.Overlaps(shapes.Fire, World.Fire.Position, shapes.Bug, bug.Position);

        // 出たばかりの虫が鍋や火に重なって消えることがある。虫がいなければ、止まって次の出現を待つ
        internal void ChaseBugs(Func<bool> done, int limit, string message)
        {
            for (int i = 0; i < limit && !done(); i++)
            {
                var direction = default(Vector2F);
                if (Find(HazardKinds.Bug) is HazardState bug)
                {
                    var target = Reachable(bug.Position.X, bug.Position.Z);
                    float dx = target.X - World.Fire.Position.X;
                    float dz = target.Z - World.Fire.Position.Z;
                    if (Mathf.Abs(dx) > Tolerance) direction = new Vector2F(Mathf.Sign(dx), 0);
                    else if (Mathf.Abs(dz) > Tolerance) direction = new Vector2F(0, Mathf.Sign(dz));
                }
                writer.SetFireMove(direction);
                Tick();
            }
            writer.SetFireMove(default);
            Assert.That(done(), Is.True, message);
        }

        void Move(Func<Vec2> position, Action<Vector2F> set, float x, float z, string name)
        {
            var target = Reachable(x, z);
            Axis(() => target.X - position().X, sign => new Vector2F(sign, 0));
            Axis(() => target.Z - position().Z, sign => new Vector2F(0, sign));
            set(default);

            void Axis(Func<float> rest, Func<float, Vector2F> direction)
            {
                set(direction(Mathf.Sign(rest())));
                Advance(() => Mathf.Abs(rest()) <= Tolerance, 300, $"{name}が ({target.X}, {target.Z}) に届きません。");
            }
        }

        // 口や調理台の端は移動可能範囲の外にある。範囲は #76 で調整するので、値は配置から取る
        Vec2 Reachable(float x, float z)
        {
            var area = layout.MovableArea;
            return new Vec2(Mathf.Clamp(x, area.Min(v => v.X), area.Max(v => v.X)),
                Mathf.Clamp(z, area.Min(v => v.Z), area.Max(v => v.Z)));
        }
    }
}
