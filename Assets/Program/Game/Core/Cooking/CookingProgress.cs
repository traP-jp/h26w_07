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
        // 低温の許容幅でたまった1 Tick 未満の端数（0 以上 1 未満）。
        public decimal HeatCredit { get; }
        // この Tick で加熱が進んだか（端数だけ進んだ Tick も含む）。
        public bool Heated { get; }
        public float Progress { get; }
        public bool IsComplete => Progress >= 1f;
        public CookingFailure Failure { get; }

        private CookingProgress(int stepIndex, long heatedTicks, decimal heatCredit, decimal burnPoints,
            bool heated, float progress, CookingFailure failure)
        {
            StepIndex = stepIndex;
            HeatedTicks = heatedTicks;
            HeatCredit = heatCredit;
            BurnPoints = burnPoints;
            Heated = heated;
            Progress = progress;
            Failure = failure;
        }

        public static CookingProgress Advance(IReadOnlyList<StepRule> steps, long heatedTicks, decimal burnPoints,
            float temperature, long burnLimitTicks, float recoveryRate, float overcookLimit) =>
            Advance(steps, heatedTicks, 0m, burnPoints, temperature, burnLimitTicks, recoveryRate, overcookLimit,
                default);

        public static CookingProgress Advance(IReadOnlyList<StepRule> steps, long heatedTicks, decimal heatCredit,
            decimal burnPoints, float temperature, long burnLimitTicks, float recoveryRate, float overcookLimit,
            CookingToleranceRule tolerance)
        {
            // 1〜2工程。工程の境界は浮動小数点の進捗を足し込まず、累計の適温Tickで比較する。
            long first = steps[0].RequiredTicks;
            long total = steps.Count == 1 ? first : first + steps[1].RequiredTicks;
            int index = steps.Count == 2 && heatedTicks >= first ? 1 : 0;
            var current = steps[index];
            // 許容幅（仕様書 6.2）。既定（0）では low == 下限、high == 上限なので、許容幅の枝には入らない。
            float low = current.MinTemperature - tolerance.LowTemperature;
            float high = current.MaxTemperature + tolerance.HighTemperature;
            bool heated = false;
            if (temperature > current.MaxTemperature)
            {
                burnPoints += 1m;
                // 高温側（上限 < 温度 ≤ 上限 + 許容幅）は通常の速さで進み、焦げポイントもたまる。
                if (temperature <= high)
                {
                    heatedTicks++;
                    heated = true;
                }
            }
            else
            {
                // 0.1ずつ10回回復した場合も、上限との一致を1Tick遅らせない。
                burnPoints = Math.Max(0m, burnPoints - (decimal)recoveryRate);
                if (temperature >= current.MinTemperature)
                {
                    heatedTicks++;
                    heated = true;
                }
                else if (temperature >= low && tolerance.LowSpeed > 0m)
                {
                    // 低温側（下限 − 許容幅 ≤ 温度 < 下限）は端数を持ち越し、1にそろった Tick で1進める。
                    heatCredit += tolerance.LowSpeed;
                    heated = true;
                    if (heatCredit >= 1m)
                    {
                        heatedTicks++;
                        heatCredit -= 1m;
                    }
                }
            }

            // 到達したTickの判定には旧工程の適温を使い、結果から次の工程を公開する。
            if (steps.Count == 2 && heatedTicks >= first)
                index = 1;
            float progress = (float)heatedTicks / total;
            var failure = burnPoints >= burnLimitTicks ? CookingFailure.Burn :
                progress >= overcookLimit ? CookingFailure.Overcook : CookingFailure.None;
            return new CookingProgress(index, heatedTicks, heatCredit, burnPoints, heated, progress, failure);
        }
    }
}
