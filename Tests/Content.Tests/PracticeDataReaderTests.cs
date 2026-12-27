using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    public sealed class PracticeDataReaderTests
    {
        JObject scenario;
        JObject captions;
        DishData[] dishes;

        [SetUp]
        public void SetUp()
        {
            string directory = TestContext.CurrentContext.TestDirectory;
            string Read(string file) => File.ReadAllText(Path.Combine(directory, "Tutorial", file));
            scenario = JObject.Parse(Read("scenario.json"));
            captions = JObject.Parse(Read("lines.ja.json"));
            dishes = ContentData.Read(ContentFiles.ReadFrom(Path.Combine(directory, "Production"))).Balance.Core.Dishes;
        }

        void Reject(string key)
        {
            var error = Assert.Throws<FormatException>(() =>
                PracticeDataReader.Parse(scenario.ToString(), captions.ToString(), dishes));
            Assert.That(error.Message, Does.Contain(key));
        }

        [Test]
        public void ChangingOneCaptionPreservesTheInitialStepAndFocus()
        {
            var lesson = PracticeDataReader.Parse(scenario.ToString(), captions.ToString(), dishes);
            captions["intro"] = "ふたりで協力しよう！";
            var edited = PracticeDataReader.Parse(scenario.ToString(), captions.ToString(), dishes);
            Assert.That(edited.Line("intro"), Is.Not.EqualTo(lesson.Line("intro")));
            Assert.That(edited.Line("intro"), Is.EqualTo((string)captions["intro"]));
            Assert.That(edited.Step.Id, Is.EqualTo(lesson.Step.Id));
            Assert.That(edited.Step.Focus, Is.EqualTo(lesson.Step.Focus));
        }

        [Test]
        public void MissingPracticeDishIsReportedBeforeEnteringGame()
        {
            dishes = dishes.Where(d => d.Id != "hamburg_steak").ToArray();
            Reject("hamburg_steak");
        }

        [Test]
        public void SingleStepDishCannotStartTheHalfwayExercise()
        {
            var dish = dishes.Single(d => d.Id == "hamburg_steak");
            dish.Steps = new[] { dish.Steps[0] };
            Reject("steps");
        }

        [Test]
        public void ReversedCookingStagesAreNotCompatibleWithTheGuidance()
        {
            Array.Reverse(dishes.Single(d => d.Id == "hamburg_steak").Steps);
            Reject("steps");
        }

        [TestCase("unknown")]
        [TestCase("none")]
        [TestCase("pot")]
        public void InvalidFocusIsReportedAtPickup(string key)
        {
            scenario["steps"][5]["focus"][1] = key;
            Reject("S06.focus");
        }

        [TestCase(10)]
        [TestCase(13)]
        public void ReversedPagesAreRejected(int number)
        {
            var step = scenario["steps"][number - 1];
            step["pages"] = new JArray(step["pages"].Reverse());
            Reject($"S{number:00}.pages");
        }

        [Test]
        public void MissingTextNamesTheUnresolvedKey()
        {
            captions.Remove("pickup");
            Reject("pickup");
        }

        [Test]
        public void NonStringCaptionIsNotConvertedToText()
        {
            captions["pickup"] = 123;
            Reject("pickup");
        }

        [TestCase(5, "pot")]
        [TestCase(6, "delivery")]
        [TestCase(7, "recipe")]
        [TestCase(8, "power")]
        [TestCase(10, "pot")]
        [TestCase(11, "recipe")]
        [TestCase(12, "recipe")]
        public void ValidFocusOnTheWrongStepIsRejected(int number, string replacement)
        {
            var focus = scenario["steps"][number - 1]["focus"];
            focus[focus.Count() - 1] = replacement;
            Reject($"S{number:00}.focus");
        }

        [Test]
        public void HazardFocusOutsideHazardStepsIsRejected()
        {
            scenario["steps"][0]["focus"] = new JArray("hazard");
            Reject("S01.focus");
        }

        [TestCase("good", "fire")]
        [TestCase("hint", "fire_hint")]
        [TestCase("retry", "bug_retry")]
        public void PickupRejectsAnActionForAnotherStep(string key, string value)
        {
            scenario["steps"][5]["action"][key] = value;
            Reject("S06.action." + key);
        }

        [Test]
        public void MissingTimingIsRejected()
        {
            scenario.Remove("timing");
            Reject("timing");
        }

        [TestCase("holdTicks", 0)]
        [TestCase("goodTicks", 3601)]
        [TestCase("ticksPerCharacter", "3")]
        [TestCase("retryTicks", 0.5)]
        [TestCase("holdTicks", null)]
        public void InvalidTimingIdentifiesTheField(string key, object value)
        {
            scenario["timing"][key] = new JValue(value);
            Reject("timing." + key);
        }

        [TestCase("distance", 0.0)]
        [TestCase("distance", 1.1)]
        [TestCase("power", 0.0)]
        [TestCase("power", 0.51)]
        public void InvalidThresholdsIdentifyTheField(string key, double value)
        {
            scenario["thresholds"][key] = value;
            Reject("thresholds." + key);
        }

        [Test]
        public void UnknownRootKeyIsRejected()
        {
            scenario["extraRoot"] = true;
            Reject("extraRoot");
        }

        [Test]
        public void UnknownStepKeyIsRejected()
        {
            ((JObject)scenario["steps"][0])["extraStep"] = true;
            Reject("S01.extraStep");
        }

        [Test]
        public void UnknownActionKeyIsRejected()
        {
            ((JObject)scenario["steps"][1]["action"])["extraAction"] = true;
            Reject("S02.action.extraAction");
        }

        [Test]
        public void UnknownTimingKeyIsRejected()
        {
            ((JObject)scenario["timing"])["extraTiming"] = 1;
            Reject("timing.extraTiming");
        }

        [TestCase("power_dial")]
        [TestCase("dial_hint")]
        [TestCase("help_dial")]
        public void MissingDialCaptionKeyIsRejected(string key)
        {
            captions.Remove(key);
            Reject(key);
        }

        [TestCase("power_wheel")]
        [TestCase("wheel_hint")]
        [TestCase("help_wheel")]
        public void MissingDialOverrideEntryIsRejected(string key)
        {
            ((JObject)scenario["dialOverride"]).Remove(key);
            Reject("dialOverride." + key);
        }

        [Test]
        public void UnusedCaptionKeyIsRejected()
        {
            captions["unused_extra_line"] = "使われない文面";
            Reject("unused_extra_line");
        }

        [Test]
        public void DuplicateKeyInScenarioIsRejected()
        {
            string raw = scenario.ToString();
            int insert = raw.IndexOf("\"version\": 1", StringComparison.Ordinal);
            Assert.That(insert, Is.GreaterThan(0));
            string duplicated = raw.Insert(insert, "\"version\": 1,\n  ");
            var ex = Assert.Throws<FormatException>(() =>
                PracticeDataReader.Parse(duplicated, captions.ToString(), dishes));
            Assert.That(ex.Message, Does.Contain("Tutorial/scenario"));
        }

        [Test]
        public void DuplicateKeyInCaptionsIsRejected()
        {
            string raw = captions.ToString();
            int insert = raw.IndexOf("\"intro\"", StringComparison.Ordinal);
            Assert.That(insert, Is.GreaterThan(0));
            string duplicated = raw.Insert(insert, "\"intro\": \"重複\",\n  ");
            var ex = Assert.Throws<FormatException>(() =>
                PracticeDataReader.Parse(scenario.ToString(), duplicated, dishes));
            Assert.That(ex.Message, Does.Contain("Tutorial/lines.ja"));
        }

        [Test]
        public void UnorderedAssistanceThresholdsAreRejected()
        {
            scenario["assistance"]["captionTicks"] = 600;
            Reject("assistance.captionTicks");
        }

        [Test]
        public void ParsedTimingAndAssistanceValuesDrivePracticeLesson()
        {
            scenario["timing"]["ticksPerCharacter"] = 2;
            scenario["timing"]["holdTicks"] = 10;
            scenario["timing"]["goodTicks"] = 12;
            scenario["timing"]["retryTicks"] = 15;
            scenario["assistance"]["ringTicks"] = 5;
            scenario["assistance"]["captionTicks"] = 10;
            scenario["assistance"]["repeatTicks"] = 15;

            var lesson = PracticeDataReader.Parse(scenario.ToString(), captions.ToString(), dishes);
            Assert.That(lesson.GoodTicks, Is.EqualTo(12));
        }
    }
}
