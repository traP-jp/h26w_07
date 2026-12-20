using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 操作の案内（W87）の動き。出てからの秒数だけで決まる。長さは HUD の Canvas（3840×2160）の単位。
    public static class InputHintMotion
    {
        // Period ごとに、DownSeconds で下へ Distance だけ動き、BackSeconds で戻る
        public const float Period = 0.7f;
        public const float DownSeconds = 0.04f;
        public const float BackSeconds = 0.06f;
        public const float Distance = 24f;
        // 戻りの OutBack の係数。行き過ぎは約 4%（約 0.9）
        public const float Overshoot = 1f;

        public const float FadeSeconds = 0.5f;
        public const float MaxAlpha = 0.6f;

        // y のずれ。下が負
        public static float Bounce(float seconds)
        {
            float t = Mathf.Repeat(seconds, Period);
            if (t < DownSeconds) return -Distance * HudEasing.OutQuad(t / DownSeconds);
            t -= DownSeconds;
            return t < BackSeconds ? -Distance * (1f - HudEasing.OutBack(t / BackSeconds, Overshoot)) : 0f;
        }

        public static float FadeAlpha(float seconds) => MaxAlpha * Mathf.Clamp01(seconds / FadeSeconds);
    }
}
