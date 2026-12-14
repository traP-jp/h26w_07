using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Result;
using NUnit.Framework;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class ResultHandlerTests
    {
        [Test]
        public void W22_01_RecreatingTheScreenReadsEveryFieldWithoutSubmittingScores()
        {
            var stats = new GameStatistics(166, 2, 1, 0.55f, 10800);
            var update = new HighScoreUpdate(200, 200, false, false);
            var source = new ResultSource(stats, update);
            for (int visit = 0; visit < 2; visit++)
            {
                using var scope = BuildResult(source, new Navigator());
                var handler = scope.Resolve<IResultHandler>();
                Assert.That(handler.TryGetLatest(out var display), Is.True);
                Assert.That(display.Statistics.Score, Is.EqualTo(166));
                Assert.That(display.Statistics.SuccessCount, Is.EqualTo(2));
                Assert.That(display.Statistics.FailureCount, Is.EqualTo(1));
                Assert.That(display.AverageQualityText, Is.EqualTo("55%"));
                Assert.That(display.HighScore, Is.SameAs(update));
                Assert.That(display.HighScore.Current, Is.EqualTo(200));
            }
            Assert.That(source.Reads, Is.EqualTo(2));
            Assert.That(source.Writes, Is.Zero);
        }

        [TestCase(0, null, "--%")]
        [TestCase(1, 0f, "0%")]
        public void W22_02_DistinguishesNoOrdersFromFailedOrders(int failures, float? average, string text)
        {
            var stats = new GameStatistics(0, 0, failures, average, 10800);
            var source = new ResultSource(stats, new HighScoreUpdate(200, 200, false, false));
            using var scope = BuildResult(source, new Navigator());
            var handler = scope.Resolve<IResultHandler>();
            Assert.That(handler.TryGetLatest(out var display), Is.True);
            Assert.That(display.Statistics.AverageQuality, Is.EqualTo(average));
            Assert.That(display.AverageQualityText, Is.EqualTo(text));
        }

        [Test]
        public async Task W22_03_NoStaleDisplayWhenTheResultIsMissingAndBackRequestsOnlyStart()
        {
            var source = new ResultSource(new GameStatistics(220, 1, 0, 1f, 10800),
                new HighScoreUpdate(200, 220, true, true));
            var navigator = new Navigator();
            using var scope = BuildResult(source, navigator);
            var handler = scope.Resolve<IResultHandler>();
            Assert.That(handler.TryGetLatest(out var display), Is.True);
            Assert.That(display.HighScore.Current, Is.EqualTo(220));
            Assert.That(display.HighScore.SaveFailed, Is.True);
            Assert.That(display.Statistics.Score, Is.EqualTo(220));
            source.Available = false;
            Assert.That(handler.TryGetLatest(out display), Is.False);
            Assert.That(display, Is.Null);

            using var lifetime = new CancellationTokenSource();
            Assert.That(navigator.StartCalls, Is.Zero);
            Assert.That(await handler.ReturnToStartAsync(lifetime.Token), Is.EqualTo(SceneTransitionResult.Success));
            Assert.That(navigator.LastToken, Is.EqualTo(lifetime.Token));
            Assert.That(navigator.StartCalls, Is.EqualTo(1));
            Assert.That(source.Writes, Is.Zero);
        }

        static IObjectResolver BuildResult(ResultSource source, ISceneNavigator scenes)
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance<IResultQuery>(source);
            builder.RegisterInstance(scenes);
            builder.RegisterResultPresentation();
            return builder.Build();
        }

        sealed class ResultSource : IResultQuery, IHighScoreWriter
        {
            readonly ResultSnapshot latest;
            public bool Available = true;
            public int Reads;
            public int Writes;

            public ResultSource(GameStatistics stats, HighScoreUpdate update)
            {
                // 仮Coreで再現できない固定成績を使う。GameResult の生成は本番では Core 内部に限る。
                var result = (GameResult)Activator.CreateInstance(typeof(GameResult),
                    BindingFlags.NonPublic | BindingFlags.Instance, null, new object[] { stats }, null);
                latest = new ResultSnapshot(result, update);
            }

            public bool TryGetLatest(out ResultSnapshot snapshot)
            {
                Reads++;
                // false のときは出力に前回の値が残っていても表示しない。
                snapshot = latest;
                return Available;
            }

            public HighScoreUpdate Submit(int score)
            {
                Writes++;
                return latest.HighScore;
            }
        }

        sealed class Navigator : ISceneNavigator
        {
            public int StartCalls;
            public CancellationToken LastToken;

            public UniTask<SceneTransitionResult> GoToStartAsync(CancellationToken ct)
            {
                StartCalls++;
                LastToken = ct;
                return UniTask.FromResult(SceneTransitionResult.Success);
            }

            public UniTask<SceneTransitionResult> GoToGameAsync(CancellationToken ct) => throw new InvalidOperationException();
            public UniTask<SceneTransitionResult> GoToResultAsync(CancellationToken ct) => throw new InvalidOperationException();
        }
    }
}
