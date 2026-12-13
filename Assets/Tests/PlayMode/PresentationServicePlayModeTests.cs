using System.Collections;
using System.IO;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class PresentationServicePlayModeTests
    {
        static IObjectResolver BuildRoot()
        {
            var data = ContentData.Read(file =>
                Resources.Load<TextAsset>("W38/" + Path.GetFileNameWithoutExtension(file)).bytes);
            data.Visuals.Title["logo"].Image = "w41_shared.png";
            data.Visuals.Character["pot.standing"].Image = "w41_shared.png";
            var builder = new ContainerBuilder();
            builder.RegisterInstance(new GameContent(data, "normal").Catalog);
            builder.RegisterPresentationServices();
            return builder.Build();
        }

        [Test, Description("W41-03")]
        public void ResolvesOnlyRequestedSlotsAndLabelsMissingImages()
        {
            using var root = BuildRoot();
            var sprites = root.Resolve<ISpriteResolver>();
            var shared = Resources.Load<Sprite>("art/w41_shared");
            Assert.That(shared, Is.Not.Null);
            Assert.That(sprites.GetSprite(CommonSlotIds.TitleLogo), Is.SameAs(shared));
            Assert.That(sprites.GetSprite(CommonSlotIds.PotStanding), Is.SameAs(shared));
            Assert.That(() => sprites.GetSprite("title.unknown"),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("title.unknown"));

            string missing = GameSlotIds.DishCooking("fried_rice");
            string unassigned = GameSlotIds.DishDone("fried_rice");
            var cooking = sprites.GetSprite(missing);
            var done = sprites.GetSprite(unassigned);
            CheckDummy(cooking, missing, 650, 260);
            CheckDummy(done, unassigned, 650, 260);
            Assert.That(done.texture.GetPixel(0, 0), Is.Not.EqualTo(cooking.texture.GetPixel(0, 0)));
            Assert.That(sprites.GetSprite(missing), Is.SameAs(cooking));
            Assert.That(sprites.GetSprite(unassigned), Is.SameAs(done));
            Assert.That(sprites.GetSprite(CommonSlotIds.TitleLogo), Is.SameAs(shared));
        }

        static void CheckDummy(Sprite sprite, string id, int width, int height)
        {
            Assert.That(sprite.name, Is.EqualTo(id));
            Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(width, height)));
            Assert.That(sprite.pixelsPerUnit, Is.EqualTo(100));
            var pixels = sprite.texture.GetPixels32();
            Assert.That(pixels[0].a, Is.EqualTo(255));
            Assert.That(pixels.Any(p => p.r == 255 && p.g == 255 && p.b == 255), Is.True, "IDの文字がない");
        }

        [Test, Description("W41-03")]
        public void TitleButtonLabelLeavesSpaceForTheCaption()
        {
            using var root = BuildRoot();
            var sprite = root.Resolve<ISpriteResolver>().GetSprite(CommonSlotIds.TitleButton);
            CheckDummy(sprite, CommonSlotIds.TitleButton, 770, 150);
            var pixels = sprite.texture.GetPixels32();
            int bottom = sprite.texture.height * 22 / 100 * sprite.texture.width;
            Assert.That(pixels.Skip(bottom).All(pixel => pixel.Equals(pixels[0])), Is.True);
        }

        [UnityTest, Description("W41-04")]
        public IEnumerator ChildrenShareTheCacheAndOnlyRootReleasesGeneratedObjects()
        {
            Sprite generated;
            Texture2D texture;
            var shared = Resources.Load<Sprite>("art/w41_shared");
            var sharedTexture = shared.texture;
            using (var root = BuildRoot())
            {
                ISpriteResolver resolver;
                using (var start = root.CreateScope())
                {
                    resolver = start.Resolve<ISpriteResolver>();
                    generated = resolver.GetSprite(CommonSlotIds.TitleButton);
                    texture = generated.texture;
                    Assert.That(resolver.GetSprite(CommonSlotIds.TitleLogo), Is.SameAs(shared));
                }
                yield return null;
                using var reopened = root.CreateScope();
                var next = reopened.Resolve<ISpriteResolver>();
                Assert.That(next, Is.SameAs(resolver));
                Assert.That(next.GetSprite(CommonSlotIds.TitleButton), Is.SameAs(generated));
                Assert.That(generated.texture, Is.SameAs(texture));
                Assert.That(next.GetSprite(CommonSlotIds.TitleLogo), Is.SameAs(shared));
            }
            yield return null;
            Assert.That(generated == null, Is.True);
            Assert.That(texture == null, Is.True);
            Assert.That(shared != null && sharedTexture != null, Is.True);
            Assert.That(Resources.Load<Sprite>("art/w41_shared"), Is.SameAs(shared));
        }
    }
}
