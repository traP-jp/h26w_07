using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.TypeIII
{
    // 演出 View（W18）が出し分ける演出の種類。事象型を Core に足したら、ここと EffectUseCase の対応表に足す。
    // 例：DishFailed のうち油・焦げ・加熱超過の失敗では、失敗の演出とは別に焦げ画像（dish.<id>.burnt）を重ねる種類を足す（#123・#58）
    public enum EffectKind
    {
        // 焼かれた虫ごとに、その地点で焼却の演出と虫焼却の SE
        BugBurned,
        // 納品成功の演出と納品成功の SE
        DeliverySucceeded,
        // 焦げ割合がしきい値を超えた状態に移ったときの警告の SE。表情・台詞は W15・W16 が出す
        NearBurnWarning,
    }

    // 一度だけ出す演出と SE の要求。届いた要求をそのまま1回ずつ再生すればよく、受け手は重複を除かない。
    public sealed class EffectRequest
    {
        public EffectKind Kind { get; }
        // 元になった事象の Tick。公開状態の変化から作った要求（焦げ警告）は、WorldState が Tick を持たないので null
        public long? Tick { get; }
        // 対象の識別子（虫 ID など）。対象を持たない演出は null。
        // 料理 ID（string）を持つ事象（DishCompleted・DishFailed など）を足すときは、文字列の項目をここに足す
        public int? TargetId { get; }
        // 演出を出す論理座標。地点を持たない演出は null
        public Vec2? Position { get; }
        // 同時に1回鳴らす SE の ID（EffectSeIds）。音を鳴らさない演出は null
        public string SeId { get; }

        public EffectRequest(EffectKind kind, long? tick, int? targetId, Vec2? position, string seId)
        {
            Kind = kind;
            Tick = tick;
            TargetId = targetId;
            Position = position;
            SeId = seId;
        }
    }
}
