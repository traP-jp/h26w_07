using System;

namespace Hackathon26Win07.Game.Core.Cooking
{
    internal readonly struct IceEffects
    {
        public long FireRemaining { get; }
        public long PotRemaining { get; }

        public IceEffects(long fireRemaining, long potRemaining)
        {
            FireRemaining = fireRemaining;
            PotRemaining = potRemaining;
        }
    }

    internal static class Heating
    {
        // 命中した側の期間だけ更新する。残り時間には現在のTickを含める。
        public static IceEffects AdvanceIce(IceEffects previous, bool hitFire, bool hitPot, IceRule rule) =>
            new IceEffects(hitFire ? rule.FireTicks : Math.Max(0, previous.FireRemaining - 1),
                hitPot ? rule.PotTicks : Math.Max(0, previous.PotRemaining - 1));

        public static float EffectivePower(float setPower, IceEffects effects, IceRule rule) =>
            effects.FireRemaining > 0 ? setPower * rule.PowerMultiplier : setPower;

        public static float Cool(float baseTemperature, IceEffects effects, IceRule rule) =>
            effects.PotRemaining > 0 ? baseTemperature - rule.Cooling : baseTemperature;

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
