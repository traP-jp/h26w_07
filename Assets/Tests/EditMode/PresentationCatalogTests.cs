using System.Collections.Generic;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using NUnit.Framework;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class PresentationCatalogTests
    {
        [Test]
        public void CatalogCopiesDictionariesAndNestedLines()
        {
            var slots = new Dictionary<string, SlotVisual>
            {
                ["pot"] = new SlotVisual(null, 1, default, 0, 0, false)
            };
            var names = new Dictionary<string, string> { ["pot"] = "鍋" };
            var lines = new[] { "注文" };
            var groups = new Dictionary<string, IReadOnlyList<string>> { ["customer"] = lines };
            var catalog = new PresentationCatalog(
                new StageVisualRule(default, new Vector2F(16, 0), new Vector2F(16, 6),
                    new Vector2F(0, 6), new Vec2(8, 3), 0.35f, 3),
                new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#ABCDEF", 0.5f, 1, 2),
                slots, names, names, groups);

            slots.Clear();
            names.Clear();
            groups.Clear();
            lines[0] = "変更済み";

            Assert.That(catalog.Slots.ContainsKey("pot"), Is.True);
            Assert.That(catalog.Names["pot"], Is.EqualTo("鍋"));
            Assert.That(catalog.UiTexts["pot"], Is.EqualTo("鍋"));
            Assert.That(catalog.Lines["customer"][0], Is.EqualTo("注文"));
            Assert.That(catalog.Lines["customer"], Is.Not.InstanceOf<System.Collections.ICollection>());
            Assert.That(catalog.Names, Is.Not.InstanceOf<System.Collections.ICollection>());
        }
    }
}
