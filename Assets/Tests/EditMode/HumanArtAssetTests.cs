using System.IO;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // W48：班の制作担当が描いた絵の割り当てと、ハンバーグの切り出し。
    public sealed class HumanArtAssetTests
    {
        const string ArtDirectory = ContentFiles.ResourcesDirectory + "/art/";
        const string Hamburg = "dish.hamburg_steak.";

        [Description("W37-01")]
        [TestCase(GameSlotIds.PotCalm, "character/character_pot_mini_calm.png", 400, 400)]
        [TestCase(GameSlotIds.PotHappy, "character/character_pot_mini_happy.png", 400, 400)]
        [TestCase(GameSlotIds.PotPanic, "character/character_pot_mini_panic.png", 400, 400)]
        [TestCase(CommonSlotIds.PotStanding, "character/characters_pot_calm.png", 1258, 1530)]
        [TestCase(CommonSlotIds.FireStanding, "character/characters_fire_calm.png", 1314, 1530)]
        [TestCase(Hamburg + "ingredients", "dish/dish_hamburg_ingredients.png", 650, 363)]
        [TestCase(Hamburg + "cooking", "dish/dish_hamburg_cooking.png", 650, 363)]
        [TestCase(Hamburg + "done", "dish/dish_hamburg_done.png", 650, 363)]
        [TestCase(Hamburg + "burnt", "dish/dish_hamburg_burnt.png", 650, 363)]
        [TestCase(GameSlotIds.Smoke, "effect/effect_smoke.png", 200, 200)]
        [TestCase(GameSlotIds.Knob, "ui/ui_knob_base.png", 1100, 1100)]
        [TestCase(GameSlotIds.KnobLit, "ui/ui_knob_fire.png", 1100, 1100)]
        [TestCase(GameSlotIds.KnobGrip, "ui/ui_knob_handle.png", 1100, 1100)]
        [TestCase(GameSlotIds.Thermometer, "ui/ui_thermometer_outline.png", 471, 1237)]
        [TestCase(GameSlotIds.ThermometerLiquid, "ui/ui_thermometer_liquid.png", 432, 1198)]
        [TestCase(GameSlotIds.ThermometerMark, "ui/ui_thermometer_mark.png", 432, 1198)]
        public void W48_班の絵16枚が決まったスロットに割り当たり読み込める(string slotId, string image, int width, int height)
        {
            var data = ContentData.Read(file => Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            Assert.That(new GameContent(data, "normal").Catalog.Slots[slotId].Image, Is.EqualTo(image));

            var sprite = Resources.Load<Sprite>("art/" + image.Substring(0, image.Length - ".png".Length));
            Assert.That(sprite != null, Is.True, image);
            Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(width, height)), "取り込みで縮まない");
        }

        // 客の反応の4枚と吹き出しの割り当て。visuals.json でファイル名を取り違えても、ほかのテストは絵の中身を見ないので、ここで固定する。
        // 置き場所はスロットのカテゴリに合わせる（制作データ管理設計書 7章）。吹き出しは ui、反応は customer
        [TestCase(GameSlotIds.ReactionGreat, "customer/customer_reaction_great.png")]
        [TestCase(GameSlotIds.ReactionGood, "customer/customer_reaction_good.png")]
        [TestCase(GameSlotIds.ReactionMeh, "customer/customer_reaction_meh.png")]
        [TestCase(GameSlotIds.ReactionAngry, "customer/customer_reaction_angry.png")]
        [TestCase(GameSlotIds.Balloon, "ui/customer_reaction_frame.png")]
        public void W48_客の反応の4枚と吹き出しが決まったファイルに割り当たり同じ大きさで読み込める(string slotId, string image)
        {
            var data = ContentData.Read(file => Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            Assert.That(new GameContent(data, "normal").Catalog.Slots[slotId].Image, Is.EqualTo(image));
            Assert.That(image.Substring(0, image.IndexOf('/')), Is.EqualTo(slotId.Substring(0, slotId.IndexOf('.'))),
                "フォルダはスロットのカテゴリに合わせる");

            var sprite = Resources.Load<Sprite>("art/" + image.Substring(0, image.Length - ".png".Length));
            Assert.That(sprite != null, Is.True, image);
            Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(327, 322)), "取り込みで縮まない");
        }

        // 原画は鍋ごと描いてあるが、割り当てるのは鍋と違う画素だけを残した絵。鍋が入っていると、演出で鍋が二重に見える
        [Test, Description("W37-02")]
        public void W48_ハンバーグの3枚は料理だけで_鍋に重ねる範囲が同じ()
        {
            var pot = ReadPixels("kitchen/kitchen_pot.png", out var size);
            foreach (var name in new[] { "cooking", "done", "burnt" })
            {
                var food = ReadPixels($"dish/dish_hamburg_{name}.png", out var foodSize);
                Assert.That(foodSize, Is.EqualTo(size), name);
                // GetPixels32 は左下から並ぶので、原画と同じ左上の原点に直す
                var shown = Enumerable.Range(0, food.Length).Where(i => food[i].a > 0)
                    .Select(i => (Index: i, X: i % size.x, Y: size.y - 1 - i / size.x)).ToArray();
                Assert.That(shown, Has.Length.InRange(18000, 18500), name + " の料理の画素の数");
                Assert.That(shown.Where(p => p.X < 161 || p.X > 370 || p.Y < 71 || p.Y > 179), Is.Empty, name + " は料理の場所だけ");
                Assert.That(shown.Count(p => food[p.Index].a != 255), Is.Zero, name + " に半透明の画素が無い");
                Assert.That(shown.Count(p => pot[p.Index].a != 255), Is.Zero, name + " は鍋の中だけ");
            }
        }

        // 取り込みの設定に左右されないように、PNG を直接読む
        static Color32[] ReadPixels(string image, out Vector2Int size)
        {
            var texture = new Texture2D(2, 2);
            try
            {
                Assert.That(texture.LoadImage(File.ReadAllBytes(ArtDirectory + image)), Is.True, image);
                size = new Vector2Int(texture.width, texture.height);
                return texture.GetPixels32();
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }
    }
}
