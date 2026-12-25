using System;
using System.IO;
using System.Linq;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.EditMode
{
    // W39 の製品ウィンドウと B05 の保存先を接続する。画面表示の代わりにテスト用パネルに載せる。
    public sealed class ContentWindowTests
    {
        const string NameKey = "names.fried_rice";
        const string StepKey = "names['fried_rice.fry']";
        string directory;
        IDisposable scope;
        ContentWindow window;
        GameObject host;
        PanelSettings settings;
        VisualElement root;

        string PathOf(string file) => Path.Combine(directory, file);

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "W39-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            foreach (string file in ContentFiles.All)
                File.Copy(Path.Combine("Assets/Tests/Editor/Resources/W38", file), PathOf(file));
            scope = ContentStore.UseDirectoryForTests(directory);
            host = new GameObject("W39") { hideFlags = HideFlags.HideAndDontSave };
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = settings;
            root = document.rootVisualElement;
            window = ScriptableObject.CreateInstance<ContentWindow>();
            window.Build(root, directory);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                try { Object.DestroyImmediate(window); }
                finally
                {
                    try { Object.DestroyImmediate(host); }
                    finally { Object.DestroyImmediate(settings); }
                }
            }
            finally
            {
                try { scope.Dispose(); }
                finally { Directory.Delete(directory, true); }
            }
        }

        void Click(string name, VisualElement parent = null)
        {
            var button = (parent ?? root).Q<Button>(name);
            Assert.That(button, Is.Not.Null, name);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        VisualElement Row(string file, string key)
        {
            var row = root.Q(file + ":" + key);
            Assert.That(row, Is.Not.Null, key);
            return row;
        }

        [Test, Description("W39-01 保存する組み合わせだけを検証する")]
        public void RejectPartialRangeButAllowBothBoundsTogether()
        {
            const string min = "core.heatLevels.mid.minTemp";
            const string max = "core.heatLevels.mid.maxTemp";
            var original = File.ReadAllBytes(PathOf(ContentFiles.Balance));
            root.Q<FloatField>(min).value = 150;
            root.Q<FloatField>(max).value = 155;
            Click("save", Row(ContentFiles.Balance, min));
            Assert.That(File.ReadAllBytes(PathOf(ContentFiles.Balance)), Is.EqualTo(original));
            Assert.That(ContentStore.PendingChanges, Has.Count.EqualTo(2));
            Assert.That(root.Q<HelpBox>("save-error").text, Does.Contain("core.heatLevels.mid"));
            Click("save-all");
            Assert.That(root.Q<HelpBox>("save-error"), Is.Null);
            Assert.That(ContentStore.AnyDirty, Is.False);
            var range = ContentData.Read(ContentFiles.ReadFrom(directory)).Balance.Core.HeatLevels.Mid;
            Assert.That(range.MinTemp, Is.EqualTo(150));
            Assert.That(range.MaxTemp, Is.EqualTo(155));
        }

        [Test, Description("W39-02 不正な編集を含む一括保存と、無関係の個別保存")]
        public void ZeroSecondsStopsAllWritesButNotAnIndependentEdit()
        {
            const string seconds = "core.dishes[0].steps[0].requiredSec";
            var original = ContentFiles.All.Select(f => File.ReadAllText(PathOf(f))).ToArray();
            root.Q<TextField>(seconds).value = "0";
            Click("文言");
            root.Q<TextField>(NameKey).value = "五目炒飯";
            Click("save-all");
            Assert.That(ContentFiles.All.Select(f => File.ReadAllText(PathOf(f))), Is.EqualTo(original));
            Assert.That(ContentStore.PendingChanges, Has.Count.EqualTo(2));
            Assert.That(root.Q<HelpBox>("save-error").text, Does.Contain("requiredSec"));
            Click("save", Row(ContentFiles.Text, NameKey));
            Assert.That(ContentStore.PendingChanges.Single().TokenPath, Is.EqualTo(seconds));
            Assert.That(ContentStore.ReadSaved().Text.Names["fried_rice"], Is.EqualTo("五目炒飯"));
        }

        [Test, Description("W39-02 一時ストアの終了後も元のウィンドウで編集できる")]
        public void ExistingWindowReturnsToItsOwnEditsAfterTestScope()
        {
            Click("文言");
            root.Q<TextField>(NameKey).value = "元の未保存値";
            var outer = ContentStore.Current;
            using (ContentStore.UseDirectoryForTests(directory))
            {
                ContentStore.Edit(data => data.Text.Names["fried_rice"] = "一時データ");
            }
            Assert.That(ContentStore.Current, Is.SameAs(outer));
            Assert.That(root.Q<TextField>(NameKey).value, Is.EqualTo("元の未保存値"));
            Assert.That(Row(ContentFiles.Text, NameKey).Q<Label>().text, Does.Contain("元の未保存値"));
            root.Q<TextField>(NameKey).value = "復帰後の変更";
            Assert.That(outer.Text.Names["fried_rice"], Is.EqualTo("復帰後の変更"));
        }

        [Test, Description("W39-01 秒数を丸めずに Undo・Redo・保存する")]
        public void SecondsKeepDecimalPrecisionThroughWindowUndoAndSave()
        {
            using var history = ContentStore.UseDirectoryForTests(directory, recordUndo: true);
            window.Build(root, directory);
            const string key = "core.dishes[0].timeLimitSec";
            const decimal value = 8.0249999999999999999m;
            root.Q<TextField>(key).value = "8.0249999999999999999";
            Assert.That(ContentStore.Current.Balance.Core.Dishes[0].TimeLimitSec, Is.EqualTo(value));
            UnityEditor.Undo.FlushUndoRecordObjects();
            UnityEditor.Undo.PerformUndo();
            Assert.That(ContentStore.AnyDirty, Is.False);
            Assert.That(root.Q<TextField>(key).value, Is.EqualTo("8"));
            UnityEditor.Undo.PerformRedo();
            Assert.That(root.Q<TextField>(key).value, Is.EqualTo("8.0249999999999999999"));
            Click("save", Row(ContentFiles.Balance, key));
            var core = ContentData.Read(ContentFiles.ReadFrom(directory)).Balance.Core;
            Assert.That(core.Dishes[0].TimeLimitSec, Is.EqualTo(value));
            Assert.That(RulesBuilder.Build(core, "normal").Dishes["fried_rice"].TimeLimitTicks, Is.EqualTo(481));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Description("W39-01 書き込めなかった変更を残して再試行できる（一括保存は2ファイル目失敗時の復旧まで検証する）")]
        public void LockedFileLeavesAnEditableChange(bool saveAll)
        {
            if (saveAll) root.Q<FloatField>("core.heatLevels.mid.minTemp").value = 122;
            Click("文言");
            root.Q<TextField>(NameKey).value = "変更";
            var path = PathOf(ContentFiles.Text);
            var before = ContentFiles.All.ToDictionary(f => f, f => File.ReadAllBytes(PathOf(f)));
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (saveAll) Click("save-all");
                else Click("save", Row(ContentFiles.Text, NameKey));
                Assert.That(ContentStore.AnyDirty, Is.True);
                Assert.That(ContentStore.PendingChanges, Has.Count.EqualTo(saveAll ? 2 : 1));
                Assert.That(root.Q<HelpBox>("save-error"), Is.Not.Null);
            }
            foreach (string file in ContentFiles.All)
                Assert.That(File.ReadAllBytes(PathOf(file)), Is.EqualTo(before[file]), file);
            Assert.That(ContentData.Read(ContentFiles.ReadFrom(directory)).Text.Names["fried_rice"], Is.EqualTo("チャーハン"));
            if (saveAll)
                Assert.That(ContentData.Read(ContentFiles.ReadFrom(directory)).Balance.Core.HeatLevels.Mid.MinTemp, Is.Not.EqualTo(122));
            Click("save-all");
            Assert.That(ContentStore.AnyDirty, Is.False);
            Assert.That(ContentStore.ReadSaved().Text.Names["fried_rice"], Is.EqualTo("変更"));
            Assert.That(ContentData.Read(ContentFiles.ReadFrom(directory)).Text.Names["fried_rice"], Is.EqualTo("変更"));
            if (saveAll)
                Assert.That(ContentData.Read(ContentFiles.ReadFrom(directory)).Balance.Core.HeatLevels.Mid.MinTemp, Is.EqualTo(122));
        }

        [TestCase(ContentFiles.Balance, "core.heatLevels.mid.minTemp")]
        [TestCase(ContentFiles.Visuals, "kitchen.pot.image")]
        [TestCase(ContentFiles.Text, NameKey)]
        [Description("W39-01")]
        public void IndividualSaveWritesOnlyTheChosenValue(string file, string key)
        {
            var expected = ContentData.Read(ContentFiles.ReadFrom(directory));
            var before = ContentFiles.All.ToDictionary(f => f, f => File.ReadAllBytes(PathOf(f)));
            if (file == ContentFiles.Balance)
            {
                root.Q<FloatField>(key).value = 122;
                expected.Balance.Core.HeatLevels.Mid.MinTemp = 122;
            }
            else if (file == ContentFiles.Visuals)
            {
                Click("画像");
                root.Q<TextField>(key).value = "kitchen/pot.png";
                expected.Visuals.Kitchen["pot"].Image = "kitchen/pot.png";
            }
            else
            {
                Click("文言");
                root.Q<TextField>(key).value = "五目炒飯";
                expected.Text.Names["fried_rice"] = "五目炒飯";
            }
            Click("save", Row(file, key));
            ContentStore.Reload();
            var data = ContentStore.Current;
            Assert.That(ContentJson.Format(data.Balance), Is.EqualTo(ContentJson.Format(expected.Balance)));
            Assert.That(ContentJson.Format(data.Visuals), Is.EqualTo(ContentJson.Format(expected.Visuals)));
            Assert.That(ContentJson.Format(data.Text), Is.EqualTo(ContentJson.Format(expected.Text)));
            foreach (string other in ContentFiles.All.Where(f => f != file))
                Assert.That(File.ReadAllBytes(PathOf(other)), Is.EqualTo(before[other]));
        }

        [Test, Description("W39-02")]
        public void IndividualRevertRebindsFieldsAndKeepsTheOtherEdit()
        {
            var before = ContentFiles.All.Select(f => File.ReadAllText(PathOf(f))).ToArray();
            Click("文言");
            root.Q<TextField>(NameKey).value = "五目炒飯";
            root.Q<TextField>(StepKey).value = "強く炒める";
            Click("revert", Row(ContentFiles.Text, StepKey));
            Assert.That(root.Q<TextField>(StepKey).value, Is.EqualTo("炒める"));
            Assert.That(root.Q<TextField>(NameKey).value, Is.EqualTo("五目炒飯"));
            Assert.That(ContentStore.PendingChanges.Single().TokenPath, Is.EqualTo(NameKey));
            Assert.That(ContentFiles.All.Select(f => File.ReadAllText(PathOf(f))), Is.EqualTo(before));
            root.Q<TextField>(StepKey).value = "再編集";
            Click("save", Row(ContentFiles.Text, StepKey));
            Assert.That(ContentStore.ReadSaved().Text.Names["fried_rice.fry"], Is.EqualTo("再編集"));
            Assert.That(ContentStore.ReadSaved().Text.Names["fried_rice"], Is.EqualTo("チャーハン"));
            Assert.That(ContentStore.PendingChanges.Single().TokenPath, Is.EqualTo(NameKey));
        }

        [Test, Description("W39-02")]
        public void ValidationUsesUnwrittenTextAndReportsTheDottedKey()
        {
            Click("文言");
            root.Q<TextField>(StepKey).value = "";
            Click("検証");
            Assert.That(root.Query<HelpBox>().ToList().Any(box =>
                box.messageType == HelpBoxMessageType.Error && box.text.Contains(StepKey)), Is.True);
            Assert.That(ContentStore.ReadSaved().Text.Names["fried_rice.fry"], Is.EqualTo("炒める"));
        }

        [Test, Description("W39-03 の検証表示")]
        public void ValidationDistinguishesMissingImageFromMissingSlot()
        {
            int CleanSections() => root.Query<Label>().ToList().Count(label => label.text == "エラー・警告なし");
            // W38 の見本が意図的に持つ画像欠落と Tick 丸めの警告を、試験用コピーで解消する。
            ContentStore.Edit(data =>
            {
                data.Visuals.Dish["fried_rice"]["cooking"].Image = null;
                data.Balance.Core.Customer.ReactionSec = 0.5m;
            });
            Assert.That(ContentStore.SaveAll(), Is.True);
            Click("検証");
            Assert.That(CleanSections(), Is.EqualTo(2), "画像未割当の情報は警告に含めない");
            Click("画像");
            root.Q<TextField>("kitchen.pot.image").value = "kitchen/pot.png";
            Click("save-all");
            Click("検証");
            Assert.That(root.Query<HelpBox>().ToList().Any(box =>
                box.messageType == HelpBoxMessageType.Warning && box.text.Contains("missing-image") &&
                box.text.Contains("kitchen.pot.image")), Is.True);
            Assert.That(CleanSections(), Is.EqualTo(1), "画像欠落は保存済みの側だけに警告");

            ContentStore.Edit(data => data.Visuals.Kitchen.Remove("pot"));
            Assert.That(root.Query<HelpBox>().ToList().Any(box =>
                box.messageType == HelpBoxMessageType.Error && box.text.Contains("kitchen.pot")), Is.True);
        }

        [TestCase("syntax")]
        [TestCase("missing-file")]
        [Description("W39-03 読み込みに失敗しても保存済みのファイルを検証できる")]
        public void ValidationShowsDiskErrorsUntilReloadSucceeds(string code)
        {
            var path = PathOf(ContentFiles.Balance);
            var original = File.ReadAllBytes(path);
            if (code == "syntax") File.WriteAllText(path, "{");
            else File.Delete(path);
            ContentStore.Reload();
            Assert.That(ContentStore.Current, Is.Null);
            Click("検証");
            bool HasLabel(string text) => root.Query<Label>().ToList().Any(label => label.text == text);
            Assert.That(HasLabel("編集中の値と参照"), Is.False);
            Assert.That(HasLabel("保存済みのファイルと画像"), Is.True);
            Assert.That(root.Q<ScrollView>().Query<HelpBox>().ToList().Any(box =>
                box.messageType == HelpBoxMessageType.Error && box.text.Contains(ContentFiles.Balance)
                && box.text.Contains($"[{code}]")), Is.True);

            File.WriteAllBytes(path, original);
            ContentStore.Reload();
            Assert.That(HasLabel("編集中の値と参照"), Is.True);
            Assert.That(HasLabel("保存済みのファイルと画像"), Is.True);
            Assert.That(root.Query<HelpBox>().ToList().Any(box => box.text.Contains($"[{code}]")), Is.False);
            Click("料理");
            Assert.That(root.Q<FloatField>("core.heatLevels.mid.minTemp"), Is.Not.Null);
        }

        [TestCase(1e29f)]
        [TestCase(-1e30f)]
        [TestCase(float.MaxValue)]
        [TestCase(1e-30f)]
        [TestCase(1.4e-28f)]
        [TestCase(-1.4e-28f)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NaN)]
        [Description("W39-02")]
        public void InvalidScaleDoesNotBreakPendingChanges(float invalid)
        {
            root.Q<FloatField>("core.heatLevels.mid.minTemp").value = 122;
            Click("画像");
            const string key = "kitchen.pot.scale";
            var field = root.Q<FloatField>(key);
            field.value = 1.25f;
            field.value = invalid;
            Assert.That(field.value, Is.EqualTo(1.25f));
            Assert.That(ContentStore.Current.Visuals.Kitchen["pot"].Scale, Is.EqualTo(1.25f));
            Assert.That(root.Q<HelpBox>(key + ".error"), Is.Not.Null);
            Assert.That(ContentStore.PendingChanges.Count, Is.EqualTo(2));
            field.value = 1.5f;
            Assert.That(root.Q<HelpBox>(key + ".error"), Is.Null);
            Click("save", Row(ContentFiles.Visuals, key));
            Assert.That(ContentStore.ReadSaved().Visuals.Kitchen["pot"].Scale, Is.EqualTo(1.5f));
            Assert.That(ContentStore.PendingChanges.Count, Is.EqualTo(1));
        }

        [Test, Description("W39-02")]
        public void NumericFieldsRejectOverflowButKeepRepresentableValues()
        {
            const string heat = "core.heatLevels.mid.minTemp";
            var temperature = root.Q<FloatField>(heat);
            var original = temperature.value;
            temperature.value = -1e29f;
            Assert.That(temperature.value, Is.EqualTo(original));
            Click("画像");
            var pivot = root.Q<Vector2Field>("kitchen.pot.pivot");
            var before = pivot.value;
            pivot.value = new Vector2(float.NegativeInfinity, 0.25f);
            Assert.That(pivot.value, Is.EqualTo(before));
            pivot.value = new Vector2(0.25f, 1e30f);
            Assert.That(pivot.value, Is.EqualTo(before));
            pivot.value = new Vector2(1.4e-28f, 0.25f);
            Assert.That(pivot.value, Is.EqualTo(before));
            pivot.value = new Vector2(0.25f, -1.4e-28f);
            Assert.That(pivot.value, Is.EqualTo(before));
            Assert.That(ContentStore.AnyDirty, Is.False);
            var scale = root.Q<FloatField>("kitchen.pot.scale");
            scale.value = 1e-28f;
            Assert.That(ContentStore.Current.Visuals.Kitchen["pot"].Scale, Is.EqualTo(1e-28f));
            scale.value = 1e28f;
            Assert.That(ContentStore.Current.Visuals.Kitchen["pot"].Scale, Is.EqualTo(1e28f));
            Assert.That(ContentStore.PendingChanges.Count, Is.EqualTo(1));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        [Description("W39-02、W39-04")]
        public void NonFiniteInputKeepsUnsavedTextAcrossExternalChange(float invalid)
        {
            Click("文言");
            root.Q<TextField>(NameKey).value = "編集中";
            Click("料理");
            var temperature = root.Q<FloatField>("core.heatLevels.mid.minTemp");
            float previous = temperature.value;
            temperature.value = invalid;
            Assert.That(temperature.value, Is.EqualTo(previous));
            Assert.That(ContentStore.Current.Balance.Core.HeatLevels.Mid.MinTemp, Is.EqualTo(previous));
            Assert.That(root.Q<HelpBox>(temperature.name + ".error").text, Does.Contain("元の値"));

            Click("画像");
            var pivot = root.Q<Vector2Field>("kitchen.pot.pivot");
            var original = pivot.value;
            foreach (var point in new[] { new Vector2(invalid, 0.25f), new Vector2(0.25f, invalid) })
            {
                pivot.value = point;
                Assert.That(pivot.value, Is.EqualTo(original));
                Assert.That(ContentStore.Current.Visuals.Kitchen["pot"].Pivot, Is.EqualTo(new[] { original.x, original.y }));
                Assert.That(root.Q<HelpBox>(pivot.name + ".error").text, Does.Contain("元の値"));
            }
            Assert.That(ContentStore.AnyDirty, Is.True);
            Assert.That(ContentStore.PendingChanges.Single().TokenPath, Is.EqualTo(NameKey));

            var path = PathOf(ContentFiles.Text);
            var external = File.ReadAllText(path).Replace("チャーハン", "外部の変更");
            File.WriteAllText(path, external);
            ContentStore.OnFilesChanged();
            Assert.That(ContentStore.HasExternalChange, Is.True);
            Assert.That(ContentStore.AnyDirty, Is.True);
            Assert.That(ContentStore.PendingChanges.Single().TokenPath, Is.EqualTo(NameKey));
            Click("文言");
            Assert.That(root.Q<TextField>(NameKey).value, Is.EqualTo("編集中"));
            Assert.That(ContentStore.Current.Text.Names["fried_rice"], Is.EqualTo("編集中"));
            Assert.That(File.ReadAllText(path), Is.EqualTo(external));
        }

        [Test, Description("W39-03 の外部更新")]
        public void CleanWindowReflectsExternalEditAfterSaving()
        {
            Click("文言");
            root.Q<TextField>(NameKey).value = "五目炒飯";
            Click("save-all");
            var path = PathOf(ContentFiles.Text);
            File.WriteAllText(path, File.ReadAllText(path).Replace("五目炒飯", "外部の更新"));
            ContentStore.OnFilesChanged();
            Assert.That(root.Q<TextField>(NameKey).value, Is.EqualTo("外部の更新"));
            Assert.That(ContentStore.AnyDirty, Is.False);
        }

        [Test, Description("W39-05")]
        public void IndividualSaveDialogWarnsAboutAllUnsavedFiles()
        {
            var error = new ContentConflictException(new[] { ContentFiles.Text });
            Assert.That(ContentStore.ConflictMessage(error), Does.Contain(ContentFiles.Text)
                .And.Contain("料理・画像・文言").And.Contain("すべての未保存の編集を破棄").And.Contain("全ファイル"));
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        [TestCase(false, true)]
        [Description("W39-04、W39-05")]
        public void ExternalChangeSurvivesCancellationAndReload(bool notify, bool retrySave)
        {
            var original = ContentStore.Current.Balance.Core.HeatLevels.Mid.MinTemp;
            root.Q<FloatField>("core.heatLevels.mid.minTemp").value = 122;
            Click("文言");
            root.Q<TextField>(NameKey).value = "未保存";
            var path = PathOf(ContentFiles.Text);
            var external = File.ReadAllText(path).Replace("チャーハン", "外部の変更");
            File.WriteAllText(path, external);
            if (notify) ContentStore.OnFilesChanged();
            else Click("save", Row(ContentFiles.Text, NameKey));
            Click("cancel");
            Assert.That(ContentStore.Current.Balance.Core.HeatLevels.Mid.MinTemp, Is.EqualTo(122));
            Assert.That(ContentStore.ReadSaved().Balance.Core.HeatLevels.Mid.MinTemp, Is.EqualTo(original));
            Assert.That(root.Q<TextField>(NameKey).value, Is.EqualTo("未保存"));
            Click("料理");
            Click("文言");
            Assert.That(root.Q<ContentConflictNotice>(), Is.Not.Null);
            Assert.That(ContentStore.PendingChanges.Count, Is.EqualTo(2));
            if (retrySave) Click("save-all");
            Assert.That(File.ReadAllText(path), Is.EqualTo(external));
            Click("reload");
            Assert.That(root.Q<ContentConflictNotice>(), Is.Null);
            Assert.That(ContentStore.HasExternalChange, Is.False);
            Assert.That(ContentStore.Current.Balance.Core.HeatLevels.Mid.MinTemp, Is.EqualTo(original));
            Assert.That(root.Q<TextField>(NameKey).value, Is.EqualTo("外部の変更"));
            Assert.That(ContentStore.AnyDirty, Is.False);
        }

        [Test, Description("W39-04、W39-05")]
        public void CanReloadExternalChangeAfterRevertingEveryFile()
        {
            const string heat = "core.heatLevels.mid.minTemp";
            root.Q<FloatField>(heat).value = 122;
            Click("文言");
            root.Q<TextField>(NameKey).value = "未保存";
            string path = PathOf(ContentFiles.Text);
            string external = File.ReadAllText(path).Replace("チャーハン", "外部の変更");
            File.WriteAllText(path, external);
            ContentStore.OnFilesChanged();
            Click("cancel");
            Click("save-all");
            Click("revert", Row(ContentFiles.Text, NameKey));
            Click("cancel");
            Assert.That(ContentStore.Current.Balance.Core.HeatLevels.Mid.MinTemp, Is.EqualTo(122));
            Click("revert", Row(ContentFiles.Balance, heat));

            Assert.That(ContentStore.AnyDirty, Is.False);
            Assert.That(ContentStore.HasExternalChange, Is.True);
            Assert.That(root.Q<Button>("cancel"), Is.Null);
            Click("料理");
            Click("文言");
            Assert.That(root.Q<TextField>(NameKey).value, Is.EqualTo("チャーハン"));
            Click("reload");
            Assert.That(root.Q<TextField>(NameKey).value, Is.EqualTo("外部の変更"));
            Assert.That(ContentStore.HasExternalChange, Is.False);
            Assert.That(root.Q<Button>("reload"), Is.Null);
            Assert.That(File.ReadAllText(path), Is.EqualTo(external));
        }

        [Test, Description("W39-01 秒数が decimal への変換で Tick 境界を越える入力を拒否する")]
        public void SecondsRejectRoundingAcrossTickBoundary()
        {
            const string key = "core.dishes[0].timeLimitSec";
            const string previous = "8.0249999999999999999";
            var field = root.Q<TextField>(key);
            var error = root.Q<HelpBox>(key + ".error");
            long Ticks() => RulesBuilder.Build(ContentStore.Current.Balance.Core, "normal")
                .Dishes["fried_rice"].TimeLimitTicks;

            field.value = previous;
            Assert.That(Ticks(), Is.EqualTo(481));
            field.value = "8.02499999999999999999999999999";
            Assert.That(field.value, Is.EqualTo(previous));
            Assert.That(Ticks(), Is.EqualTo(481));
            Assert.That(error.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(error.text, Does.Contain("正確"));

            field.value = "0008.02500000000000000000000000000";
            Assert.That(error.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(ContentStore.Current.Balance.Core.Dishes[0].TimeLimitSec, Is.EqualTo(8.025m));
            Assert.That(Ticks(), Is.EqualTo(482));
        }

        [TestCase("0.00000000000000000000000000001")]
        [TestCase("1.25000000000000000000000000001")]
        [Description("W39-02 必要時間の精度が失われても変更一覧に追加しない")]
        public void SecondsRejectInexactStepDuration(string input)
        {
            const string key = "core.dishes[0].steps[0].requiredSec";
            var field = root.Q<TextField>(key);
            var original = field.value;
            field.value = input;
            Assert.That(field.value, Is.EqualTo(original));
            Assert.That(ContentStore.AnyDirty, Is.False);
            Assert.That(root.Q<HelpBox>(key + ".error").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            field.value = ".500";
            Assert.That(ContentStore.Current.Balance.Core.Dishes[0].Steps[0].RequiredSec, Is.EqualTo(0.5m));
        }

        [Test, Description("W39-05")]
        public void NewlineOnlyChangeAllowsIndividualSave()
        {
            Click("文言");
            root.Q<TextField>(NameKey).value = "五目炒飯";
            string path = PathOf(ContentFiles.Text);
            string text = File.ReadAllText(path);
            File.WriteAllText(path, text.Contains("\r\n") ? text.Replace("\r\n", "\n") : text.Replace("\n", "\r\n"));
            Click("save", Row(ContentFiles.Text, NameKey));
            Assert.That(ContentStore.AnyDirty, Is.False);
            Assert.That(new ContentDocument(directory).Current.Text.Names["fried_rice"], Is.EqualTo("五目炒飯"));
        }

        [Test, Description("W39-05 競合時の全破棄再読込は確認が拒否されると実行しない")]
        public void ConflictReloadWaitsForConfirmationBeforeDiscardingEdits()
        {
            Click("文言");
            root.Q<TextField>(NameKey).value = "未保存の編集";
            var path = PathOf(ContentFiles.Text);
            var external = File.ReadAllText(path).Replace("チャーハン", "外部の変更");
            File.WriteAllText(path, external);
            ContentStore.OnFilesChanged();

            int asks = 0;
            bool allow = false;
            window.ConfirmConflictReload = () =>
            {
                asks++;
                return allow;
            };
            window.Build(root, directory);

            Click("reload");
            Assert.That(asks, Is.EqualTo(1));
            Assert.That(ContentStore.AnyDirty, Is.True);
            Assert.That(ContentStore.Current.Text.Names["fried_rice"], Is.EqualTo("未保存の編集"));
            Assert.That(root.Q<ContentConflictNotice>(), Is.Not.Null);

            allow = true;
            Click("reload");
            Assert.That(asks, Is.EqualTo(2));
            Assert.That(ContentStore.AnyDirty, Is.False);
            Assert.That(ContentStore.Current.Text.Names["fried_rice"], Is.EqualTo("外部の変更"));
            Assert.That(root.Q<ContentConflictNotice>(), Is.Null);
        }

        [Test, Description("W39-03 検証タブで読み込み例外が出ても空にならずエラーを表示する")]
        public void ValidationTabShowsErrorInsteadOfBlankWhenFileCannotBeRead()
        {
            var path = PathOf(ContentFiles.Text);
            using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.DoesNotThrow(() => Click("検証"));
                var box = root.Q<HelpBox>("validation-error");
                Assert.That(box, Is.Not.Null);
                Assert.That(box.messageType, Is.EqualTo(HelpBoxMessageType.Error));
                Assert.That(root.Q<ScrollView>().childCount, Is.GreaterThan(0));
            }
        }
    }
}
