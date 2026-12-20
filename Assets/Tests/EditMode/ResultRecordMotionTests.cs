using System.Linq;
using Hackathon26Win07.Result;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // 最高得点を更新したときの演出の、時刻から姿を決める計算（W68）
    [Category("W68")]
    public sealed class ResultRecordMotionTests
    {
        [Test, Description("W68-03")]
        public void StampWaitsThenShrinksToItsFinalSize()
        {
            Assert.That(ResultRecordMotion.StampVisible(0f), Is.False);
            Assert.That(ResultRecordMotion.StampVisible(0.199f), Is.False);
            Assert.That(ResultRecordMotion.StampVisible(0.201f), Is.True);
            Assert.That(ResultRecordMotion.StampScale(0.2f), Is.EqualTo(1.35f).Within(0.002f));
            // OutQuad：半分の時刻で、直線なら 1.175 のところが 1.0875
            Assert.That(ResultRecordMotion.StampScale(0.2f + 0.167f / 2f), Is.EqualTo(1.0875f).Within(0.002f));
            Assert.That(ResultRecordMotion.StampScale(0.367f), Is.EqualTo(1f).Within(0.002f));
            Assert.That(ResultRecordMotion.StampScale(2f), Is.EqualTo(1f).Within(0.002f));
        }

        [Test, Description("W68-04")]
        public void CelebrationStartsAfterTheNumbersAndEndsWithTheConfetti()
        {
            Assert.That(ResultRecordMotion.End(5) - ResultMotion.End(5), Is.EqualTo(0.2f + 0.167f + 2.0f).Within(0.001f));
            Assert.That(ResultRecordMotion.Glow(ResultRecordMotion.PayoffAt), Is.Zero);
            Assert.That(ResultRecordMotion.Glow(ResultRecordMotion.PayoffAt + 0.05f), Is.GreaterThan(0f));
        }

        [Test, Description("W68-05")]
        public void GlowRisesOnlyOnce()
        {
            int rises = 0;
            float max = 0f, previous = 0f;
            for (float x = 0f; x <= ResultRecordMotion.Length; x += 1f / 120f)
            {
                float glow = ResultRecordMotion.Glow(x);
                if (glow > previous && previous <= 0f) rises++;
                max = Mathf.Max(max, glow);
                previous = glow;
            }
            Assert.That(rises, Is.EqualTo(1));
            Assert.That(max, Is.GreaterThanOrEqualTo(0.9f));
            Assert.That(ResultRecordMotion.Glow(ResultRecordMotion.Length), Is.Zero);
        }

        [Test, Description("W68-06")]
        public void ConfettiFallsThroughTheWholeScreenWithinTwoSeconds()
        {
            var pieces = ResultConfetti.Create();
            Assert.That(pieces.Length, Is.InRange(60, 80));
            Assert.That(pieces.Select(p => p.Shape).Distinct().Count(), Is.EqualTo(3));
            Assert.That(pieces.Select(p => p.Color).Distinct().OrderBy(c => c), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
            var again = ResultConfetti.Create();
            for (int i = 0; i < pieces.Length; i++)
            {
                Assert.That(again[i].X, Is.EqualTo(pieces[i].X));
                Assert.That(again[i].Delay, Is.EqualTo(pieces[i].Delay));
                Assert.That(again[i].Angle, Is.EqualTo(pieces[i].Angle));
            }

            var area = new Vector2(3840f, 2160f);
            foreach (var piece in pieces)
            {
                // 伝票（中央）の裏に隠れる位置には出さない
                Assert.That(piece.X, Is.InRange(0.01f, 0.24f).Or.InRange(0.76f, 0.99f));
                float half = Mathf.Max(piece.Size.x, piece.Size.y) / 2f;
                var positions = new System.Collections.Generic.List<float>();
                for (int step = 0; step <= 240; step++)
                {
                    float seconds = step / 120f;
                    if (ResultConfetti.TryEvaluate(piece, seconds, area, out var position, out _)) positions.Add(position.y);
                }
                Assert.That(positions.Count, Is.GreaterThan(10));
                for (int i = 1; i < positions.Count; i++) Assert.That(positions[i], Is.LessThan(positions[i - 1]));
                Assert.That(positions.First(), Is.GreaterThanOrEqualTo(area.y / 2f + half), "上の外から出る");
                Assert.That(positions.Last(), Is.LessThanOrEqualTo(-area.y / 2f - half), "下の外で消える");
                float firstHalf = positions[0] - positions[positions.Count / 2];
                float secondHalf = positions[positions.Count / 2] - positions.Last();
                Assert.That(secondHalf, Is.GreaterThan(firstHalf), "重力で、後ろほど速く落ちる");
                Assert.That(ResultConfetti.TryEvaluate(piece, 2f, area, out _, out _), Is.False);
            }
        }
    }
}
