using System;
using System.IO;
using System.Linq;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Point = Hackathon26Win07.EditorTools.StageLayoutEditor.Point;

namespace Hackathon26Win07.Tests.EditMode
{
    // B05（#22）。StageLayout の配置をハンドルで動かし、逆投影・範囲内への補正・丸め・Undo・シーンの保存と再読込を確かめる（D09 4章）
    [Category("B05")]
    public sealed class StageLayoutEditorTests
    {
        const string FolderPrefix = "Assets/Tests/EditMode/B05_";

        // D09 3章の台形（幅12・奥行き6）
        static readonly StageProjection Trapezoid = new StageProjection(new Vector2(12f, 6f),
            new Vector2(-6f, -3f), new Vector2(6f, -3f), new Vector2(4f, 2f), new Vector2(-4f, 2f), new Vector2(6f, 3f));

        Scene scene;
        string folder;

        [SetUp]
        public void SetUp()
        {
            var id = AssetDatabase.CreateFolder("Assets/Tests/EditMode", "B05_" + Guid.NewGuid().ToString("N"));
            folder = AssetDatabase.GUIDToAssetPath(id);
            Assert.That(folder, Does.StartWith(FolderPrefix));
            // Test Runner が用意する空の無題シーンでは Additive で新規作成できない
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
            if (folder != null && folder.StartsWith(FolderPrefix, StringComparison.Ordinal))
                AssetDatabase.DeleteAsset(folder);
        }

        StageLayout Place()
        {
            var instance = new GameObject("StageLayout");
            SceneManager.MoveGameObjectToScene(instance, scene);
            return instance.AddComponent<StageLayout>();
        }

        [Test]
        public void HandlePositionIsUnprojectedAndRoundedToHundredths()
        {
            var world = Trapezoid.ToWorld(new Vector2(3.456f, 2.347f));
            Assert.That(StageLayoutEditor.TryToLogical(Trapezoid, world, out var logical), Is.True);
            Assert.That(logical.x, Is.EqualTo(3.46f));
            Assert.That(logical.y, Is.EqualTo(2.35f));
        }

        [Test]
        public void HandleOutsideTheBoardIsClampedToTheEdge()
        {
            // 手前右の角より右下は、x が幅を超え、z が 0 未満になる
            Assert.That(StageLayoutEditor.TryToLogical(Trapezoid, new Vector2(8f, -4f), out var logical), Is.True);
            Assert.That(logical, Is.EqualTo(new Vector2(12f, 0f)));
            Assert.That(StageLayoutEditor.TryToLogical(Trapezoid, new Vector2(-9f, 1f), out logical), Is.True);
            Assert.That(logical.x, Is.EqualTo(0f));
        }

        [TestCase(12.006f, 12f)]
        [TestCase(10.2699995f, 10.26f)]
        public void RoundedEdgeStaysInsideFractionalBoard(float width, float expected)
        {
            var board = new Vector2(width, 6.006f);
            var projection = new StageProjection(board, new Vector2(-6, -3), new Vector2(6, -3),
                new Vector2(4, 2), new Vector2(-4, 2), new Vector2(6, 3));
            Assert.That(StageLayoutEditor.TryToLogical(projection, projection.ToWorld(board), out var logical), Is.True);
            Assert.That(logical, Is.EqualTo(new Vector2(expected, 6)));
        }

        [Test]
        public void MovingAPointCanBeUndone()
        {
            var layout = Place();
            Undo.IncrementCurrentGroup();
            StageLayoutEditor.Move(layout, Point.Port, 1, new Vector2(0f, 2.5f));
            Assert.That(layout.Ports[1], Is.EqualTo(new Vector2(0f, 2.5f)));

            Undo.PerformUndo();
            Assert.That(layout.Ports[1], Is.EqualTo(new Vector2(0f, 3f)));
        }

        [Test]
        public void ResizingAPortChangesTheSharedShapeForEveryPort()
        {
            var layout = Place();
            Undo.IncrementCurrentGroup();
            // 受け渡し口 3 の中心から右上へ 0.3・0.4 のところまでつまみを動かす → 半径 0.5
            StageLayoutEditor.ResizePort(layout, StageLayoutEditor.Grip.Width, new Vector2(0.3f, 0.4f));
            Assert.That(layout.PortShape.radius, Is.EqualTo(0.5f));

            layout.PortShape = new HitShapeData { type = HitShapeType.Box, size = new Vector2(1f, 1f) };
            StageLayoutEditor.ResizePort(layout, StageLayoutEditor.Grip.Depth, new Vector2(0f, -0.754f));
            Assert.That(layout.PortShape.size, Is.EqualTo(new Vector2(1f, 1.51f)));
            StageLayoutEditor.ResizePort(layout, StageLayoutEditor.Grip.Width, new Vector2(0.001f, 0f));
            Assert.That(layout.PortShape.size.x, Is.EqualTo(0.01f), "0.01 未満にしない");

            Undo.PerformUndo();
            Assert.That(layout.PortShape.radius, Is.EqualTo(0.25f));
        }

        [Test]
        public void SavedSceneKeepsTheLayoutAndContentFilesDoNotChange()
        {
            var contentDirectory = Path.Combine(Path.GetTempPath(), "B05_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(contentDirectory);
            foreach (var file in ContentFiles.All)
                File.Copy(Path.Combine("Assets/Tests/Editor/Resources/W38", file), Path.Combine(contentDirectory, file));
            var before = ContentFiles.All.ToDictionary(file => file, file => File.ReadAllBytes(Path.Combine(contentDirectory, file)));
            using var store = ContentStore.UseDirectoryForTests(contentDirectory);
            try
            {
                var layout = Place();
                StageLayoutEditor.Move(layout, Point.AreaVertex, 2, new Vector2(11.25f, 5.75f));
                StageLayoutEditor.Move(layout, Point.PotSpawn, 0, new Vector2(4.5f, 2.5f));
                StageLayoutEditor.Move(layout, Point.FireSpawn, 0, new Vector2(7.25f, 3.5f));
                StageLayoutEditor.Move(layout, Point.Port, 4, new Vector2(12f, 2.75f));
                var path = $"{folder}/layout.unity";
                Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);

                // ほかのシーンを開いたまま実行しても閉じないように、W40 のテストと同じ開き方にする
                if (SceneManager.sceneCount == 1)
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                else
                {
                    EditorSceneManager.CloseScene(scene, true);
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                }
                var reloaded = scene.GetRootGameObjects().Select(o => o.GetComponent<StageLayout>()).Single(l => l != null);
                Assert.That(reloaded.MovableArea[2], Is.EqualTo(new Vector2(11.25f, 5.75f)));
                Assert.That(reloaded.PotSpawn, Is.EqualTo(new Vector2(4.5f, 2.5f)));
                Assert.That(reloaded.FireSpawn, Is.EqualTo(new Vector2(7.25f, 3.5f)));
                Assert.That(reloaded.Ports[4], Is.EqualTo(new Vector2(12f, 2.75f)));
                Assert.That(StageLayoutEditor.Problems(reloaded, new Vector2(12f, 6f)), Is.Empty);

                // 配置は JSON を通さない
                Assert.That(ContentStore.AnyDirty, Is.False);
                foreach (var file in ContentFiles.All)
                    Assert.That(File.ReadAllBytes(Path.Combine(contentDirectory, file)), Is.EqualTo(before[file]), file);
            }
            finally
            {
                Directory.Delete(contentDirectory, true);
            }
        }

        [Test]
        public void InspectorProblemsComeFromFindProblemsAndThePortShape()
        {
            var layout = Place();
            Assert.That(StageLayoutEditor.Problems(layout, new Vector2(12f, 6f)), Is.Empty);

            // 奥右の頂点を手前右より手前へ動かすと、反時計回りでなくなる
            StageLayoutEditor.Move(layout, Point.AreaVertex, 2, new Vector2(11.5f, 0f));
            StageLayoutEditor.Move(layout, Point.AreaVertex, 1, new Vector2(11.5f, 5.5f));
            layout.PortShape = new HitShapeData { type = HitShapeType.Circle, radius = 0f };

            var problems = StageLayoutEditor.Problems(layout, new Vector2(12f, 6f));
            Assert.That(problems, Has.Some.Contains("反時計回り"));
            Assert.That(problems, Has.Some.StartsWith("受け渡し口の判定形状"));
        }

        [Test]
        public void ToRuleUsesLogicalValuesAndToShapeSetNeedsEveryReference()
        {
            var layout = Place();
            layout.transform.position = new Vector3(100f, 100f, 0f);
            var rule = layout.ToRule();
            Assert.That(rule.Ports.Count, Is.EqualTo(6));
            Assert.That(rule.Ports[3].X, Is.EqualTo(12f));
            Assert.That(rule.Spawns[SpawnIds.Pot].X, Is.EqualTo(5f));
            Assert.Throws<InvalidOperationException>(() => layout.ToShapeSet());

            HitShapeAuthoring Shape(string name)
            {
                var instance = new GameObject(name);
                SceneManager.MoveGameObjectToScene(instance, scene);
                return instance.AddComponent<HitShapeAuthoring>();
            }
            using var serialized = new SerializedObject(layout);
            serialized.FindProperty("pot").objectReferenceValue = Shape("pot");
            serialized.FindProperty("fire").objectReferenceValue = Shape("fire");
            serialized.FindProperty("bugPrefab").objectReferenceValue = Shape("bug");
            serialized.FindProperty("icePrefab").objectReferenceValue = Shape("ice");
            serialized.FindProperty("oilPrefab").objectReferenceValue = Shape("oil");
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var shapes = layout.ToShapeSet();
            Assert.That(shapes.Port.Radius, Is.EqualTo(0.25f));
            Assert.That(shapes.Pot.Radius, Is.EqualTo(0.5f));
            Object.DestroyImmediate(layout.gameObject);
        }
    }
}
