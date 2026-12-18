using System;
using System.Text.RegularExpressions;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Grip = Hackathon26Win07.EditorTools.HitShapeAuthoringEditor.Grip;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class HitShapeEditorTests
    {
        Scene scene;
        string folder;

        [SetUp]
        public void SetUp()
        {
            var id = AssetDatabase.CreateFolder("Assets/Tests/EditMode", "W40_" + Guid.NewGuid().ToString("N"));
            folder = AssetDatabase.GUIDToAssetPath(id);
            Assert.That(folder, Does.StartWith("Assets/Tests/EditMode/W40_"));
            // Test Runner が用意する空の無題シーンでは Additive で新規作成できない。
            var active = SceneManager.GetActiveScene();
            bool empty = SceneManager.sceneCount == 1 && active.path == "" && !active.isDirty;
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                empty ? NewSceneMode.Single : NewSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (scene.IsValid() && scene.isLoaded)
            {
                if (SceneManager.sceneCount == 1)
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                else
                    EditorSceneManager.CloseScene(scene, true);
            }
            if (folder != null && folder.StartsWith("Assets/Tests/EditMode/W40_", StringComparison.Ordinal))
                AssetDatabase.DeleteAsset(folder);
        }

        HitShapeAuthoring Place(string name, HitShapeType type)
        {
            var instance = new GameObject(name);
            SceneManager.MoveGameObjectToScene(instance, scene);
            var authoring = instance.AddComponent<HitShapeAuthoring>();
            authoring.Shape = new HitShapeData { type = type, radius = 0.5f, size = new Vector2(1, 2) };
            return authoring;
        }

        [Test, Description("W40-01")]
        public void ReloadsTwoSceneShapesAndTwoPrefabsWithoutUsingImageScale()
        {
            var pot = Place("pot", HitShapeType.Circle);
            var fire = Place("fire", HitShapeType.Box);
            var bug = Place("bug", HitShapeType.Ellipse);
            var falling = Place("falling", HitShapeType.Box);
            HitShapeAuthoringEditor.Move(pot, Grip.Center, new Vector2(-0.124f, 0.228f));
            HitShapeAuthoringEditor.Move(pot, Grip.Width, new Vector2(0.63f, 0.23f));
            HitShapeAuthoringEditor.Move(fire, Grip.Width, new Vector2(0.75f, 3));
            HitShapeAuthoringEditor.Move(bug, Grip.Depth, new Vector2(5, 0.355f));
            HitShapeAuthoringEditor.Move(falling, Grip.Center, new Vector2(0.25f, -1));
            var image = new GameObject("image", typeof(SpriteRenderer));
            SceneManager.MoveGameObjectToScene(image, scene);
            image.transform.SetParent(pot.transform);
            image.transform.localScale = new Vector3(7, 9, 1);
            pot.transform.localScale = new Vector3(3, 4, 1);
            pot.transform.position = new Vector3(6, 2, 0);

            string bugPath = $"{folder}/bug.prefab";
            string fallingPath = $"{folder}/falling.prefab";
            Assert.That(PrefabUtility.SaveAsPrefabAsset(bug.gameObject, bugPath), Is.Not.Null);
            Assert.That(PrefabUtility.SaveAsPrefabAsset(falling.gameObject, fallingPath), Is.Not.Null);
            Object.DestroyImmediate(bug.gameObject);
            Object.DestroyImmediate(falling.gameObject);

            string scenePath = $"{folder}/shapes.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, scenePath), Is.True);
            if (SceneManager.sceneCount == 1)
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            else
            {
                EditorSceneManager.CloseScene(scene, true);
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            }
            var roots = scene.GetRootGameObjects();
            HitShape ReadScene(string name) =>
                Array.Find(roots, root => root.name == name).GetComponent<HitShapeAuthoring>().ToShape();
            HitShape ReadPrefab(string path) =>
                AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<HitShapeAuthoring>().ToShape();
            var set = new HitShapeSet(ReadScene("pot"), ReadScene("fire"), ReadPrefab(bugPath),
                ReadPrefab(fallingPath), HitShape.Circle(0.25f));
            Assert.That(set.Pot.Radius, Is.EqualTo(0.75f));
            Assert.That(set.Pot.Offset, Is.EqualTo(new Vec2(-0.12f, 0.23f)));
            Assert.That(set.Fire.Size, Is.EqualTo(new Vec2(1.5f, 2)));
            Assert.That(set.Bug.Type, Is.EqualTo(HitShapeType.Ellipse));
            Assert.That(set.Bug.Size, Is.EqualTo(new Vec2(1, 0.71f)));
            Assert.That(set.Falling.Offset, Is.EqualTo(new Vec2(0.25f, -1)));
        }

        [TestCase("pot", HitShapeType.Circle, false)]
        [TestCase("fire", HitShapeType.Box, false)]
        [TestCase("bug", HitShapeType.Ellipse, true)]
        [TestCase("falling", HitShapeType.Box, true)]
        [Description("W40-03 ハンドル移動の逆投影、判定輪郭と Undo の補助検査")]
        public void ProjectedGripEditsMatchTheOutlineAndUndo(string name, HitShapeType type, bool prefab)
        {
            var item = Place(name, type);
            var projection = new StageProjection(new Vector2(12, 6), new Vector2(-6, -3),
                new Vector2(6, -3), new Vector2(4, 4), new Vector2(-5, 2), new Vector2(6, 3));
            // Scene は配置した足元、Prefab は作画基準を原点にハンドルの移動先を求める。
            var origin = prefab ? new Vector2(6, 3) : new Vector2(3, 2);
            Vector2 foot = prefab ? Vector2.zero : projection.ToWorld(origin);
            item.transform.position = foot;
            var before = item.Shape;
            void Drag(Grip grip, Vector2 target)
            {
                var world = foot + (projection.ToWorld(origin + target) - projection.ToWorld(origin));
                HitShapeAuthoringEditor.Move(item, grip, projection.WorldToLocal(world, foot, prefab));
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            var center = new Vector2(0.25f, -0.12f);
            Drag(Grip.Center, center);
            Drag(Grip.Width, center + Vector2.right * 0.75f);
            if (type != HitShapeType.Circle)
                Drag(Grip.Depth, center + Vector2.up * 0.4f);
            Undo.FlushUndoRecordObjects();
            Undo.CollapseUndoOperations(group);

            var shape = item.ToShape();
            Assert.That(shape.Offset, Is.EqualTo(new Vec2(0.25f, -0.12f)));
            var outline = shape.Outline();
            var bounds = new Bounds(new Vector3(outline[0].X, outline[0].Z, 0), Vector3.zero);
            foreach (var point in outline)
                bounds.Encapsulate(new Vector3(point.X, point.Z, 0));
            Assert.That(bounds.center.x, Is.EqualTo(center.x).Within(1e-5f));
            Assert.That(bounds.center.y, Is.EqualTo(center.y).Within(1e-5f));
            Assert.That(bounds.size.x, Is.EqualTo(1.5f).Within(1e-5f));
            Assert.That(bounds.size.y, Is.EqualTo(type == HitShapeType.Circle ? 1.5f : 0.8f).Within(1e-5f));

            Undo.PerformUndo();
            Assert.That(item.Shape, Is.EqualTo(before));
        }

        [Test, Description("W40-02")]
        public void InspectorReportsNonPositiveSizesAndUndoRestoresTheStoredShape()
        {
            var pot = Place("pot", HitShapeType.Circle);
            var editor = (HitShapeAuthoringEditor)Editor.CreateEditor(pot);
            try
            {
                var serialized = editor.serializedObject;
                var shape = serialized.FindProperty("shape");
                Undo.IncrementCurrentGroup();
                int group = Undo.GetCurrentGroup();
                shape.FindPropertyRelative("radius").floatValue = 0;
                serialized.ApplyModifiedProperties();
                Assert.That(editor.Problem, Does.Contain("半径"));
                Assert.Throws<InvalidOperationException>(() => pot.ToShape());
                shape.FindPropertyRelative("type").enumValueIndex = (int)HitShapeType.Ellipse;
                shape.FindPropertyRelative("size").vector2Value = new Vector2(1, -1);
                serialized.ApplyModifiedProperties();
                Assert.That(editor.Problem, Does.Contain("奥行き"));
                shape.FindPropertyRelative("size").vector2Value = new Vector2(1, 3);
                serialized.ApplyModifiedProperties();
                Assert.That(editor.Problem, Is.Null);
                HitShapeAuthoringEditor.Move(pot, Grip.Center, new Vector2(2, -3));
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
                Assert.That(pot.ToShape().Offset, Is.EqualTo(new Vec2(2, -3)));
                Undo.PerformUndo();
                Assert.That(pot.ToShape().Type, Is.EqualTo(HitShapeType.Circle));
                Assert.That(pot.ToShape().Radius, Is.EqualTo(0.5f));
                Assert.That(pot.ToShape().Offset, Is.EqualTo(default(Vec2)));
                Assert.That(pot.Shape.size, Is.EqualTo(new Vector2(1, 2)));
            }
            finally { Object.DestroyImmediate(editor); }
        }

        [Test, Description("W40-02")]
        public void RecordsPrefabOverridesWithoutChangingTheSource()
        {
            var bug = Place("bug", HitShapeType.Ellipse);
            var prefab = PrefabUtility.SaveAsPrefabAsset(bug.gameObject, $"{folder}/bug.prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var item = instance.GetComponent<HitShapeAuthoring>();
            HitShapeAuthoringEditor.Move(item, Grip.Width, new Vector2(0.625f, 0));
            Undo.FlushUndoRecordObjects();
            Assert.That(PrefabUtility.HasPrefabInstanceAnyOverrides(instance, false), Is.True);
            Assert.That(item.ToShape().Size.X, Is.EqualTo(1.25f));
            Assert.That(prefab.GetComponent<HitShapeAuthoring>().ToShape().Size.X, Is.EqualTo(1f));
        }
    }

    public sealed class HitShapeProjectionTests
    {
        [TestCase(0.5f, 6f)]
        [TestCase(200f, 6f)]
        [TestCase(12f, 0.5f)]
        [TestCase(12f, 200f)]
        [Description("W40-01")]
        public void OutOfRangeSavedBoardKeepsTheLastValidStage(float width, float depth)
        {
            var good = HitShapeStage.ReadStage(SavedBoard(12, 6), SmallAnchorVisuals, null);
            Assert.That(good, Is.Not.Null);
            LogAssert.Expect(LogType.Warning, new Regex("^判定形状の投影に前回の設定を使います。"));
            Assert.That(HitShapeStage.ReadStage(SavedBoard(width, depth), SmallAnchorVisuals, good),
                Is.SameAs(good));
        }

        [TestCase(1, 100)]
        [TestCase(100, 1)]
        [Description("W40-01")]
        public void SavedBoardAcceptsBothLimits(int width, int depth)
        {
            var stage = HitShapeStage.ReadStage(SavedBoard(width, depth), SmallAnchorVisuals, null);
            Assert.That(stage.Board, Is.EqualTo(new Vector2(width, depth)));
        }

        // 0.5 の寸法でも基準点が内側に入り、基準点の検査とは独立して寸法だけを検査できる。
        const string SmallAnchorVisuals = @"{""stage"":{""artAnchor"":[0.25,0.25],""corners"":{
            ""frontLeft"":[-6,-3],""frontRight"":[6,-3],""backRight"":[4,4],""backLeft"":[-5,2]}}}";

        static string SavedBoard(float width, float depth) =>
            FormattableString.Invariant($@"{{""core"":{{""board"":{{""width"":{width},""depth"":{depth}}}}}}}");

        [Test, Description("W40-01")]
        public void ValidSavedCornerReplacesThePreviousProjection()
        {
            var balance = SavedBoard(12, 6);
            var previous = HitShapeStage.ReadStage(balance, SmallAnchorVisuals, null);
            Assert.That(previous.BackRight, Is.EqualTo(new Vector2(4, 4)));

            var updated = HitShapeStage.ReadStage(balance, SmallAnchorVisuals.Replace("[4,4]", "[5,4]"), previous);
            var corner = new Vector2(5, 4);
            Assert.That(updated.BackRight, Is.EqualTo(corner));
            Assert.That((updated.FromWorld(corner) - new Vector2(12, 6)).magnitude, Is.LessThan(1e-5f));
        }

        [TestCase("[4,4]", "[6,-3]")]
        [TestCase("[6,3]", "[7,3,99]")]
        [TestCase("[-6,-3]", "[-7,-3,99]")]
        [TestCase("[6,-3]", "[7,-3,99]")]
        [TestCase("[4,4]", "[5,4,99]")]
        [TestCase("[-5,2]", "[-4,2,99]")]
        [TestCase("[6,3]", "[6]")]
        [TestCase("[6,3]", "null")]
        [Description("W40-01")]
        public void InvalidSavedCoordinatesKeepTheLastValidStage(string original, string invalid)
        {
            const string balance = @"{""core"":{""board"":{""width"":12,""depth"":6}}}";
            const string visuals = @"{""stage"":{""artAnchor"":[6,3],""corners"":{
                ""frontLeft"":[-6,-3],""frontRight"":[6,-3],""backRight"":[4,4],""backLeft"":[-5,2]}}}";
            var good = HitShapeStage.ReadStage(balance, visuals, null);
            Assert.That(good.BackRight, Is.EqualTo(new Vector2(4, 4)));
            Assert.That(good.ArtAnchor, Is.EqualTo(new Vector2(6, 3)));

            LogAssert.Expect(LogType.Warning, new Regex("^判定形状の投影に前回の設定を使います。"));
            var retained = HitShapeStage.ReadStage(balance, visuals.Replace(original, invalid), good);
            Assert.That(retained, Is.SameAs(good));
            Assert.That((retained.FromWorld(new Vector2(4, 4)) - new Vector2(12, 6)).magnitude, Is.LessThan(1e-5f));
        }

        [TestCase("width")]
        [TestCase("anchor")]
        [TestCase("corner")]
        [TestCase("flat")]
        [TestCase("overflow")]
        public void InvalidStageCannotReplaceTheLastUsableProjection(string problem)
        {
            var board = new Vector2(12, 6);
            var anchor = new Vector2(6, 3);
            var stage = new StageProjection(board, new Vector2(-6, -3), new Vector2(6, -3),
                new Vector2(4, 2), new Vector2(-4, 2), anchor);
            var backRight = new Vector2(4, 2);
            switch (problem)
            {
                case "width": board.x = float.PositiveInfinity; break;
                case "anchor": anchor.y = float.NaN; break;
                case "corner": backRight.x = float.NegativeInfinity; break;
                case "flat": backRight.y = -3; break;
                case "overflow": backRight.y = float.MaxValue; break;
            }
            Assert.Throws<ArgumentException>(() => stage = new StageProjection(board, new Vector2(-6, -3),
                new Vector2(6, -3), backRight, new Vector2(-4, 2), anchor));
            Assert.That((stage.FromWorld(Vector2.zero) - new Vector2(6, 3)).magnitude, Is.LessThan(0.00001f));
        }

        [Test, Description("W40-01")]
        public void MapsAllFourCornersOnAnAsymmetricBoard()
        {
            var projection = new StageProjection(new Vector2(12, 6), new Vector2(-6, -3),
                new Vector2(6, -3), new Vector2(4, 4), new Vector2(-5, 2), new Vector2(6, 3));
            const float epsilon = 0.00001f;
            void Check(Vector2 logical, Vector2 world)
            {
                Assert.That((projection.ToWorld(logical) - world).magnitude, Is.LessThan(epsilon));
                Assert.That((projection.FromWorld(world) - logical).magnitude, Is.LessThan(epsilon));
            }
            Check(Vector2.zero, new Vector2(-6, -3));
            Check(new Vector2(12, 0), new Vector2(6, -3));
            Check(new Vector2(12, 6), new Vector2(4, 4));
            Check(new Vector2(0, 6), new Vector2(-5, 2));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Description("W40-01")]
        public void ProjectedOutlineAndHandlesRoundTripAtTheSceneFootOrPrefabAnchor(bool prefab)
        {
            var projection = new StageProjection(new Vector2(12, 6), new Vector2(-6, -3),
                new Vector2(6, -3), new Vector2(4, 2), new Vector2(-4, 2), new Vector2(6, 3));
            const float epsilon = 0.00001f;
            Assert.That(projection.ToWorld(new Vector2(6, 3)).magnitude, Is.LessThan(epsilon));
            var foot = new Vector2(-6, -3);
            var outline = HitShape.Ellipse(new Vec2(2, 1), new Vec2(0.25f, 0)).Outline();
            foreach (var point in outline)
            {
                var local = new Vector2(point.X, point.Z);
                var world = projection.LocalToWorld(local, foot, prefab);
                Assert.That((projection.WorldToLocal(world, foot, prefab) - local).magnitude, Is.LessThan(epsilon));
            }
            var right = projection.LocalToWorld(Vector2.right, foot, prefab);
            Assert.That(right.x, Is.EqualTo(prefab ? -5.2f : -5f).Within(epsilon));
        }
    }
}
