using System.Collections.Generic;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.EditMode
{
    // Root と各シーンの LifetimeScope を、実際の登録内容のまま組み立てて解決する（team-development.md 10.6）。
    // VContainer の登録漏れ・循環依存は、ここで組み立てに失敗して見つかる。
    // 各 Package が登録を足すと、このテストもそのまま本物の検査になる。
    public sealed class LifetimeScopeBuildTests
    {
        const string RootPrefabPath = "Assets/Prefabs/RootLifetimeScope.prefab";

        readonly List<GameObject> _createdObjects = new List<GameObject>();
        readonly List<Scene> _openedScenes = new List<Scene>();

        [TearDown]
        public void TearDown()
        {
            // 子から先に破棄する（子のコンテナは親のコンテナに依存する）
            foreach (var scene in _openedScenes)
            {
                foreach (var scope in FindScopes(scene))
                {
                    scope.DisposeCore();
                }
                EditorSceneManager.CloseScene(scene, true);
            }
            foreach (var go in _createdObjects)
            {
                foreach (var scope in go.GetComponentsInChildren<LifetimeScope>(true))
                {
                    scope.DisposeCore();
                }
                Object.DestroyImmediate(go);
            }
            _openedScenes.Clear();
            _createdObjects.Clear();
        }

        [Test]
        public void RootLifetimeScopeBuilds()
        {
            var root = BuildRoot();

            Assert.That(root.Container, Is.Not.Null);
        }

        [Test]
        public void StageAndSimulationUseTheSameBoardDimensions()
        {
            var root = BuildRoot().Container;
            var rules = root.Resolve<IGameRulesProvider>().GetRules();
            var stage = root.Resolve<PresentationCatalog>().Stage;

            Assert.That(stage.BoardWidth, Is.EqualTo(rules.BoardWidth));
            Assert.That(stage.BoardDepth, Is.EqualTo(rules.BoardDepth));
        }

        [Test]
        public void RootProvidesDummySizesFromTheGraphicsOrder()
        {
            var slots = BuildRoot().Container.Resolve<PresentationCatalog>().Slots;
            Assert.That(slots.Count, Is.EqualTo(57));
            Assert.That(slots["kitchen.pot"].DummyWidthPx, Is.EqualTo(650));
            Assert.That(slots["kitchen.pot"].DummyHeightPx, Is.EqualTo(260));
            Assert.That(slots["dish.fried_rice.cooking"].DummyWidthPx, Is.EqualTo(slots["kitchen.pot"].DummyWidthPx));
            Assert.That(slots["dish.fried_rice.ingredients"].DummyWidthPx, Is.EqualTo(140));
            Assert.That(slots["ui.thermometer"].DummyHeightPx, Is.EqualTo(790));
        }

        [Test]
        public void RootRejectsLateAndDuplicateResultsAndKeepsAcceptedResultWhenLoadFails()
        {
            var root = BuildRoot().Container;
            var registry = root.Resolve<IGameSessionRegistry>();
            var sink = root.Resolve<IGameResultSink>();
            var query = root.Resolve<IResultQuery>();
            var score = root.Resolve<IHighScoreReader>();
            Assert.That(sink, Is.SameAs(query));

            // 確定値は必ず Core の Finished 遷移から得る。EditMode では実ロードできない。
            var shape = HitShape.Circle(0.5f);
            var simulation = new GameSimulation(new GameRules(1, "none", 16, 6),
                new HitShapeSet(shape, shape, shape, shape, shape),
                new LayoutRule(new[] { new Vec2(0, 0), new Vec2(16, 0), new Vec2(16, 6), new Vec2(0, 6) },
                    new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(6, 3), [SpawnIds.Fire] = new Vec2(10, 3) },
                    new[] { new Vec2(0, 3), new Vec2(16, 3) }), seed: 1);
            var result = simulation.Step(new InputFrame(new PotInput(default, true), default)).Result;
            var a = System.Guid.NewGuid();
            var b = System.Guid.NewGuid();
            registry.Begin(a);
            registry.End(a);
            registry.Begin(b);
            sink.Submit(new GameOutcome(a, result));
            Assert.That(query.TryGetLatest(out _), Is.False);
            Assert.That(score.Get(), Is.Zero);

            var accepted = new GameOutcome(b, result);
            sink.Submit(accepted);
            Assert.That(query.TryGetLatest(out var snapshot), Is.True);
            Assert.That(snapshot.Result, Is.SameAs(result));
            Assert.That(score.Get(), Is.EqualTo(result.Statistics.Score));
            root.Resolve<IHighScoreResetter>().Reset();
            sink.Submit(accepted);
            registry.End(b);
            Assert.That(query.TryGetLatest(out var retained), Is.True);
            Assert.That(retained, Is.SameAs(snapshot));
            Assert.That(score.Get(), Is.Zero);
            registry.Begin(System.Guid.NewGuid());
            Assert.That(query.TryGetLatest(out _), Is.False);
        }

        [TestCase("Assets/Scenes/Start.unity", typeof(StartLifetimeScope))]
        [TestCase("Assets/Scenes/Game.unity", typeof(GameLifetimeScope))]
        [TestCase("Assets/Scenes/Result.unity", typeof(ResultLifetimeScope))]
        public void SceneLifetimeScopeBuildsUnderRoot(string scenePath, System.Type scopeType)
        {
            var root = BuildRoot();
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            _openedScenes.Add(scene);

            var scopes = FindScopes(scene);
            Assert.That(scopes, Has.Count.EqualTo(1), $"{scenePath} には LifetimeScope を1つだけ置く");
            Assert.That(scopes[0], Is.InstanceOf(scopeType));

            // 実行時は VContainerSettings が Root を親にする。Edit モードではそれが動かないので、親を直接渡す
            scopes[0].parentReference.Object = root;
            scopes[0].Build();

            Assert.That(scopes[0].Container, Is.Not.Null);
        }

        RootLifetimeScope BuildRoot()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RootPrefabPath);
            Assert.That(prefab, Is.Not.Null, $"{RootPrefabPath} が見つからない");

            // Edit モードでは Awake が呼ばれないので、自動では組み立てられない
            var instance = Object.Instantiate(prefab);
            _createdObjects.Add(instance);
            var root = instance.GetComponent<RootLifetimeScope>();
            Assert.That(root, Is.Not.Null, $"{RootPrefabPath} に RootLifetimeScope がない");

            root.Build();
            return root;
        }

        static List<LifetimeScope> FindScopes(Scene scene)
        {
            var scopes = new List<LifetimeScope>();
            foreach (var go in scene.GetRootGameObjects())
            {
                scopes.AddRange(go.GetComponentsInChildren<LifetimeScope>(true));
            }
            return scopes;
        }
    }
}
