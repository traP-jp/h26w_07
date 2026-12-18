using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Result;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class ResultScopeTests
    {
        [UnityTest, Description("W34-02")]
        public IEnumerator ReopeningTheResultKeepsTheScoreAndOnlyTheNewButtonNavigates()
        {
            var services = new Services();
            using var root = LifetimeScope.Create(builder =>
            {
                builder.RegisterInstance<IHighScoreWriter>(services);
                builder.RegisterInstance<ISceneNavigator>(services);
                builder.RegisterInstance<IUiTextReader>(services);
                builder.RegisterResultApplication();
            });

            var id = Guid.NewGuid();
            var registry = root.Container.Resolve<IGameSessionRegistry>();
            registry.Begin(id);
            root.Container.Resolve<IGameResultSink>().Submit(new GameOutcome(id, SampleResult()));
            registry.End(id);
            Assert.That(services.Saves, Is.EqualTo(1));
            Assert.That(services.Results, Is.EqualTo(1));

            using var first = root.CreateChild<ResultLifetimeScope>();
            yield return null;
            var previous = CheckDisplay(first);

            // 旧ボタンを破棄する前にコンテナだけを破棄し、購読解除を検査する。
            first.DisposeCore();
            using var second = root.CreateChild<ResultLifetimeScope>();
            yield return null;
            var current = CheckDisplay(second);
            Assert.That(current, Is.Not.SameAs(previous));
            Assert.That(previous != null && previous.interactable, Is.True);
            previous.onClick.Invoke();
            Assert.That(services.Starts, Is.Zero);
            current.onClick.Invoke();
            Assert.That(services.Starts, Is.EqualTo(1));
            Assert.That(services.Saves, Is.EqualTo(1));
            Assert.That(services.Results, Is.EqualTo(1));
        }

        static GameResult SampleResult()
        {
            // W22 と同じく、仮 Core だけでは作れない成績をテスト内に限定して用意する。
            var stats = new GameStatistics(166, 2, 1, 0.55f, 10800);
            return (GameResult)Activator.CreateInstance(typeof(GameResult),
                BindingFlags.NonPublic | BindingFlags.Instance, null, new object[] { stats }, null);
        }

        static Button CheckDisplay(ResultLifetimeScope scope)
        {
            var view = scope.Container.Resolve<ResultView>();
            Assert.That(scope.GetComponentsInChildren<ResultView>(), Is.EqualTo(new[] { view }));
            var labels = view.GetComponentsInChildren<TMPro.TMP_Text>().ToDictionary(t => t.name, t => t.text);
            Assert.That(labels["Title"], Is.EqualTo("集計"));
            Assert.That(labels["Score"], Is.EqualTo("166"));
            Assert.That(labels["Success"], Is.EqualTo("2"));
            Assert.That(labels["Failure"], Is.EqualTo("1"));
            Assert.That(labels["AverageQuality"], Is.EqualTo("55%"));
            Assert.That(labels["HighScore"], Is.EqualTo("200"));
            var button = view.GetComponentInChildren<Button>();
            Assert.That(button.isActiveAndEnabled && button.interactable, Is.True);
            return button;
        }

        sealed class Services : IHighScoreWriter, ISceneNavigator, IUiTextReader
        {
            public int Saves;
            public int Results;
            public int Starts;

            public string GetText(string key) => key == GameUiTextKeys.ResultTitle ? "集計" : key;

            public HighScoreUpdate Submit(int score)
            {
                Saves++;
                Assert.That(score, Is.EqualTo(166));
                return new HighScoreUpdate(200, 200, false, false);
            }

            public UniTask<SceneTransitionResult> GoToResultAsync(CancellationToken ct)
            {
                Results++;
                return UniTask.FromResult(SceneTransitionResult.Success);
            }

            public UniTask<SceneTransitionResult> GoToStartAsync(CancellationToken ct)
            {
                Starts++;
                return UniTask.FromResult(SceneTransitionResult.Success);
            }

            public UniTask<SceneTransitionResult> GoToGameAsync(CancellationToken ct) =>
                throw new InvalidOperationException();
        }
    }
}
