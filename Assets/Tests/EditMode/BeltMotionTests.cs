using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // W50：ベルトで食材・料理を運ぶ道すじと時間配分（仕様書 12.2）。
    public sealed class BeltMotionTests
    {
        static readonly Vector2 LeftCenter = new Vector2(0f, 4f);
        static readonly Vector2 RightCenter = new Vector2(29f, 4f);
        static readonly Vector2 Port = new Vector2(3f, 5f);

        [Test]
        public void W50_道すじは長さで進み_曲がり角でも速さが変わらない()
        {
            var route = new BeltMotion.Route(new[] { new Vector2(0, 0), new Vector2(4, 0), new Vector2(4, 4) });

            Assert.That(route.Length, Is.EqualTo(8f).Within(1e-4f));
            Assert.That(route.At(0f), Is.EqualTo(route.Start));
            Assert.That(route.At(0.25f).x, Is.EqualTo(2f).Within(1e-4f));
            Assert.That(route.At(0.5f).x, Is.EqualTo(4f).Within(1e-4f));
            Assert.That(route.At(0.75f).y, Is.EqualTo(2f).Within(1e-4f));
            Assert.That(route.At(1f), Is.EqualTo(route.End));
            Assert.That(route.At(2f), Is.EqualTo(route.End), "進み具合は1で止まる");
            Assert.That(route.At(-1f), Is.EqualTo(route.Start), "進み具合は0より前に戻らない");
        }

        [Test]
        public void W50_食材は画面の左の外から上の帯を右へ進み_斜めの帯を下って受け取り口に着く()
        {
            var route = BeltMotion.Ingredient(LeftCenter, 1f, Port);

            var leftEdge = LeftCenter.x - BeltMotion.ImageWidthPx / BeltMotion.PixelsPerUnit / 2f;
            Assert.That(route.Start.x, Is.LessThan(leftEdge), "ベルトの絵の左の端より外から出てくる");
            Assert.That(route.End, Is.EqualTo(Port), "指定の受け取り口に着く");
            var beam = route.Start.y;
            Assert.That(route.At(0.2f).y, Is.EqualTo(beam).Within(1e-3f), "はじめは上の帯を水平に進む");
            Assert.That(route.At(0.2f).x, Is.GreaterThan(route.Start.x));
            var previous = route.At(0.5f);
            for (var progress = 0.55f; progress <= 1f; progress += 0.05f)
            {
                var point = route.At(progress);
                Assert.That(point.y, Is.LessThanOrEqualTo(previous.y + 1e-4f), "斜めの帯では手前（下）へ進む");
                previous = point;
            }
        }

        [Test]
        public void W50_納品した料理は納品口から斜めの帯を奥へ上り_上の帯を右の外へ進む()
        {
            var route = BeltMotion.Dish(RightCenter, 1f, Port);

            var rightEdge = RightCenter.x + BeltMotion.ImageWidthPx / BeltMotion.PixelsPerUnit / 2f;
            Assert.That(route.Start, Is.EqualTo(Port), "納品口から出てくる");
            Assert.That(route.End.x, Is.GreaterThan(rightEdge), "ベルトの絵の右の端より外へ出ていく");
            Assert.That(route.End.y, Is.GreaterThan(Port.y), "奥（上）の帯を進む");
            var previous = route.Start;
            for (var progress = 0.05f; progress <= 0.6f; progress += 0.05f)
            {
                var point = route.At(progress);
                Assert.That(point.y, Is.GreaterThanOrEqualTo(previous.y - 1e-4f), "斜めの帯では奥（上）へ進む");
                previous = point;
            }
        }

        [Test]
        public void W50_右のベルトは左のベルトを左右反転した形で_絵の位置と倍率に付いて動く()
        {
            var px = new Vector2(770f, 170f);

            var left = BeltMotion.ToWorld(LeftCenter, 1f, px, false);
            var right = BeltMotion.ToWorld(LeftCenter, 1f, px, true);
            Assert.That(right.y, Is.EqualTo(left.y).Within(1e-4f));
            Assert.That(right.x - LeftCenter.x, Is.EqualTo(-(left.x - LeftCenter.x)).Within(1e-4f));

            var scaled = BeltMotion.ToWorld(LeftCenter, 2f, px, false);
            Assert.That(scaled - LeftCenter, Is.EqualTo((left - LeftCenter) * 2f).Using(Vector2EqualityComparer.Instance));
        }

        [Test]
        public void W50_食材の動きは約0_5秒で口の手前に着き_届くまでは口の上まで進まない()
        {
            Assert.That(BeltMotion.IngredientProgress(0f), Is.Zero);
            Assert.That(BeltMotion.IngredientProgress(0.1f), Is.GreaterThan(0f));
            var previous = 0f;
            for (var seconds = 0f; seconds <= 2f; seconds += 0.05f)
            {
                var progress = BeltMotion.IngredientProgress(seconds);
                Assert.That(progress, Is.GreaterThanOrEqualTo(previous));
                Assert.That(progress, Is.LessThanOrEqualTo(BeltMotion.WaitProgress));
                previous = progress;
            }
            Assert.That(BeltMotion.IngredientProgress(BeltMotion.IngredientSeconds), Is.EqualTo(BeltMotion.WaitProgress));
        }

        [Test]
        public void W50_料理の動きは箱から出て少しずつ速くなり_最後に道すじの終点へ着く()
        {
            Assert.That(BeltMotion.DishProgress(0f), Is.Zero);
            Assert.That(BeltMotion.DishProgress(BeltMotion.DishSeconds), Is.EqualTo(1f).Within(1e-4f));
            var previous = 0f;
            for (var seconds = 0f; seconds <= BeltMotion.DishSeconds; seconds += 0.05f)
            {
                var progress = BeltMotion.DishProgress(seconds);
                Assert.That(progress, Is.GreaterThanOrEqualTo(previous));
                previous = progress;
            }
            Assert.That(BeltMotion.DishPop(0f), Is.Zero);
            Assert.That(BeltMotion.DishPop(BeltMotion.DishPopSeconds), Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void W50_食材は届くとき最初が速く口の手前でゆっくり止まる()
        {
            var half = BeltMotion.IngredientProgress(BeltMotion.IngredientSeconds / 2f);
            Assert.That(half, Is.GreaterThan(BeltMotion.WaitProgress * 0.75f), "半分の時間で、道すじの大半を進んでいる（ease-out）");
            var firstStep = BeltMotion.IngredientProgress(0.05f) - BeltMotion.IngredientProgress(0f);
            var lastStep = BeltMotion.IngredientProgress(BeltMotion.IngredientSeconds) -
                BeltMotion.IngredientProgress(BeltMotion.IngredientSeconds - 0.05f);
            Assert.That(firstStep, Is.GreaterThan(lastStep * 5f), "最初の一歩は、止まる前の一歩よりずっと大きい");
            Assert.That(BeltMotion.IngredientSpeed(0f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(BeltMotion.IngredientSpeed(BeltMotion.IngredientSeconds), Is.Zero, "口の手前で止まる");
            Assert.That(BeltMotion.IngredientSpeed(BeltMotion.IngredientSeconds * 2f), Is.Zero, "止まったあとは動かない");
            var previous = 1f;
            for (var seconds = 0f; seconds <= BeltMotion.IngredientSeconds; seconds += 0.025f)
            {
                var speed = BeltMotion.IngredientSpeed(seconds);
                Assert.That(speed, Is.LessThanOrEqualTo(previous + 1e-4f), "だんだん遅くなる");
                previous = speed;
            }
        }

        [Test]
        public void W50_料理は運ばれるとき最初がゆっくりでだんだん速くなって画面の外へ出る()
        {
            var half = BeltMotion.DishProgress(BeltMotion.DishSeconds / 2f);
            Assert.That(half, Is.LessThan(0.25f), "半分の時間では、まだ道すじの手前にいる（ease-in）");
            var firstStep = BeltMotion.DishProgress(0.05f) - BeltMotion.DishProgress(0f);
            var lastStep = BeltMotion.DishProgress(BeltMotion.DishSeconds) - BeltMotion.DishProgress(BeltMotion.DishSeconds - 0.05f);
            Assert.That(lastStep, Is.GreaterThan(firstStep * 5f), "最後の一歩は、最初の一歩よりずっと大きい");
            Assert.That(BeltMotion.DishSpeed(0f), Is.Zero);
            Assert.That(BeltMotion.DishSpeed(BeltMotion.DishSeconds), Is.EqualTo(1f).Within(1e-4f));
            var previous = 0f;
            for (var seconds = 0f; seconds <= BeltMotion.DishSeconds; seconds += 0.05f)
            {
                var speed = BeltMotion.DishSpeed(seconds);
                Assert.That(speed, Is.GreaterThanOrEqualTo(previous - 1e-4f), "だんだん速くなる");
                previous = speed;
            }
        }

        [Test]
        public void W50_ブラーの強さは速さに比例し_遅いときは出ない()
        {
            Assert.That(BeltMotion.Stretch(1f), Is.EqualTo(1.15f).Within(1e-4f), "いちばん速いとき、進む向きに1.15倍");
            Assert.That(BeltMotion.Stretch(0.5f), Is.EqualTo(1.075f).Within(1e-4f), "速さに比例する");
            Assert.That(BeltMotion.Stretch(0f), Is.EqualTo(1f), "止まったら伸びない");

            Assert.That(BeltMotion.GhostCount, Is.InRange(2, 3));
            Assert.That(BeltMotion.GhostAlpha(0, 1f), Is.EqualTo(0.35f).Within(1e-4f));
            Assert.That(BeltMotion.GhostAlpha(BeltMotion.GhostCount - 1, 1f), Is.EqualTo(0.15f).Within(1e-4f));
            for (var index = 1; index < BeltMotion.GhostCount; index++)
            {
                Assert.That(BeltMotion.GhostAlpha(index, 1f), Is.LessThan(BeltMotion.GhostAlpha(index - 1, 1f)), "奥の残像ほど薄い");
                Assert.That(BeltMotion.GhostBehind(index, 1f), Is.GreaterThan(BeltMotion.GhostBehind(index - 1, 1f)), "奥の残像ほど後ろ");
            }
            Assert.That(BeltMotion.GhostAlpha(0, 0.5f), Is.EqualTo(0.175f).Within(1e-4f), "濃さは速さに比例する");
            Assert.That(BeltMotion.GhostBehind(0, 0.5f), Is.EqualTo(BeltMotion.GhostBehind(0, 1f) / 2f).Within(1e-4f));
            Assert.That(BeltMotion.GhostAlpha(0, 0.01f), Is.Zero, "止まる前に消える");
            Assert.That(BeltMotion.GhostAlpha(0, 0f), Is.Zero);
        }

        [Test]
        public void W50_道すじの上で後ろの位置と進む向きが分かる()
        {
            var route = new BeltMotion.Route(new[] { new Vector2(0, 0), new Vector2(4, 0), new Vector2(4, 4) });

            Assert.That(route.Behind(0.75f, 1f), Is.EqualTo(new Vector2(4f, 1f)).Using(Vector2EqualityComparer.Instance), "角を曲がって後ろへ戻る");
            Assert.That(route.Behind(0.25f, 5f), Is.EqualTo(route.Start), "始点より後ろには下がらない");
            Assert.That(route.Direction(0.25f), Is.EqualTo(Vector2.right).Using(Vector2EqualityComparer.Instance));
            Assert.That(route.Direction(0.75f), Is.EqualTo(Vector2.up).Using(Vector2EqualityComparer.Instance));
            Assert.That(route.Direction(1f), Is.EqualTo(Vector2.up).Using(Vector2EqualityComparer.Instance), "終点では最後の区間の向き");
        }

        sealed class Vector2EqualityComparer : System.Collections.Generic.IEqualityComparer<Vector2>
        {
            public static readonly Vector2EqualityComparer Instance = new Vector2EqualityComparer();

            public bool Equals(Vector2 a, Vector2 b) => (a - b).magnitude < 1e-4f;

            public int GetHashCode(Vector2 value) => value.GetHashCode();
        }
    }
}
