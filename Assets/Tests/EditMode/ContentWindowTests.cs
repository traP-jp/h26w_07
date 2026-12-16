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
                Object.DestroyImmediate(window);
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(settings);
            }
            finally
            {
                scope.Dispose();
                Directory.Delete(directory, true);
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

        [TestCase(true)]
        [TestCase(false)]
        [Description("W39-04、W39-05")]
        public void ExternalChangeSurvivesCancellationAndReload(bool notify)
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
            Click("save-all");
            Assert.That(File.ReadAllText(path), Is.EqualTo(external));
            Click("reload");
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
    }
}
