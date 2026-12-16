using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hackathon26Win07.Game.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;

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
            AssertPreserved(SceneManager.GetActiveScene(), () => W36ProductionStage.WithGame(game =>
            {
                AssertPreserved(game, () => W36ProductionStage.Read());
                Assert.That(SceneManager.SetActiveScene(game), Is.True);
                CheckRoundTrip(game, false);
                CheckRoundTrip(game, true);
            }));
        }

        public enum UntitledCase { Empty, Default, RenamedCamera, ExtraRoot, Dirty, GlobalLight }

        [Test, Description("W36-01")]
        public void RoundTripPreservesUntitledSceneEvenOnFailure([Values] UntitledCase scenario, [Values] bool fail)
        {
            // EditMode Runner の作業用 Scene に限って、旧 Single 分岐の「無題が1つ」を再現する。
            // dirty だけで判断せず、名前変更やルート追加が既にあれば置き換える前に止める。
            var initial = SceneManager.GetActiveScene();
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            Assert.That(initial.path, Is.Empty);
            Assert.That(initial.isDirty, Is.False);
            var initialRoots = initial.GetRootGameObjects();
            Assert.That(initialRoots.Length, Is.LessThanOrEqualTo(2));
            foreach (var root in initialRoots)
            {
                Assert.That(root.transform.childCount, Is.Zero);
                Assert.That(root.name == "Main Camera" && root.GetComponent<Camera>() != null ||
                            root.name == "Directional Light" && root.GetComponent<Light>() != null ||
                            root.name == "Global Light 2D" && root.GetComponent<Light2DBase>() != null,
                    Is.True, root.name);
            }
            var setup = scenario == UntitledCase.Empty || scenario == UntitledCase.GlobalLight
                ? NewSceneSetup.EmptyScene : NewSceneSetup.DefaultGameObjects;
            var original = EditorSceneManager.NewScene(setup, NewSceneMode.Single);
            try
            {
                int rootCount = original.rootCount;
                switch (scenario)
                {
                    case UntitledCase.Empty:
                        Assert.That(rootCount, Is.Zero);
                        break;
                    case UntitledCase.Default:
                        foreach (var root in original.GetRootGameObjects())
                        {
                            string light3D = root.TryGetComponent<Light>(out var light) ? light.type.ToString() : "none";
                            TestContext.WriteLine($"{root.name} / Light={light3D} / " +
                                $"Light2D={root.GetComponent<Light2DBase>() != null}");
                        }
                        break;
                    case UntitledCase.RenamedCamera:
                        original.GetRootGameObjects().Single(r => r.GetComponent<Camera>() != null).name = "変更したカメラ";
                        break;
                    case UntitledCase.ExtraRoot:
                        new GameObject("追加したルート");
                        Assert.That(original.rootCount, Is.EqualTo(rootCount + 1));
                        break;
                    case UntitledCase.Dirty:
                        new GameObject("未保存のルート");
                        EditorSceneManager.MarkSceneDirty(original);
                        break;
                    case UntitledCase.GlobalLight:
                        AddGlobalLightOnDefaultLayer();
                        EditorSceneManager.MarkSceneDirty(original);
                        break;
                }
                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
                Assert.That(original.path, Is.Empty);
                bool dirty = scenario == UntitledCase.Dirty || scenario == UntitledCase.GlobalLight;
                Assert.That(original.isDirty, Is.EqualTo(dirty));
                CheckRoundTrip(original, fail);
            }
            finally
            {
                if (SceneManager.sceneCount == 1 && SceneManager.GetActiveScene() == original)
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        static void AddGlobalLightOnDefaultLayer()
        {
            // テスト asmdef に URP 参照を追加せず、Game と Default だけが重なる条件を作る。
            var root = new GameObject("Default の Global Light 2D");
            root.SetActive(false);
            var type = TypeCache.GetTypesDerivedFrom<Light2DBase>()
                .Single(t => t.FullName == "UnityEngine.Rendering.Universal.Light2D");
            using var light = new SerializedObject(root.AddComponent(type));
            light.FindProperty("m_LightType").intValue = 4;
            light.FindProperty("m_BlendStyleIndex").intValue = 0;
            var layers = light.FindProperty("m_ApplyToSortingLayers");
            layers.arraySize = 1;
            layers.GetArrayElementAtIndex(0).intValue = SortingLayer.NameToID("Default");
            light.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(true);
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
                Assert.That(original.isDirty, Is.EqualTo(dirty));
                CheckRoundTrip(original, fail);
            });
        }

        static void CheckRoundTrip(Scene original, bool fail)
        {
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(original));
            AssertPreserved(original, () =>
            {
                void BeforeSave(Scene copy)
                {
                    Assert.That(original.IsValid() && original.isLoaded, Is.True);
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
            });
        }

        static void AssertPreserved(Scene original, Action run)
        {
            int count = SceneManager.sceneCount;
            var active = SceneManager.GetActiveScene();
            string path = original.path;
            bool dirty = original.isDirty;
            var roots = original.GetRootGameObjects();
            var names = roots.Select(root => root.name).ToArray();
            var bytes = path == "" ? null : File.ReadAllBytes(path);

            run();

            Assert.That(SceneManager.sceneCount, Is.EqualTo(count));
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(active));
            Assert.That(original.IsValid() && original.isLoaded, Is.True);
            Assert.That(original.path, Is.EqualTo(path));
            Assert.That(original.isDirty, Is.EqualTo(dirty));
            var restored = original.GetRootGameObjects();
            Assert.That(restored.Length, Is.EqualTo(roots.Length));
            for (int i = 0; i < roots.Length; i++)
            {
                Assert.That(restored[i], Is.SameAs(roots[i]), names[i]);
                Assert.That(restored[i].name, Is.EqualTo(names[i]));
            }
            if (bytes != null) Assert.That(File.ReadAllBytes(path).SequenceEqual(bytes), Is.True, path);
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
