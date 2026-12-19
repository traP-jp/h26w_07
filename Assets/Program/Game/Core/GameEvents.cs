namespace Hackathon26Win07.Game.Core
{
    // #123（D03 §4）の事象。地点は論理座標 Vec2(X, Z)。
    // 不変で、テストや Core の外からも固定の事象列を組み立てられるよう公開コンストラクタを持つ。

    // 料理が失敗した理由。D03 §4 の油・焦げ・加熱超過・納品0点・時間切れ。
    public enum DishFailureReason
    {
        Oil,
        Burn,
        Overcook,
        ZeroScore,
        TimeUp
    }

    // 開店前が終わった（仕様書 12.3）。営業はこの次の Tick から動く。
    // 開店前は通常 Tick に数えないので、Tick は営業を始める前の値（0）になる。
    public sealed class ShopOpened : GameEvent
    {
        public ShopOpened(long tick) : base(tick) { }
    }

    // 注文が受取口で受け取れるようになった。
    public sealed class OrderArrived : GameEvent
    {
        public string DishId { get; }
        public int PickupPortIndex { get; }

        public OrderArrived(long tick, string dishId, int pickupPortIndex) : base(tick)
        {
            DishId = dishId;
            PickupPortIndex = pickupPortIndex;
        }
    }

    // 鍋側が受取口で料理を受け取った。
    public sealed class DishPickedUp : GameEvent
    {
        public string DishId { get; }
        public int PickupPortIndex { get; }

        public DishPickedUp(long tick, string dishId, int pickupPortIndex) : base(tick)
        {
            DishId = dishId;
            PickupPortIndex = pickupPortIndex;
        }
    }

    // 落下物の予告が始まった。Kind は HazardState.Kind と同じ値。
    public sealed class FallingWarned : GameEvent
    {
        public int HazardId { get; }
        public string Kind { get; }
        public Vec2 Position { get; }

        public FallingWarned(long tick, int hazardId, string kind, Vec2 position) : base(tick)
        {
            HazardId = hazardId;
            Kind = kind;
            Position = position;
        }
    }

    // 氷が命中した。火と鍋の両方に当たっても1件で、両方のフラグを持つ。
    public sealed class IceHit : GameEvent
    {
        public int HazardId { get; }
        public Vec2 Position { get; }
        public bool HitFire { get; }
        public bool HitPot { get; }

        public IceHit(long tick, int hazardId, Vec2 position, bool hitFire, bool hitPot) : base(tick)
        {
            HazardId = hazardId;
            Position = position;
            HitFire = hitFire;
            HitPot = hitPot;
        }
    }

    // 油が火に命中した。
    public sealed class OilHitFire : GameEvent
    {
        public int HazardId { get; }
        public Vec2 Position { get; }

        public OilHitFire(long tick, int hazardId, Vec2 position) : base(tick)
        {
            HazardId = hazardId;
            Position = position;
        }
    }

    // 虫が料理に混入した。焼却（BugBurned）とは1匹につき片方だけ。
    public sealed class BugMixedIn : GameEvent
    {
        public int BugId { get; }
        public Vec2 Position { get; }

        public BugMixedIn(long tick, int bugId, Vec2 position) : base(tick)
        {
            BugId = bugId;
            Position = position;
        }
    }

    // 次の工程へ移った。StepIndex は移行後の工程で、OrderState と同じく0始まり。
    public sealed class StepAdvanced : GameEvent
    {
        public string DishId { get; }
        public int StepIndex { get; }

        public StepAdvanced(long tick, string dishId, int stepIndex) : base(tick)
        {
            DishId = dishId;
            StepIndex = stepIndex;
        }
    }

    // 最終工程が初めて100%に達した。
    public sealed class DishCompleted : GameEvent
    {
        public string DishId { get; }
        public Vec2 PotPosition { get; }

        public DishCompleted(long tick, string dishId, Vec2 potPosition) : base(tick)
        {
            DishId = dishId;
            PotPosition = potPosition;
        }
    }

    // 1皿が失敗した。鍋位置は皿を消す前の値。
    public sealed class DishFailed : GameEvent
    {
        public string DishId { get; }
        public Vec2 PotPosition { get; }
        public DishFailureReason Reason { get; }

        public DishFailed(long tick, string dishId, Vec2 potPosition, DishFailureReason reason) : base(tick)
        {
            DishId = dishId;
            PotPosition = potPosition;
            Reason = reason;
        }
    }
}
