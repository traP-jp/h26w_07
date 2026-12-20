using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 論理座標（調理台を真上から見た座標）とワールド座標の投影・逆投影（制作データ管理設計書 12.1）、
    // 判定の輪郭の投影（12.3）、置いた位置に応じた画像の歪み（12.2）を求める。
    // 実行時の盤面表示と Editor の配置・判定の編集が同じこの型を使う（D09、#124）。
    //
    // 論理座標は Vector2(x, z)。原点は調理台の手前左の角で、x は右、z は奥が正。
    // ワールド座標は Vector2(x, y)。四隅は手前左・手前右・奥右・奥左の順。
    // 計算は double で行い、結果だけを float にする。投影の結果は丸めない（範囲への補正と 0.01 単位の丸めは Editor が保存時に行う）。
    public sealed class StageProjection
    {
        readonly double _width;
        readonly double _depth;

        // 単位正方形 (u, v) から四隅への射影変換 H = [[a, b, c], [d, e, f], [g, h, 1]]
        readonly double _a, _b, _c, _d, _e, _f, _g, _h;

        // H の逆行列（ワールド座標から単位正方形へ）
        readonly double _i00, _i01, _i02, _i10, _i11, _i12, _i20, _i21, _i22;

        readonly Linear2 _anchorJacobianInverse;

        // 制作データの表示定義（PresentationCatalog.Stage）から作る。幅と奥行きは判定と同じ値。
        public StageProjection(StageVisualRule stage)
            : this(
                BoardOf(stage),
                ToVector(stage.FrontLeft),
                ToVector(stage.FrontRight),
                ToVector(stage.BackRight),
                ToVector(stage.BackLeft),
                new Vector2(stage.ArtAnchor.X, stage.ArtAnchor.Z),
                stage.DistortionStrength)
        {
        }

        // board は調理台の幅と奥行き（ユニット）、artAnchor は画像と判定の輪郭を描いた前提の位置（論理座標）。
        // distortionStrength は画像の歪み（12.2）の強さ k（0〜1、省略すると 1 で計算どおり）。投影・逆投影・判定の輪郭は k で変わらない。
        // 不正な寸法・基準点、非有限値、凸な反時計回りの四角形にならない四隅、逆変換できない四隅、0〜1 の外の強さでは ArgumentException
        public StageProjection(
            Vector2 board,
            Vector2 frontLeft,
            Vector2 frontRight,
            Vector2 backRight,
            Vector2 backLeft,
            Vector2 artAnchor,
            float distortionStrength = 1f)
        {
            if (!(distortionStrength >= 0f && distortionStrength <= 1f))
            {
                throw new ArgumentException($"歪みの強さは 0〜1 の有限値にする: {distortionStrength}");
            }

            if (!IsFinite(board) || !(board.x > 0f) || !(board.y > 0f))
            {
                throw new ArgumentException($"調理台の幅と奥行きは正の有限値にする: {board}");
            }
            if (!IsFinite(artAnchor) || artAnchor.x < 0f || artAnchor.x > board.x || artAnchor.y < 0f || artAnchor.y > board.y)
            {
                throw new ArgumentException($"基準位置 artAnchor は調理台の中の有限値にする: {artAnchor}");
            }
            if (!IsFinite(frontLeft) || !IsFinite(frontRight) || !IsFinite(backRight) || !IsFinite(backLeft))
            {
                throw new ArgumentException("調理台の四隅に有限でない値がある");
            }

            // 12.1 の式。p0 手前左、p1 手前右、p2 奥右、p3 奥左
            double p0x = frontLeft.x, p0y = frontLeft.y;
            double p1x = frontRight.x, p1y = frontRight.y;
            double p2x = backRight.x, p2y = backRight.y;
            double p3x = backLeft.x, p3y = backLeft.y;

            // 手前左→手前右→奥右→奥左が、凸で反時計回りの四角形になっていること。
            // 3点が一直線に並ぶ・へこむ・ねじれる・裏返る四隅では、調理台の中に地平線が入り逆変換が一つに決まらない
            if (!(Cross(p1x - p0x, p1y - p0y, p2x - p1x, p2y - p1y) > 0d)
                || !(Cross(p2x - p1x, p2y - p1y, p3x - p2x, p3y - p2y) > 0d)
                || !(Cross(p3x - p2x, p3y - p2y, p0x - p3x, p0y - p3y) > 0d)
                || !(Cross(p0x - p3x, p0y - p3y, p1x - p0x, p1y - p0y) > 0d))
            {
                throw new ArgumentException("調理台の四隅は手前左・手前右・奥右・奥左の順に、凸で反時計回りの四角形にする");
            }

            _width = board.x;
            _depth = board.y;
            Board = board;
            FrontLeft = frontLeft;
            FrontRight = frontRight;
            BackRight = backRight;
            BackLeft = backLeft;
            ArtAnchor = artAnchor;
            DistortionStrength = distortionStrength;

            var dx1 = p1x - p2x;
            var dx2 = p3x - p2x;
            var dx3 = p0x - p1x + p2x - p3x;
            var dy1 = p1y - p2y;
            var dy2 = p3y - p2y;
            var dy3 = p0y - p1y + p2y - p3y;

            var denominator = dx1 * dy2 - dx2 * dy1;
            _g = (dx3 * dy2 - dx2 * dy3) / denominator;
            _h = (dx1 * dy3 - dx3 * dy1) / denominator;
            _a = p1x - p0x + _g * p1x;
            _b = p3x - p0x + _h * p3x;
            _c = p0x;
            _d = p1y - p0y + _g * p1y;
            _e = p3y - p0y + _h * p3y;
            _f = p0y;

            // 3×3 の逆行列（余因子行列 / 行列式）
            var c00 = _e - _f * _h;
            var c01 = _f * _g - _d;
            var c02 = _d * _h - _e * _g;
            var det = _a * c00 + _b * c01 + _c * c02;
            _i00 = c00 / det;
            _i01 = (_c * _h - _b) / det;
            _i02 = (_b * _f - _c * _e) / det;
            _i10 = c01 / det;
            _i11 = (_a - _c * _g) / det;
            _i12 = (_c * _d - _a * _f) / det;
            _i20 = c02 / det;
            _i21 = (_b * _g - _a * _h) / det;
            _i22 = (_a * _e - _b * _d) / det;

            // 極端な四隅で係数が 0・非有限になったら、四隅と基準位置を往復させる前に拒否する
            if (!(det != 0d) || !IsFinite(det)
                || !IsFinite(_a, _b, _c, _d, _e, _f, _g, _h)
                || !IsFinite(_i00, _i01, _i02, _i10, _i11, _i12, _i20, _i21, _i22)
                || !IsFinite(FromWorld(frontLeft)) || !IsFinite(FromWorld(frontRight))
                || !IsFinite(FromWorld(backRight)) || !IsFinite(FromWorld(backLeft))
                || !IsFinite(ToWorld(artAnchor)))
            {
                throw new ArgumentException("調理台の四隅から逆変換を作れない");
            }

            var anchorJacobian = Jacobian(artAnchor);
            var anchorDeterminant = anchorJacobian.Determinant;
            if (!(anchorDeterminant != 0f) || float.IsNaN(anchorDeterminant) || float.IsInfinity(anchorDeterminant))
            {
                throw new ArgumentException("基準位置 artAnchor で投影の微分が逆にできない");
            }
            _anchorJacobianInverse = anchorJacobian.Inverse();
        }

        // 幅と奥行き（ユニット）。x が幅、y が奥行き
        public Vector2 Board { get; }
        public Vector2 FrontLeft { get; }
        public Vector2 FrontRight { get; }
        public Vector2 BackRight { get; }
        public Vector2 BackLeft { get; }

        // 画像と判定の輪郭を描いた前提の位置（論理座標）
        public Vector2 ArtAnchor { get; }

        // 画像の歪み（12.2）の強さ k（0〜1）。1 で計算どおり、0.5 で半分、0 で歪めない。口の絵と、氷と油の予告の絵には効かない
        public float DistortionStrength { get; }

        // 論理座標 → ワールド座標
        public Vector2 ToWorld(Vector2 logical)
        {
            Project(logical.x, logical.y, out var x, out var y);
            return new Vector2((float)x, (float)y);
        }

        // ワールド座標 → 論理座標。調理台の平面に戻せない点（地平線上）では非有限値になる
        public Vector2 FromWorld(Vector2 world)
        {
            Unproject(world.x, world.y, out var x, out var z);
            return new Vector2((float)x, (float)z);
        }

        // 判定の輪郭の点 point（足元からのずれを論理座標で表したもの。形状のずれを含む）を、足元 foot（ワールド座標）に置いたときのワールド座標にする（12.3）。
        // 基準はシーンに置いたものなら足元の論理座標（FromWorld(foot)）、Prefab Mode なら artAnchor。
        // point に形状のずれが含まれるので、ずれをここで足さない
        public Vector2 LocalToWorld(Vector2 point, Vector2 foot, bool prefab)
        {
            OriginOf(foot, prefab, out var originX, out var originZ);
            Project(originX, originZ, out var baseX, out var baseY);
            Project(originX + point.x, originZ + point.y, out var x, out var y);
            return new Vector2((float)(foot.x + (x - baseX)), (float)(foot.y + (y - baseY)));
        }

        // LocalToWorld の逆。ワールド座標の点（Editor のハンドル位置）を、足元からの論理座標のずれに戻す
        public Vector2 WorldToLocal(Vector2 point, Vector2 foot, bool prefab)
        {
            OriginOf(foot, prefab, out var originX, out var originZ);
            Project(originX, originZ, out var baseX, out var baseY);
            Unproject(baseX + (point.x - foot.x), baseY + (point.y - foot.y), out var x, out var z);
            return new Vector2((float)(x - originX), (float)(z - originZ));
        }

        // 論理座標 logical が地平線の手前（射影の分母が正）にあり、投影できるか。調理台の中の点は常に投影できる。
        // 地平線にちょうど乗る（射影の分母が 0）と投影が無限大に、向こう側では反対側に裏返った有限の点になるので、
        // 調理台の外へはみ出しうる点（判定の輪郭など）を投影する前にこれで確かめる
        public bool CanProject(Vector2 logical)
        {
            var w = _g * (logical.x / _width) + _h * (logical.y / _depth) + 1d;
            return w > 0d;
        }

        // 投影の微分 J(p)。列0 は右へ1ユニット、列1 は奥へ1ユニット動いたときのワールド座標での移動。
        // 設計書のモックは ±0.01 ユニットの中心差分で求めていたが、ここでは式を微分して求める
        public Linear2 Jacobian(Vector2 logical)
        {
            var u = logical.x / _width;
            var v = logical.y / _depth;
            var w = _g * u + _h * v + 1d;
            var nx = _a * u + _b * v + _c;
            var ny = _d * u + _e * v + _f;
            var w2 = w * w;
            var dxdu = (_a * w - nx * _g) / w2;
            var dydu = (_d * w - ny * _g) / w2;
            var dxdv = (_b * w - nx * _h) / w2;
            var dydv = (_e * w - ny * _h) / w2;
            return new Linear2(
                (float)(dxdu / _width), (float)(dxdv / _depth),
                (float)(dydu / _width), (float)(dydv / _depth));
        }

        // 位置 logical に置いた画像にかける歪み M' = I + k × (M − I)（12.2）。M = J(p) × J(artAnchor)⁻¹、k は DistortionStrength。
        // k = 1 なら M そのまま、k = 0 なら単位行列。
        // artAnchor では単位行列、四隅が平行四辺形ならどこでも単位行列になる。
        // 歪めるのは画像だけで、投影・逆投影・判定の輪郭・影（12.3・12.5）は k によらない
        public Linear2 Distortion(Vector2 logical)
        {
            var m = FullDistortion(logical);
            var k = DistortionStrength;
            return new Linear2(1f - k + k * m.M00, k * m.M01, k * m.M10, 1f - k + k * m.M11);
        }

        // 強さ k をかける前の歪み M = J(p) × J(artAnchor)⁻¹（12.2）
        Linear2 FullDistortion(Vector2 logical) => Jacobian(logical) * _anchorJacobianInverse;

        // スロット slotId の絵を位置 logical に置くときの歪み。盤面に絵を描くところは、これを使う。
        //
        // 受け渡し口の箱と強調（port・port_highlight）と、強調の▼だけの絵（port_marker・port_marker_left）は、
        // 人間の絵が最初から斜めの立体として描いてあるので、位置の歪み（傾き・せん断）をかけない。
        // 奥ほど小さくなる拡大率だけを、縦横同じ値でかける。
        // 拡大率は、作画の基準位置と置いた位置での、右へ1ユニットの画面上の長さの比（左右方向の大きさの変化）。
        // 箱と強調は1種類で右の納品口の向きに描いてある（D07 5章）。左半分に置いた口では、接地点を軸に横だけ裏返す。
        // ▼だけの絵は、左の受け取り口用に初めから左向きの別の絵を描いてあるので、裏返さない。
        // 左の受け取り口の箱の絵（port_left、W80）も、初めから左向きに描いてあるので、裏返さず倍率だけをかける。
        //
        // 氷と油の予告（warning・warning.band）は落ちる範囲を示す絵なので、判定の投影（12.3）と重なるように、強さ k をかけない M をかける。
        // そのほかの絵は、強さ k をかけた M'（12.2）をかける。
        public Linear2 Distortion(string slotId, Vector2 logical)
        {
            if (slotId == GameSlotIds.Warning || slotId == GameSlotIds.WarningBand)
            {
                return FullDistortion(logical);
            }
            var mirroredArt = slotId == GameSlotIds.Port || slotId == GameSlotIds.PortHighlight;
            if (!mirroredArt && slotId != GameSlotIds.PortLeft
                && slotId != GameSlotIds.PortMarker && slotId != GameSlotIds.PortMarkerLeft)
            {
                return Distortion(logical);
            }
            var scale = Jacobian(logical).Column0Length / Jacobian(ArtAnchor).Column0Length;
            return Linear2.Scale(mirroredArt && IsLeftHalf(logical) ? -scale : scale, scale);
        }

        // 論理座標 logical が調理台の左半分にあるか。左半分の口が受け取り口、右半分が納品口（D06）。口の絵の左右はこれで決める
        public bool IsLeftHalf(Vector2 logical) => logical.x < Board.x / 2f;

        void Project(double x, double z, out double worldX, out double worldY)
        {
            var u = x / _width;
            var v = z / _depth;
            var w = _g * u + _h * v + 1d;
            worldX = (_a * u + _b * v + _c) / w;
            worldY = (_d * u + _e * v + _f) / w;
        }

        void Unproject(double worldX, double worldY, out double x, out double z)
        {
            var u = _i00 * worldX + _i01 * worldY + _i02;
            var v = _i10 * worldX + _i11 * worldY + _i12;
            var w = _i20 * worldX + _i21 * worldY + _i22;
            x = u / w * _width;
            z = v / w * _depth;
        }

        void OriginOf(Vector2 foot, bool prefab, out double x, out double z)
        {
            if (prefab)
            {
                x = ArtAnchor.x;
                z = ArtAnchor.y;
                return;
            }
            Unproject(foot.x, foot.y, out x, out z);
        }

        static Vector2 BoardOf(StageVisualRule stage)
        {
            if (stage == null)
            {
                throw new ArgumentNullException(nameof(stage));
            }
            return new Vector2(stage.BoardWidth, stage.BoardDepth);
        }

        static Vector2 ToVector(Vector2F value) => new Vector2(value.X, value.Y);

        static double Cross(double ax, double ay, double bx, double by) => ax * by - ay * bx;

        static bool IsFinite(Vector2 value) => IsFinite(value.x) && IsFinite(value.y);

        static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        static bool IsFinite(params double[] values)
        {
            foreach (var value in values)
            {
                if (!IsFinite(value))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
