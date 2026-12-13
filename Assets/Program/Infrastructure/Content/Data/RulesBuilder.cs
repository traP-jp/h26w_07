using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Infrastructure.Content
{
    public static class RulesBuilder
    {
        public static GameRules Build(CoreData core, string randomEventPolicyId, Action<string> warn = null)
        {
            long Ticks(decimal seconds, int max, string key, bool allowZero = false)
            {
                Require(seconds <= max && (allowZero ? seconds >= 0 : seconds > 0), key);
                decimal exact = seconds * GameRules.TicksPerSecond;
                long rounded = (long)Math.Round(exact, MidpointRounding.AwayFromZero);
                if (!allowZero && rounded == 0)
                    throw new InvalidDataException($"balance.json: core.{key} は四捨五入すると 0 Tick になります");
                if (exact != rounded)
                    warn?.Invoke($"balance.json: core.{key} を {rounded} Tick に四捨五入しました");
                return rounded;
            }

            var heat = core.HeatLevels;
            CheckRange(heat.Low, "low");
            CheckRange(heat.Mid, "mid");
            CheckRange(heat.High, "high");
            Require(heat.Low.MinTemp < heat.Mid.MinTemp && heat.Mid.MinTemp < heat.High.MinTemp &&
                heat.Low.MaxTemp < heat.Mid.MaxTemp && heat.Mid.MaxTemp < heat.High.MaxTemp, "heatLevels");

            var dishes = new Dictionary<string, DishRule>(StringComparer.Ordinal);
            foreach (var dish in core.Dishes)
            {
                Require(dish != null && Regex.IsMatch(dish.Id, @"\A[a-z]+(_[a-z]+)*\z"), "dishes.id");
                Require(!dishes.ContainsKey(dish.Id), $"dishes.id {dish.Id} 重複");
                Require(dish.BaseScore >= 0 && dish.BaseScore <= 100000, $"{dish.Id}.baseScore");
                Require(dish.Steps.Length is 1 or 2, $"{dish.Id}.steps");
                var steps = new List<StepRule>();
                foreach (var step in dish.Steps)
                {
                    Require(step != null && !string.IsNullOrWhiteSpace(step.Id) &&
                        !steps.Any(s => s.Id == step.Id), $"{dish.Id}.steps.id");
                    var range = step.Heat switch
                    {
                        HeatLevel.Low => heat.Low,
                        HeatLevel.Mid => heat.Mid,
                        HeatLevel.High => heat.High,
                        _ => throw new InvalidDataException($"balance.json: {dish.Id}.{step.Id}.heat")
                    };
                    steps.Add(new StepRule(step.Id, Ticks(step.RequiredSec, 600, $"{dish.Id}.{step.Id}.requiredSec"),
                        range.MinTemp, range.MaxTemp));
                }
                dishes.Add(dish.Id, new DishRule(dish.Id, dish.BaseScore,
                    Ticks(dish.TimeLimitSec, 3600, $"{dish.Id}.timeLimitSec"), steps));
            }
            Require(dishes.Count > 0, "dishes");

            // D07 で炎は4段階、最大段階だけが虫を焼ける。
            Require(core.FlameStages.Length == 4, "flameStages");
            var flames = new FlameStageRule[core.FlameStages.Length];
            for (int i = 0; i < flames.Length; i++)
            {
                var stage = core.FlameStages[i];
                Require(stage != null && stage.BurnsBugs == (i == flames.Length - 1), $"flameStages[{i}].burnsBugs");
                var power = Fraction(stage.MinPowerPct, $"flameStages[{i}].minPowerPct");
                Require(i == 0 ? power == 0 : power > flames[i - 1].MinPower, $"flameStages[{i}].minPowerPct");
                flames[i] = new FlameStageRule(power, stage.BurnsBugs);
            }

            Require(core.Session.DurationSec >= 1, "session.durationSec");
            Require(core.Overcook.LimitPct > 100 && core.Overcook.LimitPct <= 1000, "overcook.limitPct");
            Require(core.Quality.BugPenaltyPct >= 0 && core.Quality.BugPenaltyPct <= 100, "quality.bugPenaltyPct");
            float ambientTemp = InRange(core.Heat.AmbientTemp, -50, 1000, "heat.ambientTemp");
            float maxTemp = InRange(core.Heat.MaxTemp, 0, 1000, "heat.maxTemp");
            if (maxTemp <= ambientTemp)
                throw new InvalidDataException("balance.json: core.heat.maxTemp は core.heat.ambientTemp より高くしてください");

            return new GameRules(
                Ticks(core.Session.DurationSec, 3600, "session.durationSec"), randomEventPolicyId,
                InRange(core.Board.Width, 1, 100, "board.width"), InRange(core.Board.Depth, 1, 100, "board.depth"),
                Speed(core.Movement.PotSpeed, "movement.potSpeed"), Speed(core.Movement.FireSpeed, "movement.fireSpeed"),
                ambientTemp, maxTemp,
                InRange(core.Heat.ReachDistance, float.Epsilon, 100, "heat.reachDistance"),
                dishes.Values, flames,
                Ticks(core.Burn.LimitSec, 600, "burn.limitSec"),
                InRange(core.Burn.RecoveryRate, 0, 10, "burn.recoveryRate"),
                // Tick 比と同じ丸めになるよう、百分率の変換後に一度だけ float にする。
                (float)(core.Overcook.LimitPct / 100m),
                core.Quality.BugPenaltyPct / 100m,
                Ticks(core.Customer.ReactionSec, 60, "customer.reactionSec", allowZero: true),
                new BugRule(Ticks(core.Bug.SpawnIntervalSec, 600, "bug.spawnIntervalSec"),
                    Ticks(core.Bug.LifetimeSec, 600, "bug.lifetimeSec"),
                    InRange(core.Bug.Speed, 0, 100, "bug.speed") / GameRules.TicksPerSecond));
        }

        static void CheckRange(HeatRangeData range, string level)
        {
            Require(range.MinTemp >= -50 && range.MaxTemp <= 1000 && range.MinTemp < range.MaxTemp,
                $"heatLevels.{level}");
        }

        static float Speed(float value, string key)
            => InRange(value, float.Epsilon, 100, key) / GameRules.TicksPerSecond;

        static float Fraction(float value, string key) => InRange(value, 0, 100, key) / 100f;

        static float InRange(float value, float min, float max, string key)
        {
            Require(value >= min && value <= max, key);
            return value;
        }

        static void Require(bool valid, string key)
        {
            if (!valid) throw new InvalidDataException($"balance.json: core.{key} が不正です");
        }
    }
}
