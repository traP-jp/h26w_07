using System.IO;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // W66：客の上半身16枚と、氷で弱った炎4枚の割り当て。ファイル名を取り違えても、ほかのテストは絵の中身を見ないので、ここで固定する
    public sealed class CustomerArtAssetTests
    {
        [Description("W66-25")]
        [TestCase("customer.c1.calm", "customer/customer_1_calm.png", 600, 712)]
        [TestCase("customer.c1.happy", "customer/customer_1_happy.png", 600, 712)]
        [TestCase("customer.c1.meh", "customer/customer_1_meh.png", 600, 712)]
        [TestCase("customer.c1.angry", "customer/customer_1_angry.png", 600, 712)]
        [TestCase("customer.c2.calm", "customer/customer_2_calm.png", 600, 712)]
        [TestCase("customer.c2.happy", "customer/customer_2_happy.png", 600, 712)]
        [TestCase("customer.c2.meh", "customer/customer_2_meh.png", 600, 712)]
        [TestCase("customer.c2.angry", "customer/customer_2_angry.png", 600, 712)]
        [TestCase("customer.c3.calm", "customer/customer_3_calm.png", 600, 712)]
        [TestCase("customer.c3.happy", "customer/customer_3_happy.png", 600, 712)]
        [TestCase("customer.c3.meh", "customer/customer_3_meh.png", 600, 712)]
        [TestCase("customer.c3.angry", "customer/customer_3_angry.png", 600, 712)]
        [TestCase("customer.c4.calm", "customer/customer_4_calm.png", 600, 712)]
        [TestCase("customer.c4.happy", "customer/customer_4_happy.png", 600, 712)]
        [TestCase("customer.c4.meh", "customer/customer_4_meh.png", 600, 712)]
        [TestCase("customer.c4.angry", "customer/customer_4_angry.png", 600, 712)]
        [TestCase("kitchen.fire.0.ice", "kitchen/kitchen_fire_0_ice.png", 220, 270)]
        [TestCase("kitchen.fire.1.ice", "kitchen/kitchen_fire_1_ice.png", 220, 270)]
        [TestCase("kitchen.fire.2.ice", "kitchen/kitchen_fire_2_ice.png", 220, 270)]
        [TestCase("kitchen.fire.3.ice", "kitchen/kitchen_fire_3_ice.png", 220, 270)]
        public void W66_25_客と青い炎の絵が決まったスロットに割り当たり読み込める(string slotId, string image, int width, int height)
        {
            var data = ContentData.Read(file => Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            Assert.That(new GameContent(data, "normal").Catalog.Slots[slotId].Image, Is.EqualTo(image));

            var sprite = Resources.Load<Sprite>("art/" + image.Substring(0, image.Length - ".png".Length));
            Assert.That(sprite != null, Is.True, image);
            Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(width, height)), "取り込みで縮まない");
        }
    }
}
