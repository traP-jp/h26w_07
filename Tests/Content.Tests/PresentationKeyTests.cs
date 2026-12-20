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

        static ContentIssue[] ValidateImages(string logo, string button)
        {
            var read = ReadFixture();
            var json = JObject.Parse(Encoding.UTF8.GetString(read(ContentFiles.Visuals)));
            json["title"]["logo"]["image"] = logo;
            json["title"]["button"]["image"] = button;
            return ContentValidator.ValidateCatalog(file =>
                file == ContentFiles.Visuals ? Encoding.UTF8.GetBytes(json.ToString()) : read(file)).ToArray();
        }

        [TestCase("w41_shared.png", "w41_shared.jpg")]
        [TestCase("title/Image.jpeg", "title/image.png")]
        [TestCase("title/Icon.png", "title/icon.png")]
        [TestCase("title/ガ.png", "title/カ\u3099.jpeg")]
        public void DifferentFilesCannotUseOneResourceKey(string logo, string button)
        {
            var issue = ValidateImages(logo, button).Single();
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.File, Is.EqualTo(ContentFiles.Visuals));
            Assert.That(issue.Message, Does.Contain("title.logo").And.Contain("title.button"));
            Assert.That(issue.Message, Does.Contain(logo).And.Contain(button));
        }

        [TestCase("w41_shared.png", "w41_shared.png")]
        [TestCase("title/仮.1.jpeg", "other/仮.1.jpg")]
        [TestCase("title/final.PNG", null)]
        public void AllowsSharedImagesAndDifferentFolders(string logo, string button)
        {
            Assert.That(ValidateImages(logo, button), Is.Empty);
        }

        [TestCase("")]
        [TestCase("title/no_extension")]
        [TestCase("title/.png")]
        [TestCase("title/logo.gif")]
        [TestCase("/title/logo.png")]
        [TestCase("C:/title/logo.png")]
        [TestCase("title\\logo.png")]
        [TestCase("title/../logo.png")]
        [TestCase("title/./logo.png")]
        [TestCase("title//logo.png")]
        public void InvalidRelativeImagePathIdentifiesTheSlot(string path)
        {
            var issue = ValidateImages(path, null).Single();
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Message, Does.Contain("title.logo.image"));
        }

        [Test]
        public void UsesTheSameIdsForTheCatalogAndTheCommandLine()
        {
            Assert.That(ContentValidator.ValidateCatalog(ReadFixture()), Is.Empty);
            var slots = SlotCatalog.GetDummySizes(new[] { "fried_rice" });
            Assert.That(slots[CommonSlotIds.TitleLogo], Is.EqualTo((1920, 530)));
            Assert.That(CommonUiTextKeys.Start, Is.EqualTo("ui.start"));
            Assert.That(CommonUiTextKeys.HowToPlay, Is.EqualTo("ui.how_to_play"));
            Assert.That(CommonUiTextKeys.HowToPlayKeyShift, Is.EqualTo("ui.how_to_play_key_shift"));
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

        static readonly string[] HintTextKeys =
        {
            GameUiTextKeys.HintPickup, GameUiTextKeys.HintDelivery, GameUiTextKeys.HintPotMove,
            GameUiTextKeys.HintFireMove, GameUiTextKeys.HintPowerKnob, GameUiTextKeys.HintPowerMouse
        };

        static ContentIssue[] ValidateProductionUiTexts(Action<JObject> change)
        {
            var read = ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "Production"));
            var json = JObject.Parse(Encoding.UTF8.GetString(read(ContentFiles.Text)));
            change((JObject)json["ui"]);
            return ContentValidator.ValidateCatalog(file =>
                file == ContentFiles.Text ? Encoding.UTF8.GetBytes(json.ToString()) : read(file)).ToArray();
        }

        [Test, Category("W87")]
        public void HintIdsAreStable()
        {
            Assert.That(GameSlotIds.HintController, Is.EqualTo("ui.hint.controller"));
            Assert.That(GameSlotIds.HintMouse, Is.EqualTo("ui.hint.mouse"));
            Assert.That(HintTextKeys, Is.EqualTo(new[]
            {
                "ui.hint.pickup", "ui.hint.delivery", "ui.hint.pot_move",
                "ui.hint.fire_move", "ui.hint.power_knob", "ui.hint.power_mouse"
            }));
            Assert.That(GameUiTextKeys.Optional, Is.EquivalentTo(HintTextKeys));
        }

        // 操作の案内の文言は、無ければその案内を出さないだけ（W87）。
        [Test, Category("W87")]
        public void OptionalHintTextsMayBeMissing()
        {
            Assert.That(GameUiTextKeys.Required.Intersect(HintTextKeys), Is.Empty);
            foreach (var key in HintTextKeys)
                Assert.That(ValidateProductionUiTexts(ui => Assert.That(ui.Remove(key), Is.True, key)), Is.Empty, key);
            Assert.That(ValidateProductionUiTexts(ui =>
            {
                foreach (var key in HintTextKeys) ui.Remove(key);
            }), Is.Empty);
        }

        [Test, Category("W87")]
        public void OptionalHintTextsMustNotBeBlankAndUnknownKeysStillFail()
        {
            foreach (var key in HintTextKeys)
            {
                var blank = ValidateProductionUiTexts(ui => ui[key] = " ").Single();
                Assert.That((blank.Severity, blank.File), Is.EqualTo((ContentSeverity.Error, ContentFiles.Text)), key);
                Assert.That(blank.Message, Does.Contain(key));
            }
            var unknown = ValidateProductionUiTexts(ui => ui["ui.hint.unknown"] = "案内").Single();
            Assert.That(unknown.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(unknown.Message, Does.Contain("ui.hint.unknown").And.Contain("未定義"));
        }

        [Test]
        public void UnknownHowToPlayLabelReportsItsOwnKey()
        {
            var read = ReadFixture();
            var json = JObject.Parse(Encoding.UTF8.GetString(read(ContentFiles.Text)));
            const string key = "ui.how_to_play_unknown";
            json["ui"][key] = "未定義";
            var issue = ContentValidator.ValidateCatalog(file =>
                file == ContentFiles.Text ? Encoding.UTF8.GetBytes(json.ToString()) : read(file)).Single();
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.File, Is.EqualTo(ContentFiles.Text));
            Assert.That(issue.Key, Is.EqualTo($"ui['{key}']"));
            Assert.That(issue.Message, Does.Contain("未定義"));
        }

        [TestCase(ContentFiles.Visuals, "title", "logo", "title.logo")]
        [TestCase(ContentFiles.Visuals, "dish.fried_rice", "done", "dish.fried_rice.done")]
        [TestCase(ContentFiles.Visuals, "kitchen", "fire.2", "kitchen.fire.2")]
        [TestCase(ContentFiles.Text, "ui", "ui.start", "ui.start")]
        [TestCase(ContentFiles.Text, "ui", "ui.how_to_play", "ui.how_to_play")]
        [TestCase(ContentFiles.Text, "ui", "ui.how_to_play_key_shift", "ui.how_to_play_key_shift")]
        [TestCase(ContentFiles.Text, "ui", "ui.se_volume", "ui.se_volume")]
        [TestCase(ContentFiles.Text, "ui", "ui.time_left", "ui.time_left")]
        [TestCase(ContentFiles.Text, "ui", "ui.signal_ready", "ui.signal_ready")]
        [TestCase(ContentFiles.Text, "ui", "ui.signal_finish", "ui.signal_finish")]
        [TestCase(ContentFiles.Text, "ui", "ui.signal_go", "ui.signal_go")]
        [TestCase(ContentFiles.Text, "ui", "ui.new_record", "ui.new_record")]
        [TestCase(ContentFiles.Text, "lines", "line.pot.done", "line.pot.done")]
        [TestCase(ContentFiles.Text, "lines", "line.pot.failed", "line.pot.failed")]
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
