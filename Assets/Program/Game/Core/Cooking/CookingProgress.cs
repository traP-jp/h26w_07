using System;
using System.Collections.Generic;

namespace Hackathon26Win07.Game.Core.Cooking
{
    internal enum CookingFailure { None, Burn, Overcook }

    // 1回の通常Tickの計算結果。皿への反映と失敗の確定は呼び出し元が行う。
    internal readonly struct CookingProgress
    {
        public int StepIndex { get; }
        public long HeatedTicks { get; }
        public decimal BurnPoints { get; }
        public float Progress { get; }
        public bool IsComplete => Progress >= 1f;
        public CookingFailure Failure { get; }

        private CookingProgress(int stepIndex, long heatedTicks, decimal burnPoints, float progress,
            CookingFailure failure)
        {
            StepIndex = stepIndex;
            HeatedTicks = heatedTicks;
            BurnPoints = burnPoints;
            Progress = progress;
            Failure = failure;
        }

        public static CookingProgress Advance(IReadOnlyList<StepRule> steps, long heatedTicks, decimal burnPoints,
            float temperature, long burnLimitTicks, float recoveryRate, float overcookLimit)
        {
            // 1〜2工程。工程の境界は浮動小数点の進捗を足し込まず、累計の適温Tickで比較する。
            long first = steps[0].RequiredTicks;
            long total = steps.Count == 1 ? first : first + steps[1].RequiredTicks;
            int index = steps.Count == 2 && heatedTicks >= first ? 1 : 0;
            var current = steps[index];
            if (temperature > current.MaxTemperature)
            {
                burnPoints += 1m;
            }
            else
            {
                // 0.1ずつ10回回復した場合も、上限との一致を1Tick遅らせない。
                burnPoints = Math.Max(0m, burnPoints - (decimal)recoveryRate);
                if (temperature >= current.MinTemperature)
                    heatedTicks++;
            }

            // 到達したTickの判定には旧工程の適温を使い、結果から次の工程を公開する。
            if (steps.Count == 2 && heatedTicks >= first)
                index = 1;
            float progress = (float)heatedTicks / total;
            var failure = burnPoints >= burnLimitTicks ? CookingFailure.Burn :
                progress >= overcookLimit ? CookingFailure.Overcook : CookingFailure.None;
            return new CookingProgress(index, heatedTicks, burnPoints, progress, failure);
        }
    }
}
