using System;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Infrastructure.Content;
using Hackathon26Win07.Start;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Tests.EditMode
{
    // タイトル画面の Prefab が、共通の書体（TMP の Font Asset）だけを使い、画像や元のフォントを直に持たないことの検査。
    public sealed class StartViewAssetTests
    {
        const string Path = "Assets/Prefabs/Resources/StartView.prefab";

        [Test]
        public void HowToPlayIsWiredLikeSettings()
        {
            var view = AssetDatabase.LoadAssetAtPath<GameObject>(Path).GetComponent<StartView>();
            var menu = view.transform.Find("Menu");
            var group = menu.Find("HowToPlayPop").GetComponent<CanvasGroup>();
            var button = group.transform.Find("HowToPlay").GetComponent<Button>();
            Assert.That(menu.GetComponentsInChildren<Button>(true).Select(item => item.name),
                Is.EquivalentTo(new[] { "Play", "Settings", "HowToPlay" }));
            Assert.That(button.targetGraphic, Is.SameAs(button.transform.Find("Face").GetComponent<Image>()));
            Assert.That(button.GetComponents<MonoBehaviour>().Select(c => c.GetType().Name),
                Does.Contain("TitleButtonMotion"));
            Assert.That(button.onClick.GetPersistentEventCount(), Is.Zero);
            using var serialized = new SerializedObject(view);
            Assert.That(serialized.FindProperty("howToPlay").objectReferenceValue, Is.SameAs(button));
            Assert.That(serialized.FindProperty("howToPlayPop").objectReferenceValue, Is.SameAs(group));
        }

        [TestCase("popFont", "Pop SDF")]
        [TestCase("bodyFont", "Body SDF")]
        public void SharedFontsContainTheHowToPlayGlyphs(string property, string expected)
        {
            var view = AssetDatabase.LoadAssetAtPath<GameObject>(Path).GetComponent<StartView>();
            using var serialized = new SerializedObject(view);
            var font = (TMP_FontAsset)serialized.FindProperty(property).objectReferenceValue;
            Assert.That(font.name, Is.EqualTo(expected));
            var ui = ContentData.Read(ContentFiles.ReadFrom(ContentFiles.ResourcesDirectory)).Text.Ui;
            var labels = CommonUiTextKeys.Required.Where(key => key.StartsWith("ui.how_to_play", StringComparison.Ordinal)
                || key == CommonUiTextKeys.Close).Select(key => ui[key]);
            Assert.That(ui[CommonUiTextKeys.HowToPlayKeyShift], Is.EqualTo("左 Shift"));
            var glyphs = font.characterTable.ToDictionary(c => c.unicode);
            foreach (char c in string.Concat(labels).Distinct())
            {
                Assert.That(c, Is.Not.EqualTo('⇧'));
                Assert.That(glyphs.ContainsKey(c), Is.True, $"{expected} に {c} がありません");
                if (char.IsWhiteSpace(c)) continue;
                var rect = glyphs[c].glyph.glyphRect;
                Assert.That(rect.width * rect.height, Is.Positive, c.ToString());
            }
        }

        [Test]
        public void StartViewUsesPopSdfAndBodySdfAndNotTheSourceFonts()
        {
            // 「最高得点」とその数字は共通フォント Pop SDF（Mochiy Pop One、W72）、タイトルのボタンの文字は Body SDF（Zen Maru Gothic、W78）。
            var dependencies = AssetDatabase.GetDependencies(Path, true);
            Assert.That(dependencies, Does.Contain("Assets/Fonts/Pop SDF.asset"));
            Assert.That(dependencies, Does.Contain("Assets/Fonts/Body SDF.asset"));
            // 見出しの書体・数字の書体は、タイトルではもう直には使わない（Pop SDF の予備として Heading SDF は再帰の依存に入る）。
            var direct = AssetDatabase.GetDependencies(Path, false);
            Assert.That(direct, Does.Contain("Assets/Fonts/Pop SDF.asset"));
            Assert.That(direct, Does.Contain("Assets/Fonts/Body SDF.asset"));
            Assert.That(direct, Does.Not.Contain("Assets/Fonts/Heading SDF.asset"));
            Assert.That(direct, Does.Not.Contain("Assets/Fonts/HudNumber SDF.asset"));
            // 元の otf・ttf を Prefab から参照すると、Resources の下なので配布版に入ってしまう（Assets/Fonts/README.md）。
            Assert.That(dependencies.Where(dependency => dependency.StartsWith("Assets/Fonts/Source/", StringComparison.Ordinal)), Is.Empty);
        }

        [Test]
        public void StartViewHoldsNoArtworkDirectly()
        {
            // 画像はすべてスロット ID から ISpriteResolver で受け取る。ボタンは実行時に作るので、絵の参照は持たない。
            Assert.That(AssetDatabase.GetDependencies(Path, true).Where(dependency =>
                dependency.StartsWith("Assets/Content/Resources/art/", StringComparison.Ordinal) ||
                dependency.StartsWith("Assets/_Sandbox/", StringComparison.Ordinal)), Is.Empty);
        }
    }
}
