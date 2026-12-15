using System.Collections;
using System.Collections.Generic;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    // シーン遷移の PlayMode テスト（team-development.md 10.6）。
    // 仮: Root のシーン遷移の仕組みがまだないので、SceneManager で直接読み込む。
    //     B10（#82）でRootの遷移処理を配線したら、B09（#31）でそれを通す形に置き換え、10.6 の確認項目まで広げる。
    public sealed class SceneTransitionTests
    {
        [UnityTest]
        public IEnumerator StartGameResultStartGame()
        {
            // Game の Scope が組み上がった時点で購読し、最初の Tick より前に配信された状態から記録する。
            var playedTicks = new List<long>();
            var statuses = new List<GameStatus>();
            using var subscriptions = new CompositeDisposable();
            using var recorder = LifetimeScope.Enqueue(builder =>
            {
                if (!builder.Exists(typeof(GameSimulation), false)) return;
                builder.RegisterBuildCallback(container =>
                {
                    var output = container.Resolve<IGameOutput>();
                    output.World.Subscribe(world => playedTicks.Add(world.Statistics.PlayedTicks)).AddTo(subscriptions);
                    output.Status.Subscribe(statuses.Add).AddTo(subscriptions);
                });
            });

            foreach (var scene in new[] { "Start", "Game", "Result", "Start", "Game" })
            {
                playedTicks.Clear();
                statuses.Clear();
                yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
                yield return null; // 読み込んだシーンの Start などを1フレーム進める

                var roots = Object.FindObjectsByType<RootLifetimeScope>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                Assert.That(roots, Has.Length.EqualTo(1), $"{scene} の読み込み後に RootLifetimeScope が1つだけある");
                Assert.That(roots[0].Container, Is.Not.Null, "RootLifetimeScope が組み立てられている");

                var sceneScope = FindSceneScope(SceneManager.GetActiveScene());
                Assert.That(sceneScope, Is.Not.Null, $"{scene} に LifetimeScope がある");
                Assert.That(sceneScope.Container, Is.Not.Null, $"{scene} の LifetimeScope が組み立てられている");
                Assert.That(sceneScope.Parent, Is.SameAs(roots[0]), $"{scene} の LifetimeScope の親が Root である");
                if (scene == "Game")
                {
                    Assert.That(sceneScope.Container.Resolve<FixedTickDriver>(), Is.Not.Null);
                    Assert.That(playedTicks, Is.Not.Empty);
                    Assert.That(playedTicks[0], Is.Zero, "最初の Tick より前に初期状態が届く");
                    Assert.That(statuses, Is.Not.Empty);
                    Assert.That(statuses[0], Is.EqualTo(GameStatus.Running));
                    // 初期配信後の状態は Root が読み込んだ本番ルールと照合する。
                    var output = sceneScope.Container.Resolve<IGameOutput>();
                    float deadline = Time.realtimeSinceStartup + 5;
                    while (output.World.CurrentValue.Statistics.PlayedTicks == 0)
                    {
                        Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline));
                        yield return null;
                    }
                    var rules = roots[0].Container.Resolve<IGameRulesProvider>().GetRules();
                    var world = output.World.CurrentValue;
                    Assert.That(rules.Dishes.ContainsKey(world.Order.DishId), Is.True);
                    Assert.That(world.RemainingTicks + world.Statistics.PlayedTicks, Is.EqualTo(rules.DurationTicks));
                }
            }

            // 例外やエラーのログが出ていれば、ここまでに Test Framework がテストを失敗にしている
            LogAssert.NoUnexpectedReceived();
        }

        // 最後に開いた Game の営業と画面を、後のテストに残さない
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            var empty = SceneManager.CreateScene("SceneTransitionTests.Empty");
            var game = SceneManager.GetSceneByName("Game");
            SceneManager.SetActiveScene(empty);
            if (game.IsValid() && game.isLoaded) yield return SceneManager.UnloadSceneAsync(game);
        }

        static LifetimeScope FindSceneScope(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                var scope = go.GetComponentInChildren<LifetimeScope>(true);
                if (scope != null)
                {
                    return scope;
                }
            }
            return null;
        }
    }
}
