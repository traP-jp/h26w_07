using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    // CI の検証用。マージしない
    public sealed class BreakTests
    {
        [Test]
        public void FailsOnPurpose()
        {
            Assert.That(1 + 1, Is.EqualTo(3));
        }
    }
}
