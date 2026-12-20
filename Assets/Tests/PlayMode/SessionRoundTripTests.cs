using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using Hackathon26Win07.Result;
using Hackathon26Win07.Start;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W30-01・W30-02。本番の遷移と本番の Game.unity で営業を繰り返し、前の営業が残らないことを確かめる。
    // 1回分の往復は StubRoundTripTests が確かめている。
    public sealed class SessionRoundTripTests
    {
        // 入れ子の待ちの中で失敗しても、登録・購読・シーン・時間設定を後のテストに残さない
        CompositeDisposable _disposables;
        float _timeScale;
        GameContent _content;

        [SetUp]
        public void SetUp()
        {
            _disposables = new CompositeDisposable();
            _timeScale = Time.timeScale;
            // 前のテストが時間を止めたままだと、戻し忘れを見逃す。開始時の値をそろえる
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            _disposables.Dispose();
            Time.timeScale = _timeScale;
        }

        [UnityTearDown]
        public IEnumerator CloseScenes() => GameSceneSteps.CloseScenes();

        [UnityTest]
        public IEnumerator W30_01_成績の違う営業を2回終えても結果は今回の値で最高得点は最大値になる()
        {
            yield return SceneManager.LoadSceneAsync("Start", LoadSceneMode.Single);
            yield return WaitForTitle();
            var root = Object.FindFirstObjectByType<RootLifetimeScope>();
            var query = root.Container.Resolve<IResultQuery>();
            var best = root.Container.Resolve<IHighScoreReader>();
            int initialBest = best.Get();
            ProvideContent();

            // A：満点の1皿。保存先は全テストで共有するので、基礎点を開始時の最高得点より高くして必ず新記録にする
            _content = Content(15, initialBest + 200);
            StartSceneTests.Click<StartView>("Play");
            yield return GameSceneSteps.WaitForGame();
            var first = Object.FindFirstObjectByType<GameLifetimeScope>();
            var oldDriver = first.Container.Resolve<FixedTickDriver>();
            var oldSimulation = first.Container.Resolve<GameSimulation>();
            var oldOutput = first.Container.Resolve<IGameOutput>();
            WorldState lastA = null;
            int updatesA = 0;
            oldOutput.World.Subscribe(world =>
            {
                lastA = world;
                updatesA++;
            }).AddTo(_disposables);
            GameSceneSteps.DeliverOneDish(first.Container);
            new GamePlayer(first.Container).RunUntilRemaining(30);
            yield return ResultScreen.WaitUntilShown();

            Assert.That(first == null, Is.True, "A の Game Scope が残っています。");
            AssertSingleRoot(root);
            Assert.That(lastA.Status, Is.EqualTo(GameStatus.Finished));
            string qualityA = AssertResult(query, lastA.Statistics, initialBest, lastA.Statistics.Score, true);
            int updatesAtEnd = updatesA;
            var finishedA = oldSimulation.Current;

            // B：失敗1皿と、半端な品質の成功2皿。得点は A より必ず低い
            ResultScreen.ReturnToTitle();
            yield return WaitForTitle();
            _content = Content(25);
            StartSceneTests.Click<StartView>("Play");
            yield return GameSceneSteps.WaitForGame();
            AssertSingleRoot(root);
            Assert.That(query.TryGetLatest(out _), Is.False, "B を始めても A の結果が残っています。");
            var second = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
            var output = second.Resolve<IGameOutput>();
            Assert.That(second.Resolve<GameSimulation>(), Is.Not.SameAs(oldSimulation));
            Assert.That(output, Is.Not.SameAs(oldOutput));
            Assert.That(output.World.CurrentValue.Statistics.Score, Is.Zero);
            WorldState lastB = null;
            output.World.Subscribe(world => lastB = world).AddTo(_disposables);
            var qualities = new List<float>();
            output.Events.Subscribe(e =>
            {
                if (e is DeliverySucceeded delivery) qualities.Add(delivery.Quality);
            }).AddTo(_disposables);

            var player = new GamePlayer(second);
            player.PickUp();
            player.Deliver();
            for (int i = 0; i < 2; i++)
            {
                player.PickUp();
                player.MovePot(player.World.Fire.Position.X, player.World.Fire.Position.Z);
                player.SetPower(0.5f); // 見本の中火の帯に入る
                player.Advance(() => player.World.Order.Progress >= 0.5f, 120, "料理が半分まで進みません。");
                player.SetPower(0f);
                player.Deliver();
            }
            player.RunUntilRemaining(30);
            yield return ResultScreen.WaitUntilShown();

            AssertSingleRoot(root);
            Assert.That(lastB.Status, Is.EqualTo(GameStatus.Finished));
            GameStatistics a = lastA.Statistics, b = lastB.Statistics;
            Assert.That(b.Score, Is.Positive.And.LessThan(a.Score));
            Assert.That(b.SuccessCount, Is.Not.EqualTo(a.SuccessCount));
            Assert.That(b.FailureCount, Is.Not.EqualTo(a.FailureCount));
            Assert.That(b.AverageQuality, Is.Not.EqualTo(a.AverageQuality));
            Assert.That(b.PlayedTicks, Is.Not.EqualTo(a.PlayedTicks));
            // 平均品質は、成功した皿の品質の合計を、失敗した1皿も含む完了注文数で割る（D06 3章）
            Assert.That(qualities, Has.Count.EqualTo(2));
            Assert.That(b.AverageQuality, Is.EqualTo(qualities.Sum() / 3).Within(0.0001f), "B の平均品質");
            string qualityB = AssertResult(query, b, a.Score, a.Score, false);
            Assert.That(qualityB, Is.Not.EqualTo(qualityA));
            Assert.That(best.Get(), Is.EqualTo(a.Score));

            // A は終了しているので、Driver の停止が抜けていても Core の側で止まり、ここは落ちない。
            // 停止の抜けは、停止中に退出した営業へ再開要求を送る W30-02 で検出する
            for (int i = 0; i < 2; i++) oldDriver.Advance(1d / GameRules.TicksPerSecond);
            Assert.That(updatesA, Is.EqualTo(updatesAtEnd), "破棄した A の World が配信されました。");
            Assert.That(oldSimulation.Current, Is.SameAs(finishedA), "破棄した A の Core が更新されました。");
        }

        [UnityTest]
        public IEnumerator W30_02_停止中に退出して再入場しても結果を送らず旧い営業と時間設定が残らない()
        {
            // 効果音の素材は順に追加している。無い素材の警告だけは、最後の LogAssert で既知のものとして除く
            var missingAudio = new List<string>();
            void Record(string message, string stackTrace, LogType type)
            {
                if (type == LogType.Warning && message.StartsWith("音声素材が見つかりません", StringComparison.Ordinal))
                    missingAudio.Add(message);
            }
            Application.logMessageReceived += Record;
            _disposables.Add(Disposable.Create(() => Application.logMessageReceived -= Record));

            yield return SceneManager.LoadSceneAsync("Start", LoadSceneMode.Single);
            yield return WaitForTitle();
            var root = Object.FindFirstObjectByType<RootLifetimeScope>();
            var query = root.Container.Resolve<IResultQuery>();
            var best = root.Container.Resolve<IHighScoreReader>();
            int initialBest = best.Get();
            var time = (Time.timeScale, Time.fixedDeltaTime, Time.maximumDeltaTime);
            var sink = new CountingSink(root.Container.Resolve<IGameResultSink>());
            _content = Content(60, initialBest + 100);
            ProvideContent(sink);

            StartSceneTests.Click<StartView>("Play");
            yield return GameSceneSteps.WaitForGame();
            var first = Object.FindFirstObjectByType<GameLifetimeScope>();
            var game = first.Container;
            Assert.That(game.Resolve<IGameResultSink>(), Is.SameAs(sink), "結果の送信を数える差し替えが営業に届いていません。");
            GameSceneSteps.DeliverOneDish(game);
            var player = new GamePlayer(game);
            Assert.That(player.World.Statistics.Score, Is.GreaterThan(initialBest));
            player.PickUp();
            player.MovePot(player.World.Fire.Position.X, player.World.Fire.Position.Z);
            player.SetPower(0.5f);
            player.Advance(() => player.World.Order.Heating, 3, "2皿目の調理が始まりません。");
            var clip = Resources.Load<AudioClip>("Audio/" + AudioIds.Cooking);
            Assert.That(clip != null, Is.True);
            var cooking = root.GetComponentsInChildren<AudioSource>().Single(source => source.loop && source.clip == clip);
            Assert.That(cooking.isPlaying, Is.True);

            yield return GameSceneSteps.OpenPauseMenu(game);
            var effects = game.Resolve<BoardView>().GetComponentsInChildren<EntityView>()
                .Where(view => view.name.StartsWith("Effect.", StringComparison.Ordinal)).ToArray();
            Assert.That(effects, Is.Not.Empty, "退出するときに再生中の演出がありません。");
            var menu = game.Resolve<PauseMenuView>();
            var oldViews = new List<Component>(effects) { game.Resolve<BoardView>(), game.Resolve<HudView>(), menu };
            var output = game.Resolve<IGameOutput>();
            var closed = new List<string>();
            void Watch<T>(string name, Observable<T> stream) =>
                stream.Subscribe(_ => { }, _ => closed.Add(name)).AddTo(_disposables);
            Watch("World", output.World);
            Watch("Status", output.Status);
            Watch("Events", output.Events);
            Watch("Hud", game.Resolve<IHudHandler>().Hud);
            Watch("MenuOpen", game.Resolve<IHudHandler>().MenuOpen);
            Watch("Board", game.Resolve<IBoardHandler>().Board);
            Watch("Effects", game.Resolve<IEffectHandler>().Effects);
            Watch("CookingLoop", game.Resolve<IEffectHandler>().CookingLoop);
            var oldControl = game.Resolve<IGameControl>();
            var oldDriver = game.Resolve<FixedTickDriver>();
            var oldSimulation = game.Resolve<GameSimulation>();
            var paused = oldSimulation.Current;
            GameSceneSteps.ClickAtCenter(menu.ExitButton);
            yield return WaitForTitle();

            Assert.That(first == null, Is.True);
            AssertNothingRecorded();
            Assert.That(closed, Is.EquivalentTo(new[]
                { "World", "Status", "Events", "Hud", "MenuOpen", "Board", "Effects", "CookingLoop" }), "退出後に完了した配信");
            Assert.That(oldViews.Count(view => view != null), Is.Zero, "退出後に残った旧い View");
            AssertViews(0);
            Assert.That(Count<EntityView>(), Is.Zero);
            Assert.That(cooking.isPlaying, Is.False);
            AssertTime();

            // 遅れて届いた再開要求でも、旧い営業は動かない
            oldControl.Request(ControlRequest.Resume);
            for (int i = 0; i < 3; i++) oldDriver.Advance(1d / GameRules.TicksPerSecond);
            Assert.That(oldSimulation.Current, Is.SameAs(paused), "退出した営業の Core が更新されました。");
            Assert.That(paused.Status, Is.EqualTo(GameStatus.Paused));

            // Root の設定を購読していた旧い画面が残っていれば、破棄済みの部品に触れて例外になる
            var settings = root.Container.Resolve<ISettingsWriter>();
            float volume = root.Container.Resolve<ISettingsReader>().BgmVolume.CurrentValue;
            try
            {
                settings.SetBgmVolume(volume > 0.5f ? 0.25f : 0.75f);
            }
            finally
            {
                settings.SetBgmVolume(volume);
            }
            foreach (string message in missingAudio) LogAssert.Expect(LogType.Warning, message);
            LogAssert.NoUnexpectedReceived();

            StartSceneTests.Click<StartView>("Play");
            yield return GameSceneSteps.WaitForGame();
            var second = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
            var world = second.Resolve<IGameOutput>().World;
            Assert.That(world.CurrentValue.Status, Is.EqualTo(GameStatus.Running));
            Assert.That(world.CurrentValue.Statistics.Score, Is.Zero);
            Assert.That(world.CurrentValue.Pot.HasOrder, Is.False);
            Assert.That(world.CurrentValue.Fire.Power, Is.Zero);
            Assert.That(second.Resolve<PauseMenuView>().IsVisible, Is.False);
            AssertViews(1);
            long ticks = world.CurrentValue.Statistics.PlayedTicks;
            yield return GameSceneSteps.WaitUntil(() => world.CurrentValue.Statistics.PlayedTicks > ticks,
                "再入場した営業が進みません。");
            AssertTime();
            AssertNothingRecorded();

            void AssertNothingRecorded()
            {
                Assert.That(sink.Submits, Is.Zero, "途中退出した営業の結果が送られました。");
                Assert.That(query.TryGetLatest(out _), Is.False);
                Assert.That(best.Get(), Is.EqualTo(initialBest));
            }

            void AssertTime() => Assert.That((Time.timeScale, Time.fixedDeltaTime, Time.maximumDeltaTime),
                Is.EqualTo(time), "時間設定が営業の前に戻っていません。");
        }

        static GameContent Content(decimal durationSec, int? baseScore = null)
        {
            var data = GameSceneSteps.SampleData();
            data.Balance.Core.Session.DurationSec = durationSec;
            if (baseScore.HasValue) data.Balance.Core.Dishes[0].BaseScore = baseScore.Value;
            return new GameContent(data, "normal");
        }

        // Game Scope だけに、その時点の _content を渡す
        void ProvideContent(IGameResultSink sink = null) => _disposables.Add(LifetimeScope.Enqueue(builder =>
        {
            if (!builder.Exists(typeof(GameSimulation), false)) return;
            builder.RegisterInstance<IGameRulesProvider>(_content);
            builder.RegisterInstance(_content.Catalog);
            if (sink != null) builder.RegisterInstance<IGameResultSink>(sink);
        }));

        // Root の保持している結果、実 Handler の値、画面の各欄の文字を、営業の最後の成績と照らす
        static string AssertResult(IResultQuery query, GameStatistics expected, int previousBest, int currentBest, bool isNewRecord)
        {
            Assert.That(query.TryGetLatest(out var snapshot), Is.True);
            var handler = Object.FindFirstObjectByType<ResultLifetimeScope>().Container.Resolve<IResultHandler>();
            Assert.That(handler.TryGetLatest(out var display), Is.True);
            Check("IResultQuery", snapshot.Result.Statistics, snapshot.HighScore);
            Check("IResultHandler", display.Statistics, display.HighScore);
            Assert.That(ResultScreen.Value("Score"), Is.EqualTo(expected.Score.ToString()), "画面の得点");
            Assert.That(ResultScreen.Value("Success"), Is.EqualTo(expected.SuccessCount.ToString()), "画面の成功数");
            Assert.That(ResultScreen.Value("Failure"), Is.EqualTo(expected.FailureCount.ToString()), "画面の失敗数");
            Assert.That(ResultScreen.Value("AverageQuality"), Is.EqualTo(display.AverageQualityText), "画面の平均品質");
            Assert.That(ResultScreen.Value("HighScore"), Is.EqualTo(currentBest.ToString()), "画面の最高得点");
            return display.AverageQualityText;

            void Check(string source, GameStatistics actual, HighScoreUpdate highScore)
            {
                Assert.That(actual.Score, Is.EqualTo(expected.Score), source);
                Assert.That(actual.SuccessCount, Is.EqualTo(expected.SuccessCount), source);
                Assert.That(actual.FailureCount, Is.EqualTo(expected.FailureCount), source);
                Assert.That(actual.AverageQuality, Is.EqualTo(expected.AverageQuality), source);
                Assert.That(actual.PlayedTicks, Is.EqualTo(expected.PlayedTicks), source);
                Assert.That(highScore.Previous, Is.EqualTo(previousBest), source);
                Assert.That(highScore.Current, Is.EqualTo(currentBest), source);
                Assert.That(highScore.IsNewRecord, Is.EqualTo(isNewRecord), source);
            }
        }

        static void AssertSingleRoot(RootLifetimeScope root) =>
            Assert.That(Object.FindObjectsByType<RootLifetimeScope>(FindObjectsSortMode.None), Is.EqualTo(new[] { root }));

        static void AssertViews(int expected)
        {
            Assert.That(Count<BoardView>(), Is.EqualTo(expected), nameof(BoardView));
            Assert.That(Count<HudView>(), Is.EqualTo(expected), nameof(HudView));
            Assert.That(Count<PauseMenuView>(), Is.EqualTo(expected), nameof(PauseMenuView));
        }

        static int Count<T>() where T : Object =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        // StubRoundTripTests の手順と同じ
        static IEnumerator WaitForTitle()
        {
            yield return GameSceneSteps.WaitUntil(() => Object.FindFirstObjectByType<StartView>() != null,
                "タイトル画面が開きません。");
            yield return null;
            yield return StartSceneTests.WaitForTitleButtons();
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Count(e => e.isActiveAndEnabled),
                Is.EqualTo(1), "タイトル画面で有効な EventSystem は1つ");
        }

        // 送られた回数を数えてから、Root の実物に渡す
        sealed class CountingSink : IGameResultSink
        {
            readonly IGameResultSink _inner;
            public int Submits { get; private set; }

            public CountingSink(IGameResultSink inner) => _inner = inner;

            public void Submit(GameOutcome outcome)
            {
                Submits++;
                _inner.Submit(outcome);
            }
        }

        // 結果画面（ResultView）の操作と、表示している文字の読み取り
        static class ResultScreen
        {
            static ResultView View => Object.FindFirstObjectByType<ResultView>();

            internal static IEnumerator WaitUntilShown()
            {
                yield return GameSceneSteps.WaitUntil(() => SceneManager.GetActiveScene().name == "Result" && View != null,
                    "結果画面が開きません。");
                yield return null; // 表示値の反映と、ボタンのレイキャストが有効になるまで待つ
            }

            internal static string Value(string name)
            {
                var text = View.GetComponentsInChildren<TMPro.TMP_Text>().SingleOrDefault(t => t.name == name);
                Assert.That(text != null, Is.True, $"結果画面に {name} の文字（TMP_Text）がありません。");
                return text.text;
            }

            internal static void ReturnToTitle() =>
                GameSceneSteps.ClickAtCenter(View.GetComponentInChildren<Button>());
        }
    }
}
