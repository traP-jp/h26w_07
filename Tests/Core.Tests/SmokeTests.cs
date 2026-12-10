using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    // Core のテストが置かれるまで、dotnet test の実行環境そのものを確認するためのテスト。
    // Core にテストを追加したら削除してよい。
    public sealed class SmokeTests
    {
        [Test]
        public void TestEnvironmentRuns()
        {
            Assert.Pass();
        }
    }
}
