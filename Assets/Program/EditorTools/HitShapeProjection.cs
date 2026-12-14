using System;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // 制作データ管理設計書 §12.1・12.3。輪郭とハンドルの逆変換で同じ射影を使う。
    public readonly struct HitShapeProjection
    {
        readonly Matrix4x4 toWorld;
        readonly Matrix4x4 fromWorld;
        readonly Vector2 artAnchor;

        public HitShapeProjection(Vector2 board, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Vector2 artAnchor)
        {
            static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
            var x = p1 - p2;
            var y = p3 - p2;
            var d = p0 - p1 + p2 - p3;
            if (!(board.x >= 1 && board.x <= 100 && board.y >= 1 && board.y <= 100 &&
                artAnchor.x >= 0 && artAnchor.x <= board.x && artAnchor.y >= 0 && artAnchor.y <= board.y &&
                Finite(p0) && Finite(p1) && Finite(p2) && Finite(p3) && Cross(p1 - p0, p2 - p1) > 0 &&
                Cross(p2 - p1, p3 - p2) > 0 && Cross(p3 - p2, p0 - p3) > 0 && Cross(p0 - p3, p1 - p0) > 0))
                throw new ArgumentException("調理台の寸法または四隅が不正です。");

            float g = Cross(d, y) / Cross(x, y);
            float h = Cross(x, d) / Cross(x, y);
            var a = (p1 - p0 + g * p1) / board.x;
            var b = (p3 - p0 + h * p3) / board.y;
            toWorld = new Matrix4x4(
                new Vector4(a.x, a.y, 0, g / board.x),
                new Vector4(b.x, b.y, 0, h / board.y),
                new Vector4(0, 0, 1, 0),
                new Vector4(p0.x, p0.y, 0, 1));
            fromWorld = toWorld.inverse;
            this.artAnchor = artAnchor;
            // 極端な四隅で逆行列がゼロや非有限になった場合も、前回の設定を保つ。
            if (!float.IsFinite(toWorld.determinant) || toWorld.determinant == 0 ||
                !Finite(FromWorld(p0)) || !Finite(FromWorld(p1)) ||
                !Finite(FromWorld(p2)) || !Finite(FromWorld(p3)) || !Finite(ToWorld(artAnchor)))
                throw new ArgumentException("調理台の四隅を逆投影できません。");
        }

        static bool Finite(Vector2 p) => float.IsFinite(p.x) && float.IsFinite(p.y);

        public Vector2 ToWorld(Vector2 logical) => toWorld.MultiplyPoint(logical);
        public Vector2 FromWorld(Vector2 world) => fromWorld.MultiplyPoint(world);

        public Vector2 LocalToWorld(Vector2 point, Vector2 foot, bool prefab)
        {
            var origin = prefab ? artAnchor : FromWorld(foot);
            return foot + (ToWorld(origin + point) - ToWorld(origin));
        }

        public Vector2 WorldToLocal(Vector2 point, Vector2 foot, bool prefab)
        {
            var origin = prefab ? artAnchor : FromWorld(foot);
            return FromWorld(ToWorld(origin) + (point - foot)) - origin;
        }
    }
}
