using System;
using System.Collections.Generic;
using System.Linq;

namespace Hackathon26Win07.Game.Core
{
    public sealed class GameRules
    {
        public const int TicksPerSecond = 60;

        public long DurationTicks { get; }
        public string RandomEventPolicyId { get; }
        public float BoardWidth { get; }
        public float BoardDepth { get; }
        public float PotSpeedPerTick { get; }
        public float FireSpeedPerTick { get; }
        public float AmbientTemperature { get; }
        public float MaximumTemperature { get; }
        public float HeatingRange { get; }
        public IReadOnlyDictionary<string, DishRule> Dishes { get; }
        public IReadOnlyList<FlameStageRule> FlameStages { get; }
        public float BugBurnThreshold => FlameStages.Count == 0 ? 0f : FlameStages[FlameStages.Count - 1].MinPower;
        public long BurnLimitTicks { get; }
        public float BurnRecoveryRate { get; }
        public float OvercookLimit { get; }
        // 品質を下げない進捗の上限（猶予の境目。進捗の比で、1 = 完成）。1 以上。
        // 100% を超えてもここまでは完成と同じ品質で、超えた分だけ下がる。加熱しすぎの演出もここを超えてから出す。
        // 読み込んだ小数のまま持ち、品質の計算で丸め直さない。
        public decimal OvercookGrace { get; }
        public decimal BugPenalty { get; }
        public long CustomerReactionTicks { get; }
        public BugRule Bug { get; }
        public DifficultyRule Difficulty { get; }
        // 適温から少し外れたときの調理（仕様書 6.2）。default は許容幅なし（適温の外では進まない）。
        public CookingToleranceRule CookingTolerance { get; }

        public GameRules(long durationTicks, string randomEventPolicyId, float boardWidth, float boardDepth)
            : this(durationTicks, randomEventPolicyId, boardWidth, boardDepth, 0, 0, 0, 0, 0,
                Array.Empty<DishRule>(), Array.Empty<FlameStageRule>(), 0, 0, 0, 0, 0, default)
        {
        }

        public GameRules(long durationTicks, string randomEventPolicyId, float boardWidth, float boardDepth,
            float potSpeedPerTick, float fireSpeedPerTick, float ambientTemperature, float maximumTemperature,
            float heatingRange, IEnumerable<DishRule> dishes, IEnumerable<FlameStageRule> flameStages,
            long burnLimitTicks, float burnRecoveryRate, float overcookLimit, decimal bugPenalty,
            long customerReactionTicks, BugRule bug, DifficultyRule difficulty = null, decimal overcookGrace = 1m,
            CookingToleranceRule cookingTolerance = default)
        {
            DurationTicks = durationTicks > 0 ? durationTicks : throw new ArgumentOutOfRangeException(nameof(durationTicks));
            if (!(boardWidth > 0f) || float.IsInfinity(boardWidth)) throw new ArgumentOutOfRangeException(nameof(boardWidth));
            if (!(boardDepth > 0f) || float.IsInfinity(boardDepth)) throw new ArgumentOutOfRangeException(nameof(boardDepth));
            if (overcookGrace < 1m) throw new ArgumentOutOfRangeException(nameof(overcookGrace));
            RandomEventPolicyId = randomEventPolicyId ?? throw new ArgumentNullException(nameof(randomEventPolicyId));
            BoardWidth = boardWidth;
            BoardDepth = boardDepth;
            PotSpeedPerTick = potSpeedPerTick;
            FireSpeedPerTick = fireSpeedPerTick;
            AmbientTemperature = ambientTemperature;
            MaximumTemperature = maximumTemperature;
            HeatingRange = heatingRange;
            Dishes = new SnapshotDictionary<DishRule>(dishes.Select(d => new KeyValuePair<string, DishRule>(d.Id, d)));
            FlameStages = new SnapshotList<FlameStageRule>(flameStages);
            BurnLimitTicks = burnLimitTicks;
            BurnRecoveryRate = burnRecoveryRate;
            OvercookLimit = overcookLimit;
            OvercookGrace = overcookGrace;
            BugPenalty = bugPenalty;
            CustomerReactionTicks = customerReactionTicks;
            Bug = bug;
            if (difficulty != null)
            {
                foreach (var candidate in difficulty.Dishes)
                {
                    if (!Dishes.ContainsKey(candidate.Id))
                        throw new ArgumentException($"抽選候補の料理IDが未定義です（{candidate.Id}）。", nameof(difficulty));
                }
            }
            Difficulty = difficulty;
            CookingTolerance = cookingTolerance;
        }
    }

    public readonly struct FlameStageRule
    {
        public float MinPower { get; }
        public bool BurnsBugs { get; }

        public FlameStageRule(float minPower, bool burnsBugs)
        {
            MinPower = minPower;
            BurnsBugs = burnsBugs;
        }
    }

    public readonly struct BugRule
    {
        public long SpawnIntervalTicks { get; }
        public long LifetimeTicks { get; }
        public float SpeedPerTick { get; }

        public BugRule(long spawnIntervalTicks, long lifetimeTicks, float speedPerTick)
        {
            SpawnIntervalTicks = spawnIntervalTicks;
            LifetimeTicks = lifetimeTicks;
            SpeedPerTick = speedPerTick;
        }
    }

    // 適温から外れたときの調理（仕様書 6.2）。default は許容幅なし（今までどおり、適温の外では進まない）。
    // 100℃の上限は制作データの検証（RulesBuilder）で見る。
    public readonly struct CookingToleranceRule
    {
        // 適温の下限から下へ何℃まで進めるか。
        public float LowTemperature { get; }
        // 低温の許容幅の中で進む速さ（通常を1とする比、0〜1）。
        public decimal LowSpeed { get; }
        // 適温の上限から上へ何℃まで進めるか（焦げポイントはたまる）。
        public float HighTemperature { get; }

        public CookingToleranceRule(float lowTemperature, decimal lowSpeed, float highTemperature)
        {
            if (!(lowTemperature >= 0f) || float.IsInfinity(lowTemperature))
                throw new ArgumentOutOfRangeException(nameof(lowTemperature));
            if (lowSpeed < 0m || lowSpeed > 1m) throw new ArgumentOutOfRangeException(nameof(lowSpeed));
            if (!(highTemperature >= 0f) || float.IsInfinity(highTemperature))
                throw new ArgumentOutOfRangeException(nameof(highTemperature));
            LowTemperature = lowTemperature;
            LowSpeed = lowSpeed;
            HighTemperature = highTemperature;
        }
    }
}
