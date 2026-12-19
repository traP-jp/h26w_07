namespace Hackathon26Win07.Game.Core.Board
{
    internal readonly struct FallResult
    {
        public FallingWarning? Pending { get; }
        public bool HitPot { get; }
        public bool HitFire { get; }

        public FallResult(FallingWarning? pending, bool hitPot, bool hitFire)
        {
            Pending = pending;
            HitPot = hitPot;
            HitFire = hitFire;
        }
    }

    internal static partial class BoardDispatcher
    {
        // 予告中は命中を調べず、落下時の移動後の位置で一度だけ調べる。外れた場合も予約を消す。
        public static FallResult AdvanceFall(FallingWarning warning, long tick, Vec2 pot, Vec2 fire,
            HitShapeSet shapes)
        {
            if (!HazardMotion.HasLanded(warning, tick))
                return new FallResult(warning, false, false);

            var shape = warning.Kind == FallingKind.Ice ? shapes.Ice : shapes.Oil;
            bool hitPot = warning.Kind == FallingKind.Ice &&
                Geometry.Overlaps(warning.Position, shape, pot, shapes.Pot);
            bool hitFire = Geometry.Overlaps(warning.Position, shape, fire, shapes.Fire);
            return new FallResult(null, hitPot, hitFire);
        }
    }
}
