using System;
using System.Collections.Generic;
using Hackathon26Win07.Game.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hackathon26Win07.Tests.EditMode
{
    [Category("W36"), Category("W36Production")]
    public sealed class W36ProductionStageTests
    {
        W36StageFixture stage;

        [OneTimeSetUp]
        public void LoadStage() => stage = W36ProductionStage.Read();

        // PR #235 の配置と寸法。正式に調整したときは接点と Seed も合わせて確認する。
        [Test, Description("W36-01")]
        public void ProductionRulesLayoutAndFiveShapesMatchTheBoard()
        {
            Assert.That(stage.Rules.RandomEventPolicyId, Is.EqualTo("normal"));
            Assert.That(stage.Rules.Dishes.Count, Is.Positive);
            Assert.That(stage.Rules.Difficulty, Is.Not.Null);
            Assert.That(stage.Rules.PotSpeedPerTick, Is.Positive);
            Assert.That(stage.Rules.FireSpeedPerTick, Is.Positive);
            Assert.That(stage.Rules.BoardWidth, Is.EqualTo(12));
            Assert.That(stage.Rules.BoardDepth, Is.EqualTo(6));
            W36LayoutHitShapeTests.CheckLayout(stage);
            var shapes = stage.Shapes;
            foreach (var (shape, radius, name) in new[]
            {
                (shapes.Pot, .5f, "鍋"), (shapes.Fire, .5f, "火"), (shapes.Bug, .25f, "虫"), (shapes.Port, .25f, "口")
            })
            {
                Assert.That(shape.Type, Is.EqualTo(HitShapeType.Circle), name);
                Assert.That(shape.Radius, Is.EqualTo(radius), name);
                Assert.That(shape.Offset, Is.EqualTo(default(Vec2)), name);
            }
            Assert.That(shapes.Falling.Type, Is.EqualTo(HitShapeType.Ellipse));
            Assert.That(shapes.Falling.Size, Is.EqualTo(new Vec2(1.31f, .77f)));
            Assert.That(shapes.Falling.Offset, Is.EqualTo(default(Vec2)));
        }

        [Test, Description("W36-01")]
        public void CopiesPreserveAllSerializedAndConvertedValues() => W36ProductionStage.CheckRoundTrip();

        [Test, Description("W36-01")]
        public void BorrowsTheOpenGameAndRestoresTheInitialSetup()
        {
            var initial = SceneManager.GetActiveScene();
            string path = initial.path;
            int roots = initial.rootCount;
            W36ProductionStage.WithGame(game =>
            {
                int count = SceneManager.sceneCount;
                var active = SceneManager.GetActiveScene();
                W36ProductionStage.Read();
                Assert.That(game.IsValid() && game.isLoaded && !game.isDirty, Is.True);
                Assert.That(SceneManager.sceneCount, Is.EqualTo(count));
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(active));
            });
            var restored = SceneManager.GetActiveScene();
            Assert.That(restored.path, Is.EqualTo(path));
            Assert.That(restored.rootCount, Is.EqualTo(roots));
        }

        [TestCase(false, false), TestCase(false, true)]
        [TestCase(true, false), TestCase(true, true)]
        [Description("W36-01")]
        public void RoundTripPreservesSavedSceneEvenOnFailure(bool dirty, bool fail)
        {
            W36StageFixture.Reload(afterReload: original =>
            {
                if (SceneManager.GetActiveScene() != original)
                    Assert.That(SceneManager.SetActiveScene(original), Is.True);
                if (dirty)
                {
                    new GameObject("未保存のルート");
                    EditorSceneManager.MarkSceneDirty(original);
                }
                string path = original.path;
                int count = SceneManager.sceneCount;
                var roots = original.GetRootGameObjects();
                Assert.That(original.isDirty, Is.EqualTo(dirty));
                void BeforeSave(Scene copy)
                {
                    Assert.That(copy, Is.Not.EqualTo(original));
                    Assert.That(copy.path, Does.StartWith("Assets/Tests/EditMode/W36_Production_"));
                    if (fail) throw new InvalidOperationException("複製の保存前に中断");
                }

                if (fail)
                {
                    var error = Assert.Throws<InvalidOperationException>(() => W36ProductionStage.CheckRoundTrip(BeforeSave));
                    Assert.That(error.Message, Is.EqualTo("複製の保存前に中断"));
                }
                else W36ProductionStage.CheckRoundTrip(BeforeSave);

                Assert.That(SceneManager.sceneCount, Is.EqualTo(count));
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(original));
                Assert.That(original.path, Is.EqualTo(path));
                Assert.That(original.GetRootGameObjects(), Is.EqualTo(roots));
                Assert.That(original.isDirty, Is.EqualTo(dirty));
            });
        }

        static IEnumerable<TestCaseData> PortCases() => W36LayoutHitShapeTests.MakePortCases("W36-02_本番");

        [TestCaseSource(nameof(PortCases)), Description("W36-02")]
        public void ProductionPortInteraction(int seed, int pickup, int delivery, int actual,
            float gap, bool interact, bool succeeds) =>
            W36LayoutHitShapeTests.CheckPort(stage, seed, pickup, delivery, actual, gap, interact, succeeds);

        [TestCaseSource(typeof(W36LayoutHitShapeTests), nameof(W36LayoutHitShapeTests.EdgeCases)), Description("W36-02")]
        public void ProductionCornerOrEdge(int index, bool corner) => W36LayoutHitShapeTests.CheckEdge(stage, index, corner);

        [TestCase(.01f, 0f, true, true, false, TestName = "W36-03_本番_虫_火の境界で焼却")]
        [TestCase(0f, .01f, true, false, true, TestName = "W36-03_本番_虫_鍋の境界で混入")]
        [TestCase(0f, 0f, true, true, false, TestName = "W36-03_本番_虫_同時接触は焼却優先")]
        [TestCase(0f, 0f, false, false, true, TestName = "W36-03_本番_虫_最大未満では混入")]
        [TestCase(.01f, 0f, false, false, false, TestName = "W36-03_本番_虫_最大未満の火だけ")]
        [TestCase(.01f, .01f, true, false, false, TestName = "W36-03_本番_虫_両方の外側")]
        [Description("W36-03")]
        public void ProductionBug(float potGap, float fireGap, bool maximum, bool burned, bool mixed) =>
            W36HazardTests.CheckBug(stage, potGap, fireGap, maximum, burned, mixed);

        static IEnumerable<TestCaseData> FallingCases()
        {
            foreach (bool alongZ in new[] { false, true })
            {
                TestCaseData Case(string kind, string label, float potGap, float fireGap) =>
                    new TestCaseData(kind, alongZ, potGap, fireGap)
                        .SetName($"W36-03_本番_{(kind == HazardKinds.Ice ? "氷" : "油")}_{(alongZ ? "Z" : "X")}_{label}");
                foreach (var kind in new[] { HazardKinds.Ice, HazardKinds.Oil })
                {
                    yield return Case(kind, "火だけ境界", .01f, 0);
                    yield return Case(kind, "鍋だけ境界", 0, .01f);
                    yield return Case(kind, "両方の外側", .01f, .01f);
                }
                yield return Case(HazardKinds.Ice, "両方の境界", 0, 0);
                yield return Case(HazardKinds.Oil, "火と重なる", .01f, -.01f);
            }
        }

        [TestCaseSource(nameof(FallingCases)), Description("W36-03")]
        public void ProductionFalling(string kind, bool alongZ, float potGap, float fireGap)
        {
            // 9470 は X・Z どちらの接点も float で正確に表せる油の出現位置。
            if (kind == HazardKinds.Ice) W36HazardTests.CheckIce(stage, potGap, fireGap, alongZ);
            else W36HazardTests.CheckOil(stage, 9470, potGap, fireGap, alongZ);
        }

        [Test, Description("W36-03")]
        public void FallingUsesTheInscribedPolygonAtSlopingEdges()
        {
            var ellipse = stage.Shapes.Falling;
            var circle = stage.Shapes.Fire;
            var outline = ellipse.Outline();
            Assert.That(outline.Length, Is.EqualTo(24));
            Assert.That(outline, Does.Contain(new Vec2(.655f, 0)));
            Assert.That(outline, Does.Contain(new Vec2(0, .385f)));
            Assert.That(outline, Does.Contain(new Vec2(-.655f, 0)));
            Assert.That(outline, Does.Contain(new Vec2(0, -.385f)));
            for (int i = 0; i < outline.Length; i++)
            {
                var a = outline[i];
                var b = outline[(i + 1) % outline.Length];
                var middle = new Vector2(a.X + b.X, a.Z + b.Z) * .5f;
                var outward = new Vector2(b.Z - a.Z, a.X - b.X).normalized;
                foreach (float gap in new[] { -.001f, .001f })
                {
                    var center = middle + outward * (circle.Radius + gap);
                    var position = new Vec2(center.x - circle.Offset.X, center.y - circle.Offset.Z);
                    Assert.That(HitShape.Overlaps(ellipse, default, circle, position), Is.EqualTo(gap < 0),
                        $"辺={i}, 間隔={gap:R}, 火={W36Trial.Point(position)}");
                }
            }
        }
    }
}
