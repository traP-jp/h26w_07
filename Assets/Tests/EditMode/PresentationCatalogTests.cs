using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using NUnit.Framework;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class PresentationCatalogTests
    {
        [Test, Description("W42-A-03")]
        public void PublicStateConstructorsSupplyTheDisplayWithoutRunningTheSimulation()
        {
            var steps = new[]
            {
                new StepState("fry", HeatLevel.Mid, 1),
                new StepState("coat", HeatLevel.Low, 0)
            };
            var world = new WorldState(GameStatus.Running, new GameStatistics(0, 0, 1, 0, 180), 720,
                new PotState(new Vec2(1, 2), true, 80),
                new FireState(new Vec2(1, 2), 0.9f, 0.45f, flameStage: 2, chilled: true),
                new OrderState("ketchup_rice", "coat", 0.3f, 70, 90, 360, 1, 4,
                    arrived: true, burnPoints: 2.5m, bugs: 1, burnRatio: 0.25f,
                    stepIndex: 1, steps: steps, heating: true),
                new CustomerState("regular", ReactionIds.Angry, 12, quality: 0f),
                new[] { new HazardState(3, HazardKinds.Ice, new Vec2(4, 5), HazardStates.Warning, remainingTicks: 60) });

            Assert.That(world.Fire.FlameStage, Is.EqualTo(2));
            Assert.That(world.Fire.Chilled, Is.True);
            Assert.That(world.Order.Arrived, Is.True);
            Assert.That(world.Order.BurnPoints, Is.EqualTo(2.5m));
            Assert.That(world.Order.Bugs, Is.EqualTo(1));
            Assert.That(world.Order.BurnRatio, Is.EqualTo(0.25f));
            Assert.That(world.Order.StepIndex, Is.EqualTo(1));
            Assert.That(world.Order.Steps, Is.EqualTo(steps));
            Assert.That(world.Order.Progress, Is.EqualTo(0.3f));
            Assert.That(world.Order.Heating, Is.True);
            Assert.That(world.Customer.Quality, Is.EqualTo(0f));
            Assert.That(world.Hazards[0].Kind, Is.EqualTo("ice"));
            Assert.That(world.Hazards[0].State, Is.EqualTo("warning"));
            Assert.That(world.Hazards[0].RemainingTicks, Is.EqualTo(60));
        }

        [Test, Description("W42-A-03")]
        public void DisplayScalesCanBeSuppliedWithoutLoadingProductionRules()
        {
            var stage = new StageVisualRule(new GameRules(1, "none", 16, 6), default, new Vector2F(16, 0),
                new Vector2F(16, 6), new Vector2F(0, 6), new Vec2(8, 3), 0.35f, 3);
            var rules = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2,
                thermometerMinTemp: -10, thermometerMaxTemp: 230);
            var catalog = new PresentationCatalog(stage, rules, new Dictionary<string, SlotVisual>(),
                new Dictionary<string, string>(), new Dictionary<string, string>(),
                new Dictionary<string, IReadOnlyList<string>>(), bugBurnThreshold: 0.85f);

            Assert.That(catalog.Rules.ThermometerMinTemp, Is.EqualTo(-10));
            Assert.That(catalog.Rules.ThermometerMaxTemp, Is.EqualTo(230));
            Assert.That(catalog.BugBurnThreshold, Is.EqualTo(0.85f));
        }

        // 加熱しすぎの表示を始める進捗は、足した項目。指定しない既存の呼び出しは仕様書どおりの 100% になる。
        [Test]
        public void OverheatDisplayThresholdDefaultsToTheCompletedProgress()
        {
            var eight = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2);
            var ten = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2, 20, 260);
            var eleven = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2, 20, 260, 1.15f);

            Assert.That(eight.OverheatDisplayThreshold, Is.EqualTo(1f));
            Assert.That(ten.OverheatDisplayThreshold, Is.EqualTo(1f));
            Assert.That(eleven.OverheatDisplayThreshold, Is.EqualTo(1.15f));
            Assert.That(eleven.ThermometerMaxTemp, Is.EqualTo(260f));
        }

        // 虫の予告の不透明度も足した項目。指定しない既存の呼び出しでは 50% になり、見えなくならない。
        [Test, Description("W42-A-03")]
        public void BugWarningOpacityDefaultsToHalf()
        {
            var eight = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.65f, 1, 2);
            var ten = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.65f, 1, 2, 20, 260);
            var eleven = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.65f, 1, 2, 20, 260, 1.15f);
            var given = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.65f, 1, 2, 20, 260, 1.15f,
                bugWarningOpacity: 0.3f);

            Assert.That(new[] { eight, ten, eleven, given }.Select(r => r.BugWarningOpacity),
                Is.EqualTo(new[] { 0.5f, 0.5f, 0.5f, 0.3f }));
            Assert.That(new[] { eight, ten, eleven, given }.Select(r => r.WarningOpacity), Is.All.EqualTo(0.65f));
        }

        // 開始の合図の時間も足した項目。指定しない既存の呼び出しでは「Ready?」を出さず、「GO!」は 0.8 秒になる。
        [Test, Category("W56"), Description("W56-09")]
        public void StartSignalDefaultsToNoReadyAndShortGo()
        {
            var eight = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.65f, 1, 2);
            var ten = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.65f, 1, 2, 20, 260);
            var eleven = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.65f, 1, 2, 20, 260, 1.15f);
            var given = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.65f, 1, 2, 20, 260, 1.15f,
                startReadySeconds: 1.5f, startGoSeconds: 0.6f);

            var finish = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.65f, 1, 2, 20, 260, 1.15f,
                endFinishSeconds: 1.5f);
            Assert.That(new[] { eight, ten, eleven, given }.Select(r => r.EndFinishSeconds), Is.All.Zero);
            Assert.That(finish.EndFinishSeconds, Is.EqualTo(1.5f));
            Assert.That(new[] { eight, ten, eleven, given }.Select(r => (r.StartReadySeconds, r.StartGoSeconds)),
                Is.EqualTo(new[] { (0f, 0.8f), (0f, 0.8f), (0f, 0.8f), (1.5f, 0.6f) }));
            Assert.That(given.BugWarningOpacity, Is.EqualTo(0.5f));
        }

        [TestCase(12f, 6f)]
        [TestCase(24f, 7.5f)]
        public void StageUsesLogicalDimensionsIndependentlyOfProjectionCorners(float width, float depth)
        {
            var rules = new GameRules(1, "none", width, depth);
            var stage = new StageVisualRule(rules, new Vector2F(-6, -3), new Vector2F(6, -3),
                new Vector2F(4, 2), new Vector2F(-4, 2), new Vec2(6, 3), 0.35f, 3);

            Assert.That(stage.BoardWidth, Is.EqualTo(width));
            Assert.That(stage.BoardDepth, Is.EqualTo(depth));
            Assert.That(stage.BackRight, Is.EqualTo(new Vector2F(4, 2)));
        }

        // W64：歪みの強さは末尾の省略できる引数。省略すると計算どおり（1）で、渡した値はほかの値に影響しない
        [Test, Description("W42-A-03")]
        public void DistortionStrengthDefaultsToFull()
        {
            var rules = new GameRules(1, "none", 12, 6);
            var omitted = new StageVisualRule(rules, new Vector2F(-6, -3), new Vector2F(6, -3),
                new Vector2F(4, 2), new Vector2F(-4, 2), new Vec2(6, 3), 0.35f, 3);
            var given = new StageVisualRule(rules, new Vector2F(-6, -3), new Vector2F(6, -3),
                new Vector2F(4, 2), new Vector2F(-4, 2), new Vec2(6, 3), 0.35f, 3, distortionStrength: 0.5f);

            Assert.That(omitted.DistortionStrength, Is.EqualTo(1f));
            Assert.That(given.DistortionStrength, Is.EqualTo(0.5f));
            Assert.That(given.ShadowOpacity, Is.EqualTo(0.35f));
            Assert.That(given.ShadowFadeElevation, Is.EqualTo(3f));
        }

        [Test]
        public void MissingImageCanUseOriginalDummySizeBeforeScaling()
        {
            var slot = new SlotVisual("kitchen/missing.png", 0.5f, default, 0, 0, false, 650, 260);

            Assert.That(slot.DummyWidthPx, Is.EqualTo(650));
            Assert.That(slot.DummyHeightPx, Is.EqualTo(260));
        }

        [TestCase(0, 260)]
        [TestCase(650, -1)]
        public void SlotRejectsNonPositiveDummySize(int width, int height)
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                new SlotVisual(null, 1, default, 0, 0, false, width, height));
        }

        [Test]
        public void CatalogCopiesDictionariesAndNestedLines()
        {
            var slots = new Dictionary<string, SlotVisual>
            {
                ["pot"] = new SlotVisual(null, 1, default, 0, 0, false, 650, 260)
            };
            var names = new Dictionary<string, string> { ["pot"] = "鍋" };
            var lines = new[] { "注文" };
            var groups = new Dictionary<string, IReadOnlyList<string>> { ["customer"] = lines };
            var catalog = new PresentationCatalog(
                new StageVisualRule(new GameRules(1, "none", 16, 6), default, new Vector2F(16, 0), new Vector2F(16, 6),
                    new Vector2F(0, 6), new Vec2(8, 3), 0.35f, 3),
                new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#ABCDEF", 0.5f, 1, 2),
                slots, names, names, groups);

            slots.Clear();
            names.Clear();
            groups.Clear();
            lines[0] = "変更済み";

            Assert.That(catalog.Slots.ContainsKey("pot"), Is.True);
            Assert.That(catalog.Names["pot"], Is.EqualTo("鍋"));
            Assert.That(catalog.UiTexts["pot"], Is.EqualTo("鍋"));
            Assert.That(catalog.Lines["customer"][0], Is.EqualTo("注文"));
            Assert.That(catalog.Rules.ThermometerMinTemp, Is.Zero);
            Assert.That(catalog.Rules.ThermometerMaxTemp, Is.Zero);
            Assert.That(catalog.BugBurnThreshold, Is.Zero);
            Assert.That(catalog.Lines["customer"], Is.Not.InstanceOf<System.Collections.ICollection>());
            Assert.That(catalog.Names, Is.Not.InstanceOf<System.Collections.ICollection>());
        }
    }
}
