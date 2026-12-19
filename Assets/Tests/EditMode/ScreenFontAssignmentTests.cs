using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Tests.EditMode
{
    // W47（#220）：設定画面と結果画面の文字を、TMP の共通フォントで出す。
    // 書体・大きさ・色は Prefab の TextMeshProUGUI が持ち、View は文字だけを書く
    [Category("W47")]
    public sealed class ScreenFontAssignmentTests
    {
        const string SettingsPrefab = "Assets/Prefabs/Resources/SettingsView.prefab";
        const string ResultPrefab = "Assets/Prefabs/Resources/ResultView.prefab";
        const string Heading = "Heading SDF";
        const string Number = "HudNumber SDF";
        const string Body = "Body SDF";

        static GameObject Load(string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.That(prefab, Is.Not.Null, prefabPath);
            return prefab;
        }

        [TestCase(SettingsPrefab)]
        [TestCase(ResultPrefab)]
        public void NoLegacyTextRemains(string prefabPath)
        {
            var prefab = Load(prefabPath);
            Assert.That(prefab.GetComponentsInChildren<Text>(true).Select(x => x.name), Is.Empty,
                "UI.Text が残っている");
            Assert.That(prefab.GetComponentsInChildren<TMP_Text>(true), Has.Length.EqualTo(13),
                "TMP の文字の数が、置き換える前の Text の数（13）と違う");
        }

        static IEnumerable<TestCaseData> Labels()
        {
            var settings = new (string path, string font, float size)[]
            {
                ("Overlay/Panel/Title", "Pop SDF", 110),
                ("Overlay/Panel/Controls/Reset/Caption", "Pop SDF", 56),
                ("Overlay/Panel/Controls/Close/Caption", "Pop SDF", 60),
                ("Overlay/Panel/Confirmation/Cancel/Caption", "Pop SDF", 64),
                ("Overlay/Panel/Confirmation/Confirm/Caption", "Pop SDF", 64),
                ("Overlay/Panel/Controls/BgmValue", Number, 70),
                ("Overlay/Panel/Controls/SeValue", Number, 70),
                ("Overlay/Panel/Controls/WheelValue", Number, 70),
                ("Overlay/Panel/Controls/BgmLabel", Body, 72),
                ("Overlay/Panel/Controls/SeLabel", Body, 72),
                ("Overlay/Panel/Controls/WheelLabel", Body, 72),
                ("Overlay/Panel/Controls/Error", Body, 62),
                ("Overlay/Panel/Confirmation/Question", Body, 91),
            };
            // 結果（W75、v2 カプセル統一）：見出し・項目名・ボタンは Pop SDF、数字は HudNumber SDF、保存失敗の文は Body SDF
            var result = new (string path, string font, float size)[]
            {
                ("Receipt/Title", "Pop SDF", 124),
                ("Receipt/ReturnToTitle/BackLabel", "Pop SDF", 76),
                ("Receipt/Total/Score", Number, 202),
                ("Receipt/HighScore", Number, 91),
                ("Receipt/Success", Number, 91),
                ("Receipt/Failure", Number, 91),
                ("Receipt/AverageQuality", Number, 91),
                ("Receipt/Total/ScoreLabel", "Pop SDF", 76),
                ("Receipt/HighScoreLabel", "Pop SDF", 70),
                ("Receipt/SuccessLabel", "Pop SDF", 70),
                ("Receipt/FailureLabel", "Pop SDF", 70),
                ("Receipt/AverageQualityLabel", "Pop SDF", 70),
                ("Receipt/SaveWarning", Body, 58),
            };
            foreach (var (path, font, size) in settings)
                yield return new TestCaseData(SettingsPrefab, path, font, size).SetName($"Settings {path}");
            foreach (var (path, font, size) in result)
                yield return new TestCaseData(ResultPrefab, path, font, size).SetName($"Result {path}");
        }

        [TestCaseSource(nameof(Labels))]
        public void LabelsUseTheFontForTheirRole(string prefabPath, string labelPath, string fontName, float size)
        {
            var node = Load(prefabPath).transform.Find(labelPath);
            Assert.That(node, Is.Not.Null, labelPath);
            var labels = node.GetComponents<TMP_Text>();
            Assert.That(labels, Has.Length.EqualTo(1), labelPath + " の TMP の文字");
            var label = labels[0];
            Assert.That(label.font, Is.Not.Null, labelPath);
            Assert.That(label.font.name, Is.EqualTo(fontName), labelPath + " の書体");
            Assert.That(label.fontSize, Is.EqualTo(size), labelPath + " の大きさ");
            Assert.That(label.fontSizeMax, Is.EqualTo(size), labelPath + " の最大の大きさ");
            // 自動の大きさは、この値から探し始める。TMP の既定の 36 のままだと、表示のたびに 36 から探し直す
            Assert.That(new SerializedObject(label).FindProperty("m_fontSizeBase").floatValue, Is.EqualTo(size),
                labelPath + " の基準の大きさ");
        }

        [TestCase(SettingsPrefab)]
        [TestCase(ResultPrefab)]
        public void LabelsUsePlainMaterialAndKeepPrefabSettings(string prefabPath)
        {
            var labels = Load(prefabPath).GetComponentsInChildren<TMP_Text>(true);
            Assert.That(labels, Is.Not.Empty);
            foreach (var label in labels)
            {
                Assert.That(label.font, Is.Not.Null, label.name);
                Assert.That(label.fontSharedMaterial, Is.SameAs(label.font.material),
                    label.name + " にふち・影のプリセットが付いている");
                Assert.That(label.fontStyle, Is.EqualTo(FontStyles.Normal), label.name + " の字の飾り");
                Assert.That(label.raycastTarget, Is.False, label.name + " がポインターの入力を受ける");
                Assert.That(label.richText, Is.False, label.name + " がタグを読む");
                Assert.That(label.enableAutoSizing, Is.True, label.name + " の自動の大きさ");
            }
        }

        [TestCase(SettingsPrefab, "SettingsView", 9)]
        [TestCase(ResultPrefab, "ResultView", 13)]
        public void ViewFieldsReferenceTmpLabels(string prefabPath, string viewTypeName, int expectedFields)
        {
            var prefab = Load(prefabPath);
            var view = prefab.GetComponent(viewTypeName);
            Assert.That(view, Is.Not.Null, viewTypeName);
            var inPrefab = new HashSet<Object>(prefab.GetComponentsInChildren<TMP_Text>(true));

            var referenced = new List<(string name, Object target)>();
            var property = new SerializedObject(view).GetIterator();
            while (property.Next(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                if (property.objectReferenceValue is TMP_Text || IsTextField(view, property.name))
                    referenced.Add((property.name, property.objectReferenceValue));
            }
            Assert.That(referenced, Has.Count.EqualTo(expectedFields), "TMP の文字を指す View の参照の数");
            foreach (var (name, target) in referenced)
            {
                Assert.That(target != null, Is.True, name + " の参照が外れている");
                Assert.That(inPrefab.Contains(target), Is.True, name + " が、この Prefab の外の部品を指している");
            }

            if (viewTypeName != "SettingsView") return;
            foreach (string button in new[] { "reset", "close", "confirm", "cancel" })
            {
                var target = new SerializedObject(view).FindProperty(button).objectReferenceValue as Button;
                Assert.That(target != null, Is.True, button);
                Assert.That(target.GetComponentsInChildren<TMP_Text>(true), Has.Length.EqualTo(1), button + " のボタンの文字");
            }
        }

        // 参照が外れて null になったフィールドも数えるため、フィールドの型で TMP の文字かどうかを見る
        static bool IsTextField(Component view, string name)
        {
            var field = view.GetType().GetField(name,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            return field != null && typeof(TMP_Text).IsAssignableFrom(field.FieldType);
        }
    }
}
