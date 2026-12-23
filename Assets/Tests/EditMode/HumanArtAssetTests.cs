using System.IO;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // W48：班の制作担当が描いた絵の割り当てと、ハンバーグ・チャーハン・ケチャップライス・パンケーキ・麻婆豆腐の切り出し。
    public sealed class HumanArtAssetTests
    {
        const string ArtDirectory = ContentFiles.ResourcesDirectory + "/art/";
        const string Hamburg = "dish.hamburg_steak.";
        const string FriedRice = "dish.fried_rice.";
        const string KetchupRice = "dish.ketchup_rice.";
        const string Pancake = "dish.pancake.";
        const string MapoTofu = "dish.mapo_tofu.";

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
        [TestCase(FriedRice + "ingredients", "dish/dish_fried_rice_ingredients.png", 650, 363)]
        [TestCase(FriedRice + "cooking", "dish/dish_fried_rice_cooking.png", 650, 363)]
        [TestCase(FriedRice + "done", "dish/dish_fried_rice_done.png", 650, 363)]
        [TestCase(FriedRice + "burnt", "dish/dish_fried_rice_burnt.png", 650, 363)]
        [TestCase(KetchupRice + "ingredients", "dish/dish_ketchup_rice_ingredients.png", 650, 363)]
        [TestCase(KetchupRice + "cooking", "dish/dish_ketchup_rice_cooking.png", 650, 363)]
        [TestCase(KetchupRice + "done", "dish/dish_ketchup_rice_done.png", 650, 363)]
        [TestCase(KetchupRice + "burnt", "dish/dish_ketchup_rice_burnt.png", 650, 363)]
        [TestCase(Pancake + "ingredients", "dish/dish_pancake_ingredients.png", 650, 363)]
        [TestCase(Pancake + "cooking", "dish/dish_pancake_cooking.png", 650, 363)]
        [TestCase(Pancake + "done", "dish/dish_pancake_done.png", 650, 363)]
        [TestCase(Pancake + "burnt", "dish/dish_pancake_burnt.png", 650, 363)]
        [TestCase(MapoTofu + "ingredients", "dish/dish_mapo_tofu_ingredients.png", 650, 363)]
        [TestCase(MapoTofu + "cooking", "dish/dish_mapo_tofu_cooking.png", 650, 363)]
        [TestCase(MapoTofu + "done", "dish/dish_mapo_tofu_done.png", 650, 363)]
        [TestCase(MapoTofu + "burnt", "dish/dish_mapo_tofu_burnt.png", 650, 363)]
        [TestCase(GameSlotIds.Backdrop, "field/kitchen_background.png", 3840, 2160)]
        [TestCase("kitchen.fire.2", "kitchen/kitchen_fire_2.png", 220, 270)]
        [TestCase("kitchen.fire.3", "kitchen/kitchen_fire_3.png", 220, 270)]
        [TestCase(GameSlotIds.Smoke, "effect/effect_smoke.png", 200, 200)]
        [TestCase(GameSlotIds.Knob, "ui/ui_knob_base.png", 1100, 1100)]
        [TestCase(GameSlotIds.KnobLit, "ui/ui_knob_fire.png", 1100, 1100)]
        [TestCase(GameSlotIds.KnobGrip, "ui/ui_knob_handle.png", 1100, 1100)]
        [TestCase(GameSlotIds.Thermometer, "ui/ui_thermometer_outline.png", 471, 1237)]
        [TestCase(GameSlotIds.ThermometerLiquid, "ui/ui_thermometer_liquid.png", 432, 1198)]
        [TestCase(GameSlotIds.ThermometerMark, "ui/ui_thermometer_mark.png", 432, 1198)]
        public void W48_班の絵が決まったスロットに割り当たり読み込める(string slotId, string image, int width, int height)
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

        // 原画は鍋ごと描いてあるが、割り当てるのは鍋と違う画素だけを残した絵。鍋が入っていると、演出で鍋が二重に見える。
        // 範囲（左上が原点）と画素の数は、原画との差を測った値。麻婆豆腐は、鍋の縁の線と少し違う画素が下に数十個残る。パンケーキの焦げは上のバターが無く、画素が約1,100少ない
        [Description("W37-02")]
        [TestCase("hamburg", 18000, 18500, 161, 370, 71, 179)]
        [TestCase("fried_rice", 23650, 23760, 122, 429, 74, 179)]
        [TestCase("ketchup_rice", 23650, 23730, 122, 428, 74, 179)]
        [TestCase("pancake", 28200, 29390, 131, 416, 44, 179)]
        [TestCase("mapo_tofu", 32200, 32350, 97, 437, 51, 205)]
        public void W48_料理の3枚は料理だけで_鍋に重ねる範囲が同じ(string dish, int minPixels, int maxPixels,
            int minX, int maxX, int minY, int maxY)
        {
            var pot = ReadPixels("kitchen/kitchen_pot.png", out var size);
            foreach (var name in new[] { "cooking", "done", "burnt" })
            {
                var food = ReadPixels($"dish/dish_{dish}_{name}.png", out var foodSize);
                Assert.That(foodSize, Is.EqualTo(size), name);
                // GetPixels32 は左下から並ぶので、原画と同じ左上の原点に直す
                var shown = Enumerable.Range(0, food.Length).Where(i => food[i].a > 0)
                    .Select(i => (Index: i, X: i % size.x, Y: size.y - 1 - i / size.x)).ToArray();
                Assert.That(shown, Has.Length.InRange(minPixels, maxPixels), name + " の料理の画素の数");
                Assert.That(shown.Where(p => p.X < minX || p.X > maxX || p.Y < minY || p.Y > maxY), Is.Empty,
                    name + " は料理の場所だけ");
                // W79：鍋ごとの新しい絵から鍋を差し引いて作ったので、料理の縁だけが半透明になる。
                // PR #375 の手順5（外側 2px の帯だけを分ける）と、本文の「料理の内側（3px 内側）でアルファが255でない画素は 0」に合わせる（事後審査 M07 B1）。
                // 距離は正方形で測り、画像の外は透明とみなす
                var semi = shown.Where(p => food[p.Index].a != 255).ToArray();
                Assert.That(shown.Where(p => food[p.Index].a != 255 && !NearTransparent(food, size, p.Index, 3)), Is.Empty,
                    name + " の料理の内側（3px）は不透明");
                Assert.That(semi.Where(p => !NearTransparent(food, size, p.Index, 2)), Is.Empty, name + " の半透明は外側 2px の帯だけ");
                // 差し引きに失敗すると、縁の画素に鍋の色が残る
                Assert.That(semi.Where(p => Mathf.Abs(food[p.Index].r - pot[p.Index].r) + Mathf.Abs(food[p.Index].g - pot[p.Index].g)
                    + Mathf.Abs(food[p.Index].b - pot[p.Index].b) < 30), Is.Empty, name + " の縁に鍋の色が残らない");
                Assert.That(semi, Has.Length.LessThan(shown.Length / 20), name + " の半透明は5%未満");
                Assert.That(shown.Count(p => pot[p.Index].a != 255), Is.Zero, name + " は鍋の中だけ");
            }
        }

        // index の画素からチェビシェフ距離 radius 以内（(2r+1)×(2r+1) の正方形）に、透明の画素か画像の外があるか。
        // 距離は上下に対称なので、GetPixels32 の左下の原点のままでよい
        static bool NearTransparent(Color32[] pixels, Vector2Int size, int index, int radius)
        {
            int x = index % size.x;
            int y = index / size.x;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int nx = x + dx;
                    int ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= size.x || ny >= size.y) return true;
                    if (pixels[ny * size.x + nx].a == 0) return true;
                }
            }
            return false;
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
