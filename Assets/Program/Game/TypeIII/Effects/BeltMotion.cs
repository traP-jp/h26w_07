using System.Collections.Generic;
using Hackathon26Win07.Contracts.Game;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 左右のベルトで運ぶ動き（仕様書 12.2「食材が届く」「納品に成功した後」）の、道すじと時間配分。
    // ベルトは受け取り口・納品口ごとにまっすぐな絵を1本ずつ置く（W80）。
    // 食材は、画面の左の外から、その口と同じ高さの水平な帯を右へ進んで受け取り口に着く。
    // 料理は、納品口の箱から、同じ高さの水平な帯を右の外へ進む。
    // 道すじは、ベルトの絵（1135×327px）の帯の中心線で、口の足元に合わせて置いた絵に付いて動く。
    // ベルトの絵を差し替えて帯の位置が変わったら、ここの px と visuals.json の pivot を直す。
    // ベルトの太さ（絵の上下）は、つながる箱の口（ベルト側の縦の辺）の画面上の幅に口ごとに合わせる（W86）。
    // 箱は奥ほど小さく描くので、ベルトは奥行きで変形せず、縦だけを口ごとに縮めて、箱の口の中心の高さまで持ち上げる。
    // 食材と料理の道すじも、持ち上げた高さで進む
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

        // ベルトの絵の大きさ（px）。1ユニット = 100px
        public const float ImageWidthPx = 1135f;
        public const float ImageHeightPx = 327f;
        public const float PixelsPerUnit = 100f;

        // 左のベルトの絵で、口の足元に合わせる点の、左からの px（口側の先端）。右の絵は左右反転なので右からの px
        public const float PortPx = 1094f;

        // 帯の中心線の、絵の上からの px。口の足元の高さにそろえる
        public const float TreadPx = 128f;

        // 運ぶ絵が画面に見えないよう、道すじの外側の端を絵の外へ延ばす px
        public const float OutsidePx = 90f;

        // ベルトの絵で、帯の上の面から下の縁まで（枠の線を含む全体）の、絵の上からの px。上の端と、下の端（その行は含まない）
        public const float BeltTopPx = 49f;
        public const float BeltBottomPx = 283f;

        // 箱の絵（belt_box_left・belt_box_right、566×470px）の高さと、ベルトが入る側の縦の辺の、絵の上からの px
        // （上の端と、下の端。その行は含まない）。斜めの受け皿は含めない。左右の箱は同じ高さで、どちらもベルト側の端がこの辺
        public const float BoxImageHeightPx = 470f;
        public const float BoxFaceTopPx = 198f;
        public const float BoxFaceBottomPx = 399f;

        // 口ごとのベルトの合わせ方。Squash は太さの方向（縦）だけにかける倍率（横は変えない）。
        // Lift は、口の足元からベルトの接地点（帯の中心線）を上へ持ち上げる長さ（ワールド単位）
        public readonly struct BeltFit
        {
            public BeltFit(float squash, float lift)
            {
                Squash = squash;
                Lift = lift;
            }

            public float Squash { get; }

            public float Lift { get; }
        }

        // 箱の絵を画面で描く倍率 boxScale（スロットの倍率に奥行きによる拡大をかけたもの）と、箱の接地点の高さ boxPivotY（0〜1）、
        // ベルトの絵の倍率 beltScale から、ベルトの太さが箱の口の幅に等しく、ベルト全体の中心が箱の口の中心の高さにそろう合わせ方を求める。
        // 箱がない・倍率が正でないときは、何も変えない
        public static BeltFit Fit(float boxScale, float boxPivotY, float beltScale)
        {
            if (!(boxScale > 0f) || !(beltScale > 0f))
            {
                return new BeltFit(1f, 0f);
            }
            var face = (BoxFaceBottomPx - BoxFaceTopPx) / PixelsPerUnit * boxScale;
            var squash = face / ((BeltBottomPx - BeltTopPx) / PixelsPerUnit * beltScale);
            // 足元から見て、箱の口の中心は上へ、ベルト全体の中心は帯の中心線より下へある
            var faceCenter = (BoxImageHeightPx * (1f - boxPivotY) - (BoxFaceTopPx + BoxFaceBottomPx) / 2f) / PixelsPerUnit * boxScale;
            var beltBelowTread = ((BeltTopPx + BeltBottomPx) / 2f - TreadPx) / PixelsPerUnit * beltScale * squash;
            return new BeltFit(squash, faceCenter + beltBelowTread);
        }

        // 論理座標 logical の口に置くベルトの合わせ方。口のある側のベルトと箱がカタログに無いときは、何も変えない
        public static BeltFit Fit(PresentationCatalog catalog, StageProjection projection, Vector2 logical)
        {
            var left = projection.IsLeftHalf(logical);
            var boxId = PortSlotId(catalog, left);
            if (!catalog.Slots.TryGetValue(left ? GameSlotIds.LeftBelt : GameSlotIds.RightBelt, out var belt)
                || !catalog.Slots.TryGetValue(boxId, out var box))
            {
                return new BeltFit(1f, 0f);
            }
            var draw = Mathf.Abs(projection.Distortion(boxId, logical).M11);
            return Fit(box.Scale * draw, box.Pivot.Y, belt.Scale);
        }

        // 口の箱の絵のスロット。左半分の口は、左用の絵（port_left）があればそれ、無ければ右の絵（port）。
        // 左用の項目が無い・image が null のときも、今までどおり port に戻す
        public static string PortSlotId(PresentationCatalog catalog, bool left)
        {
            return left && catalog.Slots.TryGetValue(GameSlotIds.PortLeft, out var slot) && slot.Image != null
                ? GameSlotIds.PortLeft
                : GameSlotIds.Port;
        }

        // 口の足元から外側の端までの道すじの長さ（ワールド単位）
        static float Length(float beltScale) => (PortPx + OutsidePx) / PixelsPerUnit * beltScale;

        // 食材が受け取り口 port（足元のワールド座標）まで運ばれる道すじ。始点は画面の左の外で、口の足元から lift だけ上の高さ
        // （ベルトの帯の高さ。BeltFit.Lift）を水平に進む
        public static Route Ingredient(float beltScale, Vector2 port, float lift = 0f)
        {
            var end = port + Vector2.up * lift;
            return new Route(new[] { end + Vector2.left * Length(beltScale), end }, lift);
        }

        // 納品した料理が、納品口 port（足元のワールド座標）から運ばれる道すじ。終点は画面の右の外で、口の足元から lift だけ上の高さ
        public static Route Dish(float beltScale, Vector2 port, float lift = 0f)
        {
            var start = port + Vector2.up * lift;
            return new Route(new[] { start, start + Vector2.right * Length(beltScale) }, lift);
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

            // lift は、points が口の足元から上へ持ち上げてある長さ。奥行きと重なり順は、持ち上げる前の位置で決めるために持つ
            public Route(IReadOnlyList<Vector2> points, float lift = 0f)
            {
                Lift = lift;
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

            public float Lift { get; }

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
