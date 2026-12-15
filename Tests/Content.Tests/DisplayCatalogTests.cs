using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    [Category("W37-01")]
    public sealed class DisplayCatalogTests
    {
        static readonly string[] DishIds =
            { "fried_rice", "keema_curry", "kimchi_fried_rice", "mapo_tofu", "hamburg_steak" };

        ContentData data;
        bool hasProductionBalance;

        [OneTimeSetUp]
        public void ReadCatalog()
        {
            var root = TestContext.CurrentContext.TestDirectory;
            var read = ContentFiles.ReadFrom(Path.Combine(root, "Production"));
            // W36 が合流するまでは balance.json だけを W38 の見本で補う。
            var balance = read(ContentFiles.Balance);
            hasProductionBalance = balance != null;
            if (balance == null)
            {
                TestContext.Progress.WriteLine("balance.json は W38 の見本を使用。全工程の ID は仕様の5品で検査します。");
                balance = ContentFiles.ReadFrom(Path.Combine(root, "W38"))(ContentFiles.Balance);
            }
            data = ContentData.Read(file => file == ContentFiles.Balance ? balance : read(file));
        }

        [Test]
        public void NamesCoverAllDishesAndSteps()
        {
            var names = data.Text.Names;
            string[] steps =
            {
                "fried_rice.fry", "keema_curry.bloom", "keema_curry.simmer",
                "kimchi_fried_rice.fry", "kimchi_fried_rice.sear", "mapo_tofu.simmer",
                "mapo_tofu.finish", "hamburg_steak.sear", "hamburg_steak.steam"
            };
            Assert.That(names.Keys, Is.EquivalentTo(DishIds.Concat(steps)));
            Assert.That(data.Visuals.Dish.Keys, Is.EquivalentTo(DishIds));
            if (hasProductionBalance)
            {
                var dishes = data.Balance.Core.Dishes;
                Assert.That(dishes.Select(d => d.Id), Is.EquivalentTo(DishIds));
                var actualSteps = dishes.SelectMany(d => d.Steps.Select(s => $"{d.Id}.{s.Id}"));
                Assert.That(actualSteps, Is.EquivalentTo(steps));
            }
            foreach (var pair in names) CheckText(pair.Key, pair.Value);
        }

        [Test]
        public void EverySlotHasAnImageOrADummy()
        {
            var v = data.Visuals;
            var sizes = SlotCatalog.GetDummySizes(DishIds);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            void Check(string group, OrdinalMap<SlotData> slots)
            {
                foreach (var pair in slots)
                {
                    var id = $"{group}.{pair.Key}";
                    Assert.That(seen.Add(id), Is.True, id);
                    Assert.That(sizes.ContainsKey(id), Is.True, id);
                    var slot = pair.Value;
                    Assert.That(slot, Is.Not.Null, id);
                    Assert.That(slot.Scale, Is.Positive, id);
                    Assert.That(slot.Pivot, Has.Length.EqualTo(2).And.All.InRange(0f, 1f), id);
                    if (slot.Image == null)
                    {
                        var size = sizes[id];
                        TestContext.Out.WriteLine($"警告 未割当 {id}.image ({size.Width}×{size.Height})");
                    }
                    else
                        Assert.That(string.IsNullOrWhiteSpace(slot.Image), Is.False, id);
                }
            }
            Check("field", v.Field);
            Check("kitchen", v.Kitchen);
            Check("hazard", v.Hazard);
            Check("effect", v.Effect);
            Check("character", v.Character);
            Check("customer", v.Customer);
            Check("ui", v.Ui);
            Check("title", v.Title);
            foreach (var dish in v.Dish) Check($"dish.{dish.Key}", dish.Value);
            Assert.That(seen, Is.EquivalentTo(sizes.Keys));
        }

        [Test]
        public void PotAndDishesShareACanvasAndCastOnlyOneShadow()
        {
            var sizes = SlotCatalog.GetDummySizes(DishIds);
            Assert.That(data.Visuals.Kitchen["pot"].Shadow, Is.True);
            foreach (var id in DishIds)
            foreach (var state in new[] { "cooking", "done", "burnt" })
            {
                var key = $"dish.{id}.{state}";
                Assert.That(sizes[key], Is.EqualTo(sizes["kitchen.pot"]), key);
                Assert.That(data.Visuals.Dish[id][state].Shadow, Is.False, key);
            }
        }

        [Test]
        public void ScreenLabelsAndPotLinesResolve()
        {
            string[] keys =
            {
                "ui.start", "ui.settings", "ui.high_score", "ui.bgm_volume", "ui.se_volume",
                "ui.wheel_sensitivity", "ui.reset_high_score", "ui.confirm_reset", "ui.reset_failed",
                "ui.save_failed", "ui.confirm", "ui.cancel", "ui.close", "ui.time_left", "ui.score",
                "ui.pause", "ui.resume", "ui.return_to_title",
                "ui.result_title", "ui.success_count", "ui.failure_count", "ui.average_quality",
                "ui.high_score_save_failed"
            };
            foreach (var key in keys) CheckText(key, data.Text.Ui[key]);
            foreach (var key in new[] { "line.pot.done", "line.pot.burn_warning" })
            {
                var lines = data.Text.Lines[key];
                Assert.That(lines, Is.Not.Empty, key);
                foreach (var line in lines) CheckText(key, line);
            }
        }

        static void CheckText(string key, string value)
        {
            Assert.That(string.IsNullOrWhiteSpace(value), Is.False, key);
            Assert.That(value, Is.Not.EqualTo(key), key);
        }
    }
}
