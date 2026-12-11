using System.Collections.Generic;
using Hackathon26Win07.CompositionRoot;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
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
