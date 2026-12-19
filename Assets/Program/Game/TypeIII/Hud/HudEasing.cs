using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // HUD の動きに使うイージング。t は 0〜1 に収めてから使う（範囲外は端の値）。
    internal static class HudEasing
    {
        // 標準の OutBack の係数。最大の行き過ぎは約 10%
        internal const float StandardBack = 1.70158f;

        // 行き過ぎの最大は 4c³ / (27(c+1)²)。c = 2.165 で約 15%、c = 1.5 で約 8%
        internal static float OutBack(float t, float overshoot)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
        }

        internal static float OutQuad(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t);
        }

        internal static float OutCubic(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }

        internal static float InQuad(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t;
        }
    }
}
