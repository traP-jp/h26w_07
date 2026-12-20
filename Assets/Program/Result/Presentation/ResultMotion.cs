using UnityEngine;

namespace Hackathon26Win07.Result
{
    // 結果の数字の動き。行は上から順に遅れて出て、数字は 0 から数え上がってはねる（時間は秒）
    internal static class ResultMotion
    {
        // 行ごとの遅れ
        internal const float Stagger = 0.105f;
        // 不透明になるまで
        internal const float Fade = 0.16f;
        // 数え上げ
        internal const float Count = 0.21f;
        // はね
        internal const float Punch = 0.26f;
        // 下から上がる量（自分の高さの割合）
        internal const float Rise = 0.25f;

        // 最後の行の動きが終わる時刻
        internal static float End(int rows) => (rows - 1) * Stagger + Mathf.Max(Fade, Mathf.Max(Count, Punch));

        internal static float Opacity(float x) => Mathf.Clamp01(x / Fade);

        // 0 から 1 へ、はじめ速く終わりゆっくり
        internal static float CountProgress(float x)
        {
            float t = Mathf.Clamp01(x / Count);
            return 1f - (1f - t) * (1f - t);
        }

        // はじめ 1.2 倍で、揺れながら 1 倍に収まる
        internal static float Scale(float x)
        {
            float t = Mathf.Clamp01(x / Punch);
            return 1f + 0.2f * (1f - t) * (1f - t) * Mathf.Cos(4f * Mathf.PI * t);
        }
    }
}
