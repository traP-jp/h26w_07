using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 指定口の▼（field.port_marker・field.port_marker_left）のパンチの動き（ArtMock/KURABE.md 5章、2026-12-15 決定）。
    // 周期 0.9 秒でくり返す。0 秒は 28.8px 上で 1.28 倍、0.126 秒で 9.6px 下に沈んで横 0.92・縦 1.04、
    // 0.324 秒で元の位置・大きさに戻り、0.9 秒まで止まる。料理の完成後は1回だけ跳ねて止まる（BoardPresenter の MarkerPlay）。
    // 値の px は、▼の絵（350×384px）の画素の大きさ。絵と同じ倍率（スロットの scale・口の奥行きの拡大・カメラ）で画面に出す
    public static class PortMarkerMotion
    {
        public const float Period = 0.9f;
        public const float PunchSeconds = 0.126f;
        public const float SettleSeconds = 0.324f;

        const float StartLiftPx = 28.8f;
        const float DipLiftPx = -9.6f;
        const float StartScale = 1.28f;
        const float DipScaleX = 0.92f;
        const float DipScaleY = 1.04f;

        // ▼の絵の大きさと、拡大の軸（▼の枠の下の中央）。軸は絵の左上からの px。
        // 絵の pivot は口の接地点なので、軸にはならない。
        // pivot の縦は、▼が自分の箱の上に収まり隣の箱に掛からない高さに下げてある（W93）。
        // 右の納品口の絵は (218, 156)、左の受け取り口の絵は初めから左向きで (132, 156)。
        // ▼の絵を差し替えて余白や▼の位置が変わったら、visuals.json の接地点だけでなく、ここの大きさと軸も直す
        public const float ImageWidthPx = 350f;
        public const float ImageHeightPx = 384f;
        static readonly Vector2 RightAxisPx = new Vector2(218f, 156f);
        static readonly Vector2 LeftAxisPx = new Vector2(132f, 156f);

        // 拡大の軸の、絵の中での位置（左下を原点とした 0〜1 の割合）
        public static Vector2 AxisUv(bool leftSide)
        {
            var axis = leftSide ? LeftAxisPx : RightAxisPx;
            return new Vector2(axis.x / ImageWidthPx, 1f - axis.y / ImageHeightPx);
        }

        public readonly struct Pose
        {
            public Pose(float liftPx, float scaleX, float scaleY)
            {
                LiftPx = liftPx;
                ScaleX = scaleX;
                ScaleY = scaleY;
            }

            // 元の位置からの上向きのずれ（絵の px）。下向きは負
            public float LiftPx { get; }

            public float ScaleX { get; }
            public float ScaleY { get; }
        }

        // 動きが始まってからの秒数 seconds での位置と拡大。周期ごとに最初へ戻る
        public static Pose Evaluate(float seconds)
        {
            var t = seconds - Mathf.Floor(seconds / Period) * Period;
            if (!(t > 0f))
            {
                return new Pose(StartLiftPx, StartScale, StartScale);
            }
            if (t < PunchSeconds)
            {
                // だんだん速く
                var p = CubicBezier(0.5f, 0f, 0.9f, 0.4f, t / PunchSeconds);
                return new Pose(Mathf.LerpUnclamped(StartLiftPx, DipLiftPx, p),
                    Mathf.LerpUnclamped(StartScale, DipScaleX, p), Mathf.LerpUnclamped(StartScale, DipScaleY, p));
            }
            if (t < SettleSeconds)
            {
                // 行き過ぎて戻る
                var p = CubicBezier(0.2f, 0.8f, 0.3f, 1.4f, (t - PunchSeconds) / (SettleSeconds - PunchSeconds));
                return new Pose(Mathf.LerpUnclamped(DipLiftPx, 0f, p),
                    Mathf.LerpUnclamped(DipScaleX, 1f, p), Mathf.LerpUnclamped(DipScaleY, 1f, p));
            }
            return new Pose(0f, 1f, 1f);
        }

        // 絵を置くときの変形。Distortion は EntityView.SetDistortion に、FootShift は足元に足す
        public readonly struct Placement
        {
            public Placement(Linear2 distortion, Vector2 footShift)
            {
                Distortion = distortion;
                FootShift = footShift;
            }

            public Linear2 Distortion { get; }
            public Vector2 FootShift { get; }
        }

        // 口の奥行きの歪み depth（接地点が足元）の絵を、軸を中心に拡大し、上へずらす。
        // axisOffset は接地点から軸までの、歪みをかける前のずれ（ユニット）。unitsPerPixel は絵の1pxのユニット数（スロットの scale ÷ 絵の PPU）。
        // 軸の位置は、拡大しても動かず、LiftPx だけ上へ動く。足元は軸の動かない分だけずれる
        public static Placement Place(Pose pose, Linear2 depth, Vector2 axisOffset, float unitsPerPixel)
        {
            var scale = Linear2.Scale(pose.ScaleX, pose.ScaleY);
            var axis = depth.Apply(axisOffset);
            var lift = depth.Apply(new Vector2(0f, pose.LiftPx * unitsPerPixel));
            return new Placement(scale * depth, axis - scale.Apply(axis) + lift);
        }

        // CSS の cubic-bezier(x1, y1, x2, y2) の、進み具合 x（時間の割合）に対する値 y。
        // x(s) は x1・x2 が 0〜1 なら単調なので、二分法で s を求める
        static float CubicBezier(float x1, float y1, float x2, float y2, float x)
        {
            float low = 0f, high = 1f;
            for (var i = 0; i < 40; i++)
            {
                var mid = (low + high) / 2f;
                if (Bezier(x1, x2, mid) < x)
                {
                    low = mid;
                }
                else
                {
                    high = mid;
                }
            }
            return Bezier(y1, y2, (low + high) / 2f);
        }

        static float Bezier(float a, float b, float s)
        {
            var inverse = 1f - s;
            return 3f * inverse * inverse * s * a + 3f * inverse * s * s * b + s * s * s;
        }
    }
}
