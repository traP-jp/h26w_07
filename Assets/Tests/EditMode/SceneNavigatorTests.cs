using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Infrastructure;
using NUnit.Framework;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class SceneNavigatorTests
    {
        sealed class Loader : ISceneLoader
        {
            public readonly List<string> Scenes = new List<string>();
            public Func<UniTask<bool>> Load = () => UniTask.FromResult(true);

            public UniTask<bool> LoadAsync(string sceneName)
            {
                Scenes.Add(sceneName);
                return Load();
            }
        }

        [Test(Description = "W28-01")]
        public async Task EachRequestLoadsItsOwnSceneExactlyOnce()
        {
            var loader = new Loader();
            ISceneNavigator navigator = new SceneNavigator(loader);
            Assert.That(await navigator.GoToStartAsync(default), Is.EqualTo(SceneTransitionResult.Success));
            Assert.That(await navigator.GoToGameAsync(default), Is.EqualTo(SceneTransitionResult.Success));
            Assert.That(await navigator.GoToResultAsync(default), Is.EqualTo(SceneTransitionResult.Success));
            Assert.That(loader.Scenes, Is.EqualTo(new[] { "Start", "Game", "Result" }));
        }

        [Test(Description = "W28-02")]
        public async Task CanceledBeforeStartDoesNotLoadOrBlockTheNextRequest()
        {
            var loader = new Loader();
            var navigator = new SceneNavigator(loader);
            Assert.That(await navigator.GoToGameAsync(new CancellationToken(true)),
                Is.EqualTo(SceneTransitionResult.Canceled));
            Assert.That(loader.Scenes, Is.Empty);
            Assert.That(await navigator.GoToStartAsync(default), Is.EqualTo(SceneTransitionResult.Success));
            Assert.That(loader.Scenes, Is.EqualTo(new[] { "Start" }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task W28_02_RecoversAfterFailure(bool throws)
        {
            var loader = new Loader
            {
                Load = () => throws ? UniTask.FromException<bool>(new InvalidOperationException()) :
                    UniTask.FromResult(false)
            };
            var navigator = new SceneNavigator(loader);
            Assert.That(await navigator.GoToResultAsync(default), Is.EqualTo(SceneTransitionResult.Failed));
            loader.Load = () => UniTask.FromResult(true);
            Assert.That(await navigator.GoToResultAsync(default), Is.EqualTo(SceneTransitionResult.Success));
            Assert.That(loader.Scenes, Is.EqualTo(new[] { "Result", "Result" }));
        }

        [Test(Description = "W28-02")]
        public async Task LoaderCancellationAllowsAnotherRequest()
        {
            var loader = new Loader { Load = () => UniTask.FromCanceled<bool>(new CancellationToken(true)) };
            var navigator = new SceneNavigator(loader);
            Assert.That(await navigator.GoToGameAsync(default), Is.EqualTo(SceneTransitionResult.Canceled));
            loader.Load = () => UniTask.FromResult(true);
            Assert.That(await navigator.GoToStartAsync(default), Is.EqualTo(SceneTransitionResult.Success));
        }

        [Test(Description = "W28-02")]
        public async Task WhileLoadingRejectsAnotherRequestAndWaitsForTheActualDestination()
        {
            var pending = new UniTaskCompletionSource<bool>();
            var loader = new Loader { Load = () => pending.Task };
            var navigator = new SceneNavigator(loader);
            using var lifetime = new CancellationTokenSource();
            var first = navigator.GoToGameAsync(lifetime.Token);
            lifetime.Cancel(); // Single ロードで元のシーンが破棄される。
            Assert.That(await navigator.GoToStartAsync(default), Is.EqualTo(SceneTransitionResult.Failed));
            Assert.That(loader.Scenes, Is.EqualTo(new[] { "Game" }));
            pending.TrySetResult(true);
            Assert.That(await first, Is.EqualTo(SceneTransitionResult.Success));
            loader.Load = () => UniTask.FromResult(true);
            Assert.That(await navigator.GoToStartAsync(default), Is.EqualTo(SceneTransitionResult.Success));
        }
    }
}
