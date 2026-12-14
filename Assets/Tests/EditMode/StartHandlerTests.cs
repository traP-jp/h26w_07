using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Start;
using NUnit.Framework;
using R3;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class StartHandlerTests
    {
        [Test]
        public void W19_01_ReadsOnDisplayAndSettingsCloseWithoutUpdatingTheRecord()
        {
            var scores = new Scores { Best = 850 };
            using var settings = new SettingsScreen();
            using var scope = BuildStart(scores, settings, new Navigator());
            var handler = scope.Resolve<IStartHandler>();
            var displayed = new List<int>();
            using (handler.HighScore.Subscribe(displayed.Add))
            {
                Assert.That(displayed, Is.EqualTo(new[] { 850 }));
                handler.OpenSettings();
                scores.Best = 0; // 設定側でリセットを完了した状態
                Assert.That(scores.Reads, Is.EqualTo(1));
                settings.Close();
                Assert.That(displayed, Is.EqualTo(new[] { 850, 0 }));
                Assert.That(scores.Reads, Is.EqualTo(2));
            }

            settings.Open();
            settings.Close();
            Assert.That(scores.Reads, Is.EqualTo(2));
            Assert.That(scores.Writes, Is.Zero);
        }

        [Test]
        public async Task W19_02_EachOperationGoesOnlyToItsOwnService()
        {
            var navigator = new Navigator();
            using var settings = new SettingsScreen();
            using var scope = BuildStart(new Scores(), settings, navigator);
            var handler = scope.Resolve<IStartHandler>();
            handler.OpenSettings();
            Assert.That(settings.OpenCalls, Is.EqualTo(1));
            Assert.That(navigator.GameCalls, Is.Zero);
            settings.Close();

            using var lifetime = new CancellationTokenSource();
            var result = await handler.StartGameAsync(lifetime.Token);
            Assert.That(result, Is.EqualTo(SceneTransitionResult.Success));
            Assert.That(navigator.GameCalls, Is.EqualTo(1));
            Assert.That(navigator.LastToken, Is.EqualTo(lifetime.Token));
            Assert.That(settings.OpenCalls, Is.EqualTo(1));
        }

        [TestCase(SceneTransitionResult.Failed)]
        [TestCase(SceneTransitionResult.Canceled)]
        public async Task W19_03_PreservesTheFailureAndAcceptsAnotherStart(SceneTransitionResult first)
        {
            var navigator = new Navigator { Result = first };
            using var settings = new SettingsScreen();
            using var scope = BuildStart(new Scores(), settings, navigator);
            var handler = scope.Resolve<IStartHandler>();
            Assert.That(await handler.StartGameAsync(default), Is.EqualTo(first));
            Assert.That(navigator.GameCalls, Is.EqualTo(1));

            navigator.Result = SceneTransitionResult.Success;
            Assert.That(await handler.StartGameAsync(default), Is.EqualTo(SceneTransitionResult.Success));
            Assert.That(navigator.GameCalls, Is.EqualTo(2));
            Assert.That(settings.OpenCalls, Is.Zero);
        }

        static IObjectResolver BuildStart(IHighScoreReader scores, ISettingsScreen settings, ISceneNavigator navigator)
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance(scores);
            builder.RegisterInstance(settings);
            builder.RegisterInstance(navigator);
            builder.RegisterStart();
            return builder.Build();
        }

        sealed class Scores : IHighScoreReader, IHighScoreWriter
        {
            public int Best;
            public int Reads;
            public int Writes;

            public int Get()
            {
                Reads++;
                return Best;
            }

            public HighScoreUpdate Submit(int score)
            {
                Writes++;
                return new HighScoreUpdate(Best, score, score > Best, false);
            }
        }

        sealed class SettingsScreen : ISettingsScreen, IDisposable
        {
            readonly ReactiveProperty<bool> open = new ReactiveProperty<bool>(false);
            public ReadOnlyReactiveProperty<bool> IsOpen => open;
            public int OpenCalls;

            public void Open()
            {
                OpenCalls++;
                open.Value = true;
            }

            public void Close() => open.Value = false;
            public void Dispose() => open.Dispose();
        }

        sealed class Navigator : ISceneNavigator
        {
            public int GameCalls;
            public CancellationToken LastToken;
            public SceneTransitionResult Result = SceneTransitionResult.Success;

            public UniTask<SceneTransitionResult> GoToGameAsync(CancellationToken ct)
            {
                GameCalls++;
                LastToken = ct;
                return UniTask.FromResult(Result);
            }

            public UniTask<SceneTransitionResult> GoToStartAsync(CancellationToken ct) => throw new InvalidOperationException();
            public UniTask<SceneTransitionResult> GoToResultAsync(CancellationToken ct) => throw new InvalidOperationException();
        }
    }
}
