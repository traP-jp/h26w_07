using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    public sealed class DifficultyDataTests
    {
        static CoreData Read()
        {
            // C06 は本番の balance.json を検証する。表示定義は W38 の見本を使う。
            var directory = TestContext.CurrentContext.TestDirectory;
            var balance = ContentFiles.ReadFrom(Path.Combine(directory, "C06"));
            var fixture = ContentFiles.ReadFrom(Path.Combine(directory, "W38"));
            return ContentData.Read(file => file == ContentFiles.Balance ? balance(file) : fixture(file)).Balance.Core;
        }

        [Test, Category("C06-01")]
        public void ProductionRecipesAndDrawsFollowTheSpecificationOrder()
        {
            var core = Read();
            var rules = RulesBuilder.Build(core, "normal");
            var ids = new[] { "fried_rice", "keema_curry", "kimchi_fried_rice", "mapo_tofu", "hamburg_steak" };
            var low = core.HeatLevels.Low;
            var mid = core.HeatLevels.Mid;
            var high = core.HeatLevels.High;
            var levels = new[] { new[] { mid }, new[] { mid, low }, new[] { mid, high },
                new[] { low, high }, new[] { high, low } };
            Assert.That(rules.DurationTicks, Is.EqualTo(180 * 60));
            Assert.That(core.Dishes.Select(d => d.Id), Is.EqualTo(ids));
            Assert.That(rules.Difficulty.Dishes.Select(d => d.Id), Is.EqualTo(ids));
            int previous = -1;
            for (int i = 0; i < ids.Length; i++)
            {
                var dish = rules.Dishes[ids[i]];
                Assert.That(dish.BaseScore, Is.GreaterThan(previous));
                previous = dish.BaseScore;
                Assert.That(dish.Steps, Has.Count.EqualTo(levels[i].Length));
                for (int j = 0; j < dish.Steps.Count; j++)
                {
                    Assert.That(dish.Steps[j].MinTemperature, Is.EqualTo(levels[i][j].MinTemp));
                    Assert.That(dish.Steps[j].MaxTemperature, Is.EqualTo(levels[i][j].MaxTemp));
                }
                Assert.That(rules.Difficulty.Dishes[i].Early, Is.EqualTo(core.Difficulty.Dishes[dish.Id].Early));
                Assert.That(rules.Difficulty.Dishes[i].Late, Is.EqualTo(core.Difficulty.Dishes[dish.Id].Late));
            }
        }

        [TestCase(2)]
        [TestCase(5)]
        [Category("C06-01")]
        public void MultipleDishesRequireDifficultyInBalanceJson(int dishCount)
        {
            var directory = TestContext.CurrentContext.TestDirectory;
            var fixture = ContentFiles.ReadFrom(Path.Combine(directory, "W38"));
            var balance = JObject.Parse(File.ReadAllText(Path.Combine(directory, "C06", ContentFiles.Balance)));
            var core = (JObject)balance["core"];
            Assert.That(core.Remove("difficulty"), Is.True);
            core["dishes"] = new JArray(core["dishes"].Take(dishCount));
            var bytes = Encoding.UTF8.GetBytes(balance.ToString());
            var data = ContentData.Read(file => file == ContentFiles.Balance ? bytes : fixture(file));

            var error = Assert.Throws<InvalidDataException>(() => RulesBuilder.Build(data.Balance.Core, "normal"));
            Assert.That(error.Message, Does.Contain("balance.json").And.Contain("core.difficulty"));
        }

        [Test, Category("C06-05")]
        public void ConvertsTunableValuesOnceAndRetainsNoDtoReferences()
        {
            var core = Read();
            var data = core.Difficulty;
            data.TimeWeightPct = 65;
            data.QualityWeightPct = 35;
            data.FailureThreshold = 3;
            data.FailurePenaltyPct = 28.6m;
            data.EarlyBugChancePct = 10;
            data.LateBugChancePct = 45;
            data.EarlyFallChancePct = 8;
            data.LateFallChancePct = 25;
            data.OilChancePct = 55;
            data.BugTrackingPct = 15;
            data.FallIntervalSec = 3;
            data.WarningSec = 2;
            data.ArrivalSec = 0.5m;
            data.Ice.PowerMultiplierPct = 48;
            data.Ice.FireSec = 1.5m;
            data.Ice.Cooling = 32;
            data.Ice.PotSec = 2.5m;
            var rule = RulesBuilder.Build(core, "normal").Difficulty;
            data.Dishes.Clear();
            data.Ice.Cooling = 0;
            Assert.That(rule.Dishes, Has.Count.EqualTo(5));
            Assert.That(rule.TimeWeight, Is.EqualTo(0.65f));
            Assert.That(rule.QualityWeight, Is.EqualTo(0.35f));
            Assert.That(rule.FailureThreshold, Is.EqualTo(3));
            Assert.That(rule.FailurePenalty, Is.EqualTo(0.286f));
            Assert.That(rule.EarlyBugChance, Is.EqualTo(0.1f));
            Assert.That(rule.LateBugChance, Is.EqualTo(0.45f));
            Assert.That(rule.EarlyFallChance, Is.EqualTo(0.08f));
            Assert.That(rule.LateFallChance, Is.EqualTo(0.25f));
            Assert.That(rule.OilChance, Is.EqualTo(0.55f));
            Assert.That(rule.BugTracking, Is.EqualTo(0.15f));
            Assert.That(rule.FallIntervalTicks, Is.EqualTo(180));
            Assert.That(rule.WarningTicks, Is.EqualTo(120));
            Assert.That(rule.ArrivalTicks, Is.EqualTo(30));
            Assert.That(rule.Ice.PowerMultiplier, Is.EqualTo(0.48f));
            Assert.That(rule.Ice.FireTicks, Is.EqualTo(90));
            Assert.That(rule.Ice.Cooling, Is.EqualTo(32));
            Assert.That(rule.Ice.PotTicks, Is.EqualTo(150));
        }

        [Test]
        public void WarningDeadlineFitsEvenAtTheLastTickOfTheLongestSession()
        {
            var core = Read();
            core.Session.DurationSec = 3600;
            const long maxDelay = long.MaxValue - 3600 * 60;
            core.Difficulty.WarningSec = maxDelay / 60m;
            var rules = RulesBuilder.Build(core, "normal");
            Assert.That(checked(rules.DurationTicks + rules.Difficulty.WarningTicks), Is.EqualTo(long.MaxValue));
            core.Difficulty.WarningSec = (maxDelay + 1) / 60m;
            var error = Assert.Throws<InvalidDataException>(() => RulesBuilder.Build(core, "normal"));
            Assert.That(error.Message, Does.Contain("warningSec"));
        }

        [TestCase("missing")]
        [TestCase("unknown")]
        [TestCase("negative")]
        [TestCase("emptyEarly")]
        [TestCase("emptyLate")]
        [TestCase("weights")]
        [TestCase("failureThreshold")]
        [TestCase("lateBugChancePct")]
        [TestCase("oilChancePct")]
        [TestCase("warningSec")]
        [TestCase("overflow")]
        [TestCase("deadlineOverflow")]
        [TestCase("fireSec")]
        [TestCase("cooling")]
        public void InvalidSettingsAreReportedAsContentErrors(string change)
        {
            var core = Read();
            var data = core.Difficulty;
            switch (change)
            {
                case "missing": data.Dishes.Remove("fried_rice"); break;
                case "unknown": data.Dishes.Add("unknown", new DishWeightData()); break;
                case "negative": data.Dishes["fried_rice"].Early = -1; break;
                case "emptyEarly": foreach (var weight in data.Dishes.Values) weight.Early = 0; break;
                case "emptyLate": foreach (var weight in data.Dishes.Values) weight.Late = 0; break;
                case "weights": data.QualityWeightPct += 1; break;
                case "failureThreshold": data.FailureThreshold = 0; break;
                case "lateBugChancePct": data.LateBugChancePct = 100.01m; break;
                case "oilChancePct": data.OilChancePct = -1; break;
                case "warningSec": data.WarningSec = 0.001m; break;
                case "overflow": data.ArrivalSec = decimal.MaxValue; break;
                case "deadlineOverflow": data.WarningSec = (long.MaxValue - 1) / 60m; break;
                case "fireSec": data.Ice.FireSec = 0; break;
                case "cooling": data.Ice.Cooling = -1; break;
            }
            var error = Assert.Throws<InvalidDataException>(() => RulesBuilder.Build(core, "normal"));
            Assert.That(error.Message, Does.Contain("difficulty"));
        }
    }
}
