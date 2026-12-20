using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Result;
using NUnit.Framework;
using VContainer;
using VContainer.Unity;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class ResultApplicationTests
    {
        [Test, Description("W34-01")]
        public void ResultScopeReadsTheCompletedGameAfterGameDisposal()
        {
            var scores = new Scores();
            var scenes = new Navigator();
            var root = LifetimeScope.Create(builder =>
            {
                builder.RegisterInstance<IHighScoreWriter>(scores);
                builder.RegisterInstance<ISceneNavigator>(scenes);
                builder.RegisterInstance<IUiTextReader>(new Texts());
                builder.RegisterInstance<ISpriteResolver>(new NoSprites());
                builder.RegisterInstance(Presentation());
                builder.RegisterResultApplication();
            });
            ResultLifetimeScope result = null;
            try
            {
                // EditMode では Awake が走らないため明示的に構築する。
                root.Build();
                var outcome = FinishGame();
                using (var game = root.Container.CreateScope())
                {
                    var registry = game.Resolve<IGameSessionRegistry>();
                    registry.Begin(outcome.SessionId);
                    game.Resolve<IGameResultSink>().Submit(outcome);
                    registry.End(outcome.SessionId);
                }

                result = root.CreateChild<ResultLifetimeScope>();
                result.Build();
                Assert.That(result.Container.Resolve<ResultView>(), Is.SameAs(result.GetComponentInChildren<ResultView>()));
                var handler = result.Container.Resolve<IResultHandler>();
                Assert.That(handler.TryGetLatest(out var display), Is.True);
                Assert.That(display.Statistics, Is.SameAs(outcome.Result.Statistics));
                Assert.That(display.Statistics.Score, Is.EqualTo(100));
                Assert.That(display.HighScore, Is.SameAs(scores.Update));
                Assert.That(display.HighScore.Current, Is.EqualTo(100));
                Assert.That(scores.Submissions, Has.Count.EqualTo(1));
                Assert.That(scenes.Calls, Is.EqualTo(1));
            }
            finally
            {
                result?.DisposeCore();
                root.DisposeCore();
                Object.DestroyImmediate(root.gameObject);
            }
        }

        [Test]
        public void W21_01_PublishesBeforeLoadingAndKeepsOneResultAfterGameScopeDisposal()
        {
            var scores = new Scores();
            var scenes = new Navigator();
            var builder = new ContainerBuilder();
            builder.RegisterInstance<IHighScoreWriter>(scores);
            builder.RegisterInstance<ISceneNavigator>(scenes);
            builder.RegisterResultApplication();
            using var root = builder.Build();
            var query = root.Resolve<IResultQuery>();
            var outcome = FinishGame();
            ResultSnapshot atLoad = null;
            scenes.OnLoad = () => query.TryGetLatest(out atLoad);
            using (var game = root.CreateScope())
            {
                var registry = game.Resolve<IGameSessionRegistry>();
                var sink = game.Resolve<IGameResultSink>();
                Assert.That(game.Resolve<IResultTransitionRetry>(), Is.SameAs(sink));
                registry.Begin(outcome.SessionId);
                scores.OnFirstSubmit = () => sink.Submit(outcome);
                sink.Submit(outcome);
                sink.Submit(outcome);
                registry.End(outcome.SessionId);
            }

            Assert.That(scores.Submissions, Is.EqualTo(new[] { outcome.Result.Statistics.Score }));
            Assert.That(scenes.Calls, Is.EqualTo(1));
            Assert.That(atLoad, Is.Not.Null);
            Assert.That(atLoad.Result, Is.SameAs(outcome.Result));
            Assert.That(atLoad.HighScore, Is.SameAs(scores.Update));
            Assert.That(query.TryGetLatest(out var latest), Is.True);
            Assert.That(latest, Is.SameAs(atLoad));
            root.Resolve<IGameSessionRegistry>().Begin(Guid.NewGuid());
            Assert.That(query.TryGetLatest(out _), Is.False);
        }

        [Test]
        public void W21_02_SaveFailureStillPublishesTheScoreAndLoadsResult()
        {
            var scores = new Scores { SaveFailed = true };
            var scenes = new Navigator();
            var app = new ResultApplication(scores, scenes);
            var outcome = FinishGame();
            app.Begin(outcome.SessionId);
            app.Submit(outcome);

            Assert.That(app.TryGetLatest(out var latest), Is.True);
            Assert.That(latest.Result.Statistics, Is.SameAs(outcome.Result.Statistics));
            Assert.That(latest.HighScore.SaveFailed, Is.True);
            Assert.That(app.LastTransition, Is.EqualTo(SceneTransitionResult.Success));
            Assert.That(app.TryRetryTransition(outcome.SessionId), Is.False);
            Assert.That(scenes.Calls, Is.EqualTo(1));
            Assert.That(scores.Submissions, Has.Count.EqualTo(1));
        }

        [TestCase(SceneTransitionResult.Failed)]
        [TestCase(SceneTransitionResult.Canceled)]
        public void W21_02_OnlyRetriesTheFailedTransition(SceneTransitionResult failure)
        {
            var scores = new Scores();
            var scenes = new Navigator { Next = UniTask.FromResult(failure) };
            var app = new ResultApplication(scores, scenes);
            var outcome = FinishGame();
            app.Begin(outcome.SessionId);
            app.Submit(outcome);
            app.End(outcome.SessionId);
            Assert.That(app.TryGetLatest(out var latest), Is.True);
            Assert.That(latest.Result.Statistics, Is.SameAs(outcome.Result.Statistics));
            Assert.That(latest.HighScore.SaveFailed, Is.False);
            Assert.That(app.LastTransition, Is.EqualTo(failure));

            var pending = new UniTaskCompletionSource<SceneTransitionResult>();
            scenes.Next = pending.Task;
            Assert.That(app.TryRetryTransition(Guid.NewGuid()), Is.False);
            Assert.That(app.TryRetryTransition(outcome.SessionId), Is.True);
            Assert.That(app.TryRetryTransition(outcome.SessionId), Is.False);
            pending.TrySetResult(SceneTransitionResult.Success);
            Assert.That(app.LastTransition, Is.EqualTo(SceneTransitionResult.Success));
            Assert.That(app.TryRetryTransition(outcome.SessionId), Is.False);
            Assert.That(app.TryGetLatest(out var retained), Is.True);
            Assert.That(retained, Is.SameAs(latest));
            Assert.That(scores.Submissions, Has.Count.EqualTo(1));
            Assert.That(scenes.Calls, Is.EqualTo(2));
        }

        [Test]
        public void W21_03_RejectsResultsOutsideTheCurrentSession()
        {
            var scores = new Scores();
            var scenes = new Navigator();
            var app = new ResultApplication(scores, scenes);
            var a = FinishGame();
            var b = FinishGame();
            app.Begin(a.SessionId);
            app.Begin(b.SessionId);
            app.End(a.SessionId);
            app.Submit(a);
            Assert.That(app.TryGetLatest(out _), Is.False);
            Assert.That(scores.Submissions, Is.Empty);
            Assert.That(scenes.Calls, Is.Zero);

            app.Submit(b);
            Assert.That(app.TryGetLatest(out var latest), Is.True);
            Assert.That(latest.Result, Is.SameAs(b.Result));
            app.Submit(a);
            Assert.That(app.TryGetLatest(out var retained), Is.True);
            Assert.That(retained, Is.SameAs(latest));
            Assert.That(scores.Submissions, Has.Count.EqualTo(1));
            Assert.That(scenes.Calls, Is.EqualTo(1));
        }

        [Test]
        public void W21_03_AnOldLoadCannotOverwriteTheNextSessionAndAnExitedGameCannotSubmit()
        {
            var pending = new UniTaskCompletionSource<SceneTransitionResult>();
            var scenes = new Navigator { Next = pending.Task };
            var scores = new Scores();
            var app = new ResultApplication(scores, scenes);
            var a = FinishGame();
            var b = FinishGame();
            app.Begin(a.SessionId);
            app.Submit(a);
            app.Begin(b.SessionId);
            app.End(b.SessionId);
            pending.TrySetResult(SceneTransitionResult.Failed);
            app.Submit(b);

            Assert.That(app.LastTransition, Is.Null);
            Assert.That(app.TryRetryTransition(b.SessionId), Is.False);
            Assert.That(app.TryGetLatest(out _), Is.False);
            Assert.That(scores.Submissions, Has.Count.EqualTo(1));
            Assert.That(scenes.Calls, Is.EqualTo(1));
        }

        static GameOutcome FinishGame()
        {
            var shape = HitShape.Circle(0.5f);
            var simulation = new GameSimulation(new GameRules(1, "none", 16, 6),
                new HitShapeSet(shape, shape, shape, shape, shape, shape),
                new LayoutRule(new[] { new Vec2(0, 0), new Vec2(16, 0), new Vec2(16, 6), new Vec2(0, 6) },
                    new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(6, 3), [SpawnIds.Fire] = new Vec2(10, 3) },
                    new[] { new Vec2(0, 3), new Vec2(16, 3) }), seed: 1);
            var final = simulation.Step(new InputFrame(new PotInput(default, true), default));
            return new GameOutcome(Guid.NewGuid(), final.Result);
        }

        // 立ち絵の仮の登録。Root が本物を持つので、ここでは境目と画像のないものだけを渡す。
        static PresentationCatalog Presentation()
        {
            var stage = new StageVisualRule(new GameRules(1, "none", 16, 6), default, new Vector2F(16, 0),
                new Vector2F(16, 6), new Vector2F(0, 6), new Vec2(8, 3), 0.35f, 3);
            var rules = new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2, 0, 250,
                overheatDisplayThreshold: 1f, resultHappyScore: 1200, resultSadScore: 400);
            return new PresentationCatalog(stage, rules, new Dictionary<string, SlotVisual>(),
                new Dictionary<string, string>(), new Dictionary<string, string>(),
                new Dictionary<string, IReadOnlyList<string>>());
        }

        sealed class NoSprites : ISpriteResolver
        {
            public Sprite GetSprite(string slotId) => null;
        }

        sealed class Texts : IUiTextReader
        {
            public string GetText(string key) => key;
        }

        sealed class Scores : IHighScoreWriter
        {
            public readonly List<int> Submissions = new List<int>();
            public HighScoreUpdate Update;
            public Action OnFirstSubmit;
            public bool SaveFailed;

            public HighScoreUpdate Submit(int score)
            {
                Submissions.Add(score);
                if (Submissions.Count == 1) OnFirstSubmit?.Invoke();
                return Update = new HighScoreUpdate(0, score, true, SaveFailed);
            }
        }

        sealed class Navigator : ISceneNavigator
        {
            public int Calls;
            public Action OnLoad;
            public UniTask<SceneTransitionResult> Next = UniTask.FromResult(SceneTransitionResult.Success);

            public UniTask<SceneTransitionResult> GoToResultAsync(CancellationToken ct)
            {
                Calls++;
                OnLoad?.Invoke();
                return Next;
            }

            public UniTask<SceneTransitionResult> GoToStartAsync(CancellationToken ct) => throw new InvalidOperationException();
            public UniTask<SceneTransitionResult> GoToGameAsync(CancellationToken ct) => throw new InvalidOperationException();
        }
    }
}
