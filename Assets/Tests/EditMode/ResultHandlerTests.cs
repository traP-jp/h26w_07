using System;
using System.Collections.Generic;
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

        // 立ち絵の表情は得点と、制作データの境目だけで決まる（W58）。
        [TestCase(399, ResultFace.Sad)]
        [TestCase(400, ResultFace.Calm)]
        [TestCase(1199, ResultFace.Calm)]
        [TestCase(1200, ResultFace.Happy)]
        [TestCase(1201, ResultFace.Happy)]
        [Description("W22-01")]
        public void FaceFollowsTheScoreThresholds(int score, ResultFace face)
        {
            Assert.That(FaceOf(score, 0.5f, 1200, 400), Is.EqualTo(face));
        }

        [TestCase(499, ResultFace.Sad)]
        [TestCase(500, ResultFace.Happy)]
        [Description("W22-01")]
        public void EqualThresholdsSkipTheCalmFace(int score, ResultFace face)
        {
            Assert.That(FaceOf(score, 0.5f, 500, 500), Is.EqualTo(face));
        }

        [TestCase(1200, ResultFace.Happy)]
        [TestCase(400, ResultFace.Calm)]
        [TestCase(0, ResultFace.Sad)]
        [Description("W22-02")]
        public void FaceDependsOnlyOnTheScore(int score, ResultFace face)
        {
            Assert.That(FaceOf(score, null, 1200, 400), Is.EqualTo(face));
        }

        static ResultFace FaceOf(int score, float? averageQuality, int happy, int sad)
        {
            // 完了した注文が0件のときだけ平均なし（D03）。Core が受け付ける成績にそろえる。
            var source = new ResultSource(
                new GameStatistics(score, averageQuality.HasValue ? 1 : 0, 0, averageQuality, 10800),
                new HighScoreUpdate(200, 200, false, false));
            using var scope = BuildResult(source, new Navigator(), happy, sad);
            Assert.That(scope.Resolve<IResultHandler>().TryGetLatest(out var display), Is.True);
            return display.Face;
        }

        static IObjectResolver BuildResult(ResultSource source, ISceneNavigator scenes, int happy = 1200, int sad = 400)
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance<IResultQuery>(source);
            builder.RegisterInstance(scenes);
            builder.RegisterInstance(Catalog(happy, sad));
            builder.RegisterResultPresentation();
            return builder.Build();
        }

        static PresentationCatalog Catalog(int happy, int sad)
        {
            var stage = new StageVisualRule(new GameRules(1, "none", 16, 6), default, new Vector2F(16, 0),
                new Vector2F(16, 6), new Vector2F(0, 6), new Vec2(8, 3), 0.35f, 3);
            var rules = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2, 0, 250,
                overheatDisplayThreshold: 1f, resultHappyScore: happy, resultSadScore: sad);
            return new PresentationCatalog(stage, rules, new Dictionary<string, SlotVisual>(),
                new Dictionary<string, string>(), new Dictionary<string, string>(),
                new Dictionary<string, IReadOnlyList<string>>());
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
