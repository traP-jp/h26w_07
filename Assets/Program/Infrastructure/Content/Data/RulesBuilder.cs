using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Hackathon26Win07.Game.Core;
using CoreHeat = Hackathon26Win07.Game.Core.HeatLevel;

namespace Hackathon26Win07.Infrastructure.Content
{
    public static class RulesBuilder
    {
        public static GameRules Build(CoreData core, string randomEventPolicyId, Action<string> warn = null)
        {
            const int maxSessionSeconds = 3600;

            long Ticks(decimal seconds, decimal max, string key, bool allowZero = false)
            {
                Require(seconds <= max && (allowZero ? seconds >= 0 : seconds > 0), key);
                decimal exact = seconds * GameRules.TicksPerSecond;
                long rounded = (long)Math.Round(exact, MidpointRounding.AwayFromZero);
                if (!allowZero && rounded == 0)
                    throw ContentIssue.Invalid($"core.{key}", $"balance.json: core.{key} は四捨五入すると 0 Tick になります");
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
            for (int i = 0; i < core.Dishes.Length; i++)
            {
                var dish = core.Dishes[i];
                string path = $"dishes[{i}]";
                Require(dish != null && Regex.IsMatch(dish.Id, @"\A[a-z]+(_[a-z]+)*\z"), $"{path}.id");
                if (dishes.ContainsKey(dish.Id))
                    throw ContentIssue.Invalid($"core.{path}.id", $"balance.json: core.{path}.id {dish.Id} 重複");
                Require(dish.BaseScore >= 0 && dish.BaseScore <= 100000, $"{path}.baseScore");
                Require(dish.Steps.Length is 1 or 2, $"{path}.steps");
                var steps = new List<StepRule>();
                for (int j = 0; j < dish.Steps.Length; j++)
                {
                    var step = dish.Steps[j];
                    string stepPath = $"{path}.steps[{j}]";
                    Require(step != null && !string.IsNullOrWhiteSpace(step.Id) &&
                        !steps.Any(s => s.Id == step.Id), $"{stepPath}.id");
                    var (range, level) = step.Heat switch
                    {
                        HeatLevel.Low => (heat.Low, CoreHeat.Low),
                        HeatLevel.Mid => (heat.Mid, CoreHeat.Mid),
                        HeatLevel.High => (heat.High, CoreHeat.High),
                        _ => throw ContentIssue.Invalid($"core.{stepPath}.heat", $"balance.json: {dish.Id}.{step.Id}.heat")
                    };
                    steps.Add(new StepRule(step.Id, Ticks(step.RequiredSec, 600, $"{stepPath}.requiredSec"),
                        range.MinTemp, range.MaxTemp, level));
                }
                dishes.Add(dish.Id, new DishRule(dish.Id, dish.BaseScore,
                    Ticks(dish.TimeLimitSec, 3600, $"{path}.timeLimitSec"), steps));
            }
            Require(dishes.Count > 0, "dishes");
            // W38 の単品見本だけは抽選設定がなくても読み込める。
            Require(dishes.Count == 1 || core.Difficulty != null, "difficulty");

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
                throw ContentIssue.Invalid("core.heat.maxTemp", "balance.json: core.heat.maxTemp は core.heat.ambientTemp より高くしてください");

            return new GameRules(
                Ticks(core.Session.DurationSec, maxSessionSeconds, "session.durationSec"), randomEventPolicyId,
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
                    InRange(core.Bug.Speed, 0, 100, "bug.speed") / GameRules.TicksPerSecond),
                core.Difficulty == null ? null : BuildDifficulty(core.Difficulty));

            DifficultyRule BuildDifficulty(DifficultyData data)
            {
                static float Rate(decimal value, string key)
                {
                    Require(value >= 0 && value <= 100, $"difficulty.{key}");
                    return (float)(value / 100m);
                }

                // 辞書のキー順ではなく、料理の定義順で抽選区間を割り当てる。
                Require(data.Dishes.Count == core.Dishes.Length, "difficulty.dishes");
                var weights = new List<DishWeight>();
                foreach (var dish in core.Dishes)
                {
                    Require(data.Dishes.TryGetValue(dish.Id, out var weight) && weight != null &&
                        weight.Early >= 0 && weight.Late >= 0, $"difficulty.dishes.{dish.Id}");
                    weights.Add(new DishWeight(dish.Id, weight.Early, weight.Late));
                }
                Require(weights.Any(w => w.Early > 0) && weights.Any(w => w.Late > 0), "difficulty.dishes");
                float time = Rate(data.TimeWeightPct, "timeWeightPct");
                float quality = Rate(data.QualityWeightPct, "qualityWeightPct");
                if (data.TimeWeightPct + data.QualityWeightPct != 100)
                    throw ContentIssue.Invalid("core.difficulty.timeWeightPct",
                        "balance.json: core.difficulty.timeWeightPct + qualityWeightPct は100にします");
                Require(data.FailureThreshold > 0, "difficulty.failureThreshold");
                // 最長の営業の最終 Tick で予告や効果を開始しても、終了 Tick が収まるようにする。
                const long maxDelay = long.MaxValue - maxSessionSeconds * GameRules.TicksPerSecond;
                const decimal maxSeconds = maxDelay / (decimal)GameRules.TicksPerSecond;
                var ice = data.Ice;
                return new DifficultyRule(weights, time, quality, data.FailureThreshold,
                    Rate(data.FailurePenaltyPct, "failurePenaltyPct"),
                    Rate(data.EarlyBugChancePct, "earlyBugChancePct"), Rate(data.LateBugChancePct, "lateBugChancePct"),
                    Rate(data.EarlyFallChancePct, "earlyFallChancePct"), Rate(data.LateFallChancePct, "lateFallChancePct"),
                    Rate(data.OilChancePct, "oilChancePct"), Rate(data.BugTrackingPct, "bugTrackingPct"),
                    Ticks(data.FallIntervalSec, maxSeconds, "difficulty.fallIntervalSec"),
                    Ticks(data.WarningSec, maxSeconds, "difficulty.warningSec"),
                    Ticks(data.ArrivalSec, maxSeconds, "difficulty.arrivalSec"),
                    new IceRule(Rate(ice.PowerMultiplierPct, "ice.powerMultiplierPct"),
                        Ticks(ice.FireSec, maxSeconds, "difficulty.ice.fireSec"),
                        InRange(ice.Cooling, 0, float.MaxValue, "difficulty.ice.cooling"),
                        Ticks(ice.PotSec, maxSeconds, "difficulty.ice.potSec")));
            }
        }

        internal static void ValidateThermometer(HeatRangeData scale, GameRules rules)
        {
            if (scale == null || !(scale.MinTemp < scale.MaxTemp) ||
                float.IsInfinity(scale.MinTemp) || float.IsInfinity(scale.MaxTemp))
                throw ContentIssue.Invalid("presentation.thermometer", "balance.json: presentation.thermometer は有限の minTemp < maxTemp で指定します");

            foreach (var dish in rules.Dishes.Values)
            foreach (var step in dish.Steps)
            {
                if (step.MinTemperature < scale.MinTemp || step.MaxTemperature > scale.MaxTemp)
                    throw ContentIssue.Invalid("presentation.thermometer",
                        $"balance.json: presentation.thermometer に {dish.Id}.{step.Id} の適温帯が収まりません");
            }
        }

        // 加熱しすぎの表示は完成（100%）より後で、焦げの限界より前に始める。
        // 限界以上にすると、煙も振動も出ないまま失敗する。
        internal static void ValidateOverheatDisplay(PresentationData presentation, CoreData core)
        {
            float pct = presentation.OverheatDisplayPct;
            // 範囲の外（NaN・無限大・1000超）は、decimal に直す前に弾く。直すと例外になる値がある。
            // 百分率どうしを decimal で比べ、さらに実行時と同じ float の倍率（表示は pct/100f、焦げは限界/100m）でも比べる。
            // どちらかで境目が限界以上になれば、表示が出る前に失敗する。
            if (!(pct >= 100 && pct <= 1000) ||
                (decimal)pct >= core.Overcook.LimitPct ||
                pct / 100f >= (float)(core.Overcook.LimitPct / 100m))
                throw ContentIssue.Invalid("presentation.overheatDisplayPct",
                    "balance.json: presentation.overheatDisplayPct は 100 以上、core.overcook.limitPct より小さくしてください");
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
            if (!valid) throw ContentIssue.Invalid($"core.{key}", $"balance.json: core.{key} が不正です");
        }
    }
}
