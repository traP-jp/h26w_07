using System.IO;
using Hackathon26Win07.Infrastructure.Content;

namespace Hackathon26Win07.Tests.EditMode
{
    // 加熱しすぎの境目（core.overcook.gracePct）の盤面・HUD 共通の試験用の値。
    // 盤面（W13-05）と HUD（W15-04）が同じ値を使うことを確かめるため、読み込みを通して作る処理はここの1か所に置く。
    internal static class OvercookGraceFixture
    {
        // core.overcook.gracePct = 115（猶予の境目）。必要100Tick の料理で、115 Tick 目が境目ちょうど、次の Tick が超えた状態。
        public const decimal GracePct = 115m;
        public const float AtGrace = 115f / 100;
        public const float OneTickBeforeGrace = 114f / 100;
        public const float OneTickAfterGrace = 116f / 100;

        // GracePct を読み込みに通した境目。
        public static readonly float GraceThreshold = ThresholdFromGracePct(GracePct);

        // 加熱しすぎの境目は、読み込み（GameContent）が core.overcook.gracePct（%）から作る値をそのまま使う。
        // null は gracePct を書かない場合（既定の 100）。
        public static float ThresholdFromGracePct(decimal? gracePct)
        {
            string path = Path.Combine(UnityEngine.Application.dataPath, "Tests", "Editor", "Resources", "W38");
            var data = ContentData.Read(ContentFiles.ReadFrom(path));
            if (gracePct.HasValue) data.Balance.Core.Overcook.GracePct = gracePct.Value;
            return new GameContent(data, "normal").Catalog.Rules.OverheatDisplayThreshold;
        }
    }
}
