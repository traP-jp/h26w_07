#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeI;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure;
using Hackathon26Win07.Infrastructure.Content;
using Hackathon26Win07.Result;
using Hackathon26Win07.Settings;
using NUnit.Framework;
using R3;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEditor;
using UnityEditor.SceneManagement;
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
    public sealed class GameScopeIntegrationTests
    {
        // 画面遷移と記録の副作用だけを捕捉し、結果の受理判定は実際の W21 に通す。
        sealed class RootProbe : IGameSessionRegistry, ISceneNavigator, IHighScoreWriter, IDisposable
        {
            public readonly ResultApplication Results;
            public readonly List<Guid> Begun = new List<Guid>();
            public readonly List<Guid> Ended = new List<Guid>();
            public int Starts;
            public UniTaskCompletionSource<SceneTransitionResult> PendingStart;
            public IInputSessionWriter InputWriter;
            public int Records;
            public int ResultScenes;
            public UniTaskCompletionSource<SceneTransitionResult> PendingResult;
            public readonly Queue<SceneTransitionResult> Transitions = new();

            public RootProbe(float seconds = 0f) => Results = new ResultApplication(this, this, seconds);

            public void Dispose() => Results.Dispose();

            public void Begin(Guid id)
            {
                Begun.Add(id);
                Results.Begin(id);
            }

            public void End(Guid id)
            {
                Ended.Add(id);
                Results.End(id);
            }

            public HighScoreUpdate Submit(int score)
            {
                Records++;
                return new HighScoreUpdate(0, score, score > 0, false);
            }

            public UniTask<SceneTransitionResult> GoToStartAsync(CancellationToken ct)
            {
                Starts++;
                return PendingStart?.Task ?? UniTask.FromResult(SceneTransitionResult.Success);
            }

            public UniTask<SceneTransitionResult> GoToResultAsync(CancellationToken ct)
            {
                ResultScenes++;
                if (PendingResult != null) return PendingResult.Task;
                return UniTask.FromResult(Transitions.Count > 0
                    ? Transitions.Dequeue() : SceneTransitionResult.Success);
            }

            public UniTask<SceneTransitionResult> GoToGameAsync(CancellationToken ct) => throw new NotSupportedException();
        }

        readonly List<Scene> scenes = new List<Scene>();
        Scene previous;
        RootProbe root;
        GameLifetimeScope scope;
        PauseMenuView menu;
        SettingsView settings;

        [SetUp]
        public void SetUp()
        {
            previous = SceneManager.GetActiveScene();
            root = new RootProbe();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SceneManager.SetActiveScene(previous);
            // Additive で Game を開くと、待機用のリスナーは本番のものに交代する。
            // Game を閉じる前に戻し、次の試験がシーンを読み込むまで音の出力先を保つ。
            GameSceneSteps.PlaceTestListener(scenes.ToArray());
            foreach (var scene in scenes)
                if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            scenes.Clear();
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)
                .Count(listener => listener.isActiveAndEnabled), Is.EqualTo(1), "営業の試験終了後のリスナー数");
            root.Dispose();
        }

        T Get<T>() => scope.Container.Resolve<T>();

        void Build(GameContent content = null, Action<StageLayout> configure = null, IAudioOutput audio = null)
        {
            var scene = SceneManager.CreateScene($"W33-{Guid.NewGuid():N}");
            scenes.Add(scene);
            SceneManager.SetActiveScene(scene);
            var go = new GameObject("Game");
            go.SetActive(false);
            var stage = go.AddComponent<StageLayout>();
            stage.SetPort(0, new Vector2(0, 4));
            configure?.Invoke(stage);
            using var serialized = new SerializedObject(stage);
            foreach (string name in new[] { "pot", "fire", "bugPrefab", "icePrefab", "oilPrefab" })
            {
                var shape = new GameObject(name).AddComponent<HitShapeAuthoring>();
                serialized.FindProperty(name).objectReferenceValue = shape;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            StartScope(go, content, audio);
        }

        static int CountActiveListeners() => Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)
            .Count(listener => listener.isActiveAndEnabled);

        void StartScope(GameObject go, GameContent content, IAudioOutput audio = null)
        {
            var camera = new GameObject("Camera", typeof(Camera)) { tag = "MainCamera" };
            // 再入場時は前の試験シーンが残るため、有効なリスナーがない場合だけ補う。
            if (CountActiveListeners() == 0)
                camera.AddComponent<AudioListener>();
            new GameObject("Board", typeof(BoardView));
            HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            menu = HudPresenterTests.Instantiate<PauseMenuView>(HudPresenterTests.PauseMenuPrefabPath);
            settings = Object.Instantiate(Resources.Load<GameObject>("SettingsView")).GetComponent<SettingsView>();
            scope = go.AddComponent<GameLifetimeScope>();
            using (LifetimeScope.Enqueue(builder =>
            {
                builder.RegisterInstance<IGameSessionRegistry>(root);
                builder.RegisterInstance(root.Results).As<IGameResultSink, IResultTransitionRetry>();
                builder.RegisterInstance<ISceneNavigator>(root);
                if (root.InputWriter != null) builder.RegisterInstance<IInputSessionWriter>(root.InputWriter);
                if (audio != null) builder.RegisterInstance<IAudioPlayer>(new AudioPlayer(audio));
                if (content != null)
                {
                    builder.RegisterInstance<IGameRulesProvider>(content);
                    builder.RegisterInstance(content.Catalog);
                }
            }))
                go.SetActive(true);
            Assert.That(Get<IGameOutput>(), Is.SameAs(Get<IGameStatusReader>()));
            Assert.That(Get<IGameOutput>().World.CurrentValue.Statistics.PlayedTicks, Is.Zero);
            Assert.That(Get<BoardPresenter>().TryGetView("pot", out _), Is.True);
            Assert.That(Get<LayoutRule>().Ports[0].Z, Is.EqualTo(4));
            Assert.That(Get<IBoardHandler>().Board.CurrentValue.Ports[0].Position.Z, Is.EqualTo(4));
            Assert.That(root.Begun.Count, Is.EqualTo(scenes.Count));
        }

        // W33-02・03。実 AudioPlayer が読む ID のうち未配置のものだけに検証用の仮音を置く。
        public sealed class OrderSounds : IPrebuildSetup, IPostBuildCleanup
        {
            const string Prefix = "Assets/Tests/Editor/W33_Audio_";
            const string Sample = "Assets/Audio/Resources/Audio/placeholder_se.wav";

            public void Setup()
            {
                var ids = new[] { AudioIds.OrderArrived, AudioIds.DishPickedUp, AudioIds.DeliverySucceeded };
                var missing = ids.Where(id => Resources.Load<AudioClip>("Audio/" + id) == null).ToArray();
                if (missing.Length == 0) return;
                var folder = Prefix + Guid.NewGuid().ToString("N");
                var paths = missing.Select(id => folder + "/Resources/Audio/" + id + ".wav").ToArray();
                SessionState.SetString(typeof(OrderSounds).FullName, folder);
                foreach (var path in paths) System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                AssetDatabase.Refresh();
                foreach (var path in paths)
                    if (!AssetDatabase.CopyAsset(Sample, path)) throw new InvalidOperationException(path);
            }

            public void Cleanup()
            {
                var key = typeof(OrderSounds).FullName;
                var folder = SessionState.GetString(key, "");
                if (!folder.StartsWith(Prefix, StringComparison.Ordinal) ||
                    !Guid.TryParseExact(folder.Substring(Prefix.Length), "N", out _)) return;
                if (!AssetDatabase.DeleteAsset(folder)) throw new InvalidOperationException(folder);
                SessionState.EraseString(key);
            }
        }

        sealed class AudioProbe : IAudioOutput
        {
            public readonly List<AudioClip> Played = new List<AudioClip>();
            // ループ出力の呼び出し順を記録する。停止は null。
            public readonly List<AudioClip> LoopChanges = new List<AudioClip>();
            public void PlaySe(AudioClip clip) => Played.Add(clip);
            public void PlayBgm(AudioClip clip) { }
            public void StopBgm() { }
            public void StartLoopSe(AudioClip clip) => LoopChanges.Add(clip);
            public void StopLoopSe() => LoopChanges.Add(null);
        }

        [UnityTest, PrebuildSetup(typeof(OrderSounds)), PostBuildCleanup(typeof(OrderSounds))]
        public IEnumerator W33_03_実入力で一皿を納品して一度だけ加点と成功音を受け取り退出する()
        {
            var input = new InputTestFixture();
            input.Setup();
            try
            {
                var keyboard = InputSystem.AddDevice<Keyboard>();
                var mouse = InputSystem.AddDevice<Mouse>();
                var sound = Resources.Load<AudioClip>("Audio/" + AudioIds.DeliverySucceeded);
                Assert.That(sound, Is.Not.Null);
                var audio = new AudioProbe();
                var sample = ContentData.Read(ReadSample);
                sample.Balance.Core.Session.DurationSec = 15;
                Build(new GameContent(sample, "normal"), stage =>
                {
                    stage.PotSpawn = stage.FireSpawn = new Vector2(0.5f, 4);
                    stage.SetPort(4, new Vector2(12, 4));
                }, audio);
                yield return null;

                var driver = Get<FixedTickDriver>();
                var output = Get<IGameOutput>();
                var reader = Get<IInputSessionReader>();
                var hud = Get<HudView>();
                int completed = 0, delivered = 0;
                var scores = new List<int>();
                using var changes = output.World.Select(w => w.Statistics.Score).DistinctUntilChanged().Subscribe(scores.Add);
                using var events = output.Events.Subscribe(e =>
                {
                    if (e is DishCompleted) completed++;
                    if (e is DeliverySucceeded) delivered++;
                });

                // フレームレートによらず、入力を配信した後で実 Driver を1 Tickずつ進める。
                WorldState World() => output.World.CurrentValue;
                void Tick() => driver.Advance(1d / GameRules.TicksPerSecond);
                void Keys(params Key[] keys)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                    InputSystem.Update();
                    Tick();
                }

                Tick();
                Assert.That(World().Order.Arrived, Is.True);
                Assert.That(World().Pot.HasOrder, Is.False);
                Assert.That(World().Statistics.Score, Is.Zero);
                Keys(Key.LeftShift);
                Assert.That(World().Pot.HasOrder, Is.True);
                Keys();

                float sensitivity = Get<ISettingsReader>().WheelSensitivity.CurrentValue;
                float notches = 0.5f / (sensitivity * GameInputPresenter.PowerPerWheelNotch);
                input.Set(mouse.scroll, new Vector2(0, notches), queueEventOnly: true);
                InputSystem.Update();
                Tick();
                Assert.That(World().Fire.Power, Is.EqualTo(0.5f).Within(0.001f));
                for (int i = 0; i < 3 * GameRules.TicksPerSecond && completed == 0; i++) Tick();
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(World().Pot.HasOrder, Is.True);
                Assert.That(World().Statistics.Score, Is.Zero);

                Keys(Key.D);
                for (int i = 0; i < 2 * GameRules.TicksPerSecond && World().Pot.Position.X < 11.45f; i++) Tick();
                Keys();
                Assert.That(World().Pot.Position.X, Is.EqualTo(11.5f).Within(0.01f));
                Assert.That(World().Order.Progress, Is.GreaterThanOrEqualTo(1f));
                Assert.That(World().Statistics.SuccessCount, Is.Zero);
                // 注文到着・受取・完成などの音が配置済みでも、納品成功音だけを数える。
                int DeliverySoundCount() => audio.Played.Count(clip => clip == sound);
                Assert.That(DeliverySoundCount(), Is.Zero);
                var order = World().Order;
                var destination = Get<LayoutRule>().Ports[order.DeliveryPortIndex];
                Keys(Key.LeftShift);
                Assert.That(World().Pot.HasOrder, Is.False);
                // 公開状態が先に空鍋へ切り替わっても、直前の皿が指定した箱まで届く。
                var flight = Get<BoardView>().GetComponentsInChildren<EntityView>()
                    .Single(e => e.name == "Effect.DeliverySucceeded");
                Assert.That(flight.SlotId, Is.EqualTo(GameSlotIds.DishDone(order.DishId)));
                Assert.That(DeliverySoundCount(), Is.Zero, "納品音は料理が箱に着くまで鳴らさない");
                Get<EffectPresenter>().Advance(DeliveryTiming.LandingSeconds);
                var projection = new StageProjection(Get<PresentationCatalog>().Stage);
                var target = projection.ToWorld(new Vector2(destination.X, destination.Z));
                Assert.That(Vector2.Distance(flight.transform.position, target), Is.LessThan(0.001f));
                int score = World().Statistics.Score;
                Assert.That(score, Is.Positive);
                Keys();
                for (int i = 0; i < 10; i++) Tick();
                Assert.That(World().Statistics.Score, Is.EqualTo(score));
                Assert.That(World().Statistics.SuccessCount, Is.EqualTo(1));
                Assert.That(delivered, Is.EqualTo(1));
                Assert.That(scores, Is.EqualTo(new[] { 0, score }));
                Assert.That(hud.ScoreText.text, Is.EqualTo("0"), "納品イベント直後は加点前の値で始める");
                hud.Advance(DeliveryTiming.LandingSeconds + 0.156f);
                Assert.That(hud.ScoreText.text, Is.EqualTo(score.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                Assert.That(DeliverySoundCount(), Is.EqualTo(1));
                Assert.That(Get<IHudHandler>().Hud.CurrentValue.Score, Is.EqualTo(score));

                int playedBeforeExit = audio.Played.Count;
                driver.Exit();
                Assert.That(root.Ended, Is.EqualTo(root.Begun));
                var before = World();
                string displayed = hud.ScoreText.text;
                Assert.That(Get<BoardPresenter>().TryGetView("pot", out var pot), Is.True);
                var position = pot.transform.position;
                Keys(Key.A, Key.LeftShift);
                Assert.That(pot.transform.position, Is.EqualTo(position));
                Assert.That(reader.TryTake(out _), Is.False);
                Assert.That(World(), Is.SameAs(before));
                Assert.That(hud.ScoreText.text, Is.EqualTo(displayed));
                Assert.That(audio.Played.Count, Is.EqualTo(playedBeforeExit));
            }
            finally
            {
                scope?.Dispose();
                input.TearDown();
            }
        }

        const string PortScene = "Hackathon26Win07.Tests.EditMode.PortSceneSetup";

        [UnityTest, PrebuildSetup(PortScene), PostBuildCleanup(PortScene)]
        public IEnumerator W33_07_保存前の受取口では受け取れない() => CheckSavedPort(false);

        [UnityTest, PrebuildSetup(PortScene), PostBuildCleanup(PortScene)]
        public IEnumerator W33_07_保存した印の位置で受け取れる() => CheckSavedPort(true);

        IEnumerator CheckSavedPort(bool moveToNewPort)
        {
            var path = SessionState.GetString(PortScene, "");
            Assert.That(path, Is.Not.Empty);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            var scene = SceneManager.GetSceneByPath(path);
            scenes.Add(scene);
            SceneManager.SetActiveScene(scene);
            var stage = scene.GetRootGameObjects().Single(o => o.GetComponent<StageLayout>() != null);
            StartScope(stage, new GameContent(ContentData.Read(ReadSample), "normal"));
            Assert.That(Get<LayoutRule>().Ports[0], Is.EqualTo(new Vec2(0, 4)));
            Assert.That(Get<HitShapeSet>().Port.Radius, Is.EqualTo(0.35f));
            yield return null;

            var driver = Get<FixedTickDriver>();
            var writer = Get<IInputSessionWriter>();
            var world = Get<IGameOutput>().World;
            const double period = 1d / GameRules.TicksPerSecond;
            driver.Advance(period);
            Assert.That(world.CurrentValue.Order.Arrived, Is.True);
            Assert.That(world.CurrentValue.Order.PickupPortIndex, Is.Zero);
            var projection = new StageProjection(Get<PresentationCatalog>().Stage);
            var expected = projection.ToWorld(new Vector2(0, 4));
            var board = Get<BoardPresenter>();
            Assert.That(board.TryGetView("port.0", out var box), Is.True);
            Assert.That(Vector2.Distance(box.transform.position, expected), Is.LessThan(0.0001f));
            Assert.That(board.TryGetView("port.0.marker", out _), Is.True);
            Assert.That(board.TryGetView("port.0.highlight", out _), Is.False);
            Assert.That(board.TryGetView("ingredients", out var ingredients), Is.True);
            Assert.That(Vector2.Distance(ingredients.transform.position, expected), Is.LessThan(0.0001f));
            string delivery = $"port.{world.CurrentValue.Order.DeliveryPortIndex}.marker";
            Assert.That(board.TryGetView(delivery, out var arrow), Is.True);

            Assert.That(world.CurrentValue.Pot.Position, Is.EqualTo(new Vec2(0.5f, 5)));
            if (moveToNewPort)
            {
                writer.SetPotMove(new Vector2F(0, -1));
                for (int i = 0; i < GameRules.TicksPerSecond / 6; i++) driver.Advance(period);
                writer.SetPotMove(default);
                Assert.That(world.CurrentValue.Pot.Position.Z, Is.EqualTo(4).Within(0.001f));
            }
            writer.PressInteract();
            driver.Advance(period);
            Assert.That(world.CurrentValue.Pot.HasOrder, Is.EqualTo(moveToNewPort));
            Assert.That(board.TryGetView("port.0.marker", out _), Is.EqualTo(!moveToNewPort));
            Assert.That(board.TryGetView(delivery, out var remaining), Is.True);
            Assert.That(remaining, Is.SameAs(arrow));
        }

        static byte[] ReadSample(string file) =>
            Resources.Load<TextAsset>("W38/" + System.IO.Path.GetFileNameWithoutExtension(file)).bytes;

        [UnityTest]
        public IEnumerator W33_06_適温帯Aの中では調理が進む() => CheckTargetBand(125, 150, true);

        [UnityTest]
        public IEnumerator W33_06_適温帯Bより低いと調理が進まない() => CheckTargetBand(145, 155, false);

        IEnumerator CheckTargetBand(float min, float max, bool shouldProgress)
        {
            // 難易度設定のない一品の見本は受取口が先頭で固定。起動前に中火の上下限だけ異なる入力を用意する。
            var balance = ContentData.Read(ReadSample).Balance;
            balance.Core.HeatLevels.Mid.MinTemp = min;
            balance.Core.HeatLevels.Mid.MaxTemp = max;
            var bytes = ContentJson.ToBytes(balance);
            var data = ContentData.Read(file => file == ContentFiles.Balance ? bytes : ReadSample(file));
            Build(new GameContent(data, "normal"), stage =>
            {
                stage.PotSpawn = stage.FireSpawn = new Vector2(0.5f, 4);
            });
            yield return null;

            var writer = Get<IInputSessionWriter>();
            var driver = Get<FixedTickDriver>();
            var world = Get<IGameOutput>().World;
            const double period = 1d / GameRules.TicksPerSecond;
            writer.SetPowerTarget(0.5f);
            driver.Advance(period);
            Assert.That(world.CurrentValue.Order.Arrived, Is.True);
            writer.PressInteract();
            driver.Advance(period);
            Assert.That(world.CurrentValue.Pot.HasOrder, Is.True);
            Assert.That(world.CurrentValue.Order.Progress, Is.Zero);

            driver.Advance(period);
            var state = world.CurrentValue;
            Assert.That(state.Order.DishId, Is.EqualTo("fried_rice"));
            Assert.That(state.Order.StepId, Is.EqualTo("fry"));
            Assert.That(state.Pot.Position, Is.EqualTo(new Vec2(0.5f, 4)));
            Assert.That(state.Fire.Position, Is.EqualTo(state.Pot.Position));
            Assert.That(state.Fire.Power, Is.EqualTo(0.5f));
            Assert.That(state.Pot.Temperature, Is.EqualTo(137.5f));
            if (shouldProgress) Assert.That(state.Order.Progress, Is.Positive);
            else Assert.That(state.Order.Progress, Is.Zero);

            var hud = Get<IHudHandler>().Hud.CurrentValue;
            Assert.That(hud.HasTargetBand, Is.True);
            Assert.That(hud.TargetMinTemperature, Is.EqualTo(min));
            Assert.That(hud.TargetMaxTemperature, Is.EqualTo(max));
            var band = Get<HudView>().TargetBand;
            Assert.That(band.gameObject.activeSelf, Is.True);
            Assert.That(band.anchorMin.y, Is.EqualTo(min / 250f).Within(0.0001f));
            Assert.That(band.anchorMax.y, Is.EqualTo(max / 250f).Within(0.0001f));
        }

        [UnityTest]
        public IEnumerator W33_06_許容幅内は端数だけ進むTickも調理音が続き_範囲外で止まる()
        {
            var clip = Resources.Load<AudioClip>("Audio/" + AudioIds.Cooking);
            Assert.That(clip, Is.Not.Null);
            var audio = new AudioProbe();
            var data = ContentData.Read(ReadSample);
            // W38 の中火は 120〜145℃。この試験だけ 115〜160℃ で調理が進む。
            data.Balance.Core.Cooking = new CookingData
            {
                LowToleranceTemp = 5, LowSpeedPct = 50, HighToleranceTemp = 15
            };
            Build(new GameContent(data, "normal"), stage =>
            {
                stage.PotSpawn = stage.FireSpawn = new Vector2(0.5f, 4);
            }, audio);
            yield return null;

            var writer = Get<IInputSessionWriter>();
            var driver = Get<FixedTickDriver>();
            var world = Get<IGameOutput>().World;
            void Tick(float power)
            {
                writer.SetPowerTarget(power);
                driver.Advance(1d / GameRules.TicksPerSecond);
            }

            Tick(0.4f);
            writer.PressInteract();
            Tick(0.4f);
            Assert.That(world.CurrentValue.Pot.HasOrder, Is.True);
            Assert.That(audio.LoopChanges, Is.Empty);

            Tick(0.4f);
            Assert.That(world.CurrentValue.Pot.Temperature, Is.EqualTo(115f));
            Assert.That(world.CurrentValue.Order.Progress, Is.Zero);
            Assert.That(audio.LoopChanges, Is.EqualTo(new[] { clip }));
            Tick(0.4f);
            var progress = world.CurrentValue.Order.Progress;
            Assert.That(progress, Is.Positive);
            Tick(0.4f);
            Assert.That(world.CurrentValue.Order.Progress, Is.EqualTo(progress));
            Assert.That(audio.LoopChanges, Is.EqualTo(new[] { clip }));

            Tick(0.39f);
            Assert.That(world.CurrentValue.Order.Progress, Is.EqualTo(progress));
            Assert.That(audio.LoopChanges, Is.EqualTo(new[] { clip, null }));
            Tick(0.6f);
            Assert.That(world.CurrentValue.Pot.Temperature, Is.EqualTo(160f));
            Assert.That(world.CurrentValue.Order.Progress, Is.GreaterThan(progress));
            Assert.That(world.CurrentValue.Order.BurnPoints, Is.Positive);
            Assert.That(audio.LoopChanges, Is.EqualTo(new[] { clip, null, clip }));
            Tick(0.61f);
            Assert.That(audio.LoopChanges, Is.EqualTo(new[] { clip, null, clip, null }));
        }

        [UnityTest]
        public IEnumerator W33_02_調理中の停止と再開で最新入力を反映し_退出後の営業でも調理音は一つだけ鳴る()
        {
            var clip = Resources.Load<AudioClip>("Audio/" + AudioIds.Cooking);
            Assert.That(clip, Is.Not.Null);
            AudioSource first = null;
            const double period = 1d / GameRules.TicksPerSecond;

            for (int visit = 0; visit < 2; visit++)
            {
                Build(new GameContent(ContentData.Read(ReadSample), "normal"), stage =>
                {
                    stage.PotSpawn = stage.FireSpawn = new Vector2(0.5f, 4);
                });
                yield return null;
                var driver = Get<FixedTickDriver>();
                var writer = Get<IInputSessionWriter>();
                var world = Get<IGameOutput>().World;
                var audioRoot = Object.FindFirstObjectByType<RootLifetimeScope>();
                AudioSource[] CookingSources() => audioRoot.GetComponentsInChildren<AudioSource>()
                    .Where(source => source.loop && source.clip == clip).ToArray();

                Assert.That(CookingSources().Any(source => source.isPlaying), Is.False);
                driver.Advance(period);
                writer.PressInteract();
                driver.Advance(period);
                writer.SetPowerTarget(0.5f);
                driver.Advance(period);
                Assert.That(world.CurrentValue.Order.Heating, Is.True);
                var loop = CookingSources().Single();
                Assert.That(loop.isPlaying, Is.True);
                if (visit == 1)
                {
                    Assert.That(loop, Is.SameAs(first));
                    // 加熱をやめてから一時停止すると、再開だけでは音は戻らない。
                    writer.SetPowerTarget(0f);
                    driver.Advance(period);
                    Assert.That(world.CurrentValue.Order.Heating, Is.False);
                    Assert.That(loop.isPlaying, Is.False);
                    driver.Request(ControlRequest.Pause);
                    driver.Advance(0);
                    Assert.That(world.CurrentValue.Status, Is.EqualTo(GameStatus.Paused));
                    menu.ResumeButton.onClick.Invoke();
                    driver.Advance(0);
                    Assert.That(world.CurrentValue.Status, Is.EqualTo(GameStatus.Running));
                    Assert.That(loop.isPlaying, Is.False);

                    writer.SetPowerTarget(0.5f);
                    driver.Advance(period);
                    Assert.That(loop.isPlaying, Is.True);
                    scope.Dispose();
                    Assert.That(loop.isPlaying, Is.False);
                    break;
                }

                first = loop;
                // 再開時に一時停止位置から続く場合と、先頭から再生する場合を区別する。
                loop.timeSamples = clip.samples / 2;
                Assert.That(loop.timeSamples, Is.GreaterThan(clip.samples / 4));
                long ticks = world.CurrentValue.Statistics.PlayedTicks;
                driver.Request(ControlRequest.Pause);
                driver.Advance(0);
                Assert.That(world.CurrentValue.Status, Is.EqualTo(GameStatus.Paused));
                Assert.That(loop.isPlaying, Is.False);
                writer.SetPotMove(new Vector2F(0, -1));
                writer.SetPowerTarget(0.2f);
                writer.SetPotMove(new Vector2F(1, 0));
                writer.SetPowerTarget(0.48f);
                driver.Advance(period);
                Assert.That(world.CurrentValue.Statistics.PlayedTicks, Is.EqualTo(ticks));
                Assert.That(loop.isPlaying, Is.False);

                menu.ResumeButton.onClick.Invoke();
                driver.Advance(0);
                Assert.That(world.CurrentValue.Status, Is.EqualTo(GameStatus.Running));
                Assert.That(loop.isPlaying, Is.True);
                Assert.That(loop.timeSamples, Is.LessThan(clip.samples / 4));
                driver.Advance(period);
                Assert.That(world.CurrentValue.Pot.Position.X, Is.GreaterThan(0.5f));
                Assert.That(world.CurrentValue.Pot.Position.Z, Is.EqualTo(4));
                Assert.That(world.CurrentValue.Fire.Power, Is.EqualTo(0.48f));
                Assert.That(loop.isPlaying, Is.True);

                // テストから音声サービスを停止せず、退出要求だけで破棄前に止まることを確かめる。
                driver.Exit();
                Assert.That(loop.isPlaying, Is.False);
                Assert.That(root.Starts, Is.EqualTo(1));
                scope.Dispose();
                yield return null;
            }
        }

        [UnityTest, PrebuildSetup(typeof(OrderSounds)), PostBuildCleanup(typeof(OrderSounds))]
        public IEnumerator W33_02_開店前の再開後にGOと同じフレームの営業Tickへ押下と差分を持ち越さない()
        {
            var arrivalSound = Resources.Load<AudioClip>("Audio/" + AudioIds.OrderArrived);
            var pickupSound = Resources.Load<AudioClip>("Audio/" + AudioIds.DishPickedUp);
            Assert.That(arrivalSound, Is.Not.Null);
            Assert.That(pickupSound, Is.Not.Null.And.Not.SameAs(arrivalSound));
            var audio = new AudioProbe();
            IEnumerable<AudioClip> OrderSoundsPlayed() =>
                audio.Played.Where(clip => clip == arrivalSound || clip == pickupSound);

            var sample = GameSceneSteps.SampleData();
            sample.Balance.Core.Opening.Sec = 0.05m;
            Build(new GameContent(sample, "normal"), stage =>
            {
                stage.PotSpawn = new Vector2(0.5f, 4);
                stage.FireSpawn = new Vector2(4, 4);
            }, audio);
            yield return null;

            var driver = Get<FixedTickDriver>();
            var writer = Get<IInputSessionWriter>();
            var output = Get<IGameOutput>();
            var world = output.World;
            var arrivals = new List<OrderArrived>();
            int pickups = 0;
            using var events = output.Events.Subscribe(e =>
            {
                if (e is OrderArrived arrival) arrivals.Add(arrival);
                if (e is DishPickedUp) pickups++;
            });
            const double period = 1d / GameRules.TicksPerSecond;
            writer.PressInteract();
            driver.Advance(period);
            Assert.That(world.CurrentValue.OpeningTicks, Is.EqualTo(2));
            Assert.That(world.CurrentValue.Pot.HasOrder, Is.False);
            writer.SetFireMove(new Vector2F(-1, 0));
            writer.SetPowerTarget(0.8f);
            driver.Request(ControlRequest.Pause);
            driver.Advance(0);
            Assert.That(world.CurrentValue.Status, Is.EqualTo(GameStatus.Paused));

            writer.SetFireMove(new Vector2F(1, 0));
            writer.SetPowerTarget(null);
            menu.ResumeButton.onClick.Invoke();
            driver.Advance(0);
            Assert.That(world.CurrentValue.OpeningTicks, Is.EqualTo(3));
            driver.Advance(2 * period);
            Assert.That(world.CurrentValue.OpeningTicks, Is.EqualTo(1));
            Assert.That(world.CurrentValue.Fire.Position.X, Is.EqualTo(4));

            // GO と最初の営業 Tick を同じフレームで処理する。移動だけが次の Tick に残る。
            writer.PressInteract();
            writer.AddPowerDelta(0.5f);
            driver.Advance(2 * period);
            Assert.That(world.CurrentValue.Statistics.PlayedTicks, Is.EqualTo(1));
            Assert.That(world.CurrentValue.Order.Arrived, Is.True);
            Assert.That(world.CurrentValue.Pot.HasOrder, Is.False);
            // 開店前をやり直しても最初の到着通知は1件だけ。受取は押し直してから成立する。
            Assert.That(arrivals, Has.Count.EqualTo(1));
            Assert.That(arrivals[0].DishId, Is.EqualTo(world.CurrentValue.Order.DishId));
            Assert.That(arrivals[0].PickupPortIndex, Is.EqualTo(world.CurrentValue.Order.PickupPortIndex));
            Assert.That(pickups, Is.Zero);
            Assert.That(OrderSoundsPlayed(), Is.EqualTo(new[] { arrivalSound }));
            Assert.That(world.CurrentValue.Fire.Power, Is.Zero);
            Assert.That(world.CurrentValue.Fire.Position.X, Is.GreaterThan(4));

            writer.PressInteract();
            writer.AddPowerDelta(0.25f);
            driver.Advance(period);
            Assert.That(world.CurrentValue.Pot.HasOrder, Is.True);
            Assert.That(arrivals, Has.Count.EqualTo(1));
            Assert.That(pickups, Is.EqualTo(1));
            Assert.That(OrderSoundsPlayed(), Is.EqualTo(new[] { arrivalSound, pickupSound }));
            Assert.That(world.CurrentValue.Fire.Power, Is.EqualTo(0.25f));
        }

        [UnityTest]
        public IEnumerator W33_02_05_停止中の設定保存と入力の破棄を実経路で確認する()
        {
            Build();
            yield return null;
            GameSceneSteps.OpenShop(scope.Container);
            var output = Get<IGameOutput>();
            var control = Get<IGameControl>();
            var driver = Get<FixedTickDriver>();
            var writer = Get<IInputSessionWriter>();
            var reader = Get<IInputSessionReader>();
            Assert.That(writer, Is.SameAs(reader));
            var effects = Get<EffectView>();
            effects.Play(new EffectRequest(EffectKind.OilHitFire, 0, 1, new Vec2(2, 2), null), new Vec2(2, 2));
            var flare = Get<BoardView>().GetComponentsInChildren<EntityView>().Single(e => e.name == "Effect.OilHitFire");
            writer.PressInteract();
            writer.AddPowerDelta(0.25f);
            control.Request(ControlRequest.Pause);
            for (int i = 0; i < 10 && !menu.IsVisible; i++) yield return null;
            Assert.That(menu.IsVisible, Is.True);
            Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Paused));
            Assert.That(output.World.CurrentValue.Statistics.PlayedTicks, Is.Zero);
            writer.PressInteract();
            writer.SetPowerTarget(0.5f);
            writer.SetPowerTarget(null);
            writer.AddPowerDelta(0.5f);
            writer.SetPotMove(new Vector2F(1, 0));
            Assert.That(reader.TryTake(out _), Is.False);
            var pausedScale = flare.transform.localScale;
            menu.SettingsButton.onClick.Invoke();
            Assert.That(Get<ISettingsScreen>().IsOpen.CurrentValue, Is.True);
            Assert.That(menu.ResumeButton.interactable, Is.False);
            Get<IGameInputHandler>().OnTogglePause();
            driver.Advance(0);
            Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Paused));
            var slider = settings.GetComponentsInChildren<Slider>().Single(s => s.name == "Bgm");
            float old = slider.value;
            float next = old < 0.5f ? 0.75f : 0.25f;
            try
            {
                slider.value = next;
                settings.GetComponentsInChildren<Button>().Single(b => b.name == "Close").onClick.Invoke();
                yield return null;
                Assert.That(Get<ISettingsStore>().Load().BgmVolume, Is.EqualTo(next).Within(0.001f));
                Assert.That(menu.IsVisible && menu.ResumeButton.interactable, Is.True);
                Assert.That(flare.gameObject.activeSelf, Is.True);
                Assert.That(flare.transform.localScale, Is.EqualTo(pausedScale));
                Assert.That(output.World.CurrentValue.Statistics.PlayedTicks, Is.Zero);
            }
            finally
            {
                Get<ISettingsWriter>().SetBgmVolume(old);
                Get<ISettingsWriter>().Save();
            }
            menu.ResumeButton.onClick.Invoke();
            driver.Advance(0);
            Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Running));
            Assert.That(reader.TryTake(out var frame), Is.True);
            Assert.That(frame.Pot.Interact, Is.False);
            Assert.That(frame.Pot.Move.X, Is.EqualTo(1));
            Assert.That(frame.Fire.PowerTarget, Is.Null);
            Assert.That(frame.Fire.PowerDelta, Is.Zero);
            writer.AddPowerDelta(0.1f);
            driver.Advance(1d / GameRules.TicksPerSecond);
            Assert.That(output.World.CurrentValue.Statistics.PlayedTicks, Is.EqualTo(1));
            Assert.That(output.World.CurrentValue.Fire.Power, Is.EqualTo(0.1f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator W33_04_停止中に押した左Shiftでは受け取らず_離して再押下した時に一度だけ受け取る()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                var keyboard = InputSystem.AddDevice<Keyboard>();
                Build();
                yield return null;
                var driver = Get<FixedTickDriver>();
                var output = Get<IGameOutput>();
                var writer = Get<IInputSessionWriter>();
                const double period = 1d / GameRules.TicksPerSecond;
                WorldState World() => output.World.CurrentValue;
                GameSceneSteps.OpenShop(scope.Container);

                // 抽選された受取口まで Session と実際の Core を使って鍋を移動する。
                for (int i = 0; i < 300 && !World().Order.Arrived; i++) driver.Advance(period);
                Assert.That(World().Order.Arrived, Is.True);
                int index = World().Order.PickupPortIndex;
                var port = Get<LayoutRule>().Ports[index];
                for (int i = 0; i < 180; i++)
                {
                    float dz = port.Z - World().Pot.Position.Z;
                    if (Mathf.Abs(dz) < 0.06f && World().Pot.Position.X <= 0.55f) break;
                    writer.SetPotMove(Mathf.Abs(dz) >= 0.06f ? new Vector2F(0, Mathf.Sign(dz)) : new Vector2F(-1, 0));
                    driver.Advance(period);
                }
                writer.SetPotMove(default);
                Assert.That(World().Pot.Position.X, Is.LessThanOrEqualTo(0.55f));
                Assert.That(World().Pot.Position.Z, Is.EqualTo(port.Z).Within(0.06f));

                int pickedUp = 0;
                using var events = output.Events.Subscribe(e =>
                {
                    if (e is DishPickedUp pickup && pickup.PickupPortIndex == index) pickedUp++;
                });
                driver.Request(ControlRequest.Pause);
                driver.Advance(0);
                Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Paused));
                inputFixture.Press(keyboard.leftShiftKey);
                yield return null;
                Assert.That(keyboard.leftShiftKey.isPressed, Is.True);
                int presses = 0;
                using var input = Get<GameInputView>().Interacted.Subscribe(_ => presses++);
                long pausedAt = World().Statistics.PlayedTicks;
                menu.ResumeButton.onClick.Invoke();
                driver.Advance(0);
                Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Running));
                driver.Advance(period);
                Assert.That(World().Statistics.PlayedTicks, Is.EqualTo(pausedAt + 1));
                Assert.That(World().Pot.HasOrder, Is.False);
                yield return null;
                Assert.That(presses, Is.Zero);
                Assert.That(pickedUp, Is.Zero);
                Assert.That(World().Pot.HasOrder, Is.False);

                inputFixture.Release(keyboard.leftShiftKey);
                yield return null;
                Assert.That(presses, Is.Zero);
                inputFixture.Press(keyboard.leftShiftKey);
                yield return null;
                driver.Advance(period);
                Assert.That(World().Pot.HasOrder, Is.True);
                yield return null;
                Assert.That(presses, Is.EqualTo(1));
                Assert.That(pickedUp, Is.EqualTo(1));
            }
            finally
            {
                scope?.Dispose();
                inputFixture.TearDown();
            }
        }

        [UnityTest]
        public IEnumerator W33_05_設定を開く直前の再開要求は閉じても復活しない()
        {
            Build();
            yield return null;
            GameSceneSteps.OpenShop(scope.Container);
            var driver = Get<FixedTickDriver>();
            var output = Get<IGameOutput>();
            var screen = Get<ISettingsScreen>();
            var input = Get<IInputSessionReader>();
            const double period = 1d / GameRules.TicksPerSecond;
            driver.Request(ControlRequest.Pause);
            for (int i = 0; i < 10 && !menu.IsVisible; i++) yield return null;
            Assert.That(menu.IsVisible, Is.True);
            var ticks = output.World.CurrentValue.Statistics.PlayedTicks;

            void AssertPaused()
            {
                Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Paused));
                Assert.That(input.TryTake(out _), Is.False);
                Assert.That(output.World.CurrentValue.Statistics.PlayedTicks, Is.EqualTo(ticks));
            }

            // キー → 設定 → 制御要求の適用。設定中は更新せず、閉じても再開しない。
            Get<IGameInputHandler>().OnTogglePause();
            menu.SettingsButton.onClick.Invoke();
            Assert.That(screen.IsOpen.CurrentValue, Is.True);
            driver.Advance(0);
            AssertPaused();
            driver.Advance(period);
            AssertPaused();
            settings.GetComponentsInChildren<Button>().Single(b => b.name == "Close").onClick.Invoke();
            Assert.That(screen.IsOpen.CurrentValue, Is.False);
            driver.Advance(period);
            AssertPaused();

            // 再開ボタン → 設定 → 閉じるまで同一フレームでも、古い要求を適用しない。
            menu.ResumeButton.onClick.Invoke();
            menu.SettingsButton.onClick.Invoke();
            Assert.That(screen.IsOpen.CurrentValue, Is.True);
            settings.GetComponentsInChildren<Button>().Single(b => b.name == "Close").onClick.Invoke();
            Assert.That(screen.IsOpen.CurrentValue, Is.False);
            driver.Advance(period);
            AssertPaused();

            Get<IGameInputHandler>().OnTogglePause();
            driver.Advance(period);
            Assert.That(output.Status.CurrentValue, Is.EqualTo(GameStatus.Running));
            Assert.That(output.World.CurrentValue.Statistics.PlayedTicks, Is.EqualTo(ticks));
            driver.Advance(period);
            Assert.That(output.World.CurrentValue.Statistics.PlayedTicks, Is.EqualTo(ticks + 1));
        }

        [UnityTest, Category("W56"), Description("W56-15")]
        public IEnumerator W56_実ScopeでShopOpenedのTickにGOが出て_開店前の再開は最初からやり直す()
        {
            var sample = ContentData.Read(ReadSample);
            sample.Balance.Core.Opening.Sec = 0.5m;
            sample.Balance.Presentation.StartSignal.ReadySec = 0.5m;
            Build(new GameContent(sample, "normal"));
            yield return null;

            var driver = Get<FixedTickDriver>();
            var output = Get<IGameOutput>();
            var signal = Get<StartSignalView>();
            WorldState World() => output.World.CurrentValue;
            void Tick(int count = 1)
            {
                for (int i = 0; i < count; i++) driver.Advance(1d / GameRules.TicksPerSecond);
            }
            (bool Ready, bool Go) Shown() =>
                (signal.ReadyText.gameObject.activeInHierarchy, signal.GoText.gameObject.activeInHierarchy);
            int opened = 0;
            var arrivals = new List<OrderArrived>();
            using var events = output.Events.Subscribe(e =>
            {
                if (e is ShopOpened) opened++;
                if (e is OrderArrived arrival) arrivals.Add(arrival);
            });
            HudDisplay Hud() => Get<IHudHandler>().Hud.CurrentValue;

            Assert.That(World().OpeningTicks, Is.EqualTo(30));
            Assert.That(Shown(), Is.EqualTo((true, false)));
            Assert.That(signal.ReadyText.text, Is.EqualTo("Ready?"));
            Assert.That(World().Order.Arrived, Is.False, "Tick が進む前の最初の公開状態");
            Assert.That(Hud().BeforeOpening, Is.True);
            Tick(20);
            signal.Advance(0.3f);
            Assert.That(World().OpeningTicks, Is.EqualTo(10));
            Assert.That(signal.ReadyText.transform.localScale.x, Is.EqualTo(1f).Within(0.001f));
            Assert.That(World().Order.Arrived, Is.True, "最初の注文は開店前から届いている");
            Assert.That(arrivals, Has.Count.EqualTo(1));
            Assert.That(Hud().PortsHighlighted, Is.True);
            Assert.That(Get<BoardPresenter>().TryGetView("ingredients", out _), Is.True);

            driver.Request(ControlRequest.Pause);
            driver.Advance(0);
            Assert.That(World().Status, Is.EqualTo(GameStatus.Paused));
            Assert.That(World().OpeningTicks, Is.EqualTo(10));
            menu.ResumeButton.onClick.Invoke();
            driver.Advance(0);
            Assert.That(World().Status, Is.EqualTo(GameStatus.Running));
            Assert.That(World().OpeningTicks, Is.EqualTo(30), "開店前は最初からやり直す");
            Assert.That(World().Order.Arrived, Is.True, "やり直しても届いたまま");
            Assert.That(Shown(), Is.EqualTo((true, false)));
            Assert.That(signal.ReadyText.transform.localScale.x, Is.EqualTo(0.8f).Within(0.001f), "Ready? を出し直す");

            Tick(29);
            Assert.That(Shown(), Is.EqualTo((true, false)));
            Assert.That(opened, Is.Zero);
            Tick();
            Assert.That(opened, Is.EqualTo(1));
            Assert.That(Shown(), Is.EqualTo((false, true)));
            Assert.That(signal.GoText.text, Is.EqualTo("GO!"));
            Assert.That(World().Statistics.PlayedTicks, Is.Zero);
            Assert.That(World().Order.Arrived, Is.True);
            Assert.That(Hud().BeforeOpening, Is.False);

            Tick();
            Assert.That(World().Statistics.PlayedTicks, Is.EqualTo(1));
            Assert.That(World().Order.Arrived, Is.True);
            Assert.That(arrivals, Has.Count.EqualTo(1), "到着は開店前の1件だけ");
            Assert.That(opened, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator W33_ResultRetryUsesInteractWithoutRecordingTwice() => CheckResultRetry(0f);

        [UnityTest]
        public IEnumerator FinishBlocksInteractUntilTheFirstTransitionFails() => CheckResultRetry(1.5f);

        IEnumerator CheckResultRetry(float seconds)
        {
            if (seconds > 0f)
            {
                root.Dispose();
                root = new RootProbe(seconds);
            }
            // 本番 Game の UI が参照する機器を入れ替えず、再試行用のキーボードだけを追加する。
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.EnableDevice(keyboard);
                var writer = new InputWriteProbe();
                root.PendingResult = new UniTaskCompletionSource<SceneTransitionResult>();
                root.Transitions.Enqueue(SceneTransitionResult.Canceled);
                using (LifetimeScope.Enqueue(builder =>
                {
                    builder.RegisterInstance<IInputSessionWriter>(writer);
                    builder.RegisterInstance<IGameSessionRegistry>(root);
                    builder.RegisterInstance(root.Results).As<IGameResultSink, IResultTransitionRetry>();
                }))
                    yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Additive);

                var game = SceneManager.GetSceneByName("Game");
                scenes.Add(game);
                scope = game.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<GameLifetimeScope>()).Single();
                yield return null;

                // 通常営業中の押下で遷移しない。終了 Tick は本番の Driver と GameOutput を通す。
                Assert.That(Get<IResultTransitionRetry>(), Is.SameAs(root.Results));
                int presses = 0;
                using var subscription = Get<GameInputView>().Interacted.Subscribe(_ => presses++);
                void Interact()
                {
                    int before = presses;
                    InputState.Change(keyboard, new KeyboardState(Key.LeftShift), InputUpdateType.Dynamic);
                    InputState.Change(keyboard, new KeyboardState(), InputUpdateType.Dynamic);
                    Assert.That(presses, Is.EqualTo(before + 1));
                }
                Assert.That(Get<IInputSessionWriter>(), Is.SameAs(writer));
                int before = writer.Writes;
                Interact();
                Assert.That(writer.Writes, Is.GreaterThan(before));
                Assert.That(root.ResultScenes, Is.Zero);
                var simulation = Get<GameSimulation>();
                GameSceneSteps.OpenShop(simulation);
                for (long left = simulation.Current.RemainingTicks; left > 1; --left) simulation.Step(default);
                var driver = Get<FixedTickDriver>();
                driver.Advance(1d / GameRules.TicksPerSecond);
                var finished = simulation.Current;
                Assert.That(finished.Status, Is.EqualTo(GameStatus.Finished));
                int atFinish = writer.Writes;
                if (seconds > 0f)
                {
                    Assert.That(Get<PresentationCatalog>().Rules.EndFinishSeconds, Is.EqualTo(seconds));
                    var finish = Get<EndSignalView>().FinishText;
                    Assert.That(finish.isActiveAndEnabled, Is.True);
                    Assert.That(finish.text, Is.EqualTo("Finish!"));
                    Assert.That(root.Results.TryGetLatest(out _), Is.True);
                    Assert.That(root.Records, Is.EqualTo(1));
                    Interact();
                    Assert.That(root.ResultScenes, Is.Zero);
                    Assert.That(writer.Writes, Is.EqualTo(atFinish));
                    yield return GameSceneSteps.WaitUntil(() => root.ResultScenes > 0, "終了の合図の後に遷移しない");
                    Assert.That(finish.isActiveAndEnabled, Is.False);
                }
                Interact();
                Assert.That(root.ResultScenes, Is.EqualTo(1), "遷移中は再試行しない");
                Assert.That(writer.Writes, Is.EqualTo(atFinish), "遷移待ち");
                root.PendingResult.TrySetResult(SceneTransitionResult.Failed);
                root.PendingResult = null;
                yield return null;
                Assert.That(root.Results.LastTransition, Is.EqualTo(SceneTransitionResult.Failed));
                Assert.That(root.Results.TryGetLatest(out var accepted), Is.True);
                Assert.That(root.Records, Is.EqualTo(1));

                Interact();
                Assert.That(root.Results.LastTransition, Is.EqualTo(SceneTransitionResult.Canceled));
                Interact();
                Assert.That(root.Results.LastTransition, Is.EqualTo(SceneTransitionResult.Success));
                Interact();
                driver.Advance(1);
                Assert.That(root.ResultScenes, Is.EqualTo(3));
                Assert.That(root.Records, Is.EqualTo(1));
                Assert.That(root.Results.TryGetLatest(out var retained), Is.True);
                Assert.That(retained, Is.SameAs(accepted));
                Assert.That(simulation.Current, Is.SameAs(finished));
                Assert.That(writer.Writes, Is.EqualTo(atFinish), "失敗・取消・成功後");
            }
            finally
            {
                root.PendingResult?.TrySetResult(SceneTransitionResult.Success);
                if (scope) scope.Dispose();
                InputSystem.RemoveDevice(keyboard);
            }
        }

        sealed class InputWriteProbe : IInputSessionWriter
        {
            public int Writes { get; private set; }
            public void SetPotMove(Vector2F move) => Writes++;
            public void SetFireMove(Vector2F move) => Writes++;
            public void SetPowerTarget(float? target) => Writes++;
            public void AddPowerDelta(float delta) => Writes++;
            public void PressInteract() => Writes++;
        }

        [UnityTest]
        public IEnumerator W33_途中退出の遷移待ちと失敗後は入力を書き込まず退出を再試行できる() =>
            CheckExitInput(SceneTransitionResult.Failed, beforeStart: false);

        [UnityTest]
        public IEnumerator W33_途中退出の取消後も入力を書き込まず退出を再試行できる() =>
            CheckExitInput(SceneTransitionResult.Canceled, beforeStart: false);

        [UnityTest]
        public IEnumerator W33_開始前の途中退出後に入力を再開しない() =>
            CheckExitInput(SceneTransitionResult.Canceled, beforeStart: true);

        // IGameControl.Exit を直接呼び、入力停止と API からの再試行を検査する。
        // 停止メニューの表示と退出ボタンでの再試行は、下の実ボタンを使う試験で確認する。
        IEnumerator CheckExitInput(SceneTransitionResult result, bool beforeStart)
        {
            var fixture = new InputTestFixture();
            fixture.Setup();
            try
            {
                var keyboard = InputSystem.AddDevice<Keyboard>();
                var writer = new InputWriteProbe();
                root.InputWriter = writer;
                root.PendingStart = new UniTaskCompletionSource<SceneTransitionResult>();
                Build();

                void Keys(params Key[] keys)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                    InputSystem.Update();
                }

                Assert.That(Get<IInputSessionWriter>(), Is.SameAs(writer));
                if (!beforeStart)
                {
                    yield return null;
                    int before = writer.Writes;
                    Keys(Key.D);
                    Assert.That(writer.Writes, Is.GreaterThan(before));
                }
                var control = Get<IGameControl>();
                control.Exit();
                Assert.That(root.Starts, Is.EqualTo(1));
                int atExit = writer.Writes;
                if (!beforeStart)
                {
                    Keys(Key.S, Key.DownArrow, Key.LeftShift);
                    Keys();
                    Assert.That(writer.Writes, Is.EqualTo(atExit), "退出と同じフレーム");
                }
                yield return null;
                Keys(Key.A, Key.LeftArrow, Key.LeftShift);
                Assert.That(writer.Writes, Is.EqualTo(atExit), "遷移待ち");

                LogAssert.Expect(LogType.Warning, $"[Game] タイトル遷移は {result} です。再度退出できます。");
                root.PendingStart.TrySetResult(result);
                root.PendingStart = null;
                yield return null;
                Keys(Key.W, Key.RightArrow);
                Assert.That(writer.Writes, Is.EqualTo(atExit), "遷移失敗後");
                control.Exit();
                Assert.That(root.Starts, Is.EqualTo(2));
                Assert.That(root.Ended.Count, Is.EqualTo(1));
            }
            finally
            {
                root.PendingStart?.TrySetResult(SceneTransitionResult.Success);
                if (scope) scope.Dispose();
                fixture.TearDown();
            }
        }

        [UnityTest]
        public IEnumerator W33_途中退出後は再開できず失敗とキャンセルの後はタイトルだけを再試行できる()
        {
            Build();
            if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem));
            var driver = Get<FixedTickDriver>();
            driver.Request(ControlRequest.Pause);
            for (int i = 0; i < 10 && !menu.IsVisible; ++i) yield return null;
            Assert.That(menu.IsVisible, Is.True);
            Assert.That(menu.ResumeButton.IsInteractable(), Is.True);

            void Click(Button button) => ExecuteEvents.Execute(button.gameObject,
                new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);

            int starts = 0;
            foreach (var result in new[] { SceneTransitionResult.Failed, SceneTransitionResult.Canceled })
            {
                root.PendingStart = new UniTaskCompletionSource<SceneTransitionResult>();
                Click(menu.ExitButton);
                starts++;
                Assert.That(menu.ResumeButton.IsInteractable(), Is.False);
                Assert.That(menu.SettingsButton.IsInteractable(), Is.False);
                Assert.That(menu.ExitButton.IsInteractable(), Is.False);
                Click(menu.ExitButton);
                Assert.That(root.Starts, Is.EqualTo(starts));

                LogAssert.Expect(LogType.Warning, $"[Game] タイトル遷移は {result} です。再度退出できます。");
                root.PendingStart.TrySetResult(result);
                root.PendingStart = null;
                yield return null;
                Assert.That(menu.GetComponentsInChildren<Button>(), Is.EquivalentTo(new[] { menu.ExitButton }));
                Assert.That(menu.ExitButton.IsInteractable(), Is.True);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(menu.ExitButton.gameObject));
                Click(menu.ResumeButton);
                Click(menu.SettingsButton);
                driver.Advance(1d / GameRules.TicksPerSecond);
                Assert.That(Get<IGameOutput>().Status.CurrentValue, Is.EqualTo(GameStatus.Paused));
                Assert.That(Get<ISettingsScreen>().IsOpen.CurrentValue, Is.False);
            }

            Click(menu.ExitButton);
            Assert.That(root.Starts, Is.EqualTo(3));
            Assert.That(root.Ended.Count, Is.EqualTo(1));
            Assert.That(menu.ExitButton.IsInteractable(), Is.False);
        }

        [UnityTest]
        public IEnumerator W33_途中退出の遷移待ち中にスコープを破棄したら失敗しても旧メニューを復帰させない() =>
            CompleteExitAfterDispose(SceneTransitionResult.Failed);

        [UnityTest]
        public IEnumerator W33_途中退出の遷移待ち中にスコープを破棄したらキャンセルされても旧メニューを復帰させない() =>
            CompleteExitAfterDispose(SceneTransitionResult.Canceled);

        IEnumerator CompleteExitAfterDispose(SceneTransitionResult result)
        {
            // 試験開始前のフレームを除き、シーン構築から遅延結果の反映まで全スレッドのログを検査する。
            var logs = new System.Collections.Concurrent.ConcurrentQueue<string>();
            void Record(string message, string stackTrace, LogType type) => logs.Enqueue($"{type}: {message}");
            Application.logMessageReceivedThreaded += Record;
            using var watch = Disposable.Create(() => Application.logMessageReceivedThreaded -= Record);

            Build();
            if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem));
            var session = root.Begun.Single();
            Get<FixedTickDriver>().Request(ControlRequest.Pause);
            for (int i = 0; i < 10 && !menu.IsVisible; ++i) yield return null;
            Assert.That(menu.IsVisible, Is.True);

            root.PendingStart = new UniTaskCompletionSource<SceneTransitionResult>();
            var exit = menu.ExitButton;
            ExecuteEvents.Execute(exit.gameObject, new PointerEventData(EventSystem.current),
                ExecuteEvents.pointerClickHandler);
            Assert.That(root.Starts, Is.EqualTo(1));
            Assert.That(root.Ended, Is.EqualTo(new[] { session }));
            Assert.That(exit.IsInteractable(), Is.False);

            // 旧メニューを残し、遅れて届く遷移結果が次の画面から選択を奪わないことも確認する。
            scope.Dispose();
            yield return null;
            Assert.That(scope == null, Is.True);
            var nextSelection = new GameObject("NextSelection");
            EventSystem.current.SetSelectedGameObject(nextSelection);
            Assert.That(root.PendingStart.TrySetResult(result), Is.True);
            yield return null;

            Assert.That(exit.IsInteractable(), Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(nextSelection));
            Assert.That(root.Starts, Is.EqualTo(1));
            Assert.That(root.Ended, Is.EqualTo(new[] { session }));
            Assert.That(logs, Is.Empty);
        }

        [UnityTest]
        public IEnumerator W33_08_途中退出後の旧結果を拒否し次の営業の結果だけを受理する()
        {
            Build();
            Assert.That(CountActiveListeners(), Is.EqualTo(1), "初回入場時の有効なリスナーは1つ");
            var old = Get<IGameControl>();
            var reader = Get<IInputSessionReader>();
            var first = root.Begun.Single();
            old.Request(ControlRequest.Pause);
            for (int i = 0; i < 10 && !menu.IsVisible; i++) yield return null;
            Assert.That(menu.IsVisible, Is.True);
            menu.ExitButton.onClick.Invoke();
            old.Exit();
            Assert.That(root.Starts, Is.EqualTo(1));
            Assert.That(root.Ended, Is.EqualTo(new[] { first }));
            Assert.That(reader.TryTake(out _), Is.False);
            scope.Dispose();
            yield return null;
            Build();
            Assert.That(root.Begun[1], Is.Not.EqualTo(first));
            Assert.That(CountActiveListeners(), Is.EqualTo(1), "再入場後も有効なリスナーは1つ");
            Assert.That(Get<IInputSessionReader>(), Is.Not.SameAs(reader));
            old.Exit();
            Assert.That(root.Starts, Is.EqualTo(1));

            // 遅着分だけ別の Core で作る。現在の営業を終わらせる前に旧 ID で送る。
            var simulation = Get<GameSimulation>();
            var late = new GameSimulation(Get<IGameRulesProvider>().GetRules(), Get<HitShapeSet>(), Get<LayoutRule>(), 42);
            GameSceneSteps.OpenShop(late);
            var outcome = late.Step(default);
            for (long i = late.Current.RemainingTicks; i > 0 && outcome.Result == null; --i)
                outcome = late.Step(default);
            Assert.That(outcome.Result, Is.Not.Null);
            root.Results.Submit(new GameOutcome(first, outcome.Result));
            Assert.That(root.Results.TryGetLatest(out _), Is.False);
            Assert.That(root.Records + root.ResultScenes, Is.Zero);

            // 中間の描画だけ省略し、終了 Tick は Driver → GameOutput → W21 を通す。
            GameSceneSteps.OpenShop(simulation);
            for (long i = simulation.Current.RemainingTicks; i > 1; --i) simulation.Step(default);
            var driver = Get<FixedTickDriver>();
            for (int i = 0; i < 10 && simulation.Current.Status != GameStatus.Finished; ++i)
            {
                yield return null;
                driver.Advance(1d / GameRules.TicksPerSecond);
            }
            Assert.That(Get<IGameOutput>().Status.CurrentValue, Is.EqualTo(GameStatus.Finished));
            Assert.That(Get<IInputSessionReader>().TryTake(out _), Is.False);
            driver.Advance(1d / GameRules.TicksPerSecond);
            Assert.That(root.Results.TryGetLatest(out var accepted), Is.True);
            Assert.That(accepted.Result.Statistics.PlayedTicks, Is.EqualTo(simulation.Current.Statistics.PlayedTicks));
            Assert.That(root.Records, Is.EqualTo(1));
            Assert.That(root.ResultScenes, Is.EqualTo(1));
            Get<IGameControl>().Exit();
            Assert.That(root.Starts, Is.EqualTo(1));
        }
    }
}
#endif
