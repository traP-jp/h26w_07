using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using Hackathon26Win07.Result;
using Hackathon26Win07.Settings;
using Hackathon26Win07.Start;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // 本番のシーンの移動と Root の音声で、営業中の BGM が鳴る期間を確かめる（W91）。
    public sealed class GameBgmPlayModeTests
    {
        // 入れ子の待ちの中で失敗しても、登録と購読を後のテストに残さない
        CompositeDisposable _disposables;
        RootLifetimeScope _root;
        AudioClip _kitchen;
        // シーンが読み込まれた時点（その画面が出る前）に、BGM が鳴っていたか
        List<(string Scene, bool Playing)> _loaded;

        [SetUp]
        public void SetUp() => _disposables = new CompositeDisposable();

        [TearDown]
        public void TearDown() => _disposables.Dispose();

        [UnityTearDown]
        public IEnumerator CloseScenes() => GameSceneSteps.CloseScenes();

        [UnityTest, Category("W91"), Description("W91-04")]
        public IEnumerator W91_04_開店前からループで鳴り_結果画面が出る前に止まり_次の営業は頭から鳴る()
        {
            yield return OpenTitle(durationSec: 15);
            Assert.That(KitchenSources().Any(source => source.isPlaying), Is.False, "タイトルでは鳴らさない");

            StartSceneTests.Click<StartView>("Play");
            yield return WaitForBgm();
            var game = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
            Assert.That(game.Resolve<IGameOutput>().World.CurrentValue.OpeningTicks, Is.Positive, "開店前から鳴っていません。");
            var bgm = KitchenSources().Single();

            yield return GameSceneSteps.WaitForGame();
            yield return SeekToMiddle(bgm);
            Assert.That(bgm.isPlaying, Is.True);
            new GamePlayer(game).RunUntilRemaining(0);
            yield return GameSceneSteps.WaitUntil(() => SceneManager.GetActiveScene().name == "Result" &&
                Object.FindFirstObjectByType<ResultView>() != null, "結果画面が開きません。");
            AssertStoppedBeforeShown("Result");
            yield return null; // ボタンのレイキャストが有効になるまで待つ
            Assert.That(bgm.isPlaying, Is.False, "結果画面で鳴っています。");

            GameSceneSteps.ClickAtCenter(Object.FindFirstObjectByType<ResultView>().GetComponentInChildren<Button>());
            yield return WaitForTitle();
            Assert.That(bgm.isPlaying, Is.False, "タイトルで鳴っています。");

            StartSceneTests.Click<StartView>("Play");
            yield return WaitForBgm();
            game = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
            Assert.That(game.Resolve<IGameOutput>().World.CurrentValue.OpeningTicks, Is.Positive);
            Assert.That(KitchenSources(), Is.EqualTo(new[] { bgm }), "再生先が増えています。");
            Assert.That(bgm.time, Is.LessThan(_kitchen.length / 4), "前の営業の続きから鳴っています。");
        }

        [UnityTest, Category("W91"), Description("W91-05")]
        public IEnumerator W91_05_一時停止と設定の間も続き_音量が変わり_途中退出で止まる()
        {
            yield return OpenTitle(durationSec: 60);
            StartSceneTests.Click<StartView>("Play");
            yield return WaitForBgm();
            var bgm = KitchenSources().Single();
            yield return GameSceneSteps.WaitForGame();
            var game = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
            yield return SeekToMiddle(bgm);

            yield return GameSceneSteps.OpenPauseMenu(game);
            yield return AssertKeepsPlaying(bgm, "一時停止中");
            var menu = game.Resolve<PauseMenuView>();
            GameSceneSteps.ClickAtCenter(menu.SettingsButton);
            var screen = game.Resolve<ISettingsScreen>();
            Assert.That(screen.IsOpen.CurrentValue, Is.True);
            yield return AssertKeepsPlaying(bgm, "設定を開いている間");

            float volume = _root.Container.Resolve<ISettingsReader>().BgmVolume.CurrentValue;
            var slider = game.Resolve<SettingsView>().GetComponentsInChildren<Slider>().Single(s => s.name == "Bgm");
            // 入れ子の待ちの中の失敗では finally が動かないので、待たない範囲だけを囲む
            try
            {
                float changed = volume < 0.5f ? 0.75f : 0.25f;
                slider.value = changed;
                Assert.That(bgm.volume, Is.EqualTo(changed).Within(0.001f));
                Assert.That(bgm.isPlaying, Is.True);
            }
            finally
            {
                var settings = _root.Container.Resolve<ISettingsWriter>();
                settings.SetBgmVolume(volume);
                settings.Save();
            }

            GameSceneSteps.ClickAtCenter(GameSceneSteps.SettingsButton(game, "Close"));
            Assert.That(screen.IsOpen.CurrentValue, Is.False);
            yield return null;
            GameSceneSteps.ClickAtCenter(menu.ResumeButton);
            var status = game.Resolve<IGameStatusReader>().Status;
            yield return GameSceneSteps.WaitUntil(() => status.CurrentValue == GameStatus.Running, "営業が再開しません。");
            yield return AssertKeepsPlaying(bgm, "再開の後");
            Assert.That(bgm.time, Is.GreaterThanOrEqualTo(_kitchen.length / 4), "再開で頭から鳴らし直しています。");

            yield return GameSceneSteps.OpenPauseMenu(game);
            _loaded.Clear();
            GameSceneSteps.ClickAtCenter(menu.ExitButton);
            yield return WaitForTitle();
            AssertStoppedBeforeShown("Start");
            Assert.That(bgm.isPlaying, Is.False, "途中退出の後も鳴っています。");
        }

        // タイトルを開き、この後に入る Game の Scope だけに、開店前のある W38 の見本を渡す
        IEnumerator OpenTitle(decimal durationSec)
        {
            var data = GameSceneSteps.SampleData();
            data.Balance.Core.Session.DurationSec = durationSec;
            data.Balance.Core.Opening.Sec = 2.5m; // 見本は 0 秒で、開店前がない
            var content = new GameContent(data, "normal");
            _disposables.Add(LifetimeScope.Enqueue(builder =>
            {
                if (!builder.Exists(typeof(GameSimulation), false)) return;
                builder.RegisterInstance<IGameRulesProvider>(content);
                builder.RegisterInstance(content.Catalog);
            }));

            yield return SceneManager.LoadSceneAsync("Start", LoadSceneMode.Single);
            yield return WaitForTitle();
            _root = Object.FindFirstObjectByType<RootLifetimeScope>();
            _kitchen = Resources.Load<AudioClip>("Audio/" + AudioIds.KitchenBgm);
            Assert.That(_kitchen != null, Is.True);

            _loaded = new List<(string Scene, bool Playing)>();
            UnityAction<Scene, LoadSceneMode> record = (scene, _) =>
                _loaded.Add((scene.name, KitchenSources().Any(source => source.isPlaying)));
            SceneManager.sceneLoaded += record;
            _disposables.Add(Disposable.Create(() => SceneManager.sceneLoaded -= record));
        }

        AudioSource[] KitchenSources() => _root.GetComponentsInChildren<AudioSource>()
            .Where(source => source.loop && source.clip == _kitchen).ToArray();

        // 先読みしない Streaming なので、鳴り始めは同じフレームとは限らない
        IEnumerator WaitForBgm() => GameSceneSteps.WaitUntil(() =>
        {
            var scope = Object.FindFirstObjectByType<GameLifetimeScope>();
            return scope != null && scope.Container != null && KitchenSources().Any(source => source.isPlaying);
        }, "営業中の BGM が鳴りません。");

        // 頭から鳴らし直したことを、再生位置で見分けられるようにする
        IEnumerator SeekToMiddle(AudioSource bgm)
        {
            bgm.time = _kitchen.length / 2;
            yield return GameSceneSteps.WaitUntil(() => bgm.time >= _kitchen.length / 4, "再生位置が変わりません。");
        }

        static IEnumerator AssertKeepsPlaying(AudioSource bgm, string when)
        {
            for (int i = 0; i < 5; i++)
            {
                Assert.That(bgm.isPlaying, Is.True, when);
                yield return null;
            }
        }

        void AssertStoppedBeforeShown(string scene) =>
            Assert.That(_loaded.Last(), Is.EqualTo((scene, false)), $"{scene} が出る前に止まっていません。");

        static IEnumerator WaitForTitle()
        {
            yield return GameSceneSteps.WaitUntil(() => SceneManager.GetActiveScene().name == "Start" &&
                Object.FindFirstObjectByType<StartView>() != null, "タイトル画面が開きません。");
            yield return StartSceneTests.WaitForTitleButtons();
        }
    }
}
