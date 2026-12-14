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
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
        sealed class RootProbe : IGameSessionRegistry, ISceneNavigator, IHighScoreWriter
        {
            public readonly ResultApplication Results;
            public readonly List<Guid> Begun = new List<Guid>();
            public readonly List<Guid> Ended = new List<Guid>();
            public int Starts;
            public int Records;
            public int ResultScenes;

            public RootProbe() => Results = new ResultApplication(this, this);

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
                return UniTask.FromResult(SceneTransitionResult.Success);
            }

            public UniTask<SceneTransitionResult> GoToResultAsync(CancellationToken ct)
            {
                ResultScenes++;
                return UniTask.FromResult(SceneTransitionResult.Success);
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
            foreach (var scene in scenes)
                if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            scenes.Clear();
        }

        T Get<T>() => scope.Container.Resolve<T>();

        void Build(GameContent content = null, Action<StageLayout> configure = null)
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
            foreach (string name in new[] { "pot", "fire", "bugPrefab", "fallingPrefab" })
            {
                var shape = new GameObject(name).AddComponent<HitShapeAuthoring>();
                serialized.FindProperty(name).objectReferenceValue = shape;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            StartScope(go, content);
        }

        void StartScope(GameObject go, GameContent content)
        {
            new GameObject("Camera", typeof(Camera)) { tag = "MainCamera" };
            new GameObject("Board", typeof(BoardView));
            HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            menu = HudPresenterTests.Instantiate<PauseMenuView>(HudPresenterTests.PauseMenuPrefabPath);
            settings = Object.Instantiate(Resources.Load<GameObject>("SettingsView")).GetComponent<SettingsView>();
            scope = go.AddComponent<GameLifetimeScope>();
            using (LifetimeScope.Enqueue(builder =>
            {
                builder.RegisterInstance<IGameSessionRegistry>(root);
                builder.RegisterInstance<IGameResultSink>(root.Results);
                builder.RegisterInstance<ISceneNavigator>(root);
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
            Assert.That(Get<BoardPresenter>().TryGetView("port.0.highlight", out var mark), Is.True);
            Assert.That(Vector2.Distance(mark.transform.position, expected), Is.LessThan(0.0001f));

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
        public IEnumerator W33_02_05_停止中の設定保存と入力の破棄を実経路で確認する()
        {
            Build();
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

        [UnityTest]
        public IEnumerator W33_08_途中退出後の旧結果を拒否し次の営業の結果だけを受理する()
        {
            Build();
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
            Assert.That(Get<IInputSessionReader>(), Is.Not.SameAs(reader));
            old.Exit();
            Assert.That(root.Starts, Is.EqualTo(1));

            // 遅着分だけ別の Core で作る。現在の営業を終わらせる前に旧 ID で送る。
            var simulation = Get<GameSimulation>();
            var late = new GameSimulation(Get<IGameRulesProvider>().GetRules(), Get<HitShapeSet>(), Get<LayoutRule>(), 42);
            var outcome = late.Step(default);
            for (long i = late.Current.RemainingTicks; i > 0 && outcome.Result == null; --i)
                outcome = late.Step(default);
            Assert.That(outcome.Result, Is.Not.Null);
            root.Results.Submit(new GameOutcome(first, outcome.Result));
            Assert.That(root.Results.TryGetLatest(out _), Is.False);
            Assert.That(root.Records + root.ResultScenes, Is.Zero);

            // 中間の描画だけ省略し、終了 Tick は Driver → GameOutput → W21 を通す。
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
