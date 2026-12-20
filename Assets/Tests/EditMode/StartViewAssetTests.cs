using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Hackathon26Win07.Tests.EditMode
{
    // タイトル画面の Prefab が、共通の書体（TMP の Font Asset）だけを使い、画像や元のフォントを直に持たないことの検査。
    public sealed class StartViewAssetTests
    {
        const string Path = "Assets/Prefabs/Resources/StartView.prefab";

        [Test]
        public void StartViewUsesPopSdfAndBodySdfAndNotTheSourceFonts()
        {
            // 「最高得点」とその数字は共通フォント Pop SDF（Mochiy Pop One、W72）、開始・設定のボタンの文字は Body SDF（Zen Maru Gothic、W78）。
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
