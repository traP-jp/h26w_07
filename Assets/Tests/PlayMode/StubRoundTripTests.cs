using System.Collections;
using System.Collections.Generic;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Result;
using Hackathon26Win07.Settings;
using Hackathon26Win07.Start;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    // Start・Result は実画面、Game は B10 の仮画面と固定入力を使う。
    public sealed class StubRoundTripTests
    {
        [UnityTest]
        public IEnumerator ExitThenFinishAndStartAnotherSession()
        {
            // 固定入力で10秒の仮営業を行うこのテストの Game だけに B10 のルールを渡す。
            using var fixedRules = LifetimeScope.Enqueue(builder =>
            {
                if (builder.Exists(typeof(GameSimulation), false))
                    builder.RegisterInstance<IGameRulesProvider>(new RoundTripRules());
            });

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
            yield return WaitForButton("pause");
            var first = Object.FindFirstObjectByType<GameLifetimeScope>();
            var oldOutput = first.Container.Resolve<IGameOutput>();
            bool streamClosed = false;
            using var subscription = oldOutput.World.Subscribe(_ => { }, _ => streamClosed = true);
            Assert.That(first.Container.Resolve<IGameStatusReader>(), Is.SameAs(oldOutput));
            Assert.That(first.Container.Resolve<IInputSessionReader>(),
                Is.SameAs(first.Container.Resolve<IInputSessionWriter>()));
            Click("pause");
            yield return WaitForButton("resume");
            var paused = oldOutput.World.CurrentValue;
            Assert.That(paused.Status, Is.EqualTo(GameStatus.Paused));
            Click("open-settings");
            yield return WaitForButton("close-settings");
            Click("close-settings");
            Assert.That(oldOutput.World.CurrentValue, Is.SameAs(paused));
            Click("exit");
            yield return WaitForTitle();
            Assert.That(first == null, Is.True);
            Assert.That(streamClosed, Is.True, "退出後に旧 Game の配信が完了していません。");
            Assert.That(query.TryGetLatest(out _), Is.False);
            Assert.That(score.Get(), Is.EqualTo(initialBest));
            LogAssert.Expect(LogType.Log, "[B10] DeliverySucceeded @ 1");

            StartSceneTests.Click<StartView>("Play");
            yield return WaitForButton("pause");
            var second = Object.FindFirstObjectByType<GameLifetimeScope>();
            var output = second.Container.Resolve<IGameOutput>();
            Assert.That(output, Is.Not.SameAs(oldOutput));
            // 停止時は未消費の押下を捨てる。描画フレーム数に依存せず初回 Tick の消費を待つ。
            float deadline = Time.realtimeSinceStartup + 5;
            while (output.World.CurrentValue.Statistics.PlayedTicks == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline));
                yield return null;
            }
            Assert.That(output.World.CurrentValue.Statistics.Score, Is.EqualTo(100));
            Click("pause");
            yield return WaitForButton("resume");
            Click("resume");
            LogAssert.Expect(LogType.Log, "[B10] Status Finished");
            yield return WaitForResult();
            Assert.That(second == null, Is.True);
            Assert.That(query.TryGetLatest(out var result), Is.True);
            Assert.That(result.Result.Statistics.PlayedTicks, Is.EqualTo(10 * GameRules.TicksPerSecond));
            Assert.That(result.Result.Statistics.Score, Is.EqualTo(100));
            Assert.That(result.HighScore.Previous, Is.EqualTo(initialBest));
            Assert.That(score.Get(), Is.EqualTo(result.HighScore.Current));

            var resultView = Object.FindFirstObjectByType<ResultView>();
            var labels = resultView.GetComponentsInChildren<UnityEngine.UI.Text>();
            string Value(string name)
            {
                var label = System.Array.Find(labels, text => text.name == name);
                Assert.That(label, Is.Not.Null, $"ResultView に {name} が見つかりません。");
                return label.text;
            }
            Assert.That(Value("Score"), Is.EqualTo(result.Result.Statistics.Score.ToString()));
            Assert.That(Value("HighScore"), Is.EqualTo(result.HighScore.Current.ToString()));
            var texts = root.Container.Resolve<IUiTextReader>();
            Assert.That(Value("Title"), Is.EqualTo(texts.GetText(GameUiTextKeys.ResultTitle)));
            Assert.That(Value("BackLabel"), Is.EqualTo(texts.GetText(GameUiTextKeys.ReturnToTitle)));
            var back = resultView.GetComponentInChildren<UnityEngine.UI.Button>();
            Assert.That(back.IsInteractable(), Is.True);
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            UnityEngine.EventSystems.ExecuteEvents.Execute(back.gameObject, pointer,
                UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            yield return WaitForTitle();
            StartSceneTests.Click<StartView>("Play");
            yield return WaitForButton("pause");
            Assert.That(query.TryGetLatest(out _), Is.False);
            Assert.That(Object.FindObjectsByType<RootLifetimeScope>(FindObjectsSortMode.None),
                Is.EqualTo(new[] { root }));
            var third = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
            var control = third.Resolve<IGameControl>();
            var statuses = new List<GameStatus>();
            using var statusSubscription = third.Resolve<IGameOutput>().Status.Subscribe(statuses.Add);
            control.Request(ControlRequest.Pause);
            control.Request(ControlRequest.Resume);
            yield return null;
            yield return null;
            Assert.That(statuses, Is.EqualTo(new[] { GameStatus.Running, GameStatus.Paused, GameStatus.Running }));
            yield return WaitForButton("exit");
            Click("exit");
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
        }

        static Button FindButton(string name)
        {
            var document = Object.FindFirstObjectByType<UIDocument>();
            return document == null ? null : document.rootVisualElement?.Q<Button>(name);
        }

        static IEnumerator WaitForResult()
        {
            float deadline = Time.realtimeSinceStartup + 30;
            while (Object.FindFirstObjectByType<ResultView>() == null)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "結果画面が見つかりません。");
                yield return null;
            }
            yield return null;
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

        sealed class RoundTripRules : IGameRulesProvider
        {
            readonly GameRules rules = new GameRules(10 * GameRules.TicksPerSecond, "none", 16, 6);
            public GameRules GetRules() => rules;
        }
    }
}
