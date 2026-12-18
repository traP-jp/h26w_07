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

        // 食材の運ぶ動きの、経過 seconds での道すじの進み具合（0〜1）。届くときの ease-out（OutCubic）で、
        // はじめ速く、口の手前でゆっくり止まる。約 IngredientSeconds で口の手前の WaitProgress に着く。
        // 届くのがそれより遅くても、口の手前の WaitProgress より先へは進めない（届いた時点の位置は盤面の食材が引き継ぐ）
        public static float IngredientProgress(float seconds)
        {
            var t = Mathf.Clamp01(seconds / IngredientSeconds);
            var inverse = 1f - t;
            return WaitProgress * (1f - inverse * inverse * inverse);
        }

        // 料理の運ぶ動きの、経過 seconds での道すじの進み具合（0〜1）。運ばれていくときの ease-in（InCubic）で、
        // はじめゆっくり、だんだん速くなって画面の外へ出る
        public static float DishProgress(float seconds)
        {
            var t = Mathf.Clamp01(seconds / DishSeconds);
            return t * t * t;
        }

        // 食材の、経過 seconds での速さ（0〜1）。進み具合の変わる速さを、いちばん速いとき（はじめ）を 1 として割ったもの。
        // 口の手前で止まるときに 0 になる
        public static float IngredientSpeed(float seconds)
        {
            var inverse = 1f - Mathf.Clamp01(seconds / IngredientSeconds);
            return inverse * inverse;
        }

        // 料理の、経過 seconds での速さ（0〜1）。いちばん速いとき（画面の外へ出る直前）を 1 とする
        public static float DishSpeed(float seconds)
        {
            var t = Mathf.Clamp01(seconds / DishSeconds);
            return t * t;
        }

        // ブラー。速く動いている間だけ、進む向きに少し伸ばし、後ろに薄い残像をつける。強さは速さ（0〜1）に比例する。
        // 後処理は使わず、絵の伸びと残像で表す
        public const float MaxStretch = 0.15f;

        // 残像の枚数と、いちばん速いときの残像の濃さ（手前から奥へ薄くなる）
        public const int GhostCount = 3;
        static readonly float[] GhostAlphas = { 0.35f, 0.25f, 0.15f };

        // いちばん速いときの、残像どうしの間隔（道すじの上の長さ、ワールド単位）。遅くなると詰まって、重なる
        public const float GhostGap = 0.45f;

        // これより遅いときは、伸びも残像も出さない（止まる前に消える）
        public const float BlurFloor = 0.05f;

        // 進む向きの伸びの倍率（1 以上）
        public static float Stretch(float speed)
        {
            return speed < BlurFloor ? 1f : 1f + MaxStretch * Mathf.Clamp01(speed);
        }

        // index 番目（0 が手前）の残像の濃さ（0〜1）。速さに比例して、遅いときは 0
        public static float GhostAlpha(int index, float speed)
        {
            return speed < BlurFloor ? 0f : GhostAlphas[Mathf.Clamp(index, 0, GhostAlphas.Length - 1)] * Mathf.Clamp01(speed);
        }

        // index 番目の残像が、本体より道すじの上で後ろにずれる長さ（ワールド単位）
        public static float GhostBehind(int index, float speed)
        {
            return GhostGap * (index + 1) * Mathf.Clamp01(speed);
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

            // 進み具合 progress の位置から、道すじの上で distance だけ後ろの位置（始点より後ろには下がらない）
            public Vector2 Behind(float progress, float distance)
            {
                return Length > 0f ? At(progress - distance / Length) : Start;
            }

            // 進み具合 progress（0〜1）での進む向き（長さ1）。終点では最後の区間の向き
            public Vector2 Direction(float progress)
            {
                if (!(Length > 0f))
                {
                    return Vector2.right;
                }
                var distance = Mathf.Clamp01(progress) * Length;
                for (var i = 1; i < _points.Count; i++)
                {
                    if (distance <= _lengths[i] && _lengths[i] > _lengths[i - 1])
                    {
                        return (_points[i] - _points[i - 1]).normalized;
                    }
                }
                return (End - _points[_points.Count - 2]).normalized;
            }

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
