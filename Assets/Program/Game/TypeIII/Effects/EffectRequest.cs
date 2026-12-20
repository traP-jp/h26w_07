using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.TypeIII
{
    // 演出 View（W18）が出し分ける演出の種類。事象型を Core に足したら、ここと EffectUseCase の対応表に足す。
    public enum EffectKind
    {
        // 焼かれた虫ごとに、その地点で焼却の演出と虫焼却の SE
        BugBurned,
        // 納品成功の演出と納品成功の SE
        DeliverySucceeded,
        // 焦げ割合がしきい値を超えた状態に移ったときの警告の SE。表情・台詞は W15・W16 が出す
        NearBurnWarning,
        OrderArrived,
        DishPickedUp,
        FallingWarned,
        IceHit,
        OilHitFire,
        BugMixedIn,
        StepAdvanced,
        DishCompleted,
        DishFailed,
    }

    // 一度だけ出す演出と SE の要求。届いた要求をそのまま1回ずつ再生すればよく、受け手は重複を除かない。
    public sealed class EffectRequest
    {
        public EffectKind Kind { get; }
        // 元になった事象の Tick。公開状態の変化から作った要求（焦げ警告）は、WorldState が Tick を持たないので null
        public long? Tick { get; }
        // 対象の識別子（虫 ID など）。対象を持たない演出は null。
        public int? TargetId { get; }
        // 演出を出す論理座標。地点を持たない演出は null
        public Vec2? Position { get; }
        // 同時に1回鳴らす SE の ID（AudioIds）。音を鳴らさない演出は null
        public string SeId { get; }

        // 次の注文や工程に移っても、発生時点の対象を識別する。
        public string DishId { get; }
        public int? PortIndex { get; }
        public int? StepIndex { get; }
        public string HazardKind { get; }
        public bool HitFire { get; }
        public bool HitPot { get; }
        public DishFailureReason? FailureReason { get; }
        // 納品した時点の客の反応の段。星の数を決める。納品成功以外は null
        public ReactionKind? Reaction { get; }

        public EffectRequest(EffectKind kind, long? tick, int? targetId, Vec2? position, string seId,
            string dishId = null, int? portIndex = null, int? stepIndex = null, string hazardKind = null,
            bool hitFire = false, bool hitPot = false, DishFailureReason? failureReason = null,
            ReactionKind? reaction = null)
        {
            Kind = kind;
            Tick = tick;
            TargetId = targetId;
            Position = position;
            SeId = seId;
            DishId = dishId;
            PortIndex = portIndex;
            StepIndex = stepIndex;
            HazardKind = hazardKind;
            HitFire = hitFire;
            HitPot = hitPot;
            FailureReason = failureReason;
            Reaction = reaction;
        }
    }
}
