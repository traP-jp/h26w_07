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
            { "fried_rice", "ketchup_rice", "pancake", "mapo_tofu", "hamburg_steak" };

        ContentData data;

        [OneTimeSetUp]
        public void ReadCatalog()
        {
            var root = TestContext.CurrentContext.TestDirectory;
            data = ContentData.Read(ContentFiles.ReadFrom(Path.Combine(root, "Production")));
        }

        [Test]
        public void NamesCoverAllDishesAndSteps()
        {
            var names = data.Text.Names;
            string[] steps =
            {
                "fried_rice.fry", "ketchup_rice.fry", "ketchup_rice.coat",
                "pancake.cook", "pancake.brown", "mapo_tofu.simmer",
                "mapo_tofu.finish", "hamburg_steak.sear", "hamburg_steak.steam"
            };
            Assert.That(names.Keys, Is.EquivalentTo(DishIds.Concat(steps)));
            Assert.That(data.Visuals.Dish.Keys, Is.EquivalentTo(DishIds));
            var dishes = data.Balance.Core.Dishes;
            Assert.That(dishes.Select(d => d.Id), Is.EquivalentTo(DishIds));
            var actualSteps = dishes.SelectMany(d => d.Steps.Select(s => $"{d.Id}.{s.Id}"));
            Assert.That(actualSteps, Is.EquivalentTo(steps));
            foreach (var pair in names) CheckText(pair.Key, pair.Value);
        }

        [Test]
        public void EverySlotHasAnImageOrADummy()
        {
            var v = data.Visuals;
            var sizes = SlotCatalog.GetDummySizes(DishIds, v.Customers);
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
            if (v.Dish.Plate != null) Check("dish", new OrdinalMap<SlotData> { [DishSlots.PlateKey] = v.Dish.Plate });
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

        [TestCase("field.belt.left")]
        [TestCase("field.belt.right")]
        [Category("W104-01")]
        public void BeltDummiesMatchTheGraphicsOrder(string id)
        {
            Assert.That(SlotCatalog.GetDummySizes(DishIds)[id], Is.EqualTo((1135, 327)), id);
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
                "ui.high_score_save_failed", "ui.new_record"
            };
            foreach (var key in keys) CheckText(key, data.Text.Ui[key]);
            foreach (var key in new[] { "line.pot.done", "line.pot.burn_warning", "line.pot.failed" })
            {
                var lines = data.Text.Lines[key];
                Assert.That(lines, Is.Not.Empty, key);
                foreach (var line in lines) CheckText(key, line);
            }
        }

        [TestCase("ui.how_to_play", "操作方法")]
        [TestCase("ui.how_to_play_pan_role", "フライパン担当")]
        [TestCase("ui.how_to_play_fire_role", "炎・火力担当")]
        [TestCase("ui.how_to_play_move_pan", "フライパンの移動")]
        [TestCase("ui.how_to_play_move_pan_description", "キーボード W・A・S・D で上下左右に移動")]
        [TestCase("ui.how_to_play_transfer", "受け取り・受け渡し")]
        [TestCase("ui.how_to_play_transfer_description", "受け取り口で受け取り ／ 納品口で受け渡し")]
        [TestCase("ui.how_to_play_move_fire", "炎の移動")]
        [TestCase("ui.how_to_play_move_fire_description", "矢印キー または 物理デバイスのスティック")]
        [TestCase("ui.how_to_play_adjust_heat", "火力の調整")]
        [TestCase("ui.how_to_play_adjust_heat_description", "マウススクロール または 物理デバイスの可変抵抗")]
        [TestCase("ui.how_to_play_stick", "スティック")]
        [TestCase("ui.how_to_play_scroll", "スクロール")]
        [TestCase("ui.how_to_play_knob", "つまみ")]
        [TestCase("ui.how_to_play_or", "または")]
        [TestCase("ui.how_to_play_key_w", "W")]
        [TestCase("ui.how_to_play_key_a", "A")]
        [TestCase("ui.how_to_play_key_s", "S")]
        [TestCase("ui.how_to_play_key_d", "D")]
        [TestCase("ui.how_to_play_key_shift", "左 Shift")]
        [TestCase("ui.how_to_play_key_up", "↑")]
        [TestCase("ui.how_to_play_key_left", "←")]
        [TestCase("ui.how_to_play_key_down", "↓")]
        [TestCase("ui.how_to_play_key_right", "→")]
        public void HowToPlayTextMatchesTheControls(string key, string expected)
        {
            Assert.That(data.Text.Ui[key], Is.EqualTo(expected), key);
        }

        // 仕様書 3章の札の文言。全角の「！」
        [Test]
        public void NewRecordTextIsTheSpecifiedText()
        {
            Assert.That(data.Text.Ui["ui.new_record"], Is.EqualTo("新記録！"));
        }

        // 営業中の操作の案内（W87、#218）
        [Test, Category("W87")]
        public void ProductionHintTexts()
        {
            var ui = data.Text.Ui;
            Assert.That(ui["ui.hint.pickup"], Is.EqualTo("Shift で受け取る"));
            Assert.That(ui["ui.hint.delivery"], Is.EqualTo("Shift で納品"));
            Assert.That(ui["ui.hint.pot_move"], Is.EqualTo("WASD で移動"));
            Assert.That(ui["ui.hint.fire_move"], Is.EqualTo("矢印キーで移動"));
            Assert.That(ui["ui.hint.power_knob"], Is.EqualTo("で火力操作"));
            Assert.That(ui["ui.hint.power_mouse"], Is.EqualTo("ホイールで火力操作"));
        }

        [Test]
        public void PotFailedLinesAreTheTwoSpecifiedLines()
        {
            Assert.That(data.Text.Lines["line.pot.failed"], Is.EqualTo(new[] { "ああ〜っ！", "しまった…" }));
        }

        static void CheckText(string key, string value)
        {
            Assert.That(string.IsNullOrWhiteSpace(value), Is.False, key);
            Assert.That(value, Is.Not.EqualTo(key), key);
        }
    }
}
