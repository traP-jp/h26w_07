using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // W50：ベルトで食材・料理を運ぶ道すじと時間配分（仕様書 12.2）。
    public sealed class BeltMotionTests
    {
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

        // 本番の投影での受け取り口の足元（奥・中央・手前）。画面の左端は 16:9 の画面（半分の高さ 5.4、中心 x=14.58）の左端 -4.635。
        [TestCase(3.861f, 7.916f)]
        [TestCase(2.592f, 5.314f)]
        [TestCase(0.98f, 2.01f)]
        public void W80_07_食材は画面の左の外から口と同じ高さをまっすぐ進んで口に着く(float x, float y)
        {
            var port = new Vector2(x, y);
            var route = BeltMotion.Ingredient(0.82f, port);

            Assert.That(route.End, Is.EqualTo(port).Using(Vector2EqualityComparer.Instance), "指定の口に着く");
            Assert.That(route.Start.x, Is.LessThan(-4.635f), "画面の左端より外から出てくる");
            var previous = route.Start.x - 1f;
            for (var progress = 0f; progress <= 1.0001f; progress += 0.05f)
            {
                var point = route.At(progress);
                Assert.That(point.y, Is.EqualTo(port.y).Within(1e-4f), "口と同じ高さを水平に進む");
                Assert.That(point.x, Is.GreaterThan(previous), "右へ進み続ける");
                previous = point.x;
            }
            Assert.That(BeltMotion.Ingredient(1.64f, port).Length, Is.EqualTo(route.Length * 2f).Within(1e-3f),
                "長さはベルトの倍率に比例する");
        }

        [TestCase(25.26f, 7.916f)]
        [TestCase(26.532f, 5.314f)]
        [TestCase(28.147f, 2.01f)]
        public void W80_08_納品した料理は口から同じ高さをまっすぐ進んで画面の右の外へ出る(float x, float y)
        {
            var port = new Vector2(x, y);
            var route = BeltMotion.Dish(0.82f, port);

            Assert.That(route.Start, Is.EqualTo(port).Using(Vector2EqualityComparer.Instance), "口から出てくる");
            Assert.That(route.End.x, Is.GreaterThan(33.765f), "画面の右端より外へ出ていく");
            var previous = route.Start.x - 1f;
            for (var progress = 0f; progress <= 1.0001f; progress += 0.05f)
            {
                var point = route.At(progress);
                Assert.That(point.y, Is.EqualTo(port.y).Within(1e-4f), "口と同じ高さを水平に進む");
                Assert.That(point.x, Is.GreaterThan(previous), "右へ進み続ける");
                previous = point.x;
            }
        }

        // W86：ベルトの太さを、つながる箱の口（ベルト側の縦の辺）の幅に合わせる。
        // 定数は絵の画素から測った値で、絵との一致は GameSceneLayoutTests の W86_01 が確かめる
        [TestCase(0.48f)]
        [TestCase(0.67f)]
        [TestCase(0.75f)]
        [TestCase(0.85f)]
        public void W86_01_ベルトの太さは箱の口の幅に等しく_ベルト全体の中心も箱の口の中心にそろう(float boxScale)
        {
            const float beltScale = 0.82f;
            const float boxPivotY = 0.1319f;
            var fit = BeltMotion.Fit(boxScale, boxPivotY, beltScale);

            var face = (BeltMotion.BoxFaceBottomPx - BeltMotion.BoxFaceTopPx) / BeltMotion.PixelsPerUnit * boxScale;
            var belt = (BeltMotion.BeltBottomPx - BeltMotion.BeltTopPx) / BeltMotion.PixelsPerUnit * beltScale * fit.Squash;
            Assert.That(belt, Is.EqualTo(face).Within(1e-4f), "ベルトの太さ = 箱の口の幅");

            // 足元から上向きの高さ。箱の口の中心と、ベルト全体の中心
            var faceCenter = (BeltMotion.BoxImageHeightPx * (1f - boxPivotY)
                - (BeltMotion.BoxFaceTopPx + BeltMotion.BoxFaceBottomPx) / 2f) / BeltMotion.PixelsPerUnit * boxScale;
            var beltCenter = fit.Lift - ((BeltMotion.BeltTopPx + BeltMotion.BeltBottomPx) / 2f - BeltMotion.TreadPx)
                / BeltMotion.PixelsPerUnit * beltScale * fit.Squash;
            Assert.That(beltCenter, Is.EqualTo(faceCenter).Within(1e-4f), "ベルトの中心 = 箱の口の中心");
            Assert.That(fit.Lift, Is.GreaterThan(0f), "ベルトは足元より上に持ち上がる");
        }

        [Test]
        public void W86_01_箱が大きい口ほどベルトは太く_箱が無いか倍率が不正なら何も変えない()
        {
            Assert.That(BeltMotion.Fit(0.8f, 0.13f, 0.82f).Squash, Is.GreaterThan(BeltMotion.Fit(0.6f, 0.13f, 0.82f).Squash));
            foreach (var fit in new[] { BeltMotion.Fit(0f, 0.13f, 0.82f), BeltMotion.Fit(0.7f, 0.13f, 0f), BeltMotion.Fit(-1f, 0.13f, 0.82f) })
            {
                Assert.That(fit.Squash, Is.EqualTo(1f));
                Assert.That(fit.Lift, Is.Zero);
            }
        }

        [TestCase(3.861f, 7.916f, 0.95f)]
        [TestCase(2.592f, 5.314f, 1.1f)]
        [TestCase(0.98f, 2.01f, 1.3f)]
        public void W86_02_道すじはベルトの面の高さまで持ち上げて水平に進み_長さと向きは変わらない(float x, float y, float lift)
        {
            var port = new Vector2(x, y);
            var flat = BeltMotion.Ingredient(0.82f, port);
            var food = BeltMotion.Ingredient(0.82f, port, lift);
            var dish = BeltMotion.Dish(0.82f, new Vector2(25.26f, y), lift);

            Assert.That(food.Lift, Is.EqualTo(lift));
            Assert.That(food.End, Is.EqualTo(port + Vector2.up * lift).Using(Vector2EqualityComparer.Instance), "食材は持ち上げた高さで口に着く");
            Assert.That(food.Start.x, Is.EqualTo(flat.Start.x).Within(1e-4f), "始点の横の位置は変わらない");
            Assert.That(food.Length, Is.EqualTo(flat.Length).Within(1e-4f), "長さは変わらない");
            Assert.That(dish.Start.y, Is.EqualTo(y + lift).Within(1e-4f), "料理は持ち上げた高さから出る");
            Assert.That(dish.End.y, Is.EqualTo(y + lift).Within(1e-4f), "料理は水平に進む");
            Assert.That(dish.Length, Is.EqualTo(BeltMotion.Dish(0.82f, new Vector2(25.26f, y)).Length).Within(1e-4f));
            Assert.That(BeltMotion.Ingredient(0.82f, port).Lift, Is.Zero, "持ち上げを渡さなければ、今までどおり");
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
