using System;
using System.IO;
using System.Linq;
using System.Text;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    [Category("W41-01")]
    public sealed class PresentationKeyTests
    {
        static Func<string, byte[]> ReadFixture() =>
            ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "W38"));

        [Test]
        public void UsesTheSameIdsForTheCatalogAndTheCommandLine()
        {
            Assert.That(ContentValidator.ValidateCatalog(ReadFixture()), Is.Empty);
            var slots = SlotCatalog.GetDummySizes(new[] { "fried_rice" });
            Assert.That(slots[CommonSlotIds.TitleLogo], Is.EqualTo((1920, 530)));
            Assert.That(CommonUiTextKeys.Start, Is.EqualTo("ui.start"));
            Assert.That(CommonUiTextKeys.WheelSensitivity, Is.EqualTo("ui.wheel_sensitivity"));
            Assert.That(GameUiTextKeys.TimeLeft, Is.EqualTo("ui.time_left"));
            Assert.That(GameSlotIds.DishIngredients("fried_rice"), Is.EqualTo("dish.fried_rice.ingredients"));
            Assert.That(slots[GameSlotIds.DishCooking("fried_rice")], Is.EqualTo(slots[GameSlotIds.Pot]));
            Assert.That(slots[GameSlotIds.DishDone("fried_rice")], Is.EqualTo(slots[GameSlotIds.Pot]));
            Assert.That(slots[GameSlotIds.DishBurnt("fried_rice")], Is.EqualTo(slots[GameSlotIds.Pot]));
            for (int index = 0; index < 4; index++)
            {
                Assert.That(GameSlotIds.Fire(index), Is.EqualTo($"kitchen.fire.{index}"));
                Assert.That(slots[GameSlotIds.Fire(index)], Is.EqualTo((220, 270)));
            }
        }

        [TestCase(ContentFiles.Visuals, "title", "logo", "title.logo")]
        [TestCase(ContentFiles.Visuals, "dish.fried_rice", "done", "dish.fried_rice.done")]
        [TestCase(ContentFiles.Visuals, "kitchen", "fire.2", "kitchen.fire.2")]
        [TestCase(ContentFiles.Text, "ui", "ui.start", "ui.start")]
        [TestCase(ContentFiles.Text, "ui", "ui.se_volume", "ui.se_volume")]
        [TestCase(ContentFiles.Text, "ui", "ui.time_left", "ui.time_left")]
        [TestCase(ContentFiles.Text, "lines", "line.pot.done", "line.pot.done")]
        public void ReportsTheMissingKey(string file, string group, string key, string expected)
        {
            var read = ReadFixture();
            var json = JObject.Parse(Encoding.UTF8.GetString(read(file)));
            Assert.That(((JObject)json.SelectToken(group)).Remove(key), Is.True);
            var issues = ContentValidator.ValidateCatalog(name =>
                name == file ? Encoding.UTF8.GetBytes(json.ToString()) : read(name));
            var issue = issues.Single();
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.File, Is.EqualTo(file));
            Assert.That(issue.Message, Does.Contain(expected));
        }
    }
}
