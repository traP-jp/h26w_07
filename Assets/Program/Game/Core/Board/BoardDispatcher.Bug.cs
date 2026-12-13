using System;
using Hackathon26Win07.Game.Core.Random;

namespace Hackathon26Win07.Game.Core.Board
{
    internal readonly struct BugContact
    {
        public BugState Bug { get; }
        public bool TouchesPot { get; }
        public bool TouchesFire { get; }

        public BugContact(BugState bug, bool touchesPot, bool touchesFire)
        {
            Bug = bug;
            TouchesPot = touchesPot;
            TouchesFire = touchesFire;
        }
    }

    internal static partial class BoardDispatcher
    {
        public static (BugContact? Contact, RandomState Next) UpdateBug(BugState bug, long tick,
            BoardResult board, HitShapeSet shapes, GameRules rules, RandomState random)
        {
            if (bug.ExitTick <= tick) return (null, random);
            if (bug.ExitTick - tick == rules.Bug.LifetimeTicks)
                return (CheckBug(bug, board, shapes), random);

            var draw = random.Draw();
            var moved = AdvanceBug(bug, tick, board, shapes, (float)(draw.Sample * 2 * Math.PI),
                rules.Bug.SpeedPerTick, rules.Difficulty.BugTracking, rules);
            return (moved, draw.Next);
        }

        public static BugContact? AdvanceBug(BugState bug, long tick, BoardResult board, HitShapeSet shapes,
            float headingRadians, float speedPerTick, float tracking, GameRules rules)
        {
            var next = HazardMotion.MoveBug(bug, tick, board.PotPosition, headingRadians, speedPerTick, tracking, rules);
            return next.HasValue ? CheckBug(next.Value, board, shapes) : null;
        }

        // 出現直後の個体も移動後の個体も同じ形状で判定する。
        public static BugContact CheckBug(BugState bug, BoardResult board, HitShapeSet shapes) =>
            new BugContact(bug,
                Geometry.Overlaps(bug.Position, shapes.Bug, board.PotPosition, shapes.Pot),
                Geometry.Overlaps(bug.Position, shapes.Bug, board.FirePosition, shapes.Fire));
    }
}
