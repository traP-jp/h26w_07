using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Settings;
using Hackathon26Win07.Start;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    // Start・Game は実画面、Result は B10 の仮画面。
    public sealed class StubRoundTripTests
    {
        // 入れ子の待ちの中で失敗すると、テスト本体の using は実行されない。
        // W38 の見本の登録・購読・Game の営業を後のテストに残さないよう、TearDown で片付ける。
        CompositeDisposable _disposables;

        [SetUp]
        public void SetUp() => _disposables = new CompositeDisposable();

        [TearDown]
        public void TearDown() => _disposables.Dispose();

        [UnityTearDown]
        public IEnumerator UnloadGame()
        {
            var game = SceneManager.GetSceneByName("Game");
            if (!game.IsValid() || !game.isLoaded) yield break;
            SceneManager.SetActiveScene(SceneManager.CreateScene("StubRoundTripTests.Empty"));
            yield return SceneManager.UnloadSceneAsync(game);
        }

        [UnityTest]
        public IEnumerator ExitThenFinishAndStartAnotherSession()
        {
            // Game だけに W38 の見本を渡す。実際に一皿を納品してから終了まで進むよう、営業は15秒にする。
            const int durationSec = 15;
            var content = GameSceneSteps.SampleContent(durationSec);
            // 完成と同時に火を消して運ぶので品質は100%になり、得点は料理の基礎点と等しい（仕様書6.6）。
            // B10 の固定入力の100点ではなく、W38 の見本の料理定義から取る。
            int dishScore = content.GetRules().Dishes.Values.Single().BaseScore;
            _disposables.Add(LifetimeScope.Enqueue(builder =>
            {
                if (!builder.Exists(typeof(GameSimulation), false)) return;
                builder.RegisterInstance<IGameRulesProvider>(content);
                builder.RegisterInstance(content.Catalog);
            }));

            yield return SceneManager.LoadSceneAsync("Start", LoadSceneMode.Single);
            yield return WaitForTitle();
            var root = Object.FindFirstObjectByType<RootLifetimeScope>();
            var query = root.Container.Resolve<IResultQuery>();
            var score = root.Container.Resolve<IHighScoreReader>();
            var options = Object.FindFirstObjectByType<StartLifetimeScope>().Container.Resolve<ISettingsScreen>();
            var initialBest = score.Get();

            StartSceneTests.Click<StartView>("Settings");
            Assert.That(options.IsOpen.CurrentValue, Is.True);
            StartSceneTests.Click<SettingsView>("Close");
            Assert.That(options.IsOpen.CurrentValue, Is.False);
            StartSceneTests.Click<StartView>("Play");
            yield return GameSceneSteps.WaitForGame();
            var first = Object.FindFirstObjectByType<GameLifetimeScope>();
            var oldOutput = first.Container.Resolve<IGameOutput>();
            bool streamClosed = false;
            oldOutput.World.Subscribe(_ => { }, _ => streamClosed = true).AddTo(_disposables);
            Assert.That(first.Container.Resolve<IGameStatusReader>(), Is.SameAs(oldOutput));
            Assert.That(first.Container.Resolve<IInputSessionReader>(),
                Is.SameAs(first.Container.Resolve<IInputSessionWriter>()));
            yield return GameSceneSteps.OpenPauseMenu(first.Container);
            var paused = oldOutput.World.CurrentValue;
            Assert.That(paused.Status, Is.EqualTo(GameStatus.Paused));
            var firstMenu = first.Container.Resolve<PauseMenuView>();
            var gameSettings = first.Container.Resolve<ISettingsScreen>();
            GameSceneSteps.ClickAtCenter(firstMenu.SettingsButton);
            Assert.That(gameSettings.IsOpen.CurrentValue, Is.True);
            yield return null;
            GameSceneSteps.ClickAtCenter(GameSceneSteps.SettingsButton(first.Container, "Close"));
            Assert.That(gameSettings.IsOpen.CurrentValue, Is.False);
            yield return null;
            Assert.That(oldOutput.World.CurrentValue, Is.SameAs(paused));
            GameSceneSteps.ClickAtCenter(firstMenu.ExitButton);
            yield return WaitForTitle();
            Assert.That(first == null, Is.True);
            Assert.That(streamClosed, Is.True, "退出後に旧 Game の配信が完了していません。");
            Assert.That(query.TryGetLatest(out _), Is.False);
            Assert.That(score.Get(), Is.EqualTo(initialBest));

            StartSceneTests.Click<StartView>("Play");
            yield return GameSceneSteps.WaitForGame();
            var second = Object.FindFirstObjectByType<GameLifetimeScope>();
            var output = second.Container.Resolve<IGameOutput>();
            Assert.That(output, Is.Not.SameAs(oldOutput));
            int delivered = 0;
            WorldState last = null;
            output.Events.Subscribe(e => { if (e is DeliverySucceeded) delivered++; }).AddTo(_disposables);
            output.World.Subscribe(world => last = world).AddTo(_disposables);
            GameSceneSteps.DeliverOneDish(second.Container);
            Assert.That(output.World.CurrentValue.Statistics.SuccessCount, Is.EqualTo(1));
            Assert.That(output.World.CurrentValue.Statistics.Score, Is.EqualTo(dishScore));
            Assert.That(delivered, Is.EqualTo(1));
            yield return GameSceneSteps.OpenPauseMenu(second.Container);
            GameSceneSteps.ClickAtCenter(second.Container.Resolve<PauseMenuView>().ResumeButton);
            yield return WaitForButton("return-start");
            Assert.That(second == null, Is.True);
            Assert.That(query.TryGetLatest(out var result), Is.True);
            Assert.That(result.Result.Statistics.PlayedTicks, Is.EqualTo(durationSec * GameRules.TicksPerSecond));
            Assert.That(last.Status, Is.EqualTo(GameStatus.Finished));
            Assert.That(result.Result.Statistics.Score, Is.EqualTo(last.Statistics.Score));
            Assert.That(result.Result.Statistics.Score, Is.EqualTo(dishScore));
            Assert.That(result.HighScore.Previous, Is.EqualTo(initialBest));
            Assert.That(score.Get(), Is.EqualTo(result.HighScore.Current));

            Click("return-start");
            yield return WaitForTitle();
            StartSceneTests.Click<StartView>("Play");
            yield return GameSceneSteps.WaitForGame();
            Assert.That(query.TryGetLatest(out _), Is.False);
            Assert.That(Object.FindObjectsByType<RootLifetimeScope>(FindObjectsSortMode.None),
                Is.EqualTo(new[] { root }));
            var third = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
            var control = third.Resolve<IGameControl>();
            var statuses = new List<GameStatus>();
            third.Resolve<IGameOutput>().Status.Subscribe(statuses.Add).AddTo(_disposables);
            control.Request(ControlRequest.Pause);
            control.Request(ControlRequest.Resume);
            yield return null;
            yield return null;
            Assert.That(statuses, Is.EqualTo(new[] { GameStatus.Running, GameStatus.Paused, GameStatus.Running }));
            yield return GameSceneSteps.OpenPauseMenu(third);
            GameSceneSteps.ClickAtCenter(third.Resolve<PauseMenuView>().ExitButton);
            yield return WaitForTitle();
        }

        static IEnumerator WaitForTitle()
        {
            var deadline = Time.realtimeSinceStartup + 30;
            while (Object.FindFirstObjectByType<StartView>() == null)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "タイトル画面が開きません。");
                yield return null;
            }
            yield return null;
            // StartView は EventSystem が無いときだけ作る。Game から戻った後も、ボタンを押せる状態であること
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Count(e => e.isActiveAndEnabled),
                Is.EqualTo(1), "タイトル画面で有効な EventSystem は1つ");
        }

        static Button FindButton(string name)
        {
            var document = Object.FindFirstObjectByType<UIDocument>();
            return document == null ? null : document.rootVisualElement?.Q<Button>(name);
        }

        static IEnumerator WaitForButton(string name)
        {
            float deadline = Time.realtimeSinceStartup + 30;
            while (FindButton(name) is not { } button || !IsVisible(button))
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline),
                    $"Scene {SceneManager.GetActiveScene().name} で {name} が見つかりません。");
                yield return null;
            }
            yield return null;
        }

        static bool IsVisible(Button button)
        {
            var bounds = button.worldBound;
            if (button.panel == null || !(bounds.width > 0 && bounds.height > 0)) return false;
            var target = button.panel.Pick(bounds.center);
            return target == button || (target != null && button.Contains(target));
        }

        static void Click(string name)
        {
            var button = FindButton(name);
            Assert.That(button, Is.Not.Null, name);
            Assert.That(button.enabledInHierarchy, Is.True, name);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }
    }
}
