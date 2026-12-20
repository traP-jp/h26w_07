using System;
using System.IO;
using System.Linq;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Infrastructure.Content;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using Fields = Hackathon26Win07.EditorTools.ContentFields;

namespace Hackathon26Win07.Tests.ContentFields
{
    public sealed class ContentFieldsTests
    {
        const string TempKey = "core.heatLevels.mid.minTemp";
        const string ImageKey = "kitchen.pot.image";
        const string NameKey = "names.fried_rice";
        const string Image = "kitchen/pot.png";

        GameObject host;
        PanelSettings settings;
        string directory;
        VisualElement Root { get; set; }
        ContentData data;
        string edited;
        string originalText;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "W39-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            foreach (var file in ContentFiles.All)
                File.Copy(Path.Combine(Application.dataPath, "Tests", "Editor", "Resources", "W38", file), Copy(file));

            // バッチ実行でも変更イベントを送れるよう、ウィンドウを開かずパネルに接続する。
            host = new GameObject("W39") { hideFlags = HideFlags.HideAndDontSave };
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = settings;
            Root = document.rootVisualElement;
            Reload();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(settings);
            Directory.Delete(directory, true);
        }

        string Copy(string file) => Path.Combine(directory, file);

        // B05 の全ファイル再読込を模擬する。外部変更の検出対象は text.json。
        void Reload()
        {
            originalText = File.ReadAllText(Copy(ContentFiles.Text));
            data = ContentData.Read(ContentFiles.ReadFrom(directory));
            edited = null;
            var fields = new Fields((file, change) =>
            {
                edited = file;
                change();
            });
            Root.Clear();
            Root.Add(fields.Cooking(data.Balance));
            Root.Add(fields.Images(data.Visuals));
            Root.Add(fields.Words(data.Text));
        }

        bool WarnIfChanged()
        {
            string current = File.ReadAllText(Copy(ContentFiles.Text));
            if (current.Replace("\r\n", "\n") == originalText.Replace("\r\n", "\n"))
                return false;
            Root.Add(new ContentConflictNotice(ContentFiles.Text, Reload));
            return true;
        }

        bool Save()
        {
            if (edited == ContentFiles.Text && WarnIfChanged()) return false;
            object value = edited switch
            {
                ContentFiles.Balance => data.Balance,
                ContentFiles.Visuals => data.Visuals,
                ContentFiles.Text => data.Text,
                _ => throw new InvalidOperationException("未編集です")
            };
            var names = new CamelCaseNamingStrategy();
            var settings = new JsonSerializerSettings
            {
                ContractResolver = new DefaultContractResolver { NamingStrategy = names },
                Converters = { new StringEnumConverter(names, allowIntegerValues: false) }
            };
            File.WriteAllText(Copy(edited), JsonConvert.SerializeObject(value, settings));
            return true;
        }

        [Test]
        public void DeferredEditsKeepTheirValuesAfterTheChangeEventIsReused()
        {
            Action pending = null;
            var fields = new Fields((_, apply) => pending += apply);
            Root.Clear();
            Root.Add(fields.Words(data.Text));
            Root.Q<TextField>(NameKey).value = "五目炒飯";
            Root.Q<TextField>("lines['line.pot.done'][1]").value = "できあがり！";
            Assert.That(data.Text.Names["fried_rice"], Is.EqualTo("チャーハン"));
            pending();
            Assert.That(data.Text.Names["fried_rice"], Is.EqualTo("五目炒飯"));
            Assert.That(data.Text.Lines["line.pot.done"][1], Is.EqualTo("できあがり！"));
        }

        [TestCase("ui['ui.start']", "開始")]
        [TestCase("names['fried_rice.fry']", "炒める")]
        [Description("W39-02")]
        public void TextValidationLocatesTheExactField(string path, string expected)
        {
            var json = JObject.Parse(originalText);
            json.SelectToken(path).Replace(new JValue(""));
            var issue = ValidateChange(ContentFiles.Text, json);
            Assert.That(issue.Key, Is.EqualTo(path));
            var field = Root.Q<TextField>(issue.Key);
            Assert.That(field, Is.Not.Null);
            Assert.That(field.tooltip, Is.EqualTo(issue.Key));
            Assert.That(field.value, Is.EqualTo(expected));
        }

        [Test, Description("W39-02")]
        public void DialogueValidationLocatesTheGroupAndBothLines()
        {
            var json = JObject.Parse(originalText);
            json["lines"]["line.pot.done"][1] = "";
            var issue = ValidateChange(ContentFiles.Text, json);
            Assert.That(issue.Key, Is.EqualTo("lines['line.pot.done']"));
            var group = Root.Q(issue.Key);
            Assert.That(group, Is.Not.Null);
            for (int i = 0; i < 2; i++)
            {
                var field = group.Q<TextField>($"{issue.Key}[{i}]");
                Assert.That(field, Is.Not.Null);
                Assert.That(field.value, Is.EqualTo(data.Text.Lines["line.pot.done"][i]));
            }
        }

        [Test, Description("W39-02")]
        public void ImageValidationPreservesTheDotInsideTheSlotName()
        {
            var json = JObject.Parse(File.ReadAllText(Copy(ContentFiles.Visuals)));
            json["field"]["belt.left"]["image"] = "../outside.png";
            var issue = ValidateChange(ContentFiles.Visuals, json);
            Assert.That(issue.Key, Is.EqualTo("field['belt.left'].image"));
            var field = Root.Q<TextField>(issue.Key);
            Assert.That(field, Is.Not.Null);
            Assert.That(field.tooltip, Is.EqualTo(issue.Key));
        }

        ContentIssue ValidateChange(string file, JObject json)
        {
            var read = ContentFiles.ReadFrom(directory);
            var bytes = System.Text.Encoding.UTF8.GetBytes(json.ToString());
            var issue = ContentValidator.ValidateCatalog(name => name == file ? bytes : read(name))
                .Single(i => i.Severity == ContentSeverity.Error);
            Assert.That(issue.File, Is.EqualTo(file));
            return issue;
        }

        [TestCase("core.dishes[0].timeLimitSec")]
        [TestCase("core.dishes[0].steps[0].requiredSec")]
        public void SecondsTooltipShowsTheValidationKey(string key)
        {
            Assert.That(Root.Q<TextField>(key).tooltip, Is.EqualTo(key));
        }

        [Test]
        public void InvalidSecondsAreExplainedAndThePreviousValueIsKept()
        {
            const string key = "core.dishes[0].steps[0].requiredSec";
            var field = Root.Q<TextField>(key);
            var error = Root.Q<HelpBox>(key + ".error");
            field.value = "abc";
            Assert.That(field.value, Is.EqualTo("2"));
            Assert.That(error.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(edited, Is.Null);
            field.value = "1.25";
            Assert.That(data.Balance.Core.Dishes[0].Steps[0].RequiredSec, Is.EqualTo(1.25m));
            Assert.That(error.style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [TestCase(ContentFiles.Balance)]
        [TestCase(ContentFiles.Visuals)]
        [TestCase(ContentFiles.Text)]
        [Description("W39-01")]
        public void SaveAndReloadChangesOnlyTheSelectedField(string file)
        {
            var expected = ContentData.Read(ContentFiles.ReadFrom(directory));
            switch (file)
            {
                case ContentFiles.Balance:
                    Root.Q<FloatField>(TempKey).value = 122;
                    expected.Balance.Core.HeatLevels.Mid.MinTemp = 122;
                    break;
                case ContentFiles.Visuals:
                    Root.Q<TextField>(ImageKey).value = Image;
                    expected.Visuals.Kitchen["pot"].Image = Image;
                    break;
                case ContentFiles.Text:
                    Root.Q<TextField>(NameKey).value = "五目炒飯";
                    expected.Text.Names["fried_rice"] = "五目炒飯";
                    break;
            }

            Assert.That(edited, Is.EqualTo(file));
            Assert.That(Save(), Is.True);
            Reload();
            Assert.That(JsonConvert.SerializeObject(data), Is.EqualTo(JsonConvert.SerializeObject(expected)));
        }

        [Test, Description("W39-02")]
        public void CancellingLeavesAllThreeFilesUntouchedAndShowsTheInvalidReference()
        {
            var before = Array.ConvertAll(new[] { ContentFiles.Balance, ContentFiles.Visuals, ContentFiles.Text },
                file => File.ReadAllBytes(Copy(file)));
            Root.Q<TextField>(ImageKey).value = "unknown.png";
            Assert.That(data.Visuals.Kitchen["pot"].Image, Is.EqualTo("unknown.png"));

            // B06 から受け取るファイル・キー・重大度を表示する。未納画像と必須定義欠落を区別。
            var errors = Fields.Validation(new[]
            {
                new ContentIssue(ContentSeverity.Warning, "missing-image", ContentFiles.Visuals, 42,
                    ImageKey, "画像がありません"),
                new ContentIssue(ContentSeverity.Error, "missing-slot", ContentFiles.Visuals, 0,
                    "kitchen.fire.0", "スロットがありません")
            });
            var boxes = errors.Query<HelpBox>().ToList();
            Assert.That(boxes[0].messageType, Is.EqualTo(HelpBoxMessageType.Warning));
            Assert.That(boxes[0].text, Does.Contain("visuals.json:42 " + ImageKey));
            Assert.That(boxes[1].messageType, Is.EqualTo(HelpBoxMessageType.Error));
            Assert.That(boxes[1].text, Does.Contain("kitchen.fire.0"));

            Reload();
            Assert.That(Root.Q<TextField>(ImageKey).value, Is.Empty);
            for (int i = 0; i < ContentFiles.All.Count; i++)
                Assert.That(File.ReadAllBytes(Copy(ContentFiles.All[i])), Is.EqualTo(before[i]));
        }

        void ExternalEdit()
        {
            Root.Q<TextField>(NameKey).value = "未保存";
            File.WriteAllText(Copy(ContentFiles.Text), originalText.Replace("チャーハン", "外部更新"));
        }

        void Choose(string name)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            var button = Root.Q<ContentConflictNotice>().Q<Button>(name);
            submit.target = button;
            button.SendEvent(submit);
        }

        [Test, Description("W39-04")]
        public void CancellingReloadProtectsBothVersionsUntilExplicitReload()
        {
            ExternalEdit();
            Assert.That(WarnIfChanged(), Is.True);
            Assert.That(Root.Q<ContentConflictNotice>().Q<HelpBox>().text, Does.Contain("text.json"));
            Assert.That(Root.Q<TextField>(NameKey).value, Is.EqualTo("未保存"));
            Choose("cancel");
            var notice = Root.Q<ContentConflictNotice>();
            Assert.That(notice, Is.Not.Null);
            Assert.That(notice.Q<HelpBox>().text, Does.Contain("全ファイル"));
            Assert.That(notice.Q<Button>("cancel").enabledSelf, Is.False);
            Assert.That(notice.Q<Button>("reload").enabledInHierarchy, Is.True);
            Assert.That(data.Text.Names["fried_rice"], Is.EqualTo("未保存"));
            Assert.That(File.ReadAllText(Copy(ContentFiles.Text)), Is.EqualTo(originalText.Replace("チャーハン", "外部更新")));
            Choose("reload");
            Assert.That(Root.Q<TextField>(NameKey).value, Is.EqualTo("外部更新"));
            Assert.That(edited, Is.Null);
        }

        [Test, Description("W39-04")]
        public void ReloadWarnsBeforeDiscardingEditsAcrossFiles()
        {
            var originalTemp = Root.Q<FloatField>(TempKey).value;
            var balance = File.ReadAllBytes(Copy(ContentFiles.Balance));
            Root.Q<FloatField>(TempKey).value = originalTemp + 1;
            ExternalEdit();
            Assert.That(WarnIfChanged(), Is.True);
            var notice = Root.Q<ContentConflictNotice>();
            Assert.That(notice.Q<HelpBox>().text, Does.Contain("全ファイル"));
            Assert.That(notice.Q<Button>("reload").text, Does.Contain("すべて破棄"));
            Choose("cancel");
            Assert.That(Root.Q<FloatField>(TempKey).value, Is.EqualTo(originalTemp + 1));
            Assert.That(Root.Q<TextField>(NameKey).value, Is.EqualTo("未保存"));
            Assert.That(Save(), Is.False);
            Choose("reload");
            Assert.That(Root.Q<FloatField>(TempKey).value, Is.EqualTo(originalTemp));
            Assert.That(Root.Q<TextField>(NameKey).value, Is.EqualTo("外部更新"));
            Assert.That(File.ReadAllBytes(Copy(ContentFiles.Balance)), Is.EqualTo(balance));
        }

        [Test, Description("W39-05")]
        public void LineEndingOnlyChangeAllowsSave()
        {
            Root.Q<TextField>(NameKey).value = "五目炒飯";
            string changed = originalText.Contains("\r\n")
                ? originalText.Replace("\r\n", "\n")
                : originalText.Replace("\n", "\r\n");
            Assert.That(changed, Is.Not.EqualTo(originalText));
            File.WriteAllText(Copy(ContentFiles.Text), changed);
            Assert.That(Save(), Is.True);
            Reload();
            Assert.That(Root.Q<TextField>(NameKey).value, Is.EqualTo("五目炒飯"));
        }

        [Test, Description("W39-05")]
        public void LateChangeTriggersNoticeWithoutOverwriting()
        {
            ExternalEdit();
            Assert.That(Save(), Is.False);
            Assert.That(Root.Q<ContentConflictNotice>(), Is.Not.Null);
            Assert.That(Root.Q<TextField>(NameKey).value, Is.EqualTo("未保存"));
            Assert.That(File.ReadAllText(Copy(ContentFiles.Text)), Is.EqualTo(originalText.Replace("チャーハン", "外部更新")));
        }
    }
}
