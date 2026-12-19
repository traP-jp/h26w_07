using System;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 画面座標の 2×2 の線形変換（制作データ管理設計書 12.2 の M）。
    // Transform はせん断を表せないので、Decompose で「回転 φ × 拡大 (sx, sy) × 回転 θ」に分けてから当てる。
    public readonly struct Linear2 : IEquatable<Linear2>
    {
        public static readonly Linear2 Identity = new Linear2(1f, 0f, 0f, 1f);

        // 行優先。列0 が x 軸の像、列1 が y 軸の像
        public readonly float M00;
        public readonly float M01;
        public readonly float M10;
        public readonly float M11;

        public Linear2(float m00, float m01, float m10, float m11)
        {
            M00 = m00;
            M01 = m01;
            M10 = m10;
            M11 = m11;
        }

        // 列ベクトル2本から作る
        public static Linear2 FromColumns(Vector2 column0, Vector2 column1)
        {
            return new Linear2(column0.x, column1.x, column0.y, column1.y);
        }

        public float Determinant => M00 * M11 - M01 * M10;

        // 列0（x 軸の像）の長さ
        public float Column0Length => Mathf.Sqrt(M00 * M00 + M10 * M10);

        public Linear2 Inverse()
        {
            var det = Determinant;
            if (det == 0f)
            {
                throw new InvalidOperationException("行列式が 0 の変換は逆にできない");
            }
            return new Linear2(M11 / det, -M01 / det, -M10 / det, M00 / det);
        }

        public Vector2 Apply(Vector2 v)
        {
            return new Vector2(M00 * v.x + M01 * v.y, M10 * v.x + M11 * v.y);
        }

        public static Linear2 operator *(Linear2 a, Linear2 b)
        {
            return new Linear2(
                a.M00 * b.M00 + a.M01 * b.M10,
                a.M00 * b.M01 + a.M01 * b.M11,
                a.M10 * b.M00 + a.M11 * b.M10,
                a.M10 * b.M01 + a.M11 * b.M11);
        }

        public static Linear2 Rotation(float radians)
        {
            var c = Mathf.Cos(radians);
            var s = Mathf.Sin(radians);
            return new Linear2(c, -s, s, c);
        }

        public static Linear2 Scale(float sx, float sy)
        {
            return new Linear2(sx, 0f, 0f, sy);
        }

        // 2×2 の特異値分解（制作データ管理設計書 12.2）。M = Rotation(Phi) × Scale(ScaleX, ScaleY) × Rotation(Theta)。
        // 裏返しを含む M では ScaleY が負になる
        public Decomposition Decompose()
        {
            var e = (M00 + M11) / 2f;
            var f = (M00 - M11) / 2f;
            var g = (M10 + M01) / 2f;
            var h = (M10 - M01) / 2f;
            var q = Mathf.Sqrt(e * e + h * h);
            var r = Mathf.Sqrt(f * f + g * g);
            var a1 = Mathf.Atan2(g, f);
            var a2 = Mathf.Atan2(h, e);
            return new Decomposition((a2 + a1) / 2f, q + r, q - r, (a2 - a1) / 2f);
        }

        public bool Equals(Linear2 other)
        {
            return M00 == other.M00 && M01 == other.M01 && M10 == other.M10 && M11 == other.M11;
        }

        public override bool Equals(object obj) => obj is Linear2 other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = M00.GetHashCode();
                hash = hash * 397 ^ M01.GetHashCode();
                hash = hash * 397 ^ M10.GetHashCode();
                return hash * 397 ^ M11.GetHashCode();
            }
        }

        public override string ToString() => $"[[{M00}, {M01}], [{M10}, {M11}]]";

        public readonly struct Decomposition
        {
            // 角度はラジアン
            public readonly float Phi;
            public readonly float ScaleX;
            public readonly float ScaleY;
            public readonly float Theta;

            public Decomposition(float phi, float scaleX, float scaleY, float theta)
            {
                Phi = phi;
                ScaleX = scaleX;
                ScaleY = scaleY;
                Theta = theta;
            }

            public Linear2 Compose() => Rotation(Phi) * Scale(ScaleX, ScaleY) * Rotation(Theta);
        }
    }
}
