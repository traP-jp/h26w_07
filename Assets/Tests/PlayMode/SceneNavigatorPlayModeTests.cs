using System.Collections;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Infrastructure;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class SceneNavigatorPlayModeTests
    {
        [UnityTest]
        public IEnumerator W28_03_NavigatorCompletesOnlyWhenTheDestinationIsUsable()
        {
            yield return SceneManager.LoadSceneAsync("Start", LoadSceneMode.Single);
            yield return null;
            var root = Object.FindFirstObjectByType<RootLifetimeScope>();
            var navigator = root.Container.Resolve<ISceneNavigator>();
            Assert.That(navigator, Is.TypeOf<SceneNavigator>());
            yield return UniTask.ToCoroutine(async () =>
            {
                Assert.That(await navigator.GoToGameAsync(default), Is.EqualTo(SceneTransitionResult.Success));
                AssertReady("Game");
                await UniTask.NextFrame();
                Assert.That(await navigator.GoToResultAsync(default), Is.EqualTo(SceneTransitionResult.Success));
                AssertReady("Result");
                await UniTask.NextFrame();
                Assert.That(await navigator.GoToStartAsync(default), Is.EqualTo(SceneTransitionResult.Success));
                AssertReady("Start");
            });
            Assert.That(root.Container.Resolve<ISceneNavigator>(), Is.SameAs(navigator));
        }

        static void AssertReady(string expected)
        {
            var scene = SceneManager.GetActiveScene();
            Assert.That(scene.name, Is.EqualTo(expected));
            Assert.That(scene.isLoaded, Is.True);
            Assert.That(scene.GetRootGameObjects(), Is.Not.Empty);
        }
    }
}
