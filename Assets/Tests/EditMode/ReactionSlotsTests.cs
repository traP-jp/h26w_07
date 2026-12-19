using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;

namespace Hackathon26Win07.Tests.EditMode
{
    // W48：客の反応の絵を選ぶ境目。制作データの reactionTiers（great 90・good 70）を 0〜1 に直した値で比べる。
    public sealed class ReactionSlotsTests
    {
        static readonly ReactionSlots Slots = new ReactionSlots(
            new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2, 0, 250));

        [TestCase(1f, "customer.reaction.great")]
        [TestCase(0.9f, "customer.reaction.great")]
        [TestCase(0.8999f, "customer.reaction.good")]
        [TestCase(0.7f, "customer.reaction.good")]
        [TestCase(0.6999f, "customer.reaction.meh")]
        [TestCase(0f, "customer.reaction.meh")]
        [TestCase(float.NaN, "customer.reaction.meh")]
        [TestCase(null, "customer.reaction.meh")]
        public void W48_反応のスロットは境目ちょうどを上の段階にし_品質が無い成功は微妙にする(float? quality, string expected)
        {
            Assert.That(Slots.SlotFor(ReactionIds.Success, quality), Is.EqualTo(expected));
        }

        [TestCase(1f)]
        [TestCase(null)]
        public void W48_怒りは品質によらず怒りの絵にする(float? quality)
        {
            Assert.That(Slots.SlotFor(ReactionIds.Angry, quality), Is.EqualTo("customer.reaction.angry"));
        }
    }
}
