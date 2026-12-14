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
    }
}
