using System;
using System.Collections;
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
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class ResultScopeTests
    {
        // W23 の実 Prefab 接続前に、B10 の仮画面で再構築と旧画面の解除を確認する。
        [UnityTest, Description("W34-02（仮画面）")]
        public IEnumerator ReopeningTheResultKeepsTheScoreAndOnlyTheNewButtonNavigates()
        {
            var services = new Services();
            using var root = LifetimeScope.Create(builder =>
            {
                builder.RegisterInstance<IHighScoreWriter>(services);
                builder.RegisterInstance<ISceneNavigator>(services);
                builder.RegisterResultApplication();
            });

            var id = Guid.NewGuid();
            var registry = root.Container.Resolve<IGameSessionRegistry>();
            registry.Begin(id);
            root.Container.Resolve<IGameResultSink>().Submit(new GameOutcome(id, SampleResult()));
            registry.End(id);
            Assert.That(services.Saves, Is.EqualTo(1));
            Assert.That(services.Results, Is.EqualTo(1));

            Button previous;
            using (var first = root.CreateChild<ResultLifetimeScope>())
            {
                yield return null;
                previous = CheckDisplay(first);
            }
            yield return null;
            Assert.That(previous.panel, Is.Null);

            using var second = root.CreateChild<ResultLifetimeScope>();
            yield return null;
            var current = CheckDisplay(second);
            Assert.That(current, Is.Not.SameAs(previous));

            // 切り離しただけでは購読漏れを検出できないため、古いボタンを再度パネルに載せる。
            current.parent.Add(previous);
            Submit(previous);
            Assert.That(services.Starts, Is.Zero);
            previous.RemoveFromHierarchy();
            Submit(current);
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
            var root = scope.GetComponentInChildren<UIDocument>().rootVisualElement;
            var labels = root.Query<Label>().ToList().ConvertAll(label => label.text);
            Assert.That(labels, Does.Contain("Score   166"));
            Assert.That(labels, Does.Contain("Served   2     Failed   1     Quality   55%"));
            Assert.That(labels, Does.Contain("Best score   200"));
            var button = root.Q<Button>("return-start");
            Assert.That(button, Is.Not.Null);
            return button;
        }

        static void Submit(Button button)
        {
            Assert.That(button.panel, Is.Not.Null);
            Assert.That(button.enabledInHierarchy, Is.True);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        sealed class Services : IHighScoreWriter, ISceneNavigator
        {
            public int Saves;
            public int Results;
            public int Starts;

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
