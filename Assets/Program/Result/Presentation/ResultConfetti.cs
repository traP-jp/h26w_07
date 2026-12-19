using UnityEngine;

namespace Hackathon26Win07.Result
{
    internal enum ConfettiShape { Square, Strip, Star }

    internal readonly struct ConfettiPiece
    {
        internal readonly ConfettiShape Shape;
        // 色の番号 0〜4
        internal readonly int Color;
        internal readonly Vector2 Size;
        // 領域の幅に対する割合 0〜1
        internal readonly float X;
        internal readonly float Delay;
        internal readonly float Fall;
        internal readonly float Sway;
        internal readonly float SwayHz;
        internal readonly float Phase;
        internal readonly float Angle;
        internal readonly float Spin;

        internal ConfettiPiece(ConfettiShape shape, int color, Vector2 size, float x, float delay, float fall,
            float sway, float swayHz, float phase, float angle, float spin)
        {
            Shape = shape;
            Color = color;
            Size = size;
            X = x;
            Delay = delay;
            Fall = fall;
            Sway = sway;
            SwayHz = swayHz;
            Phase = phase;
            Angle = angle;
            Spin = spin;
        }
    }

    // 紙吹雪の紙片の決め方と、時刻から位置・角度を出す計算（Unity の物は作らない）。
    internal static class ResultConfetti
    {
        internal const int Count = 70;
        // 領域の上下の外に出す余白
        const float Margin = 80f;

        // 固定の種から作るので、毎回同じ紙吹雪になる。偶数番は伝票の左、奇数番は右に出す。
        internal static ConfettiPiece[] Create()
        {
            var random = new System.Random(218);
            float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
            var pieces = new ConfettiPiece[Count];
            for (int i = 0; i < Count; i++)
            {
                var shape = (ConfettiShape)(i % 3);
                Vector2 size;
                switch (shape)
                {
                    case ConfettiShape.Square:
                        size = Vector2.one * Range(40f, 56f);
                        break;
                    case ConfettiShape.Strip:
                        size = new Vector2(Range(22f, 28f), Range(72f, 104f));
                        break;
                    default:
                        size = Vector2.one * Range(56f, 76f);
                        break;
                }
                float x = i % 2 == 0 ? Range(0.01f, 0.24f) : Range(0.76f, 0.99f);
                float spin = Range(90f, 360f) * (random.Next(2) == 0 ? 1f : -1f);
                pieces[i] = new ConfettiPiece(shape, i % 5, size, x,
                    delay: Range(0f, 0.5f), fall: Range(1.2f, 1.5f),
                    sway: Range(40f, 110f), swayHz: Range(0.8f, 1.6f), phase: Range(0f, 2f * Mathf.PI),
                    angle: Range(0f, 360f), spin: spin);
            }
            return pieces;
        }

        // seconds は紙吹雪が始まってからの秒。まだ出ていない・落ち切ったときは false。position は領域の中心が原点
        internal static bool TryEvaluate(in ConfettiPiece piece, float seconds, Vector2 area, out Vector2 position, out float angle)
        {
            float t = seconds - piece.Delay;
            float u = t / piece.Fall;
            if (u <= 0f || u >= 1f)
            {
                position = Vector2.zero;
                angle = 0f;
                return false;
            }
            // 初速と重力
            float p = 0.3f * u + 0.7f * u * u;
            float y = area.y / 2f + Margin - p * (area.y + 2f * Margin);
            float x = (piece.X - 0.5f) * area.x + piece.Sway * Mathf.Sin(2f * Mathf.PI * piece.SwayHz * t + piece.Phase);
            position = new Vector2(x, y);
            angle = piece.Angle + piece.Spin * t;
            return true;
        }
    }
}
