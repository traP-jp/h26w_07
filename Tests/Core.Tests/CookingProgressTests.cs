using Hackathon26Win07.Game.Core.Cooking;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class CookingProgressTests
    {
        private static readonly StepRule[] Single = { new StepRule("cook", 10, 120f, 160f) };
        private static readonly StepRule[] Two =
        {
            new StepRule("first", 3, 120f, 160f),
            new StepRule("last", 7, 170f, 200f)
        };
        // 試遊用の値（低温 15℃・50%、高温 10℃）。Single なら低温側は [105, 120)、高温側は (160, 170]。
        private static readonly CookingToleranceRule Playtest = new CookingToleranceRule(15f, 0.5m, 10f);

        [TestCase(119f, 4, 1.5)]
        [TestCase(120f, 5, 1.5)]
        [TestCase(121f, 5, 1.5)]
        [TestCase(159f, 5, 1.5)]
        [TestCase(160f, 5, 1.5)]
        [TestCase(161f, 4, 3)]
        [Category("C02-01")]
        public void AppliesBothInclusiveBounds(float temperature, int heatedTicks, double burnPoints)
        {
            var result = CookingProgress.Advance(Single, 4, 2, temperature, 6, 0.5f, 1.5f);
            Assert.That(result.HeatedTicks, Is.EqualTo(heatedTicks));
            Assert.That(result.BurnPoints, Is.EqualTo(burnPoints));
            Assert.That(result.Failure, Is.EqualTo(CookingFailure.None));
        }

        [TestCase(0f, 0.25)]
        [TestCase(1f, 0)]
        [Category("C02-01")]
        public void RecoveryStopsAtZeroAndCanBeDisabled(float rate, double expected)
        {
            var result = CookingProgress.Advance(Single, 0, 0.25m, 10f, 4, rate, 1.2f);
            Assert.That(result.BurnPoints, Is.EqualTo(expected));
            Assert.That(result.HeatedTicks, Is.Zero);
        }

        [Test, Category("C02-02")]
        public void SwitchesOnceAndUsesNextStepTemperatureOnTheNextTick()
        {
            // C01の出力を使う。環境20℃、最大220℃、中心一致、実効火力0.6で140℃。
            float temperature = Heating.CalculateBaseTemperature(default, default, 0.6f, 20f, 220f, 5f);
            Assert.That(temperature, Is.EqualTo(140f));
            var before = CookingProgress.Advance(Two, 1, 1, temperature, 4, 1f, 1.2f);
            Assert.That(before.StepIndex, Is.Zero);
            Assert.That(before.Progress, Is.EqualTo(0.2f));
            var switched = CookingProgress.Advance(Two, before.HeatedTicks, before.BurnPoints,
                temperature, 4, 1f, 1.2f);
            Assert.That(switched.StepIndex, Is.EqualTo(1));
            Assert.That(switched.Progress, Is.EqualTo(0.3f));
            Assert.That(switched.IsComplete, Is.False);
            var stopped = CookingProgress.Advance(Two, switched.HeatedTicks, switched.BurnPoints,
                temperature, 4, 1f, 1.2f);
            Assert.That(stopped.HeatedTicks, Is.EqualTo(3));
            Assert.That(stopped.BurnPoints, Is.Zero);
            var resumed = CookingProgress.Advance(Two, stopped.HeatedTicks, stopped.BurnPoints,
                170f, 4, 1f, 1.2f);
            Assert.That(resumed.Progress, Is.EqualTo(0.4f));
        }

        [TestCase(8, 0.9f, false)]
        [TestCase(9, 1f, true)]
        [TestCase(10, 1.1f, true)]
        [Category("C02-03")]
        public void FinalStepKeepsHeatingBeyondCompletion(int ticks, float progress, bool complete)
        {
            var result = CookingProgress.Advance(Two, ticks, 0, 200f, 4, 1f, 1.2f);
            Assert.That(result.StepIndex, Is.EqualTo(1));
            Assert.That(result.Progress, Is.EqualTo(progress));
            Assert.That(result.IsComplete, Is.EqualTo(complete));
            Assert.That(result.Failure, Is.EqualTo(CookingFailure.None));
        }

        [TestCase(2.75, false)]
        [TestCase(3, true)]
        [TestCase(3.25, true)]
        [Category("C02-04")]
        public void BurnLimitUsesUpdatedPoints(double before, bool failed)
        {
            var result = CookingProgress.Advance(Single, 8, (decimal)before, 161f, 4, 1f, 1.2f);
            Assert.That(result.BurnPoints, Is.EqualTo(before + 1));
            Assert.That(result.HeatedTicks, Is.EqualTo(8));
            Assert.That(result.Failure, Is.EqualTo(failed ? CookingFailure.Burn : CookingFailure.None));
        }

        [Test, Category("C02-04")]
        public void FractionalRecoveryDoesNotPostponeBurnByOneTick()
        {
            var state = CookingProgress.Advance(Single, 0, 0, 161f, 60, 0.1f, 1.2f);
            state = CookingProgress.Advance(Single, 0, state.BurnPoints, 161f, 60, 0.1f, 1.2f);
            for (int i = 0; i < 10; i++)
                state = CookingProgress.Advance(Single, 0, state.BurnPoints, 119f, 60, 0.1f, 1.2f);

            for (int i = 0; i < 58; i++)
                state = CookingProgress.Advance(Single, 0, state.BurnPoints, 161f, 60, 0.1f, 1.2f);
            Assert.That(state.Failure, Is.EqualTo(CookingFailure.None));
            state = CookingProgress.Advance(Single, 0, state.BurnPoints, 161f, 60, 0.1f, 1.2f);
            Assert.That(state.Failure, Is.EqualTo(CookingFailure.Burn));
            Assert.That(state.BurnPoints, Is.EqualTo(60));
        }

        [TestCase(0)]
        [TestCase(-1)]
        [Category("C02-02")]
        public void RequiredTicksMustBePositive(int ticks)
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new StepRule("cook", ticks, 120f, 160f));
        }

        [Test, Category("C02-04")]
        public void FractionalPercentLimitIncludesEquality()
        {
            var steps = new[] { new StepRule("cook", 375, 120f, 160f) };
            var result = CookingProgress.Advance(steps, 452, 0, 140f, 4, 1f, 1.208f);
            Assert.That(result.Progress, Is.EqualTo(1.208f));
            Assert.That(result.Failure, Is.EqualTo(CookingFailure.Overcook));
        }

        [TestCase(1.21f, false)]
        [TestCase(1.20f, true)]
        [TestCase(1.19f, true)]
        [Category("C02-04")]
        public void OvercookLimitUsesTotalRequiredTicks(float limit, bool failed)
        {
            var result = CookingProgress.Advance(Two, 11, 1, 180f, 4, 1f, limit);
            Assert.That(result.Progress, Is.EqualTo(1.2f));
            Assert.That(result.BurnPoints, Is.Zero);
            Assert.That(result.Failure, Is.EqualTo(failed ? CookingFailure.Overcook : CookingFailure.None));
        }

        // 低温側（下限 − 許容幅 ≤ 温度 < 下限）は低温の速さで進み、焦げポイントは回復する。境目ちょうどは中、下限は適温。
        [TestCase(104f, 4, 0, 1.5, false)]
        [TestCase(105f, 4, 0.5, 1.5, true)]
        [TestCase(119f, 4, 0.5, 1.5, true)]
        [TestCase(120f, 5, 0, 1.5, true)]
        [Category("C02-05")]
        public void LowToleranceAdvancesAtTheLowSpeedFromItsInclusiveEdge(float temperature, int heatedTicks,
            double heatCredit, double burnPoints, bool heated)
        {
            var result = CookingProgress.Advance(Single, 4, 0m, 2, temperature, 6, 0.5f, 1.5f, Playtest);
            Assert.That(result.HeatedTicks, Is.EqualTo(heatedTicks));
            Assert.That(result.HeatCredit, Is.EqualTo((decimal)heatCredit));
            Assert.That(result.BurnPoints, Is.EqualTo(burnPoints));
            Assert.That(result.Heated, Is.EqualTo(heated));
            Assert.That(result.Failure, Is.EqualTo(CookingFailure.None));
        }

        // 1 Tick 未満の端数を持ち越し、1にそろった Tick で加熱済み Tick を1増やす。
        [Test, Category("C02-05")]
        public void LowSpeedCarriesTheFractionAcrossTicks()
        {
            // (a) 50% で2回
            var first = CookingProgress.Advance(Single, 0, 0m, 0, 110f, 6, 0.5f, 1.5f, Playtest);
            Assert.That((first.HeatedTicks, first.HeatCredit), Is.EqualTo((0L, 0.5m)));
            var second = CookingProgress.Advance(Single, first.HeatedTicks, first.HeatCredit, first.BurnPoints,
                110f, 6, 0.5f, 1.5f, Playtest);
            Assert.That((second.HeatedTicks, second.HeatCredit), Is.EqualTo((1L, 0m)));

            // (b) 30% で10回。decimal なので誤差なく3にそろう。
            var slow = new CookingToleranceRule(15f, 0.3m, 0f);
            var state = CookingProgress.Advance(Single, 0, 0m, 0, 110f, 6, 0.5f, 1.5f, slow);
            for (int i = 1; i < 10; i++)
                state = CookingProgress.Advance(Single, state.HeatedTicks, state.HeatCredit, state.BurnPoints,
                    110f, 6, 0.5f, 1.5f, slow);
            Assert.That(state.HeatedTicks, Is.EqualTo(3));
            Assert.That(state.HeatCredit, Is.EqualTo(0m));

            // (c) 100% なら毎回1ずつ進み、端数は残らない。
            var full = new CookingToleranceRule(15f, 1m, 0f);
            long ticks = 0;
            decimal credit = 0m, burn = 0m;
            for (int i = 1; i <= 3; i++)
            {
                var step = CookingProgress.Advance(Single, ticks, credit, burn, 110f, 6, 0.5f, 1.5f, full);
                Assert.That(step.HeatedTicks, Is.EqualTo(ticks + 1));
                Assert.That(step.HeatCredit, Is.EqualTo(0m));
                ticks = step.HeatedTicks;
                credit = step.HeatCredit;
                burn = step.BurnPoints;
            }

            // (d) 適温では端数を使わず、消しもしない。
            var normal = CookingProgress.Advance(Single, 4, 0.5m, 0, 140f, 6, 0.5f, 1.5f, Playtest);
            Assert.That(normal.HeatedTicks, Is.EqualTo(5));
            Assert.That(normal.HeatCredit, Is.EqualTo(0.5m));
        }

        // 速さ0なら許容幅の中でも進まず、調理中として扱わない（回復はする）。
        [Test, Category("C02-05")]
        public void ZeroLowSpeedNeitherAdvancesNorCountsAsHeating()
        {
            var result = CookingProgress.Advance(Single, 4, 0m, 2, 110f, 6, 0.5f, 1.5f,
                new CookingToleranceRule(15f, 0m, 0f));
            Assert.That(result.HeatedTicks, Is.EqualTo(4));
            Assert.That(result.HeatCredit, Is.EqualTo(0m));
            Assert.That(result.Heated, Is.False);
            Assert.That(result.BurnPoints, Is.EqualTo(1.5m));
        }

        // 工程が切り替わる Tick は旧工程の許容幅で判定し、次の Tick から新しい工程の許容幅を使う。
        [Test, Category("C02-05")]
        public void LowToleranceUsesTheOldStepOnTheSwitchingTick()
        {
            var switched = CookingProgress.Advance(Two, 2, 0.5m, 0, 110f, 6, 0.5f, 1.5f, Playtest);
            Assert.That(switched.HeatedTicks, Is.EqualTo(3));
            Assert.That(switched.HeatCredit, Is.EqualTo(0m));
            Assert.That(switched.StepIndex, Is.EqualTo(1));

            var outside = CookingProgress.Advance(Two, switched.HeatedTicks, switched.HeatCredit,
                switched.BurnPoints, 110f, 6, 0.5f, 1.5f, Playtest);
            Assert.That(outside.HeatedTicks, Is.EqualTo(3));
            Assert.That(outside.Heated, Is.False);

            var inside = CookingProgress.Advance(Two, outside.HeatedTicks, outside.HeatCredit,
                outside.BurnPoints, 160f, 6, 0.5f, 1.5f, Playtest);
            Assert.That(inside.HeatedTicks, Is.EqualTo(3));
            Assert.That(inside.HeatCredit, Is.EqualTo(0.5m));
            Assert.That(inside.Heated, Is.True);
        }

        // 高温側（上限 < 温度 ≤ 上限 + 許容幅）は通常の速さで進み、焦げポイントも1たまる。
        [TestCase(160f, 5, 1.5, true)]
        [TestCase(161f, 5, 3, true)]
        [TestCase(170f, 5, 3, true)]
        [TestCase(171f, 4, 3, false)]
        [Category("C02-06")]
        public void HighToleranceAdvancesAtNormalSpeedWhileBurning(float temperature, int heatedTicks,
            double burnPoints, bool heated)
        {
            var result = CookingProgress.Advance(Single, 4, 0m, 2, temperature, 6, 0.5f, 1.5f, Playtest);
            Assert.That(result.HeatedTicks, Is.EqualTo(heatedTicks));
            Assert.That(result.BurnPoints, Is.EqualTo(burnPoints));
            Assert.That(result.Heated, Is.EqualTo(heated));
            Assert.That(result.HeatCredit, Is.EqualTo(0m));
            Assert.That(result.Failure, Is.EqualTo(CookingFailure.None));
        }

        // 高温側でも加熱しすぎになる。同じ Tick に両方が上限に達したら、今までどおり焦げを先にする。
        [Test, Category("C02-06")]
        public void HighToleranceBurnTakesPrecedenceOverOvercookOnTheSameTick()
        {
            var both = CookingProgress.Advance(Single, 14, 0m, 5, 165f, 6, 0.5f, 1.5f, Playtest);
            Assert.That(both.HeatedTicks, Is.EqualTo(15));
            Assert.That(both.Progress, Is.EqualTo(1.5f));
            Assert.That(both.BurnPoints, Is.EqualTo(6m));
            Assert.That(both.Failure, Is.EqualTo(CookingFailure.Burn));

            var overcook = CookingProgress.Advance(Single, 14, 0m, 0, 165f, 6, 0.5f, 1.5f, Playtest);
            Assert.That(overcook.BurnPoints, Is.EqualTo(1m));
            Assert.That(overcook.Failure, Is.EqualTo(CookingFailure.Overcook));

            var before = CookingProgress.Advance(Single, 13, 0m, 0, 165f, 6, 0.5f, 1.5f, Playtest);
            Assert.That(before.Progress, Is.EqualTo(1.4f));
            Assert.That(before.Failure, Is.EqualTo(CookingFailure.None));
        }

        // 工程が切り替わる Tick は旧工程の上限で判定し、次の Tick から新しい工程の範囲を使う。
        [Test, Category("C02-06")]
        public void HighToleranceUsesTheOldStepOnTheSwitchingTick()
        {
            var switched = CookingProgress.Advance(Two, 2, 0m, 0, 165f, 6, 1f, 1.5f, Playtest);
            Assert.That(switched.HeatedTicks, Is.EqualTo(3));
            Assert.That(switched.StepIndex, Is.EqualTo(1));
            Assert.That(switched.BurnPoints, Is.EqualTo(1m));

            var next = CookingProgress.Advance(Two, switched.HeatedTicks, switched.HeatCredit,
                switched.BurnPoints, 165f, 6, 1f, 1.5f, Playtest);
            Assert.That(next.HeatedTicks, Is.EqualTo(3));
            Assert.That(next.HeatCredit, Is.EqualTo(0.5m));
            Assert.That(next.BurnPoints, Is.EqualTo(0m));
        }

        // 既定（許容幅なし）の9引数版は、許容幅を入れる前の計算と同じ結果になる。
        // 7引数版は9引数版を呼ぶだけなので、比べる相手は下の Original（変更前の本体の写し）にする。
        [Test, Category("C02-05"), Category("C02-06")]
        public void DefaultToleranceMatchesTheOriginalAdvance()
        {
            float[] temperatures = { 100f, 119f, 120f, 140f, 160f, 161f, 170f, 171f, 200f };
            long[] heated = { 0, 2, 9, 14 };
            decimal[] burns = { 0m, 2m };
            foreach (var steps in new[] { Single, Two })
            foreach (float temperature in temperatures)
            foreach (long ticks in heated)
            foreach (decimal burn in burns)
            {
                var original = Original(steps, ticks, burn, temperature, 6, 0.5f, 1.5f);
                var tolerant = CookingProgress.Advance(steps, ticks, 0m, burn, temperature, 6, 0.5f, 1.5f, default);
                string label = $"{steps.Length}工程 {temperature}℃ {ticks}Tick 焦げ{burn}";
                Assert.That(tolerant.HeatedTicks, Is.EqualTo(original.HeatedTicks), label);
                Assert.That(tolerant.BurnPoints, Is.EqualTo(original.BurnPoints), label);
                Assert.That(tolerant.StepIndex, Is.EqualTo(original.StepIndex), label);
                Assert.That(tolerant.Progress, Is.EqualTo(original.Progress), label);
                Assert.That(tolerant.Failure, Is.EqualTo(original.Failure), label);
                Assert.That(tolerant.HeatCredit, Is.EqualTo(0m), label);
                Assert.That(tolerant.Heated, Is.EqualTo(tolerant.HeatedTicks > ticks), label);
            }
        }

        // 許容幅を入れる前（5966588）の CookingProgress.Advance の本体の写し。実装を変えても、これは変えない。
        private static (int StepIndex, long HeatedTicks, decimal BurnPoints, float Progress, CookingFailure Failure)
            Original(StepRule[] steps, long heatedTicks, decimal burnPoints, float temperature, long burnLimitTicks,
                float recoveryRate, float overcookLimit)
        {
            long first = steps[0].RequiredTicks;
            long total = steps.Length == 1 ? first : first + steps[1].RequiredTicks;
            int index = steps.Length == 2 && heatedTicks >= first ? 1 : 0;
            var current = steps[index];
            if (temperature > current.MaxTemperature)
            {
                burnPoints += 1m;
            }
            else
            {
                burnPoints = System.Math.Max(0m, burnPoints - (decimal)recoveryRate);
                if (temperature >= current.MinTemperature)
                    heatedTicks++;
            }

            if (steps.Length == 2 && heatedTicks >= first)
                index = 1;
            float progress = (float)heatedTicks / total;
            var failure = burnPoints >= burnLimitTicks ? CookingFailure.Burn :
                progress >= overcookLimit ? CookingFailure.Overcook : CookingFailure.None;
            return (index, heatedTicks, burnPoints, progress, failure);
        }
    }
}
