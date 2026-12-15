using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // W48：指定口の▼のパンチの動き（ArtMock/KURABE.md 5章）。期待値はその表の値。
    public sealed class PortMarkerMotionTests
    {
        const float Tolerance = 1e-3f;

        // 時刻 → 上へのずれ（px）・横の拡大・縦の拡大
        [TestCase(0f, 28.8f, 1.28f, 1.28f)]
        [TestCase(0.126f, -9.6f, 0.92f, 1.04f)]
        [TestCase(0.324f, 0f, 1f, 1f)]
        [TestCase(0.5f, 0f, 1f, 1f)]
        [TestCase(0.8999f, 0f, 1f, 1f)]
        public void W48_始まり_0_126秒_0_324秒とその後の止まっている間の位置と拡大(float seconds, float lift, float scaleX, float scaleY)
        {
            var pose = PortMarkerMotion.Evaluate(seconds);

            Assert.That(pose.LiftPx, Is.EqualTo(lift).Within(Tolerance));
            Assert.That(pose.ScaleX, Is.EqualTo(scaleX).Within(Tolerance));
            Assert.That(pose.ScaleY, Is.EqualTo(scaleY).Within(Tolerance));
        }

        [TestCase(0.9f, 0f)]
        [TestCase(1.026f, 0.126f)]
        [TestCase(2.7f + 0.2f, 0.2f)]
        public void W48_周期0_9秒でくり返す(float seconds, float equivalent)
        {
            var pose = PortMarkerMotion.Evaluate(seconds);
            var expected = PortMarkerMotion.Evaluate(equivalent);

            Assert.That(pose.LiftPx, Is.EqualTo(expected.LiftPx).Within(Tolerance));
            Assert.That(pose.ScaleX, Is.EqualTo(expected.ScaleX).Within(Tolerance));
            Assert.That(pose.ScaleY, Is.EqualTo(expected.ScaleY).Within(Tolerance));
        }

        [Test]
        public void W48_最初の区間はだんだん速く沈み_次の区間は行き過ぎて戻る()
        {
            // 0〜0.126 秒は cubic-bezier(.5, 0, .9, .4)。前半はゆっくりなので、中ほどではまだ半分も沈んでいない
            var middle = PortMarkerMotion.Evaluate(0.063f);
            Assert.That(middle.LiftPx, Is.GreaterThan((28.8f + -9.6f) / 2f), "まだ半分も沈んでいない");
            Assert.That(middle.LiftPx, Is.LessThan(28.8f));
            var previous = 28.8f;
            for (var t = 0.006f; t <= 0.126f; t += 0.006f)
            {
                var lift = PortMarkerMotion.Evaluate(t).LiftPx;
                Assert.That(lift, Is.LessThanOrEqualTo(previous + Tolerance), $"{t} 秒まで下がり続ける");
                previous = lift;
            }

            // 0.126〜0.324 秒は cubic-bezier(.2, .8, .3, 1.4)。元の位置を通り過ぎてから戻る
            var overshoot = 0f;
            var overscale = 1f;
            for (var t = 0.13f; t < 0.324f; t += 0.002f)
            {
                var pose = PortMarkerMotion.Evaluate(t);
                overshoot = Mathf.Max(overshoot, pose.LiftPx);
                overscale = Mathf.Max(overscale, pose.ScaleX);
            }
            Assert.That(overshoot, Is.GreaterThan(0.1f), "元の位置より上まで行き過ぎる");
            Assert.That(overscale, Is.GreaterThan(1.001f), "元の大きさより大きくなる");
        }

        // 途中の値で緩急を見分ける。期待値は cubic-bezier を別の解き方（ニュートン法）で計算した。
        // 0.063 秒は、制御点を入れ替えると 21.25、二次曲線だと 19.20。0.16 秒は、一般的な OutBack だと -3.53 になる
        [TestCase(0.063f, 22.98f)]
        [TestCase(0.16f, -3.42f)]
        public void W48_緩急はKURABEのcubic_bezierの値に合う(float seconds, float lift)
        {
            Assert.That(PortMarkerMotion.Evaluate(seconds).LiftPx, Is.EqualTo(lift).Within(0.05f));
        }

        [Test]
        public void W48_拡大の軸は右の絵で_218_156_左の絵で_132_156_pxの位置()
        {
            // 絵は 350×384 px。左下を原点とした割合にすると、下が 0
            Assert.That(PortMarkerMotion.AxisUv(false).x, Is.EqualTo(218f / 350f).Within(Tolerance));
            Assert.That(PortMarkerMotion.AxisUv(false).y, Is.EqualTo((384f - 156f) / 384f).Within(Tolerance));
            Assert.That(PortMarkerMotion.AxisUv(true).x, Is.EqualTo(132f / 350f).Within(Tolerance));
            Assert.That(PortMarkerMotion.AxisUv(true).y, Is.EqualTo((384f - 156f) / 384f).Within(Tolerance));
            // KURABE.md 5章が丸めて書いた割合（0.624, 0.594）とも、px の値の丸めの範囲で合う
            Assert.That(PortMarkerMotion.AxisUv(false).x, Is.EqualTo(0.624f).Within(0.002f));
            Assert.That(PortMarkerMotion.AxisUv(false).y, Is.EqualTo(0.594f).Within(0.002f));
        }

        // 軸の点は、どの拡大でも動かない（上へのずれだけ動く）。軸でない足元は、拡大の分だけずれる
        [TestCase(0f)]
        [TestCase(0.063f)]
        [TestCase(0.126f)]
        [TestCase(0.2f)]
        [TestCase(0.324f)]
        public void W48_軸は拡大しても動かず_上へのずれの分だけ動く(float seconds)
        {
            var depth = Linear2.Scale(0.6f, 0.6f); // 奥の口
            var axisOffset = new Vector2(0.37f, 1.1f); // 接地点から軸まで（歪みをかける前）
            const float unitsPerPixel = 0.008f; // 0.8 倍で書き出した 100 PPU の絵

            var pose = PortMarkerMotion.Evaluate(seconds);
            var placement = PortMarkerMotion.Place(pose, depth, axisOffset, unitsPerPixel);

            // 絵の中の軸の点を、置いた後の足元から見た位置にする
            var axisNow = placement.FootShift + placement.Distortion.Apply(axisOffset);
            var axisRest = depth.Apply(axisOffset);
            var expected = axisRest + new Vector2(0f, pose.LiftPx * unitsPerPixel * 0.6f);
            Assert.That(axisNow.x, Is.EqualTo(expected.x).Within(1e-5f), "軸の横");
            Assert.That(axisNow.y, Is.EqualTo(expected.y).Within(1e-5f), "軸の縦");

            // 軸から見た倍率は、口の奥行きの拡大に、パンチの拡大をかけたもの
            Assert.That(placement.Distortion.M00, Is.EqualTo(0.6f * pose.ScaleX).Within(1e-5f));
            Assert.That(placement.Distortion.M11, Is.EqualTo(0.6f * pose.ScaleY).Within(1e-5f));
            Assert.That(placement.Distortion.M01, Is.Zero);
            Assert.That(placement.Distortion.M10, Is.Zero);
        }

        [Test]
        public void W48_元の姿勢では絵は口の奥行きの歪みだけで足元もずれない()
        {
            var depth = Linear2.Scale(0.6f, 0.6f);

            var placement = PortMarkerMotion.Place(PortMarkerMotion.Evaluate(0.5f), depth, new Vector2(0.4f, 1f), 0.008f);

            Assert.That(placement.Distortion, Is.EqualTo(depth));
            Assert.That(placement.FootShift, Is.EqualTo(Vector2.zero));
        }
    }
}
