namespace Hackathon26Win07.Game.Core.Cooking
{
    internal readonly struct HeatInput
    {
        public Vec2 Pot { get; }
        public Vec2 Fire { get; }
        public float SetPower { get; }
        public IceEffects Previous { get; }
        public bool IceHitFire { get; }
        public bool IceHitPot { get; }

        public HeatInput(Vec2 pot, Vec2 fire, float setPower, IceEffects previous, bool iceHitFire, bool iceHitPot)
        {
            Pot = pot;
            Fire = fire;
            SetPower = setPower;
            Previous = previous;
            IceHitFire = iceHitFire;
            IceHitPot = iceHitPot;
        }
    }

    internal readonly struct HeatResult
    {
        public float SetPower { get; }
        public float EffectivePower { get; }
        public float Temperature { get; }
        public IceEffects Effects { get; }

        public HeatResult(float setPower, float effectivePower, float temperature, IceEffects effects)
        {
            SetPower = setPower;
            EffectivePower = effectivePower;
            Temperature = temperature;
            Effects = effects;
        }
    }

    internal static class CookingDispatcher
    {
        public static float ChangePower(float previous, FireInput input) => Heating.UpdateSetPower(previous, input);

        public static bool IgnitesOil(FallingKind kind, bool hitFire) => HazardResolution.IgnitesOil(kind, hitFire);

        public static BugResolution ResolveBug(int id, bool touchesPot, bool touchesFire, float power,
            GameRules rules) =>
            HazardResolution.ResolveBug(id, touchesPot, touchesFire, power, rules.BugBurnThreshold);

        public static int FlameStage(float effectivePower, GameRules rules)
        {
            for (int i = rules.FlameStages.Count - 1; i > 0; i--)
                if (effectivePower >= rules.FlameStages[i].MinPower)
                    return i;
            return 0;
        }

        public static CookingProgress Advance(DishRule dish, long heatedTicks, decimal heatCredit,
            decimal burnPoints, float temperature, GameRules rules) =>
            Advance(dish, heatedTicks, heatCredit, burnPoints, temperature, rules, rules.CookingTolerance);

        internal static CookingProgress Advance(DishRule dish, long heatedTicks, decimal heatCredit,
            decimal burnPoints, float temperature, GameRules rules, CookingToleranceRule tolerance) =>
            CookingProgress.Advance(dish.Steps, heatedTicks, heatCredit, burnPoints, temperature,
                rules.BurnLimitTicks, rules.BurnRecoveryRate, rules.OvercookLimit, tolerance);

        public static HeatResult Heat(HeatInput input, IceRule ice, float ambientTemperature,
            float maximumTemperature, float heatingRange)
        {
            var effects = Heating.AdvanceIce(input.Previous, input.IceHitFire, input.IceHitPot, ice);
            float power = Heating.EffectivePower(input.SetPower, effects, ice);
            float temperature = Heating.CalculateBaseTemperature(input.Pot, input.Fire, power,
                ambientTemperature, maximumTemperature, heatingRange);
            return new HeatResult(input.SetPower, power, Heating.Cool(temperature, effects, ice), effects);
        }
    }
}
