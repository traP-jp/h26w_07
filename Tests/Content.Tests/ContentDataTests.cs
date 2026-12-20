using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hackathon26Win07.Contracts.Common;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using CoreHeat = Hackathon26Win07.Game.Core.HeatLevel;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    public sealed class ContentDataTests
    {
        static Func<string, byte[]> ReadFixture() =>
            ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "W38"));

        static IEnumerable<string> HowToPlayKeys => CommonUiTextKeys.Required
            .Where(key => key.StartsWith("ui.how_to_play", StringComparison.Ordinal));

        [TestCaseSource(nameof(HowToPlayKeys))]
        [TestCase("ui.result_title")]
        [TestCase("ui.success_count")]
        [TestCase("ui.failure_count")]
        [TestCase("ui.average_quality")]
        [TestCase("ui.high_score_save_failed")]
        [TestCase("ui.new_record")]
        [Category("W38-01")]
        public void ScreenLabelsMustBePresentAndNonBlank(string key)
        {
            var read = ReadFixture();
            var json = JObject.Parse(Encoding.UTF8.GetString(read(ContentFiles.Text)));
            var ui = (JObject)json["ui"];
            Assert.That(ui.Remove(key), Is.True, key);
            CheckError();
            ui[key] = "  ";
            CheckError();

            void CheckError()
            {
                var issues = ContentValidator.ValidateCatalog(file =>
                    file == ContentFiles.Text ? Encoding.UTF8.GetBytes(json.ToString()) : read(file));
                var error = issues.Single(i => i.Severity == ContentSeverity.Error);
                Assert.That(error.File, Is.EqualTo(ContentFiles.Text));
                Assert.That(error.Key, Is.EqualTo($"ui['{key}']"));
            }
        }

        [Test, Category("W38-01")]
        public void UsesTheSameDtosAndConversionsAsTheGame()
        {
            var data = ContentData.Read(ReadFixture());
            var rules = RulesBuilder.Build(data.Balance.Core, "normal");
            Assert.That(rules.DurationTicks, Is.EqualTo(120));
            Assert.That(rules.PotSpeedPerTick, Is.EqualTo(0.1f));
            Assert.That(rules.BugPenalty, Is.EqualTo(0.75m));
            Assert.That(rules.Difficulty, Is.Null, "難易度を省略した単品見本はそのまま読み込める");
            Assert.That(rules.Dishes["fried_rice"].Steps[0].MinTemperature, Is.EqualTo(120));
            Assert.That(data.Balance.Core.Session.DurationSec, Is.EqualTo(2m));
            Assert.That(data.Visuals.Dish["fried_rice"]["done"].Image, Is.Null);
            Assert.That(data.Text.Names["fried_rice"], Is.EqualTo("チャーハン"));
        }

        [Test, Category("W42-B-03")]
        public void ProductionScaleIncludesEveryRecipeAndPreservesTheSelectedHeat()
        {
            var read = ReadFixture();
            var production = ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "C06"));
            var data = ContentData.Read(file => file == ContentFiles.Balance ? production(file) : read(file));
            var rules = RulesBuilder.Build(data.Balance.Core, "normal");
            var scale = data.Balance.Presentation.Thermometer;
            RulesBuilder.ValidateThermometer(scale, rules);
            Assert.That((scale.MinTemp, scale.MaxTemp), Is.EqualTo((0f, 250f)));
            Assert.That(rules.Dishes["fried_rice"].Steps[0].Heat, Is.EqualTo(CoreHeat.Mid));
            Assert.That(rules.Dishes["hamburg_steak"].Steps[0].Heat, Is.EqualTo(CoreHeat.High));
            Assert.That(rules.Dishes["hamburg_steak"].Steps[1].Heat, Is.EqualTo(CoreHeat.Low));
            Assert.That(rules.BugBurnThreshold, Is.EqualTo(rules.FlameStages[3].MinPower));
        }

        [Test, Category("W42-B-03")]
        public void ChecksTheSecondStepEvenWhenVisualsAndTextAreMissing()
        {
            var read = ReadFixture();
            var json = JObject.Parse(Encoding.UTF8.GetString(read(ContentFiles.Balance)));
            var steps = (JArray)json["core"]["dishes"][0]["steps"];
            steps.Add(new JObject { ["id"] = "steam", ["heat"] = "low", ["requiredSec"] = 1 });
            json["presentation"]["thermometer"]["minTemp"] = 71;
            var issues = ContentValidator.ValidateCatalog(file =>
                file == ContentFiles.Balance ? Encoding.UTF8.GetBytes(json.ToString()) : null);
            Assert.That(issues.Count(i => i.Code == "missing-file"), Is.EqualTo(2));
            var error = issues.Single(i => i.Severity == ContentSeverity.Error);
            Assert.That(error.File, Is.EqualTo(ContentFiles.Balance));
            Assert.That(error.Message, Does.Contain("presentation.thermometer").And.Contain("fried_rice.steam"));
        }

        [TestCase(150, 100)]
        [TestCase(120, 120)]
        [TestCase(121, 145)]
        [TestCase(120, 144)]
        [Category("W42-B-03")]
        public void CatalogValidationRejectsReversedOrTruncatedScale(int min, int max)
        {
            var read = ReadFixture();
            var json = JObject.Parse(Encoding.UTF8.GetString(read(ContentFiles.Balance)));
            var scale = json["presentation"]["thermometer"];
            scale["minTemp"] = min;
            scale["maxTemp"] = max;
            var issues = ContentValidator.ValidateCatalog(file =>
                file == ContentFiles.Balance ? Encoding.UTF8.GetBytes(json.ToString()) : read(file));
            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issues[0].Message, Does.Contain("presentation.thermometer"));
        }

        [TestCase(true)]
        [TestCase(false)]
        [Category("W42-B-03")]
        public void ThermometerIsRequiredAndUsesNumericEndpoints(bool missing)
        {
            var read = ReadFixture();
            var json = JObject.Parse(Encoding.UTF8.GetString(read(ContentFiles.Balance)));
            var presentation = (JObject)json["presentation"];
            if (missing) presentation.Remove("thermometer");
            else presentation["thermometer"]["maxTemp"] = "250";
            var error = Assert.Throws<InvalidDataException>(() => ContentData.Read(file =>
                file == ContentFiles.Balance ? Encoding.UTF8.GetBytes(json.ToString()) : read(file)));
            Assert.That(error.Message, Does.Contain("thermometer"));
        }

        [TestCase(50f)]
        [TestCase(100f)]
        public void RejectsMaximumTemperatureAtOrBelowAmbient(float maximum)
        {
            var core = ContentData.Read(ReadFixture()).Balance.Core;
            core.Heat.AmbientTemp = 100f;
            core.Heat.MaxTemp = maximum;

            var error = Assert.Throws<InvalidDataException>(() => RulesBuilder.Build(core, "normal"));
            Assert.That(error.Message, Does.Contain("balance.json")
                .And.Contain("core.heat.maxTemp").And.Contain("core.heat.ambientTemp"));
        }

        [Test]
        public void PreservesAFractionalTemperatureIncrease()
        {
            var core = ContentData.Read(ReadFixture()).Balance.Core;
            core.Heat.AmbientTemp = 100f;
            core.Heat.MaxTemp = 100.5f;

            var rules = RulesBuilder.Build(core, "normal");
            Assert.That(rules.AmbientTemperature, Is.EqualTo(100f));
            Assert.That(rules.MaximumTemperature, Is.EqualTo(100.5f));
        }

        [Test]
        public void FractionalBugPenaltyPreservesTheExactHalfPointForScoring()
        {
            var read = ReadFixture();
            var json = Encoding.UTF8.GetString(read(ContentFiles.Balance));
            var balance = Encoding.UTF8.GetBytes(json.Replace("\"bugPenaltyPct\": 75", "\"bugPenaltyPct\": 9.1", StringComparison.Ordinal));
            var data = ContentData.Read(file => file == ContentFiles.Balance ? balance : read(file));
            var rules = RulesBuilder.Build(data.Balance.Core, "normal");
            Assert.That(rules.BugPenalty, Is.EqualTo(0.091m));
            Assert.That(500m * (1m - rules.BugPenalty), Is.EqualTo(454.5m));
        }

        [Test]
        public void OvercookLimitMatchesProgressAtTheExactTick()
        {
            var read = ReadFixture();
            var json = Encoding.UTF8.GetString(read(ContentFiles.Balance));
            var balance = Encoding.UTF8.GetBytes(json.Replace("\"limitPct\": 125", "\"limitPct\": 120.8", StringComparison.Ordinal));
            var data = ContentData.Read(file => file == ContentFiles.Balance ? balance : read(file));
            var rules = RulesBuilder.Build(data.Balance.Core, "normal");
            Assert.That(rules.OvercookLimit, Is.EqualTo((float)453 / 375));
        }

        [TestCase("0", 0, 0)]
        [TestCase("0.001", 0, 1)]
        [TestCase("0.025", 2, 1)]
        [TestCase("0.05", 3, 0)]
        public void OnlyFractionalTicksWarnAndCustomerReactionCanBeZero(string seconds, long expected, int count)
        {
            var core = ContentData.Read(ReadFixture()).Balance.Core;
            core.Customer.ReactionSec = decimal.Parse(seconds, System.Globalization.CultureInfo.InvariantCulture);
            var warnings = new List<string>();
            var rules = RulesBuilder.Build(core, "normal", warnings.Add);
            Assert.That(rules.CustomerReactionTicks, Is.EqualTo(expected));
            Assert.That(warnings, Has.Count.EqualTo(count));
            if (count > 0) Assert.That(warnings[0], Does.Contain("customer.reactionSec"));
        }

        [TestCase("balance.json")]
        [TestCase("visuals.json")]
        [TestCase("text.json")]
        public void MissingRuntimeFileNamesTheOffendingFile(string name)
        {
            var read = ReadFixture();
            var error = Assert.Throws<InvalidDataException>(() =>
                ContentData.Read(file => file == name ? null : read(file)));
            Assert.That(error.Message, Does.Contain(name));
        }

        [TestCase("requiredSec")]
        [TestCase("timeLimitSec")]
        [TestCase("limitSec")]
        [TestCase("spawnIntervalSec")]
        [TestCase("lifetimeSec")]
        public void RejectsPositiveDurationsThatRoundToZeroTicks(string field)
        {
            var core = ContentData.Read(ReadFixture()).Balance.Core;
            switch (field)
            {
                case "requiredSec": core.Dishes[0].Steps[0].RequiredSec = 0.001m; break;
                case "timeLimitSec": core.Dishes[0].TimeLimitSec = 0.001m; break;
                case "limitSec": core.Burn.LimitSec = 0.001m; break;
                case "spawnIntervalSec": core.Bug.SpawnIntervalSec = 0.001m; break;
                case "lifetimeSec": core.Bug.LifetimeSec = 0.001m; break;
            }
            var error = Assert.Throws<InvalidDataException>(() => RulesBuilder.Build(core, "normal"));
            Assert.That(error.Message, Does.Contain(field));
            Assert.That(error.Message, Does.Contain("0 Tick"));
        }

        [TestCase("\"durationSec\": 2", "\"durationSec\": 2,")]
        [TestCase("\"session\": {", "\"difficulty\": null, \"session\": {")]
        [TestCase("\"session\": {", "\"difficulty\": { \"failureThreshold\": 2 }, \"session\": {")]
        [TestCase("\"durationSec\": 2", "\"durationSec\": 2, \"extra\": 0")]
        [TestCase("\"durationSec\": 2", "\"durationSec\": 2, \"durationSec\": 3")]
        [TestCase("\"durationSec\": 2", "")]
        [TestCase("\"heat\": \"mid\"", "\"heat\": \"no_heat\"")]
        [TestCase("\"durationSec\": 2", "\"DurationSec\": 2")]
        [TestCase("\"durationSec\": 2", "\"durationSec\": \"2\"")]
        [TestCase("\"baseScore\": 100", "\"baseScore\": 99.75")]
        [TestCase("\"heat\": \"mid\"", "\"heat\": \"MID\"")]
        [TestCase("\"burnsBugs\": true", "\"burnsBugs\": 1")]
        public void RejectsInvalidJsonBeforeBuildingRules(string before, string after)
        {
            var read = ReadFixture();
            var json = Encoding.UTF8.GetString(read(ContentFiles.Balance));
            Assert.That(json, Does.Contain(before));
            var invalid = Encoding.UTF8.GetBytes(json.Replace(before, after, StringComparison.Ordinal));
            var error = Assert.Throws<InvalidDataException>(() =>
                ContentData.Read(file => file == ContentFiles.Balance ? invalid : read(file)));
            Assert.That(error.Message, Does.Contain(ContentFiles.Balance));
        }
    }
}
