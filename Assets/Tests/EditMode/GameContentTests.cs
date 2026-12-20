using System.Collections.Generic;
using System.IO;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEngine;
using CoreHeat = Hackathon26Win07.Game.Core.HeatLevel;
using HeatLevel = Hackathon26Win07.Infrastructure.Content.HeatLevel;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class GameContentTests
    {
        static ContentData Read()
        {
            string path = Path.Combine(Application.dataPath, "Tests", "Editor", "Resources", "W38");
            var files = new HashSet<string>();
            var read = ContentFiles.ReadFrom(path);
            var data = ContentData.Read(file =>
            {
                Assert.That(files.Add(file), Is.True, $"二重読込: {file}");
                return read(file);
            });
            Assert.That(files, Is.EquivalentTo(new[] { "balance.json", "visuals.json", "text.json" }));
            return data;
        }

        [Test]
        public void FinishUsesSecondsWithoutRoundingToTicks()
        {
            var data = Read();
            Assert.That(new GameContent(data, "normal").Catalog.Rules.EndFinishSeconds, Is.Zero);
            data.Balance.Presentation.EndSignal.FinishSec = 1.234m;
            var content = new GameContent(data, "normal");
            Assert.That(content.Catalog.Rules.EndFinishSeconds, Is.EqualTo(1.234f));
            Assert.That(content.GetRules().DurationTicks, Is.EqualTo(120));
        }

        [Test, Description("W38-01")]
        public void ConvertsCoreUnitsJustOnceAndKeepsPresentationTimeInSeconds()
        {
            var content = new GameContent(Read(), "normal");
            var rules = content.GetRules();
            Assert.That(content.GetRules(), Is.SameAs(rules));
            Assert.That(rules.DurationTicks, Is.EqualTo(120));
            Assert.That(rules.PotSpeedPerTick, Is.EqualTo(0.1f));
            Assert.That(rules.FireSpeedPerTick, Is.EqualTo(0.05f));
            Assert.That(rules.FlameStages[3].MinPower, Is.EqualTo(0.75f));
            Assert.That(rules.FlameStages[3].BurnsBugs, Is.True);
            Assert.That(rules.BugPenalty, Is.EqualTo(0.75m));
            Assert.That(rules.OvercookLimit, Is.EqualTo(1.25f));
            Assert.That(rules.CustomerReactionTicks, Is.EqualTo(2), "0.025 秒 = 1.5 Tick は切り上げ");
            Assert.That(rules.Bug.SpeedPerTick, Is.EqualTo(0.05f));
            Assert.That(rules.BurnLimitTicks, Is.EqualTo(90));
            Assert.That(rules.Dishes["fried_rice"].Steps[0].MinTemperature, Is.EqualTo(120));
            Assert.That(content.Catalog.Rules.DropSeconds, Is.EqualTo(0.5f));
            Assert.That(content.Catalog.Rules.WarningOpacity, Is.EqualTo(0.65f));
            Assert.That(content.Catalog.Stage.ShadowOpacity, Is.EqualTo(0.35f));
        }

        [Test, Description("W38-02")]
        public void SharesIdsAndOwnsAllNestedValuesAfterConstruction()
        {
            var data = Read();
            var content = new GameContent(data, "normal");
            data.Balance.Core.Board.Width = 42;
            data.Balance.Core.HeatLevels.Mid.MinTemp = 1;
            data.Balance.Core.Dishes[0].Steps[0].Id = "changed";
            data.Visuals.Dish["fried_rice"]["cooking"].Image = null;
            data.Visuals.Dish.Clear();
            data.Text.Names.Clear();
            data.Text.Ui.Clear();
            data.Text.Lines["line.pot.done"][0] = "変更";
            data.Text.Lines.Clear();

            var rules = content.GetRules();
            var dish = rules.Dishes["fried_rice"];
            var catalog = content.Catalog;
            Assert.That(dish.TimeLimitTicks, Is.EqualTo(480));
            Assert.That(dish.Steps[0].RequiredTicks, Is.EqualTo(120));
            Assert.That(dish.Steps[0].MinTemperature, Is.EqualTo(120));
            Assert.That(catalog.Names[dish.Id], Is.EqualTo("チャーハン"));
            Assert.That(catalog.Names[$"{dish.Id}.{dish.Steps[0].Id}"], Is.EqualTo("炒める"));
            var slot = catalog.Slots[$"dish.{dish.Id}.cooking"];
            Assert.That(slot.Image, Is.EqualTo("dish/missing.png"));
            Assert.That(slot.DummyWidthPx, Is.EqualTo(650));
            Assert.That(slot.DummyHeightPx, Is.EqualTo(260));
            Assert.That(slot.Scale, Is.EqualTo(1.2f));
            Assert.That(catalog.UiTexts["ui.time_left"], Is.EqualTo("残り時間"));
            Assert.That(catalog.Lines["line.pot.done"][0], Is.EqualTo("できた！"));
            Assert.That(rules.BoardWidth, Is.EqualTo(12));
            Assert.That(catalog.Stage.BoardWidth, Is.EqualTo(rules.BoardWidth));
            Assert.That(catalog.Stage.BoardDepth, Is.EqualTo(rules.BoardDepth));
            Assert.That(catalog.Stage.BackRight, Is.EqualTo(new Vector2F(13.6f, 3.6f)));
        }

        [Test, Description("W38-02")]
        public void ResolvesBothStepsFromTheCurrentHeatLevels()
        {
            var data = Read();
            data.Balance.Core.Dishes[0].Steps = new[]
            {
                new StepData { Id = "fry", Heat = HeatLevel.High, RequiredSec = 1 },
                new StepData { Id = "steam", Heat = HeatLevel.Low, RequiredSec = 2 }
            };
            data.Text.Names.Add("fried_rice.steam", "蒸す");
            var steps = new GameContent(data, "normal").GetRules().Dishes["fried_rice"].Steps;
            Assert.That(steps[0].Heat, Is.EqualTo(CoreHeat.High));
            Assert.That(steps[1].Heat, Is.EqualTo(CoreHeat.Low));
            Assert.That(steps[0].MinTemperature, Is.EqualTo(160));
            Assert.That(steps[0].MaxTemperature, Is.EqualTo(185));
            Assert.That(steps[1].MinTemperature, Is.EqualTo(70));
            Assert.That(steps[1].MaxTemperature, Is.EqualTo(90));
        }

        [Test, Description("W42-B-03")]
        public void SharesRecipeAndBurnBoundaryWithoutClippingPotTemperature()
        {
            var data = Read();
            var scale = data.Balance.Presentation.Thermometer;
            scale.MinTemp = 120;
            scale.MaxTemp = 145;
            data.Balance.Core.FlameStages[3].MinPowerPct = 82;
            var content = new GameContent(data, "normal");
            var rules = content.GetRules();
            scale.MaxTemp = 300;
            data.Balance.Core.FlameStages[3].MinPowerPct = 95;
            Assert.That(content.Catalog.Rules.ThermometerMinTemp, Is.EqualTo(120));
            Assert.That(content.Catalog.Rules.ThermometerMaxTemp, Is.EqualTo(145));
            Assert.That(content.Catalog.BugBurnThreshold, Is.EqualTo(0.82f));
            Assert.That(content.Catalog.BugBurnThreshold, Is.EqualTo(rules.FlameStages[3].MinPower));

            var center = new Vec2(6, 3);
            var layout = new LayoutRule(
                new[] { new Vec2(0, 0), new Vec2(12, 0), new Vec2(12, 6), new Vec2(0, 6) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = center, [SpawnIds.Fire] = center },
                new[] { center, new Vec2(12, 3) });
            var shape = HitShape.Circle(0.25f);
            var game = new GameSimulation(rules, new HitShapeSet(shape, shape, shape, shape, shape, shape), layout, 0);
            Assert.That(game.Current.Pot.Temperature, Is.EqualTo(25));
            Assert.That(game.Current.Order.Steps[0].Heat, Is.EqualTo(CoreHeat.Mid));
            var pickup = game.Step(new InputFrame(new PotInput(default, true),
                new FireInput(default, content.Catalog.BugBurnThreshold, 0))).State;
            Assert.That(pickup.Fire.FlameStage, Is.EqualTo(3));
            Assert.That(pickup.Pot.HasOrder, Is.True);
            var hot = game.Step(new InputFrame(default, new FireInput(default, 1, 0))).State;
            Assert.That(hot.Pot.Temperature, Is.EqualTo(250));
            Assert.That(hot.Order.BurnPoints, Is.EqualTo(1m));
        }

        [TestCase(150f, 100f)]
        [TestCase(120f, 120f)]
        [TestCase(121f, 145f)]
        [TestCase(120f, 144f)]
        [TestCase(float.NegativeInfinity, 145f)]
        [TestCase(120f, float.PositiveInfinity)]
        [TestCase(float.NaN, 145f)]
        [Description("W42-B-03")]
        public void RejectsInvalidThermometerBeforeRegistration(float min, float max)
        {
            var data = Read();
            data.Balance.Presentation.Thermometer = new HeatRangeData { MinTemp = min, MaxTemp = max };
            var error = Assert.Throws<InvalidDataException>(() => new GameContent(data, "normal"));
            Assert.That(error.Message, Does.Contain("presentation.thermometer"));
        }

        [TestCase("slot", "dish.fried_rice.cooking")]
        [TestCase("name", "fried_rice.fry")]
        [TestCase("unknown", "missing_dish")]
        [TestCase("duplicate", "fried_rice")]
        [TestCase("range", "heatLevels.mid")]
        [Description("W38-02")]
        public void RejectsInconsistentDefinitionsBeforeRegistration(string change, string key)
        {
            var data = Read();
            switch (change)
            {
                case "slot": data.Visuals.Dish["fried_rice"].Remove("cooking"); break;
                case "name": data.Text.Names.Remove("fried_rice.fry"); break;
                case "unknown": data.Text.Names["missing_dish"] = "未定義"; break;
                case "duplicate":
                    var dish = data.Balance.Core.Dishes[0];
                    data.Balance.Core.Dishes = new[] { dish, dish };
                    break;
                case "range": data.Balance.Core.HeatLevels.Mid.MaxTemp = 120; break;
            }
            var error = Assert.Throws<InvalidDataException>(() => new GameContent(data, "normal"));
            Assert.That(error.Message, Does.Contain(key));
        }
    }
}
