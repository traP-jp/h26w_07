using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeI;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure;
using Hackathon26Win07.Result;
using Hackathon26Win07.Start;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    // B09（#31、team-development.md 10.6）。W30 の短縮営業とは別に、Root の本番ルールで往復する。
    public sealed class SceneTransitionTests
    {
        CompositeDisposable _subscriptions;
        float _timeScale;

        [SetUp]
        public void SetUp()
        {
            _subscriptions = new CompositeDisposable();
            _timeScale = Time.timeScale;
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            _subscriptions.Dispose();
            Time.timeScale = _timeScale;
        }

        [UnityTearDown]
        public IEnumerator CloseScenes() => GameSceneSteps.CloseScenes();

        [UnityTest]
        public IEnumerator StartGameResultStartGame()
        {
            InputActionReference previousMove = null;
            InputActionAsset previousAsset = null;
            void CheckNavigation()
            {
                // 各シーンの表示待ちで Destroy が反映されてから、旧シーンの所有物を調べる。
                if (previousMove is not null)
                {
                    Assert.That(previousMove == null, Is.True, "旧シーンの move 参照が残っています。");
                    Assert.That(previousAsset == null, Is.True, "旧シーンの UI 入力の複製が残っています。");
                }
                previousMove = KnobUiNavigationTests.AssertNavigation();
                previousAsset = previousMove.asset;
            }

            // 注文到着音が未納品の間だけ、この警告を許す。他の音声の欠落は検出する。
            const string missingOrderSound = "音声素材が見つかりません（ID se/order_arrived）。";
            int missingCount = 0;
            void Record(string message, string stack, LogType type)
            {
                if (type == LogType.Warning && message == missingOrderSound) missingCount++;
            }
            if (Resources.Load<AudioClip>("Audio/se/order_arrived") == null)
            {
                Application.logMessageReceived += Record;
                _subscriptions.Add(Disposable.Create(() => Application.logMessageReceived -= Record));
            }

            // VContainerSettings が起動した Root を使う。以降は画面操作と営業終了に遷移を任せる。
            var root = Object.FindFirstObjectByType<RootLifetimeScope>();
            var navigator = root.Container.Resolve<ISceneNavigator>();
            Assert.That(navigator, Is.TypeOf<SceneNavigator>());
            yield return UniTask.ToCoroutine(async () =>
            {
                Assert.That(await navigator.GoToStartAsync(default), Is.EqualTo(SceneTransitionResult.Success));
            });
            yield return WaitForTitle(root);
            CheckNavigation();

            var query = root.Container.Resolve<IResultQuery>();
            var rules = root.Container.Resolve<IGameRulesProvider>().GetRules();
            var first = new Visit();
            var second = new Visit();
            var current = first;
            // Scope 構築時点で購読し、Tick 0 と最初の表示を取り逃さない。
            _subscriptions.Add(LifetimeScope.Enqueue(builder =>
            {
                if (builder.Exists(typeof(GameSimulation), false))
                    builder.RegisterBuildCallback(container => current.Observe(container, _subscriptions));
            }));
            yield return EnterGame(root, first, rules);
            CheckNavigation();

            // 1 Tick ずつ本番 Driver で進める。終了後の Core は自力で止まるため、Tick 数だけでは
            // Driver の停止漏れを検出できない。Scope 破棄より前、Finished 配信時点の入力停止を調べる。
            new GamePlayer(first.Scope.Container).RunUntilRemaining(0);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Game"));
            var finish = first.Scope.Container.Resolve<EndSignalView>().FinishText;
            Assert.That(finish.isActiveAndEnabled, Is.True);
            Assert.That(finish.text, Is.EqualTo("Finish!"));
            Assert.That(Object.FindFirstObjectByType<ResultView>() == null, Is.True);
            Assert.That(query.TryGetLatest(out var atFinish), Is.True);
            Assert.That(first.StoppedAtFinish, Is.True, "終了を配信する前に入力の取得が止まっていません。");
            yield return GameSceneSteps.WaitUntil(() => Object.FindFirstObjectByType<ResultView>() != null,
                "営業終了後に結果画面が開きません。");
            yield return null;
            var result = AssertScene<ResultLifetimeScope>("Result", root);
            CheckNavigation();
            first.AssertClosed();
            Assert.That(result.Container.Resolve<IResultQuery>(), Is.SameAs(query));
            Assert.That(query.TryGetLatest(out var snapshot), Is.True);
            Assert.That(snapshot, Is.SameAs(atFinish));
            Assert.That(snapshot.Result.Statistics.PlayedTicks, Is.EqualTo(rules.DurationTicks));
            Assert.That(snapshot.Result.Statistics.Score, Is.EqualTo(first.Last.Statistics.Score));

            GameSceneSteps.ClickAtCenter(Object.FindFirstObjectByType<ResultView>().GetComponentInChildren<Button>());
            yield return WaitForTitle(root);
            CheckNavigation();
            var title = Object.FindFirstObjectByType<StartView>().GetComponentsInChildren<Button>();
            var play = title.Single(b => b.name == "Play");
            var settings = title.Single(b => b.name == "Settings");
            var joystick = InputSystem.AddDevice<Joystick>();
            _subscriptions.Add(Disposable.Create(() => InputSystem.RemoveDevice(joystick)));
            InputSystem.EnableDevice(joystick);
            // タイトルは設定・操作方法の段の下に開始がある。
            foreach (float end in new[] { -1f, 1f })
                yield return KnobUiNavigationTests.CheckStick(joystick, settings, play, end);

            current = second;
            yield return EnterGame(root, second, rules);
            CheckNavigation();
            Assert.That(query.TryGetLatest(out _), Is.False, "前回の結果が新しい営業に残っています。");
            Assert.That(second.Driver, Is.Not.SameAs(first.Driver));
            Assert.That(second.Simulation, Is.Not.SameAs(first.Simulation));

            var game = second.Scope.Container;
            yield return CheckPauseAndResume(game);
            yield return GameSceneSteps.OpenPauseMenu(game);
            var menu = game.Resolve<PauseMenuView>();
            foreach (float end in new[] { -1f, 1f })
                yield return KnobUiNavigationTests.CheckStick(joystick, menu.SettingsButton, menu.ExitButton, end);
            var paused = second.Simulation.Current;
            GameSceneSteps.ClickAtCenter(menu.ExitButton);
            yield return WaitForTitle(root);
            CheckNavigation();

            second.AssertClosed();
            Assert.That(query.TryGetLatest(out _), Is.False, "途中退出した営業の結果が登録されました。");
            second.Driver.Request(ControlRequest.Resume);
            second.Driver.Advance(1d / GameRules.TicksPerSecond);
            Assert.That(second.Simulation.Current, Is.SameAs(paused), "退出後に旧営業が再開しました。");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            for (int i = 0; i < missingCount; i++) LogAssert.Expect(LogType.Warning, missingOrderSound);
            LogAssert.NoUnexpectedReceived();
        }

        static IEnumerator EnterGame(RootLifetimeScope root, Visit visit, GameRules rules)
        {
            StartSceneTests.Click<StartView>("Play");
            yield return GameSceneSteps.WaitForGame();
            visit.Scope = AssertScene<GameLifetimeScope>("Game", root);
            Assert.That(visit.Driver, Is.SameAs(visit.Scope.Container.Resolve<FixedTickDriver>()));
            Assert.That(visit.Initial.Statistics.PlayedTicks, Is.Zero);
            Assert.That(visit.Initial.Status, Is.EqualTo(GameStatus.Running));
            Assert.That(visit.InitialStatus, Is.EqualTo(GameStatus.Running));
            Assert.That(rules.Dishes.ContainsKey(visit.Last.Order.DishId), Is.True);
            Assert.That(visit.Last.RemainingTicks + visit.Last.Statistics.PlayedTicks, Is.EqualTo(rules.DurationTicks));
            Assert.That(visit.PotShown, Is.True, "最初の Tick の時点で盤面に鍋が表示されている");
            Assert.That(visit.FirstRemainingTicks, Is.EqualTo(rules.DurationTicks - 1));
            long seconds = (visit.FirstRemainingTicks + GameRules.TicksPerSecond - 1) / GameRules.TicksPerSecond;
            Assert.That(visit.RemainingTime, Is.EqualTo($"{seconds / 60}:{seconds % 60:00}"),
                "最初の Tick の時点で HUD に残り時間が表示されている");
        }

        static IEnumerator CheckPauseAndResume(IObjectResolver game)
        {
            var driver = game.Resolve<FixedTickDriver>();
            var writer = game.Resolve<IInputSessionWriter>();
            var reader = game.Resolve<IInputSessionReader>();
            var simulation = game.Resolve<GameSimulation>();
            // 同じフレーム内で未消費の押下・差分を積み、通常 Tick が消費する前に停止を確定する。
            writer.SetPowerTarget(null);
            writer.PressInteract();
            writer.AddPowerDelta(0.125f);
            game.Resolve<IGameInputHandler>().OnTogglePause();
            driver.Advance(0);
            var paused = simulation.Current;
            Assert.That(paused.Status, Is.EqualTo(GameStatus.Paused));
            yield return null; // 停止メニューのレイキャストが有効になるまで待つ
            Assert.That(game.Resolve<PauseMenuView>().IsVisible, Is.True);
            writer.SetPotMove(new Vector2F(-1, 0));
            writer.PressInteract();
            writer.AddPowerDelta(0.25f);
            writer.SetPotMove(new Vector2F(1, 0));
            driver.Advance(1d / GameRules.TicksPerSecond);
            Assert.That(simulation.Current, Is.SameAs(paused));
            Assert.That(reader.TryTake(out _), Is.False);

            GameSceneSteps.ClickAtCenter(game.Resolve<PauseMenuView>().ResumeButton);
            driver.Advance(0);
            Assert.That(reader.TryTake(out var frame), Is.True);
            Assert.That(frame.Pot.Move.X, Is.EqualTo(1));
            Assert.That(frame.Pot.Interact, Is.False);
            Assert.That(frame.Fire.PowerDelta, Is.Zero);
            driver.Advance(1d / GameRules.TicksPerSecond);
            Assert.That(simulation.Current.Statistics.PlayedTicks, Is.EqualTo(paused.Statistics.PlayedTicks + 1));
            Assert.That(simulation.Current.Pot.Position.X, Is.GreaterThan(paused.Pot.Position.X));
        }

        static IEnumerator WaitForTitle(RootLifetimeScope root)
        {
            yield return GameSceneSteps.WaitUntil(() => Object.FindFirstObjectByType<StartView>() != null,
                "タイトル画面が開きません。");
            yield return null;
            yield return StartSceneTests.WaitForTitleButtons();
            AssertScene<StartLifetimeScope>("Start", root);
        }

        static T AssertScene<T>(string name, RootLifetimeScope root) where T : LifetimeScope
        {
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
            Assert.That(Object.FindObjectsByType<RootLifetimeScope>(FindObjectsInactive.Include, FindObjectsSortMode.None),
                Is.EqualTo(new[] { root }), $"{name} の読み込み後に起動時の Root が1つだけある");
            var scope = Object.FindFirstObjectByType<T>();
            Assert.That(scope != null, Is.True, $"{name} に Scope がありません。");
            Assert.That(scope.Container, Is.Not.Null);
            Assert.That(scope.Parent, Is.SameAs(root));
            return scope;
        }

        sealed class Visit
        {
            public GameLifetimeScope Scope;
            public FixedTickDriver Driver;
            public GameSimulation Simulation;
            public WorldState Initial, Last;
            public GameStatus? InitialStatus;
            public bool PotShown, StoppedAtFinish;
            public long FirstRemainingTicks;
            public string RemainingTime;
            bool _worldClosed, _statusClosed, _eventsClosed;

            public void Observe(IObjectResolver game, CompositeDisposable subscriptions)
            {
                Driver = game.Resolve<FixedTickDriver>();
                Simulation = game.Resolve<GameSimulation>();
                var output = game.Resolve<IGameOutput>();
                var reader = game.Resolve<IInputSessionReader>();
                var board = game.Resolve<BoardPresenter>();
                var hud = game.Resolve<HudView>();
                output.World.Subscribe(world =>
                {
                    Initial ??= world;
                    Last = world;
                    if (world.Status == GameStatus.Finished) StoppedAtFinish = !reader.TryTake(out _);
                    if (world.Statistics.PlayedTicks != 1 || RemainingTime != null) return;
                    FirstRemainingTicks = world.RemainingTicks;
                    PotShown = board.TryGetView("pot", out _);
                    RemainingTime = hud.RemainingTimeText.text;
                }, _ => _worldClosed = true).AddTo(subscriptions);
                output.Status.Subscribe(status => InitialStatus ??= status, _ => _statusClosed = true).AddTo(subscriptions);
                output.Events.Subscribe(_ => { }, _ => _eventsClosed = true).AddTo(subscriptions);
            }

            public void AssertClosed()
            {
                Assert.That(Scope == null, Is.True);
                Assert.That(_worldClosed && _statusClosed && _eventsClosed, Is.True,
                    $"旧営業の配信が残っています。終了済み: World={_worldClosed}, Status={_statusClosed}, Events={_eventsClosed}");
            }
        }
    }
}
