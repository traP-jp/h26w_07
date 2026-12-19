using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Hackathon26Win07.Tests.EditMode
{
    // タイトル画面の Prefab が、共通の書体（W47、TMP の Font Asset）だけを使い、画像や元のフォントを直に持たないことの検査。
    public sealed class StartViewAssetTests
    {
        const string Path = "Assets/Prefabs/Resources/StartView.prefab";

        [Test]
        public void StartViewUsesTheSharedFontAssetsAndNotTheSourceFonts()
        {
            var dependencies = AssetDatabase.GetDependencies(Path, true);
            Assert.That(dependencies, Does.Contain("Assets/Fonts/Heading SDF.asset"));
            Assert.That(dependencies, Does.Contain("Assets/Fonts/HudNumber SDF.asset"));
            // 元の otf・ttf を Prefab から参照すると、Resources の下なので配布版に入ってしまう（Assets/Fonts/README.md）。
            Assert.That(dependencies.Where(dependency => dependency.StartsWith("Assets/Fonts/Source/", StringComparison.Ordinal)), Is.Empty);
        }

        [Test]
        public void StartViewHoldsNoArtworkDirectly()
        {
            // 画像はすべてスロット ID から ISpriteResolver で受け取る。
            Assert.That(AssetDatabase.GetDependencies(Path, true).Where(dependency =>
                dependency.StartsWith("Assets/Content/Resources/art/", StringComparison.Ordinal) ||
                dependency.StartsWith("Assets/_Sandbox/", StringComparison.Ordinal)), Is.Empty);
        }
    }
}
