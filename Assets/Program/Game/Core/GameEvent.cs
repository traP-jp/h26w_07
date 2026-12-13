namespace Hackathon26Win07.Game.Core
{
    public abstract class GameEvent
    {
        public long Tick { get; }

        // 発生済みの事実を表す不変の派生型だけを Core 内で定義する。
        private protected GameEvent(long tick)
        {
            Tick = tick;
        }
    }

    public sealed class DeliverySucceeded : GameEvent
    {
        public int Score { get; }
        public float Quality { get; }

        public DeliverySucceeded(long tick, int score, float quality) : base(tick)
        {
            Score = score;
            Quality = quality;
        }
    }

    public sealed class BugBurned : GameEvent
    {
        public int BugId { get; }
        public Vector2F Position { get; }

        // Position の Y を論理座標の Z として読む（D03 §4）。
        public Vec2 LogicalPosition => new Vec2(Position.X, Position.Y);

        public BugBurned(long tick, int bugId, Vector2F position) : base(tick)
        {
            BugId = bugId;
            Position = position;
        }
    }
}
