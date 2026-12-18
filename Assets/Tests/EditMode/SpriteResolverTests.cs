using System.IO;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEngine;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    // B14（#134）。Edit モードのプレビューが、実行時（PresentationService）と同じ画像とダミーを引く
    [Category("B14")]
    public sealed class SpriteResolverTests
    {
        static ContentData Read() => ContentData.Read(ContentFiles.ReadFrom(
            Path.Combine(Application.dataPath, "Tests", "Editor", "Resources", "W38")));

        static PresentationCatalog Catalog(string potImage = null)
        {
            var data = Read();
            data.Visuals.Kitchen["pot"].Image = potImage;
            return new GameContent(data, "normal").Catalog;
        }

        [Test, Description("B14-01a")]
        public void 未納のスロットは実行時と同じ大きさと画素のダミーになる()
        {
            var catalog = Catalog();
            var builder = new ContainerBuilder();
            builder.RegisterInstance(catalog);
            builder.RegisterPresentationServices();
            using var root = builder.Build();
            var runtime = root.Resolve<ISpriteResolver>();
            using var resolver = new SpriteResolver { Catalog = catalog };

            // 最後の1つは image があり、ファイルが無い
            foreach (var id in new[] { GameSlotIds.Pot, GameSlotIds.Port, CommonSlotIds.TitleButton, GameSlotIds.DishCooking("fried_rice") })
            {
                var expected = runtime.GetSprite(id);
                var actual = resolver.GetSprite(id);
                Assert.That(actual, Is.Not.Null, id);
                Assert.That(actual.rect, Is.EqualTo(expected.rect), id);
                Assert.That(actual.pixelsPerUnit, Is.EqualTo(expected.pixelsPerUnit), id);
                Assert.That(actual.pivot, Is.EqualTo(expected.pivot), id);
                Assert.That(actual.texture.GetPixels32(), Is.EqualTo(expected.texture.GetPixels32()), id);
            }
            Assert.That(resolver.GetSprite(GameSlotIds.Port).rect.size, Is.EqualTo(new Vector2(110, 110)));
            Assert.That(() => resolver.GetSprite("kitchen.none"),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("kitchen.none"));
        }

        [Test, Description("B14-01b")]
        public void 割り当てた画像があればその画像を返す()
        {
            var image = Resources.Load<Sprite>("art/w41_shared");
            Assert.That(image != null, Is.True);
            using var resolver = new SpriteResolver { Catalog = Catalog() };
            Assert.That(resolver.GetSprite(GameSlotIds.Pot).name, Is.EqualTo(GameSlotIds.Pot), "未割り当てならダミー");

            resolver.Catalog = Catalog("w41_shared.png");

            Assert.That(resolver.GetSprite(GameSlotIds.Pot), Is.SameAs(image));
        }

        [Test, Description("B14-01c")]
        public void 作ったダミーだけを破棄し取り込んだ画像は残す()
        {
            using var resolver = new SpriteResolver { Catalog = Catalog("w41_shared.png") };
            var dummy = resolver.GetSprite(GameSlotIds.Port);
            var texture = dummy.texture;
            var image = resolver.GetSprite(GameSlotIds.Pot);
            Assert.That(dummy.hideFlags & HideFlags.DontSave, Is.EqualTo(HideFlags.DontSave));
            Assert.That(texture.hideFlags & HideFlags.DontSave, Is.EqualTo(HideFlags.DontSave));
            Assert.That(resolver.GetSprite(GameSlotIds.Port), Is.SameAs(dummy), "作ったダミーは使い回す");

#pragma warning disable IDISP016, IDISP017 // 破棄した後にまた使えることを確かめる
            resolver.Dispose();

            Assert.That(dummy == null, Is.True);
            Assert.That(texture == null, Is.True);
            Assert.That(image != null && image.texture != null, Is.True, "取り込んだ画像は残す");
            Assert.That(resolver.GetSprite(GameSlotIds.Port) != null, Is.True, "破棄の後も作り直せる");
#pragma warning restore IDISP016, IDISP017
        }
    }
}
