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
    }
}
