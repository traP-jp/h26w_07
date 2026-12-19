using System.IO;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEngine;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class PresentationServiceTests
    {
        sealed class TestSettings : ISettingsWriter
        {
            public float BgmVolume { get; private set; }
            public void SetBgmVolume(float value) => BgmVolume = value;
            public void SetWheelSensitivity(float value) => throw new System.NotSupportedException();
            public void SetSeVolume(float value) => throw new System.NotSupportedException();
            public bool Save() => throw new System.NotSupportedException();
        }

        static ContentData Read() => ContentData.Read(ContentFiles.ReadFrom(
            Path.Combine(Application.dataPath, "Tests", "Editor", "Resources", "W38")));

        [Test, Description("W41-01")]
        public void UnityUsesTheCatalogKeysFromTheValidationTool()
        {
            var catalog = new GameContent(Read(), "normal").Catalog;
            Assert.That(catalog.Slots[CommonSlotIds.TitleLogo].DummyWidthPx, Is.EqualTo(1920));
            Assert.That(catalog.Slots[GameSlotIds.DishCooking("fried_rice")].Image, Is.EqualTo("dish/missing.png"));
            for (int stage = 0; stage < 4; stage++)
            {
                Assert.That(GameSlotIds.Fire(stage), Is.EqualTo($"kitchen.fire.{stage}"));
                Assert.That(catalog.Slots[GameSlotIds.Fire(stage)].DummyWidthPx, Is.EqualTo(220));
            }
            Assert.That(catalog.Lines[GameLineKeys.PotDone][0], Is.EqualTo("できた！"));
        }

        [TestCase("title.logo")]
        [TestCase("ui.settings")]
        [TestCase("ui.close")]
        [TestCase("ui.START")]
        [TestCase("line.pot.burn_warning")]
        [TestCase("line.pot.failed")]
        [Description("W41-01")]
        public void InvalidDefinitionsIdentifyTheKeyBeforeRegistration(string key)
        {
            var data = Read();
            switch (key)
            {
                case "title.logo": data.Visuals.Title.Remove("logo"); break;
                case "ui.settings": data.Text.Ui.Remove(key); break;
                case "ui.close": data.Text.Ui[key] = "  "; break;
                case "ui.START": data.Text.Ui[key] = "typo"; break;
                default: data.Text.Lines[key] = new string[0]; break;
            }
            var error = Assert.Throws<InvalidDataException>(() => new GameContent(data, "normal"));
            Assert.That(error.Message, Does.Contain(key));
        }

        [Test, Description("W41-01")]
        public void ResourceKeyConflictsAreRejectedBeforeTheFirstLookup()
        {
            var data = Read();
            data.Visuals.Title["logo"].Image = "w41_shared.png";
            data.Visuals.Title["button"].Image = "w41_shared.jpg";
            var error = Assert.Throws<InvalidDataException>(() => new GameContent(data, "normal"));
            Assert.That(error.Message, Does.Contain("title.logo").And.Contain("title.button"));
        }

        [Test, Description("W41-02")]
        public void TitleAndSettingsUseTheOriginalTextAcrossReopens()
        {
            var data = Read();
            var catalog = new GameContent(data, "normal").Catalog;
            var builder = new ContainerBuilder();
            builder.RegisterInstance(catalog);
            var settings = new TestSettings();
            builder.RegisterInstance<ISettingsWriter>(settings);
            builder.RegisterPresentationServices();
            using var root = builder.Build();
            using (var title = root.CreateScope())
            {
                var text = title.Resolve<IUiTextReader>();
                Assert.That(text.GetText(CommonUiTextKeys.Start), Is.EqualTo("開始"));
                Assert.That(text.GetText(CommonUiTextKeys.Settings), Is.EqualTo("設定"));
                Assert.That(text.GetText(CommonUiTextKeys.HighScore), Is.EqualTo("最高得点"));
                Assert.That(text.GetText(CommonUiTextKeys.BgmVolume), Is.EqualTo("BGM音量"));
                title.Resolve<ISettingsWriter>().SetBgmVolume(0.75f);
                Assert.That(settings.BgmVolume, Is.EqualTo(0.75f));
                Assert.That(text.GetText(GameUiTextKeys.TimeLeft), Is.EqualTo("残り時間"));
                Assert.That(() => text.GetText("ui.Start"), Throws.TypeOf<InvalidDataException>().With.Message.Contains("ui.Start"));
            }

            data.Text.Ui.Clear();
            using var reopened = root.CreateScope();
            Assert.That(reopened.Resolve<PresentationCatalog>(), Is.SameAs(catalog));
            var reader = reopened.Resolve<IUiTextReader>();
            Assert.That(reader.GetText(CommonUiTextKeys.BgmVolume), Is.EqualTo("BGM音量"));
            Assert.That(reader.GetText(CommonUiTextKeys.ConfirmReset), Is.EqualTo("最高得点をリセットしますか？"));
            Assert.That(catalog.UiTexts[CommonUiTextKeys.Start], Is.EqualTo("開始"));
        }
    }
}
