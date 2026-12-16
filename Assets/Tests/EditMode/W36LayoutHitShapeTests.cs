using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hackathon26Win07.Tests.EditMode
{
    [Category("W36")]
    public sealed class W36LayoutHitShapeTests
    {
        W36StageFixture stage;

        [OneTimeSetUp]
        public void LoadStage() => stage = W36StageFixture.Reload();

        [Test, Description("W36-01")]
        public void ReloadsD09LayoutAndAllFiveShapes()
        {
            CheckLayout(stage);
            Assert.That(stage.Shapes.Port.Radius, Is.EqualTo(.25f));
            Assert.That(stage.Shapes.Pot.Radius, Is.EqualTo(.5f));
            Assert.That(stage.Shapes.Fire.Offset, Is.EqualTo(new Vec2(0, .25f)));
            Assert.That(stage.Shapes.Bug.Size, Is.EqualTo(new Vec2(.5f, .25f)));
            Assert.That(stage.Shapes.Falling.Offset, Is.EqualTo(new Vec2(.25f, 0)));
        }

        internal static void CheckLayout(W36StageFixture stage)
        {
            Assert.That(stage.Layout.Spawns[SpawnIds.Pot], Is.EqualTo(new Vec2(5, 3)));
            Assert.That(stage.Layout.Spawns[SpawnIds.Fire], Is.EqualTo(new Vec2(7, 3)));
            Assert.That(stage.Layout.MovableArea, Is.EqualTo(new[]
            {
                new Vec2(.5f, .5f), new Vec2(11.5f, .5f), new Vec2(11.5f, 5.5f), new Vec2(.5f, 5.5f)
            }));
            Assert.That(stage.Layout.Ports, Is.EqualTo(new[]
            {
                new Vec2(0, 5), new Vec2(0, 3), new Vec2(0, 1),
                new Vec2(12, 5), new Vec2(12, 3), new Vec2(12, 1)
            }));
        }

        [Test, Description("W36-01")]
        public void ReloadPreservesEditedSceneAndPortShapes()
        {
            var edited = W36StageFixture.Reload(layout =>
            {
                using var data = new SerializedObject(layout);
                var pot = (HitShapeAuthoring)data.FindProperty("pot").objectReferenceValue;
                var fire = (HitShapeAuthoring)data.FindProperty("fire").objectReferenceValue;
                pot.Shape = new HitShapeData { type = HitShapeType.Circle, radius = .625f,
                    size = new Vector2(3, 2), offset = new Vector2(-.125f, .25f) };
                fire.Shape = new HitShapeData { type = HitShapeType.Box, radius = .25f,
                    size = new Vector2(.75f, 1.25f), offset = new Vector2(.25f, -.125f) };
                layout.PortShape = new HitShapeData { type = HitShapeType.Circle, radius = .375f,
                    size = new Vector2(2, 2), offset = new Vector2(.125f, -.25f) };
            });
            Assert.That(edited.Shapes.Pot.Radius, Is.EqualTo(.625f));
            Assert.That(edited.Shapes.Pot.Offset, Is.EqualTo(new Vec2(-.125f, .25f)));
            Assert.That(edited.Shapes.Fire.Size, Is.EqualTo(new Vec2(.75f, 1.25f)));
            Assert.That(edited.Shapes.Fire.Offset, Is.EqualTo(new Vec2(.25f, -.125f)));
            Assert.That(edited.Shapes.Port.Radius, Is.EqualTo(.375f));
            Assert.That(edited.Shapes.Port.Offset, Is.EqualTo(new Vec2(.125f, -.25f)));
        }

        [TestCase(false, false), TestCase(false, true)]
        [TestCase(true, false), TestCase(true, true)]
        [Description("W36-01")]
        public void AdditiveReloadPreservesSavedScene(bool dirty, bool fail)
        {
            // 外側で保存・再読込した Scene を開いたまま、内側の検証だけを終了させる。
            W36StageFixture.Reload(afterReload: original =>
            {
                if (SceneManager.GetActiveScene() != original)
                    Assert.That(SceneManager.SetActiveScene(original), Is.True);
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(original));
                string path = original.path;
                Assert.That(path, Is.Not.Empty);
                if (dirty)
                {
                    new GameObject("未保存のルート");
                    EditorSceneManager.MarkSceneDirty(original);
                }
                Assert.That(original.isDirty, Is.EqualTo(dirty));
                var roots = original.GetRootGameObjects();
                int count = SceneManager.sceneCount;
                void Edit(StageLayout layout)
                {
                    Assert.That(layout.gameObject.scene, Is.Not.EqualTo(original));
                    Assert.That(SceneManager.sceneCount, Is.EqualTo(count + 1));
                    if (fail) throw new InvalidOperationException("保存前に中断");
                }

                if (fail)
                {
                    var error = Assert.Throws<InvalidOperationException>(() => W36StageFixture.Reload(Edit));
                    Assert.That(error.Message, Is.EqualTo("保存前に中断"));
                }
                else W36StageFixture.Reload(Edit);

                Assert.That(SceneManager.sceneCount, Is.EqualTo(count));
                Assert.That(original.IsValid() && original.isLoaded, Is.True);
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(original));
                Assert.That(original.path, Is.EqualTo(path));
                Assert.That(original.GetRootGameObjects(), Is.EqualTo(roots));
                Assert.That(original.isDirty, Is.EqualTo(dirty));
            });
        }

        [TestCase("missing", "bugPrefab")]
        [TestCase("sceneAsPrefab", "Prefab アセット")]
        [TestCase("prefabAsScene", "Scene")]
        [TestCase("radius", "半径")]
        [TestCase("width", "幅")]
        [TestCase("spawn", "初期位置")]
        [TestCase("count", "6か所")]
        [TestCase("duplicate", "重複")]
        [TestCase("sides", "左右")]
        [TestCase("rows", "奥・中央・手前")]
        [Description("W36-01")]
        public void RejectsInvalidSavedData(string fault, string reason)
        {
            var error = Assert.Throws<InvalidOperationException>(() => W36StageFixture.Reload(layout =>
            {
                using var data = new SerializedObject(layout);
                var bug = data.FindProperty("bugPrefab");
                var pot = data.FindProperty("pot");
                switch (fault)
                {
                    case "missing": bug.objectReferenceValue = null; break;
                    case "sceneAsPrefab": bug.objectReferenceValue = pot.objectReferenceValue; break;
                    case "prefabAsScene": pot.objectReferenceValue = bug.objectReferenceValue; break;
                    case "radius": layout.PortShape = new HitShapeData { type = HitShapeType.Circle }; break;
                    case "width":
                        var fire = (HitShapeAuthoring)data.FindProperty("fire").objectReferenceValue;
                        fire.Shape = new HitShapeData { type = HitShapeType.Box, size = Vector2.up };
                        break;
                    case "spawn": layout.PotSpawn = Vector2.zero; break;
                    case "count": data.FindProperty("ports").arraySize = 5; break;
                    case "duplicate": layout.SetPort(0, layout.Ports[1]); break;
                    case "sides": layout.SetPort(0, new Vector2(12, 5.5f)); break;
                    case "rows": layout.SetPort(4, new Vector2(12, .75f)); break;
                    default: Assert.Fail(fault); break;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
            }));
            Assert.That(error.Message, Does.Contain(reason));
        }

        static IEnumerable<TestCaseData> PortCases() => MakePortCases("W36-02");

        internal static IEnumerable<TestCaseData> MakePortCases(string prefix)
        {
            string[] names = { "左奥", "左中央", "左手前", "右奥", "右中央", "右手前" };
            foreach (var (seed, pickup, delivery) in new[] { (69, 0, 5), (41, 1, 3), (1, 2, 4) })
            foreach (int port in new[] { pickup, delivery })
            {
                TestCaseData Case(string label, int actual, float gap, bool interact, bool succeeds) =>
                    new TestCaseData(seed, pickup, delivery, actual, gap, interact, succeeds)
                        .SetName($"{prefix}_{names[port]}_{label}");
                yield return Case("外側", port, .01f, true, false);
                yield return Case("境界", port, 0, true, true);
                yield return Case("重なり", port, -.01f, true, true);
                yield return Case("操作なし", port, 0, false, false);
                int first = port < 3 ? 0 : 3;
                for (int i = first; i < first + 3; i++)
                    if (i != port) yield return Case($"指定外_{names[i]}", i, 0, true, false);
            }
        }

        [TestCaseSource(nameof(PortCases)), Description("W36-02")]
        public void OnlyTheRequestedPortAcceptsAnInteraction(int seed, int pickup, int delivery, int actual,
            float gap, bool interact, bool succeeds) =>
            CheckPort(stage, seed, pickup, delivery, actual, gap, interact, succeeds);

        internal static void CheckPort(W36StageFixture stage, int seed, int pickup, int delivery, int actual,
            float gap, bool interact, bool succeeds)
        {
            var trial = new W36Trial(stage, seed);
            Assert.That(trial.State.Order.PickupPortIndex, Is.EqualTo(pickup), trial.Context);
            Assert.That(trial.State.Order.DeliveryPortIndex, Is.EqualTo(delivery), trial.Context);
            bool delivering = actual >= 3;
            if (delivering)
            {
                trial.Pickup();
                CookForDelivery(stage, trial);
            }
            else
            {
                for (long i = 0; i < stage.Rules.Difficulty.ArrivalTicks; i++) trial.Step();
                Assert.That(trial.State.Order.Arrived, Is.True, trial.Context);
            }

            var target = stage.AtPort(actual, gap);
            trial.MoveTo(target);
            var before = trial.State;
            string context = $"{trial.Context}, 操作口={actual}, 目標={W36Trial.Point(target)}, " +
                $"半径={stage.Shapes.Pot.Radius}+{stage.Shapes.Port.Radius}";
            bool Touches(int index) => HitShape.Overlaps(stage.Shapes.Pot, before.Pot.Position,
                stage.Shapes.Port, stage.Layout.Ports[index]);
            Assert.That(Touches(actual), Is.EqualTo(gap <= 0), context);
            int specified = delivering ? delivery : pickup;
            Assert.That(Touches(specified), Is.EqualTo(gap <= 0 && actual == specified), context);
            Assert.That(before.Pot.HasOrder, Is.EqualTo(delivering), context);
            if (delivering)
            {
                float penalty = (float)stage.Rules.BugPenalty * before.Order.Bugs;
                Assert.That(before.Order.Progress, Is.GreaterThan(penalty), context);
            }

            var result = trial.Step(interact: interact);
            var events = result.Events;
            context += $", 事象={string.Join(", ", events.Select(e => e.GetType().Name))}";
            var after = result.State;
            Assert.That(events.OfType<DishFailed>(), Is.Empty, context);
            Assert.That(events.OfType<DishPickedUp>().Select(e => e.PickupPortIndex),
                Is.EqualTo(succeeds && !delivering ? new[] { pickup } : Array.Empty<int>()), context);
            Assert.That(events.OfType<DeliverySucceeded>().Count(), Is.EqualTo(succeeds && delivering ? 1 : 0), context);
            Assert.That(after.Pot.HasOrder, Is.EqualTo(succeeds ? !delivering : delivering), context);
            Assert.That(after.Statistics.FailureCount, Is.EqualTo(before.Statistics.FailureCount), context);
            if (!delivering) Assert.That(after.Order.Progress, Is.Zero, context);
            int score = succeeds && delivering ? events.OfType<DeliverySucceeded>().Single().Score : 0;
            if (succeeds && delivering) Assert.That(score, Is.Positive, context);
            Assert.That(after.Statistics.Score, Is.EqualTo(before.Statistics.Score + score), context);
            Assert.That(after.Statistics.SuccessCount,
                Is.EqualTo(before.Statistics.SuccessCount + (succeeds && delivering ? 1 : 0)), context);
        }

        static void CookForDelivery(W36StageFixture stage, W36Trial trial)
        {
            trial.MoveTo(trial.State.Pot.Position, fire: true);
            var order = trial.State.Order;
            float middle = (order.MinTemperature + order.MaxTemperature) / 2;
            float power = (middle - stage.Rules.AmbientTemperature) /
                (stage.Rules.MaximumTemperature - stage.Rules.AmbientTemperature);
            for (int i = 0; i < GameRules.TicksPerSecond && trial.State.Order.Progress < .1f; i++)
                trial.Step(power: power);
            Assert.That(trial.State.Order.Progress, Is.GreaterThanOrEqualTo(.1f), trial.Context);
            trial.Step(power: 0);
        }

        [Test, Description("W36-02")]
        public void CannotPickUpBeforeArrivalOrDeliverWithoutADish()
        {
            // 通常の初期位置からは到着までに届かないため、この対照だけは接点から開始する。
            var contact = stage.AtPort(1);
            var early = W36StageFixture.Reload(layout => layout.PotSpawn = new Vector2(contact.X, contact.Z));
            var trial = new W36Trial(early, 41);
            Assert.That(trial.State.Order.PickupPortIndex, Is.EqualTo(1), trial.Context);
            Assert.That(HitShape.Overlaps(early.Shapes.Pot, trial.State.Pot.Position,
                early.Shapes.Port, early.Layout.Ports[1]), Is.True, trial.Context);
            var result = trial.Step(interact: true);
            Assert.That(result.State.Order.Arrived, Is.False, trial.Context);
            Assert.That(result.Events.OfType<DishPickedUp>(), Is.Empty, trial.Context);
            Assert.That(result.State.Pot.HasOrder, Is.False, trial.Context);

            trial.MoveTo(early.AtPort(trial.State.Order.DeliveryPortIndex));
            result = trial.Step(interact: true);
            Assert.That(result.State.Order.Arrived, Is.True, trial.Context);
            Assert.That(result.Events, Is.Empty, trial.Context);
            Assert.That(result.State.Pot.HasOrder, Is.False, trial.Context);
            Assert.That(result.State.Statistics.Score, Is.Zero, trial.Context);
        }

        internal static IEnumerable<TestCaseData> EdgeCases()
        {
            foreach (bool corner in new[] { true, false })
            for (int i = 0; i < 4; i++)
                yield return new TestCaseData(i, corner);
        }

        [TestCaseSource(nameof(EdgeCases)), Description("W36-02")]
        public void PotAndFireCanLeaveTheSameCornerOrEdge(int index, bool corner) => CheckEdge(stage, index, corner);

        internal static void CheckEdge(W36StageFixture stage, int index, bool corner)
        {
            var trial = new W36Trial(stage, 1);
            var area = stage.Layout.MovableArea;
            var a = area[index];
            var b = area[(index + 1) % area.Count];
            var target = corner ? a : new Vec2((a.X + b.X) / 2, (a.Z + b.Z) / 2);
            var tangent = new Vector2F(Math.Sign(b.X - a.X), Math.Sign(b.Z - a.Z));
            var outward = new Vector2F(tangent.Y - (corner ? tangent.X : 0), -tangent.X - (corner ? tangent.Y : 0));
            var inside = new Vec2(target.X - .25f * outward.X, target.Z - .25f * outward.Y);
            trial.MoveTo(inside);
            trial.MoveTo(inside, fire: true);

            void Both(Vector2F direction) => trial.Step(direction, direction);
            void AtTarget()
            {
                Assert.That(trial.State.Pot.Position, Is.EqualTo(target), trial.Context);
                Assert.That(trial.State.Fire.Position, Is.EqualTo(target), trial.Context);
            }
            // 斜めに進むと一方の辺に先に当たるため、角へは軸ごとに寄せる。
            int steps = (int)Math.Ceiling(.25 / Math.Min(stage.Rules.PotSpeedPerTick, stage.Rules.FireSpeedPerTick));
            for (int i = 0; i < steps; i++) Both(new Vector2F(outward.X, 0));
            for (int i = 0; i < steps; i++) Both(new Vector2F(0, outward.Y));
            AtTarget();
            Both(outward);
            AtTarget();
            Both(tangent);
            var along = trial.State;
            Both(new Vector2F(-tangent.Y, tangent.X));
            void CheckReturn(Vec2 edge, Vec2 interior)
            {
                Assert.That((edge.X - target.X) * tangent.X + (edge.Z - target.Z) * tangent.Y, Is.Positive, trial.Context);
                Assert.That((edge.Z - a.Z) * tangent.X - (edge.X - a.X) * tangent.Y, Is.Zero, trial.Context);
                Assert.That((interior.Z - edge.Z) * tangent.X - (interior.X - edge.X) * tangent.Y, Is.Positive, trial.Context);
            }
            CheckReturn(along.Pot.Position, trial.State.Pot.Position);
            CheckReturn(along.Fire.Position, trial.State.Fire.Position);
        }
    }
}
