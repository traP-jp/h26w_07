using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using Hackathon26Win07.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.EditMode
{
    // W45：本番の Game.unity と虫・落下物のプレハブに、保存された内容を確かめる。組み立てと操作は PlayMode の GameSceneTests。
    // 配置の数値は W36（#76）で調整するので、ここでは固定しない。
    public sealed class GameSceneLayoutTests
    {
        const string ScenePath = "Assets/Scenes/Game.unity";
        const string BugPath = "Assets/Prefabs/Game/Bug.prefab";
        const string FallingPath = "Assets/Prefabs/Game/Falling.prefab";

        // シーン所有者が上書きしてよい項目（team-development.md 6.1）。倍率はルートの Canvas が自動で動かす
        static readonly string[] AllowedOverrides =
        {
            "m_Name", "m_LocalPosition", "m_LocalRotation", "m_LocalEulerAnglesHint", "m_LocalScale", "m_Pivot",
            "m_AnchorMin", "m_AnchorMax", "m_AnchoredPosition", "m_SizeDelta"
        };

        Scene _scene;

        [SetUp]
        public void SetUp() => _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        [TearDown]
        public void TearDown() => EditorSceneManager.CloseScene(_scene, true);

        [Test]
        public void W45_01_本番シーンの配置は調理台に収まり左右3口ずつある()
        {
            var stage = Only<StageLayout>();
            Assert.That(stage.GetComponent<GameLifetimeScope>() != null, Is.True,
                "StageLayout は GameLifetimeScope と同じ GameObject に置く");

            var data = ContentData.Read(file =>
                Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            var rules = new GameContent(data, "normal").GetRules();
            var layout = stage.ToRule();
            Assert.That(layout.FindProblems(rules.BoardWidth, rules.BoardDepth), Is.Empty);
            Assert.That(layout.Ports.Select(port => port.X), Is.EqualTo(new[]
            {
                0f, 0f, 0f, rules.BoardWidth, rules.BoardWidth, rules.BoardWidth
            }), "前半が左の受け取り口、後半が右の納品口");
        }

        [Test]
        public void W45_02_鍋と火はシーンに_虫と落下物はプレハブに判定形状を持つ()
        {
            var stage = Only<StageLayout>();
            using var serialized = new SerializedObject(stage);
            HitShapeAuthoring Reference(string name)
            {
                var value = serialized.FindProperty(name).objectReferenceValue as HitShapeAuthoring;
                Assert.That(value != null, Is.True, $"StageLayout の {name} が未設定");
                return value;
            }

            foreach (var (field, objectName) in new[] { ("pot", "Pot"), ("fire", "Fire") })
            {
                var shape = Reference(field);
                Assert.That(shape.gameObject.scene, Is.EqualTo(_scene), field);
                Assert.That(shape.name, Is.EqualTo(objectName));
            }

            var shapes = stage.ToShapeSet();
            foreach (var (field, path, actual) in new[]
            {
                ("bugPrefab", BugPath, shapes.Bug), ("fallingPrefab", FallingPath, shapes.Falling)
            })
            {
                Assert.That(AssetDatabase.GetAssetPath(Reference(field)), Is.EqualTo(path), field);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(prefab.transform.childCount, Is.Zero, path);
                Assert.That(prefab.GetComponents<Component>().Select(c => c.GetType()),
                    Is.EquivalentTo(new[] { typeof(Transform), typeof(HitShapeAuthoring) }), path);
                var expected = prefab.GetComponent<HitShapeAuthoring>().ToShape();
                Assert.That(actual.Type, Is.EqualTo(expected.Type), path);
                Assert.That(actual.Radius, Is.EqualTo(expected.Radius), path);
                Assert.That(actual.Size, Is.EqualTo(expected.Size), path);
                Assert.That(actual.Offset, Is.EqualTo(expected.Offset), path);
            }
            Assert.That(shapes.Bug.Radius, Is.Not.EqualTo(shapes.Falling.Radius), "取り違えを見つけるために形を変える");
        }

        [Test]
        public void W45_03_画面の部品は一つずつでプレハブの値を上書きしない()
        {
            Only<BoardView>();
            Only<FieldAuthoring>();
            Only<LifetimeScope>();
            Assert.That(All<Camera>().Count(c => c.CompareTag("MainCamera")), Is.EqualTo(1));

            foreach (var (view, path) in new (Component, string)[]
            {
                (Only<HudView>(), "Assets/Prefabs/Game/Hud.prefab"),
                (Only<PauseMenuView>(), "Assets/Prefabs/Game/PauseMenu.prefab"),
                (Only<SettingsView>(), "Assets/Prefabs/Resources/SettingsView.prefab")
            })
            {
                var instance = PrefabUtility.GetOutermostPrefabInstanceRoot(view.gameObject);
                Assert.That(instance != null, Is.True, $"{path} のインスタンスを置く");
                Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance), Is.EqualTo(path));
                var changed = PrefabUtility.GetPropertyModifications(instance).Select(m => m.propertyPath)
                    .Where(p => !AllowedOverrides.Any(allowed => p.StartsWith(allowed, System.StringComparison.Ordinal)));
                Assert.That(changed, Is.Empty, path);
                Assert.That(PrefabUtility.GetAddedComponents(instance), Is.Empty, path);
                Assert.That(PrefabUtility.GetRemovedComponents(instance), Is.Empty, path);
                Assert.That(PrefabUtility.GetAddedGameObjects(instance), Is.Empty, path);
                Assert.That(PrefabUtility.GetRemovedGameObjects(instance), Is.Empty, path);
            }
        }

        [Test]
        public void W45_04_盤面は全Layerに光が当たり_UIは盤面より手前にある()
        {
            var field = Only<BoardView>().FixedViews.Single();
            Assert.That(field.gameObject, Is.SameAs(Only<FieldAuthoring>().gameObject));
            Assert.That(field.SlotId, Is.EqualTo("field.board"));
            Assert.That(field.transform.position, Is.EqualTo(Vector3.zero));

            // URP 2D は、どのライトの対象でもない Sorting Layer を黒く描く
            var light = All<MonoBehaviour>().Single(c => c != null && c.GetType().Name == "Light2D");
            using var serialized = new SerializedObject(light);
            var layers = serialized.FindProperty("m_ApplyToSortingLayers");
            Assert.That(Enumerable.Range(0, layers.arraySize).Select(i => layers.GetArrayElementAtIndex(i).intValue),
                Is.EquivalentTo(SortingLayer.layers.Select(layer => layer.id)));

            var canvases = new[]
            {
                Only<HudView>().Canvas, Only<PauseMenuView>().Canvas, Only<SettingsView>().GetComponent<Canvas>()
            };
            Assert.That(canvases.Select(c => c.sortingLayerName), Is.All.EqualTo(SortingLayers.UI));
            Assert.That(canvases.Select(c => c.sortingOrder), Is.Ordered.Ascending);
            Assert.That(canvases.Select(c => c.sortingOrder), Is.Unique);

            var yaml = File.ReadAllText(ScenePath);
            foreach (var generated in new[]
            {
                EntityView.VisualName, EntityView.ArtName, EntityView.ContentName, EntityView.ShadowName
            })
                Assert.That(yaml, Does.Not.Contain(generated), "実行時に作る子をシーンに保存しない");
        }

        T Only<T>() where T : Component
        {
            var found = All<T>();
            Assert.That(found, Has.Count.EqualTo(1), $"{ScenePath} には {typeof(T).Name} を1つだけ置く");
            return found[0];
        }

        List<T> All<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<T>(true)).ToList();
    }
}
