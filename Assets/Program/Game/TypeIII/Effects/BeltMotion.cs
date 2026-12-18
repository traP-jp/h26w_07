using System.Collections.Generic;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 左右のベルトで運ぶ動き（仕様書 12.2「食材が届く」「納品に成功した後」）の、道すじと時間配分。
    // 左のベルトは、画面の左の外から上の横の帯を右へ進み、調理台の左の縁の斜めの帯を手前へ下って受け取り口に着く。
    // 右のベルトは、納品口の箱から斜めの帯を奥へ上り、上の横の帯を右の外へ進む。
    // 道すじは、ベルトの絵（932×1209px）の帯の中心を結んだ線で、絵の位置と倍率に付いて動く。
    // ベルトの絵を差し替えて帯の位置が変わったら、ここの px を直す
    public static class BeltMotion
    {
        // 食材が運ばれてくる時間。注文が決まってから食材が届くまでの時間（balance.json の difficulty.arrivalSec）に合わせる。
        // Core の届く時刻は変えず、運ぶ見た目だけを、届くまでの間に出す。
        // 届くのがこれより遅くても、届くまでは口の手前で待ち、早ければ届いた時点で打ち切る
        public const float IngredientSeconds = 0.5f;

        // 料理が奥へ運ばれて、右の外へ出るまでの時間。次の受け取り・失敗・画面の退出があれば、その前に打ち切る
        public const float DishSeconds = 1.6f;

        // 届くまでは、口の手前（この割合）より先へ進めない。届いた時点の位置は盤面の食材の絵が引き継ぐ
        public const float WaitProgress = 0.97f;

        // 納品した料理を、運ぶ間は箱から出した大きさのまま見せる倍率（鍋に入った大きさに対する割合）
        public const float DishScale = 0.62f;

        // 料理が箱から出てくる時間
        public const float DishPopSeconds = 0.12f;

        // ベルトの絵の大きさ（px）。ピボットは中心、1ユニット = 100px
        public const float ImageWidthPx = 932f;
        public const float ImageHeightPx = 1209f;
        public const float PixelsPerUnit = 100f;

        // 左のベルトの帯の中心線（絵の左上を原点とした px）。右のベルトは左右反転した形
        // 上の帯の中心の高さ、画面の外の始点、帯が曲がる角、斜めの帯の手前の端
        const float BeamY = 170f;
        const float StartX = -90f;
        const float CornerX = 770f;
        static readonly Vector2 LeftCorner = new Vector2(CornerX, BeamY);
        static readonly Vector2 LeftBottom = new Vector2(320f, 1060f);

        // 絵の px を、ベルトの中心のワールド座標 center と倍率 scale からワールド座標にする。right は右のベルト（左右反転）
        public static Vector2 ToWorld(Vector2 center, float scale, Vector2 px, bool right)
        {
            var x = right ? ImageWidthPx - px.x : px.x;
            return center + new Vector2((x - ImageWidthPx / 2f) / PixelsPerUnit,
                (ImageHeightPx / 2f - px.y) / PixelsPerUnit) * scale;
        }

        // 斜めの帯の中心線のうち、高さがワールドの y になる点（帯の外では端に寄せる）
        static Vector2 OnDiagonal(Vector2 center, float scale, float y, bool right)
        {
            var corner = ToWorld(center, scale, LeftCorner, right);
            var bottom = ToWorld(center, scale, LeftBottom, right);
            var t = Mathf.Approximately(corner.y, bottom.y) ? 0f : Mathf.Clamp01((corner.y - y) / (corner.y - bottom.y));
            return Vector2.Lerp(corner, bottom, t);
        }

        // 食材が受け取り口 port（足元のワールド座標）まで運ばれる道すじ。始点は画面の左の外
        public static Route Ingredient(Vector2 beltCenter, float beltScale, Vector2 port)
        {
            var start = ToWorld(beltCenter, beltScale, new Vector2(StartX, BeamY), false);
            var corner = ToWorld(beltCenter, beltScale, LeftCorner, false);
            var down = OnDiagonal(beltCenter, beltScale, port.y, false);
            return new Route(new[] { start, corner, down, port });
        }

        // 納品した料理が、納品口 port（足元のワールド座標）から奥へ運ばれる道すじ。終点は画面の右の外
        public static Route Dish(Vector2 beltCenter, float beltScale, Vector2 port)
        {
            var up = OnDiagonal(beltCenter, beltScale, port.y, true);
            var corner = ToWorld(beltCenter, beltScale, LeftCorner, true);
            var end = ToWorld(beltCenter, beltScale, new Vector2(StartX, BeamY), true);
            return new Route(new[] { port, up, corner, end });
        }

        // 食材の運ぶ動きの、経過 seconds での道すじの進み具合（0〜1）。はじめ速く、着くころにゆっくりになる。
        // 届くまでは（この動きは届いた時点で打ち切る）、口の手前の WaitProgress より先へ進めない
        public static float IngredientProgress(float seconds)
        {
            var t = Mathf.Clamp01(seconds / IngredientSeconds);
            var eased = 1f - (1f - t) * (1f - t);
            return Mathf.Min(eased, WaitProgress);
        }

        // 料理の運ぶ動きの、経過 seconds での道すじの進み具合（0〜1）。ベルトは一定の速さで動き、はじめだけ加速する
        public static float DishProgress(float seconds)
        {
            var t = Mathf.Clamp01(seconds / DishSeconds);
            return t * t * (1.5f - 0.5f * t);
        }

        // 料理が箱から出てくる間の大きさの割合（0〜1）。行き過ぎて戻る
        public static float DishPop(float seconds)
        {
            var t = Mathf.Clamp01(seconds / DishPopSeconds);
            var inverse = t - 1f;
            return 1f + 2.70158f * inverse * inverse * inverse + 1.70158f * inverse * inverse;
        }

        // 折れ線の道すじ。長さで進み具合を割り当てるので、曲がり角でも速さが変わらない
        public sealed class Route
        {
            readonly List<Vector2> _points;
            readonly List<float> _lengths = new List<float>();

            public Route(IReadOnlyList<Vector2> points)
            {
                _points = new List<Vector2>(points);
                var total = 0f;
                _lengths.Add(0f);
                for (var i = 1; i < _points.Count; i++)
                {
                    total += Vector2.Distance(_points[i - 1], _points[i]);
                    _lengths.Add(total);
                }
                Length = total;
            }

            public float Length { get; }

            public Vector2 Start => _points[0];

            public Vector2 End => _points[_points.Count - 1];

            // 進み具合 progress（0〜1）の位置
            public Vector2 At(float progress)
            {
                if (!(Length > 0f))
                {
                    return Start;
                }
                var distance = Mathf.Clamp01(progress) * Length;
                for (var i = 1; i < _points.Count; i++)
                {
                    if (distance <= _lengths[i])
                    {
                        var span = _lengths[i] - _lengths[i - 1];
                        var t = span > 0f ? (distance - _lengths[i - 1]) / span : 0f;
                        return Vector2.Lerp(_points[i - 1], _points[i], t);
                    }
                }
                return End;
            }
        }
    }
}
