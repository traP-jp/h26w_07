using System;
using System.IO;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // 結果画面の立ち絵の表情（W58）。境目の値と4枚の割り当て。
    [Category("W58")]
    public sealed class ResultFaceDataTests
    {
        static ContentData ReadW38() =>
            ContentData.Read(ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "W38")));

        [Test]
        [Category("W37-01")]
        public void CatalogCarriesTheResultThresholds()
        {
            var data = ReadW38();
            data.Balance.Presentation.Result.HappyScore = 1234;
            data.Balance.Presentation.Result.SadScore = 321;

            var rules = new GameContent(data, "normal").Catalog.Rules;

            Assert.That(rules.ResultHappyScore, Is.EqualTo(1234));
            Assert.That(rules.ResultSadScore, Is.EqualTo(321));
        }

        [Test]
        [Category("W42-A-03")]
        public void OmittedResultThresholdsAlwaysMeanCalm()
        {
            var eight = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.65f, 0.5f, 1.5f);
            var ten = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.65f, 0.5f, 1.5f, 0, 250);

            foreach (var rules in new[] { eight, ten })
            {
                Assert.That(rules.ResultHappyScore, Is.EqualTo(int.MaxValue));
                Assert.That(rules.ResultSadScore, Is.EqualTo(int.MinValue));
            }
        }

        [TestCase(CommonSlotIds.PotStandingHappy, "character/characters_pot_happy.png")]
        [TestCase(CommonSlotIds.PotStandingSad, "character/characters_pot_sad.png")]
        [TestCase(CommonSlotIds.FireStandingHappy, "character/characters_fire_happy.png")]
        [TestCase(CommonSlotIds.FireStandingSad, "character/characters_fire_sad.png")]
        [Category("W37-01")]
        public void ProductionAssignsTheFourResultFaces(string slotId, string image)
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "Production")));
            var slots = new GameContent(data, "normal").Catalog.Slots;

            Assert.That(slots[slotId].Image, Is.EqualTo(image), slotId);
        }
    }
}
