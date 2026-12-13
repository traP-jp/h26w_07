using System;

namespace Hackathon26Win07.Game.Core.Cooking
{
    internal static class Heating
    {
        public static float UpdateSetPower(float currentPower, FireInput input)
        {
            float requested = input.PowerTarget ?? (currentPower + input.PowerDelta);
            return Math.Clamp(requested, 0f, 1f);
        }

        // 実効火力は呼び出し元が確定する。鍋の冷却量は返した基準温度から差し引く。
        public static float CalculateBaseTemperature(Vec2 pot, Vec2 fire, float effectivePower,
            float ambientTemperature, float maximumTemperature, float heatingRange)
        {
            double x = (double)pot.X - fire.X;
            double z = (double)pot.Z - fire.Z;
            double distance = Math.Sqrt(x * x + z * z);
            double heat = effectivePower * Math.Max(0d, 1d - distance / heatingRange);
            return (float)(ambientTemperature * (1d - heat) + maximumTemperature * heat);
        }
    }
}
