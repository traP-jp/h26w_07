using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 影の計算と描画（制作データ管理設計書 12.3・12.5）。実行時の盤面 Presenter と Edit モードのプレビュー（B14）が共有する
    public static class BoardShadow
    {
        // 判定の輪郭（形状のずれを含む）を1点ずつ投影し、囲む四角に影を描く（12.3・12.5）。shape が null なら影を消す。
        // logical は足元の論理座標、foot は足元のワールド座標。Prefab Mode では logical に作画の基準点を渡し、prefab を true にする。
        // 輪郭の点は、地平線にちょうど乗る（射影の分母が 0）と無限大に、越えると裏返った点になり、地平線のすぐ手前でも巨大になる。
        // 輪郭の点が1つでも地平線の手前に無いとき、または影が調理台の絵全体より大きくなるときは、影を出さない
        public static void Draw(EntityView view, ShadowSprites sprites, StageVisualRule stage, StageProjection projection,
            HitShape shape, Vector2 logical, Vector2 foot, float elevation, bool prefab)
        {
            if (shape == null || !(stage.ShadowOpacity > 0f))
            {
                view.HideShadow();
                return;
            }
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var point in shape.Outline())
            {
                var offset = new Vector2(point.X, point.Z);
                if (!projection.CanProject(logical + offset))
                {
                    view.HideShadow();
                    return;
                }
                var world = projection.LocalToWorld(offset, foot, prefab);
                if (!IsFinite(world))
                {
                    view.HideShadow();
                    return;
                }
                min = Vector2.Min(min, world);
                max = Vector2.Max(max, world);
            }
            var size = max - min;
            var stageSize = StageSize(projection);
            if (size.x > stageSize.x || size.y > stageSize.y)
            {
                view.HideShadow();
                return;
            }
            var fade = stage.ShadowFadeElevation > 0f ? Mathf.Clamp01(1f - elevation / stage.ShadowFadeElevation) : 1f;
            view.ShowShadow(sprites.For(shape.Type), stage.ShadowOpacity * fade,
                (Vector3)((min + max) / 2f - foot), size);
        }

        // 調理台の絵（四隅）を囲む四角の大きさ。影がこれより大きければ、輪郭が地平線の近くまではみ出している
        static Vector2 StageSize(StageProjection projection)
        {
            return Vector2.Max(Vector2.Max(projection.FrontLeft, projection.FrontRight), Vector2.Max(projection.BackRight, projection.BackLeft))
                - Vector2.Min(Vector2.Min(projection.FrontLeft, projection.FrontRight), Vector2.Min(projection.BackRight, projection.BackLeft));
        }

        static bool IsFinite(Vector2 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x) && !float.IsNaN(v.y) && !float.IsInfinity(v.y);
        }
    }
}
