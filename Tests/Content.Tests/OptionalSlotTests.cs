using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // UI の飾り用スロット（W48）と、氷の帯の予告（W54）、納品の皿（W69）。visuals.json に無くても既定値で補う。
    [Category("W41-01")]
    public sealed class OptionalSlotTests
    {
        static readonly string[] OptionalIds =
        {
            CommonSlotIds.PanelWindow, CommonSlotIds.Tape, CommonSlotIds.SelectMarker,
            CommonSlotIds.TitleButtonSelected, CommonSlotIds.TitleButtonPressed, CommonSlotIds.TitleButtonDisabled,
            GameSlotIds.PanelScore, GameSlotIds.PanelCustomer, GameSlotIds.BalloonWide, GameSlotIds.StepRow,
            GameSlotIds.GaugeFrame, GameSlotIds.GaugeFill, GameSlotIds.GaugeFillDone, GameSlotIds.KnobGripSide,
            GameSlotIds.KnobGrip, GameSlotIds.Check, GameSlotIds.Star,
            GameSlotIds.LabelTime, GameSlotIds.LabelScore, GameSlotIds.StepRowDone, GameSlotIds.GaugeSmallFrame,
            GameSlotIds.GaugeSmallFillDone, GameSlotIds.KnobLit, GameSlotIds.ThermometerBracket,
            GameSlotIds.PortMarker, GameSlotIds.PortMarkerLeft, GameSlotIds.PortLeft,
            GameSlotIds.ThermometerLiquid, GameSlotIds.ThermometerMark, GameSlotIds.WarningBand,
            CommonSlotIds.PotStandingHappy, CommonSlotIds.PotStandingSad,
            CommonSlotIds.FireStandingHappy, CommonSlotIds.FireStandingSad,
            CommonSlotIds.ResultBackdrop,
            GameSlotIds.HintController, GameSlotIds.HintMouse,
            GameSlotIds.DishPlate
        };

        static readonly string[] DishIds = { "fried_rice", "ketchup_rice", "pancake", "mapo_tofu", "hamburg_steak" };

        static string W38Directory => Path.Combine(TestContext.CurrentContext.TestDirectory, "W38");

        // W38 の見本は変えられず field.port_left・ui.result_backdrop・ui.hint.* が無いので、無ければ field.port・ui.panel.window の複製を足して返す（W80・W81・W87）。
        static JObject ReadVisuals()
        {
            var visuals = JObject.Parse(Encoding.UTF8.GetString(ContentFiles.ReadFrom(W38Directory)(ContentFiles.Visuals)));
            var field = (JObject)visuals["field"];
            if (!field.ContainsKey("port_left"))
                field.Add("port_left", field["port"].DeepClone());
            var ui = (JObject)visuals["ui"];
            foreach (var key in new[] { "result_backdrop", "hint.controller", "hint.mouse" })
                if (!ui.ContainsKey(key))
                    ui.Add(key, ui["panel.window"].DeepClone());
            return visuals;
        }

        // ID は最初のドットまでがカテゴリ、残りが辞書の1キー。
        static OrdinalMap<SlotData> GroupOf(VisualsData visuals, string id) =>
            id.StartsWith("title.", StringComparison.Ordinal) ? visuals.Title
            : id.StartsWith("field.", StringComparison.Ordinal) ? visuals.Field
            : id.StartsWith("hazard.", StringComparison.Ordinal) ? visuals.Hazard
            : id.StartsWith("character.", StringComparison.Ordinal) ? visuals.Character
            : visuals.Ui;

        // 皿（dish.plate）は料理ごとの2段の辞書ではなく、dish の直下の1つ（W69）。
        static bool HasSlot(VisualsData visuals, string id) =>
            id == GameSlotIds.DishPlate
                ? visuals.Dish.Plate != null
                : GroupOf(visuals, id).ContainsKey(id.Substring(id.IndexOf('.') + 1));

        static bool RemoveSlot(VisualsData visuals, string id)
        {
            if (id != GameSlotIds.DishPlate)
                return GroupOf(visuals, id).Remove(id.Substring(id.IndexOf('.') + 1));
            bool had = visuals.Dish.Plate != null;
            visuals.Dish.Plate = null;
            return had;
        }

        static bool RemoveSlot(JObject visuals, string id)
        {
            int dot = id.IndexOf('.');
            return ((JObject)visuals[id.Substring(0, dot)]).Remove(id.Substring(dot + 1));
        }

        static Func<string, byte[]> WithVisuals(JObject visuals)
        {
            var read = ContentFiles.ReadFrom(W38Directory);
            return file => file == ContentFiles.Visuals ? Encoding.UTF8.GetBytes(visuals.ToString()) : read(file);
        }

        static IEnumerable<TestCaseData> MissingCases()
        {
            foreach (var id in OptionalIds)
                yield return new TestCaseData(new object[] { new[] { id } }).SetName("MissingSlotsUseDefaults(" + id + ")");
            yield return new TestCaseData(new object[] { new[] { GameSlotIds.ThermometerLiquid, GameSlotIds.ThermometerMark } })
                .SetName("MissingSlotsUseDefaults(thermometer liquid and mark)");
            yield return new TestCaseData(new object[] { OptionalIds }).SetName("MissingSlotsUseDefaults(all)");
        }

        [TestCase(CommonSlotIds.PanelWindow, "ui.panel.window", 1236, 1053)]
        [TestCase(CommonSlotIds.Tape, "ui.tape", 242, 105)]
        [TestCase(CommonSlotIds.SelectMarker, "ui.select_marker", 59, 72)]
        [TestCase(CommonSlotIds.TitleButtonSelected, "title.button.selected", 823, 211)]
        [TestCase(CommonSlotIds.TitleButtonPressed, "title.button.pressed", 823, 211)]
        [TestCase(CommonSlotIds.TitleButtonDisabled, "title.button.disabled", 823, 211)]
        [TestCase(GameSlotIds.PanelScore, "ui.panel.score", 899, 539)]
        [TestCase(GameSlotIds.PanelCustomer, "ui.panel.customer", 899, 541)]
        [TestCase(GameSlotIds.BalloonWide, "ui.balloon.wide", 1094, 325)]
        [TestCase(GameSlotIds.StepRow, "ui.step_row", 952, 309)]
        [TestCase(GameSlotIds.GaugeFrame, "ui.gauge.frame", 679, 117)]
        [TestCase(GameSlotIds.GaugeFill, "ui.gauge.fill", 650, 89)]
        [TestCase(GameSlotIds.GaugeFillDone, "ui.gauge.fill_done", 650, 89)]
        [TestCase(GameSlotIds.KnobGripSide, "ui.knob.grip_side", 600, 600)]
        [TestCase(GameSlotIds.KnobGrip, "ui.knob.grip", 600, 600)]
        [TestCase(GameSlotIds.Check, "ui.check", 92, 86)]
        [TestCase(GameSlotIds.Star, "ui.star", 132, 132)]
        [TestCase(GameSlotIds.LabelTime, "ui.label.time", 281, 79)]
        [TestCase(GameSlotIds.LabelScore, "ui.label.score", 151, 79)]
        [TestCase(GameSlotIds.StepRowDone, "ui.step_row.done", 936, 101)]
        [TestCase(GameSlotIds.GaugeSmallFrame, "ui.gauge_small.frame", 491, 55)]
        [TestCase(GameSlotIds.GaugeSmallFillDone, "ui.gauge_small.fill_done", 471, 34)]
        [TestCase(GameSlotIds.KnobLit, "ui.knob.lit", 720, 720)]
        [TestCase(GameSlotIds.ThermometerBracket, "ui.thermometer.bracket", 35, 155)]
        [TestCase(GameSlotIds.PortMarker, "field.port_marker", 350, 384)]
        [TestCase(GameSlotIds.PortMarkerLeft, "field.port_marker_left", 350, 384)]
        [TestCase(GameSlotIds.PortLeft, "field.port_left", 566, 470)]
        [TestCase(GameSlotIds.ThermometerLiquid, "ui.thermometer.liquid", 432, 1198)]
        [TestCase(GameSlotIds.ThermometerMark, "ui.thermometer.mark", 432, 1198)]
        [TestCase(GameSlotIds.WarningBand, "hazard.warning.band", 971, 902)]
        [TestCase(CommonSlotIds.PotStandingHappy, "character.pot.standing.happy", 720, 1060)]
        [TestCase(CommonSlotIds.PotStandingSad, "character.pot.standing.sad", 720, 1060)]
        [TestCase(CommonSlotIds.FireStandingHappy, "character.fire.standing.happy", 720, 1060)]
        [TestCase(CommonSlotIds.FireStandingSad, "character.fire.standing.sad", 720, 1060)]
        [TestCase(CommonSlotIds.ResultBackdrop, "ui.result_backdrop", 3840, 2160)]
        [TestCase(GameSlotIds.HintController, "ui.hint.controller", 96, 96)]
        [TestCase(GameSlotIds.HintMouse, "ui.hint.mouse", 96, 96)]
        [TestCase(GameSlotIds.DishPlate, "dish.plate", 700, 260)]
        public void DefinesTheIdAndDummySize(string constant, string id, int width, int height)
        {
            Assert.That(constant, Is.EqualTo(id));
            Assert.That(SlotCatalog.GetDummySizes(DishIds)[id], Is.EqualTo((width, height)));
        }

        [TestCaseSource(nameof(MissingCases))]
        public void MissingSlotsUseDefaults(string[] removed)
        {
            var visuals = ReadVisuals();
            foreach (var id in removed) Assert.That(RemoveSlot(visuals, id), Is.True, id);
            var read = WithVisuals(visuals);

            Assert.That(ContentValidator.ValidateCatalog(read), Is.Empty);

            var data = ContentData.Read(read);
            var catalog = new GameContent(data, "normal").Catalog;
            var sizes = SlotCatalog.GetDummySizes(DishIds);
            Assert.That(catalog.Slots.Count, Is.EqualTo(83));
            foreach (var id in removed)
            {
                var slot = catalog.Slots[id];
                Assert.That(slot.Image, Is.Null, id);
                Assert.That(slot.Scale, Is.EqualTo(1f), id);
                Assert.That(slot.Pivot.X, Is.EqualTo(0.5f), id);
                Assert.That(slot.Pivot.Y, Is.EqualTo(0.5f), id);
                Assert.That(slot.Order, Is.EqualTo(0), id);
                Assert.That(slot.Elevation, Is.EqualTo(0f), id);
                Assert.That(slot.Shadow, Is.False, id);
                Assert.That((slot.DummyWidthPx, slot.DummyHeightPx), Is.EqualTo(sizes[id]), id);
                Assert.That(HasSlot(data.Visuals, id), Is.False, "data に書き足さない: " + id);
            }
        }

        static void WriteWithoutOptionalSlots(string source, string directory)
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(source));
            foreach (var id in OptionalIds)
            {
                // W38 の見本には field.port_left（W80）と ui.result_backdrop（W81）、ui.hint.*（W87）が無い
                bool absentInSample = id == GameSlotIds.PortLeft || id == CommonSlotIds.ResultBackdrop ||
                    id == GameSlotIds.HintController || id == GameSlotIds.HintMouse;
                Assert.That(RemoveSlot(data.Visuals, id), Is.EqualTo(source != W38Directory || !absentInSample), id);
            }
            File.WriteAllBytes(Path.Combine(directory, ContentFiles.Balance), ContentJson.ToBytes(data.Balance));
            File.WriteAllBytes(Path.Combine(directory, ContentFiles.Visuals), ContentJson.ToBytes(data.Visuals));
            File.WriteAllBytes(Path.Combine(directory, ContentFiles.Text), ContentJson.ToBytes(data.Text));
        }

        // 読み込み時の既定値で保存漏れを隠さないよう、保存後の JSON を直接検査する。
        static JObject SaveWithoutOptionalSlots(Action<ContentEditing> change)
        {
            var directory = Directory.CreateTempSubdirectory("optional-slots-");
            try
            {
                WriteWithoutOptionalSlots(Path.Combine(TestContext.CurrentContext.TestDirectory, "Production"),
                    directory.FullName);

                var edit = new ContentEditing(directory.FullName);
                change(edit);
                edit.Save();
                return JObject.Parse(File.ReadAllText(Path.Combine(directory.FullName, ContentFiles.Visuals)));
            }
            finally
            {
                directory.Delete(true);
            }
        }

        [Test]
        public void FixWritesMissingOptionalSlotsWithDefaults()
        {
            var saved = SaveWithoutOptionalSlots(edit => edit.Fix());
            var expected = new JObject
            {
                ["image"] = null, ["scale"] = 1, ["pivot"] = new JArray(0.5, 0.5),
                ["order"] = 0, ["elevation"] = 0, ["shadow"] = false
            };
            foreach (var id in OptionalIds)
            {
                var slot = saved.SelectToken(SlotCatalog.SlotPath(id));
                Assert.That(JToken.DeepEquals(slot, expected), Is.True, id + ": " + slot);
            }
        }

        [Test]
        public void AddDishKeepsMissingOptionalSlotsAbsent()
        {
            var saved = SaveWithoutOptionalSlots(edit => edit.AddDish(new DishData
            {
                Id = "soup", BaseScore = 120, TimeLimitSec = 12,
                Steps = new[] { new StepData { Id = "boil", Heat = HeatLevel.Mid, RequiredSec = 1.5m } }
            }, new DishWeightData { Early = 7, Late = 9 }));

            Assert.That(saved["dish"]["soup"], Is.TypeOf<JObject>());
            foreach (var id in OptionalIds)
                Assert.That(saved.SelectToken(SlotCatalog.SlotPath(id)), Is.Null, id);
        }

        [Test]
        [Category("W37-01")]
        public void DirectoryReportsMissingSlotsOnlyAsDummies()
        {
            var directory = Directory.CreateTempSubdirectory("w48-slots-");
            try
            {
                WriteWithoutOptionalSlots(W38Directory, directory.FullName);

                var issues = ContentValidator.ValidateDirectory(directory.FullName);
                Assert.That(issues.Where(issue => issue.Severity == ContentSeverity.Error), Is.Empty);
                // 書式を固定する4件。
                var paths = new List<string>
                    { "ui['panel.window']", "ui.tape", "title['button.selected']", "hazard['warning.band']" };
                // 38個すべて。
                paths.AddRange(OptionalIds.Select(SlotCatalog.SlotPath));
                foreach (var key in paths.Distinct())
                {
                    var issue = issues.Where(i => i.Key == key).Single();
                    Assert.That(issue.Code, Is.EqualTo("dummy"), key);
                    Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Info), key);
                }
            }
            finally
            {
                directory.Delete(true);
            }
        }

        [TestCase("ui.knob")]
        [TestCase("ui.balloon")]
        [TestCase("title.button")]
        [TestCase("hazard.warning")]
        public void RequiredSlotsStillCannotBeMissing(string required)
        {
            var visuals = ReadVisuals();
            foreach (var id in OptionalIds) Assert.That(RemoveSlot(visuals, id), Is.True, id);
            Assert.That(RemoveSlot(visuals, required), Is.True, required);

            var issue = ContentValidator.ValidateCatalog(WithVisuals(visuals)).Single();
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.File, Is.EqualTo(ContentFiles.Visuals));
            Assert.That(issue.Key, Is.EqualTo(required));
            Assert.That(issue.Message, Does.Contain(required));
        }

        [TestCase("ui", "panel.unknown")]
        [TestCase("title", "button.hover")]
        public void UnknownKeysAreStillErrors(string category, string key)
        {
            var visuals = ReadVisuals();
            var group = (JObject)visuals[category];
            var added = group.Properties().First().Value.DeepClone();
            group.Add(key, added);

            var issue = ContentValidator.ValidateCatalog(WithVisuals(visuals)).Single();
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Key, Is.EqualTo(group[key].Path));
        }

        // 左用の箱の絵が無いとき（image が null）は、検証が通り、絵は無いものとして読む。BoardPresenter は右の絵に戻す（W80）。
        [Test]
        public void W80_LeftPortImageCanBeNull()
        {
            var visuals = ReadVisuals();
            visuals["field"]["port_left"]["image"] = JValue.CreateNull();
            var read = WithVisuals(visuals);

            Assert.That(ContentValidator.ValidateCatalog(read), Is.Empty);

            var catalog = new GameContent(ContentData.Read(read), "normal").Catalog;
            Assert.That(catalog.Slots[GameSlotIds.PortLeft].Image, Is.Null);
        }

        [Test]
        public void W80_ProductionLeftPortUsesTheLeftBoxArt()
        {
            var catalog = new GameContent(ContentData.Read(ContentFiles.ReadFrom(
                Path.Combine(TestContext.CurrentContext.TestDirectory, "Production"))), "normal").Catalog;
            Assert.That(catalog.Slots[GameSlotIds.PortLeft].Image, Is.EqualTo("field/belt_box_left.png"));
            Assert.That(catalog.Slots[GameSlotIds.LeftBelt].Image, Is.EqualTo("field/belt_left_straight.png"));
            Assert.That(catalog.Slots[GameSlotIds.RightBelt].Image, Is.EqualTo("field/belt_right_straight.png"));
        }

        // W86：箱はベルトの太さに合わせて大きくした（0.48 → 0.75）。ベルトは長さ（横）の倍率を変えず、太さ（縦）は口ごとに実行時に縮めるので、
        // スロットの倍率は 1 つのまま（0.82）。箱の倍率が変わると口ごとのベルトの太さの前提が崩れるので、気づけるよう固定する
        [Test]
        public void W86_ProductionBoxesAreBigEnoughForTheBeltAndBeltLengthIsUnchanged()
        {
            var catalog = new GameContent(ContentData.Read(ContentFiles.ReadFrom(
                Path.Combine(TestContext.CurrentContext.TestDirectory, "Production"))), "normal").Catalog;
            Assert.That(catalog.Slots[GameSlotIds.Port].Scale, Is.EqualTo(0.75f));
            Assert.That(catalog.Slots[GameSlotIds.PortLeft].Scale, Is.EqualTo(0.75f));
            Assert.That(catalog.Slots[GameSlotIds.LeftBelt].Scale, Is.EqualTo(0.82f));
            Assert.That(catalog.Slots[GameSlotIds.RightBelt].Scale, Is.EqualTo(0.82f));
        }

        // 結果画面の背景の絵が無いとき（image が null）は、検証が通り、絵は無いものとして読む。ResultPresenter は今のグラデーションのままにする（W81）。
        [Test]
        public void W81_ResultBackdropImageCanBeNull()
        {
            var visuals = ReadVisuals();
            visuals["ui"]["result_backdrop"]["image"] = JValue.CreateNull();
            var read = WithVisuals(visuals);

            Assert.That(ContentValidator.ValidateCatalog(read), Is.Empty);

            var catalog = new GameContent(ContentData.Read(read), "normal").Catalog;
            Assert.That(catalog.Slots[CommonSlotIds.ResultBackdrop].Image, Is.Null);
        }

        [Test]
        public void W81_ProductionResultBackdropUsesTheClosedKitchen()
        {
            var catalog = new GameContent(ContentData.Read(ContentFiles.ReadFrom(
                Path.Combine(TestContext.CurrentContext.TestDirectory, "Production"))), "normal").Catalog;
            Assert.That(catalog.Slots[CommonSlotIds.ResultBackdrop].Image, Is.EqualTo("ui/kitchen_background_closed.png"));
            // 盤面の背景は今までの絵のまま。
            Assert.That(catalog.Slots[GameSlotIds.Backdrop].Image, Is.EqualTo("field/kitchen_background.png"));
        }

        // スロットそのものが null ならエラー（制作データ管理設計書 9.1）。省略と同じに扱って既定値で補わない。
        // dish.plate は料理の分類の中にあり、ui とは別の読み方をするので、両方で確かめる（事後審査 M02 B2）
        [TestCase("ui", "tape")]
        [TestCase("dish", "plate")]
        public void NullIsNotTreatedAsMissing(string category, string key)
        {
            var visuals = ReadVisuals();
            visuals[category][key] = JValue.CreateNull();

            var issue = ContentValidator.ValidateCatalog(WithVisuals(visuals)).Single();
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Key, Is.EqualTo(category + "." + key));
        }

        [TestCase("ui['panel.window'].scale", 0)]
        [TestCase("ui['gauge.fill'].scale", 20.5)]
        [TestCase("title['button.pressed'].pivot[0]", 1.1)]
        [TestCase("ui['panel.window'].image", "../window.png")]
        public void WrittenValuesAreStillChecked(string path, object value)
        {
            var visuals = ReadVisuals();
            visuals.SelectToken(path).Replace(JToken.FromObject(value));

            var issue = ContentValidator.ValidateCatalog(WithVisuals(visuals)).Single();
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Key, Is.EqualTo(path));
        }
    }
}
