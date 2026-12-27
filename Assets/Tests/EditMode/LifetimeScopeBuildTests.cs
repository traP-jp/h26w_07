using System.Collections.Generic;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.Session;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure;
using Hackathon26Win07.Infrastructure.Content;
using Hackathon26Win07.Result;
using Hackathon26Win07.Settings;
using Hackathon26Win07.Start;
using R3;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.EditMode
{
    // Root と各シーンの LifetimeScope を、実際の登録内容のまま組み立てて解決する（team-development.md 10.6）。
    // VContainer の登録漏れ・循環依存は、ここで組み立てに失敗して見つかる。
    // 各 Package が登録を足すと、このテストもそのまま本物の検査になる。
    public sealed class LifetimeScopeBuildTests
    {
        const string RootPrefabPath = "Assets/Prefabs/RootLifetimeScope.prefab";

        readonly List<GameObject> _createdObjects = new List<GameObject>();
        readonly List<Scene> _openedScenes = new List<Scene>();

        [TearDown]
        public void TearDown()
        {
            // 子から先に破棄する（子のコンテナは親のコンテナに依存する）
            foreach (var scene in _openedScenes)
            {
                foreach (var scope in FindScopes(scene))
                {
                    scope.DisposeCore();
                }
                if (EditorSceneManager.IsPreviewScene(scene)) EditorSceneManager.ClosePreviewScene(scene);
                else EditorSceneManager.CloseScene(scene, true);
            }
            foreach (var go in _createdObjects)
            {
                foreach (var scope in go.GetComponentsInChildren<LifetimeScope>(true))
                {
                    scope.DisposeCore();
                }
                Object.DestroyImmediate(go);
            }
            _openedScenes.Clear();
            _createdObjects.Clear();
        }

        [Test]
        public void RootLifetimeScopeBuilds()
        {
            var root = BuildRoot();

            Assert.That(root.Container, Is.Not.Null);
        }

        [Test, Description("W32-01")]
        public void StartScopePublishesRootScoreAndSharesTheSettingsHandler()
        {
            var root = BuildRoot();
            root.Container.Resolve<IHighScoreWriter>().Submit(850);
            var scope = BuildScene(root, "Assets/Scenes/Start.unity");
            var start = scope.Container.Resolve<IStartHandler>();
            var settings = scope.Container.Resolve<ISettingsScreen>();
            Assert.That(scope.Container.Resolve<ISettingsHandler>(), Is.SameAs(settings));
            Assert.That(scope.Container.Resolve<StartView>().gameObject.scene, Is.EqualTo(scope.gameObject.scene));
            Assert.That(scope.Container.Resolve<SettingsView>().gameObject.scene, Is.EqualTo(scope.gameObject.scene));
            var scores = new List<int>();
            using var subscription = start.HighScore.Subscribe(scores.Add);
            Assert.That(scores, Is.EqualTo(new[] { 850 }));
            start.OpenSettings();
            Assert.That(settings.IsOpen.CurrentValue, Is.True);
        }

        [Test]
        public void W31_01_ThreeScenesShareSettingsRecordsAndRootServices()
        {
            var root = BuildRoot();
            var start = BuildScene(root, "Assets/Scenes/Start.unity");
            AssertSharedServices(root.Container, start.Container);
            var settings = start.Container.Resolve<ISettingsWriter>();
            Assert.That(settings, Is.TypeOf<Hackathon26Win07.Infrastructure.SettingsService>());
            settings.SetSeVolume(0.25f);
            CloseScene(start);

            var game = BuildScene(root, "Assets/Scenes/Game.unity");
            AssertSharedServices(root.Container, game.Container);
            Assert.That(game.Container.Resolve<ISettingsReader>().SeVolume.CurrentValue, Is.EqualTo(0.25f));
            var scores = game.Container.Resolve<IHighScoreWriter>();
            Assert.That(scores, Is.TypeOf<HighScoreService>());
            scores.Submit(123);
            CloseScene(game);

            var result = BuildScene(root, "Assets/Scenes/Result.unity");
            AssertSharedServices(root.Container, result.Container);
            Assert.That(result.Container.Resolve<IHighScoreReader>().Get(), Is.EqualTo(123));
            Assert.That(result.Container.Resolve<IHighScoreResetter>().Reset(), Is.True);
            Assert.That(root.Container.Resolve<IHighScoreReader>().Get(), Is.Zero);
            CloseScene(result);

            Assert.That(root.Container.TryResolve(typeof(IInputSessionReader), out _), Is.False);
            Assert.That(root.Container.TryResolve(typeof(IInputSessionWriter), out _), Is.False);
            Assert.That(root.Container.TryResolve(typeof(IGameOutput), out _), Is.False);
            Assert.That(root.Container.TryResolve(typeof(ISettingsScreen), out _), Is.False);
        }

        [Test]
        public void W33_01_GameScopesConsumeOnlyTheirOwnMovementAndPress()
        {
            var root = BuildRoot();
            var first = BuildGamePreview(root);
            var second = BuildGamePreview(root);
            var writer = first.Resolve<IInputSessionWriter>();
            var reader = first.Resolve<IInputSessionReader>();
            var other = second.Resolve<IInputSessionReader>();
            Assert.That(reader, Is.SameAs(writer));
            Assert.That(other, Is.SameAs(second.Resolve<IInputSessionWriter>()));
            Assert.That(other, Is.Not.SameAs(reader));

            writer.SetPotMove(new Vector2F(1, 0));
            writer.SetFireMove(new Vector2F(0, -1));
            writer.PressInteract();
            Assert.That(other.TryTake(out var idle), Is.True);
            Assert.That(idle.Pot.Move, Is.EqualTo(default(Vector2F)));
            Assert.That(idle.Fire.Move, Is.EqualTo(default(Vector2F)));
            Assert.That(idle.Pot.Interact, Is.False);

            Assert.That(reader.TryTake(out var frame), Is.True);
            Assert.That(frame.Pot.Move, Is.EqualTo(new Vector2F(1, 0)));
            Assert.That(frame.Fire.Move, Is.EqualTo(new Vector2F(0, -1)));
            Assert.That(frame.Pot.Interact, Is.True);
            Assert.That(reader.TryTake(out var next), Is.True);
            Assert.That(next.Pot.Interact, Is.False);
        }

        [Test]
        public void W33_01_配置がない営業は仮実装に切り替えず初期化に失敗する()
        {
            var root = BuildRoot();
            var scene = EditorSceneManager.NewPreviewScene();
            _openedScenes.Add(scene);
            var go = new GameObject("Game");
            SceneManager.MoveGameObjectToScene(go, scene);
            var scope = go.AddComponent<GameLifetimeScope>();
            scope.parentReference.Object = root;

            var error = Assert.Throws<VContainerException>(() => scope.Build());
            Assert.That(error.Message, Does.Contain(nameof(StageLayout)));
        }

        [Test]
        public void W33_01_本番配置と別オブジェクトの配置で実際の営業を組み立てる()
        {
            var root = BuildRoot();
            var production = BuildScene(root, "Assets/Scenes/Game.unity");
            var other = BuildGamePreview(root, separateLayout: true);
            Assert.That(production.Container.Resolve<StageLayout>(),
                Is.SameAs(production.GetComponent<StageLayout>()));
            foreach (var game in new[] { production.Container, other })
            {
                var input = game.Resolve<IInputSessionReader>();
                Assert.That(input.GetType().Assembly, Is.EqualTo(typeof(GameSession).Assembly));
                Assert.That(game.Resolve<IInputSessionWriter>(), Is.SameAs(input));
                Assert.That(game.Resolve<IGameOutput>(), Is.TypeOf<GameOutput>());
                Assert.That(game.Resolve<IGameControl>(), Is.TypeOf<FixedTickDriver>());
                Assert.That(game.Resolve<LayoutRule>().Ports, Has.Count.EqualTo(6));
                // 操作の案内（W87）と、それが読む入力の様子
                Assert.That(game.Resolve<IInputActivityReader>(), Is.Not.Null);
                Assert.That(game.Resolve<InputHintPresenter>().View != null, Is.True);
            }
        }

        IObjectResolver BuildGamePreview(RootLifetimeScope root, bool separateLayout = false)
        {
            // 本番シーンの配置に依存せず、StageLayout のある Game Scope を同じ Root の下に作る。
            var scene = EditorSceneManager.NewPreviewScene();
            _openedScenes.Add(scene);
            var stage = PortSceneSetup.CreateStage(scene);
            SceneManager.MoveGameObjectToScene(new GameObject("Board", typeof(BoardView)), scene);
            foreach (string path in new[] { "Game/Hud", "Game/PauseMenu", "Resources/SettingsView" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{path}.prefab");
                Assert.That(prefab, Is.Not.Null, path);
                PrefabUtility.InstantiatePrefab(prefab, scene);
            }
            var owner = stage.gameObject;
            if (separateLayout)
            {
                owner = new GameObject("GameScope");
                SceneManager.MoveGameObjectToScene(owner, scene);
            }
            var scope = owner.AddComponent<GameLifetimeScope>();
            scope.parentReference.Object = root;
            scope.Build();
            Assert.That(scope.Container.Resolve<StageLayout>(), Is.SameAs(stage));
            Assert.That(scope.Container.Resolve<LayoutRule>().Ports[0].Z, Is.EqualTo(stage.Ports[0].y));
            return scope.Container;
        }

        static void AssertSharedServices(IObjectResolver root, IObjectResolver child)
        {
            var settings = root.Resolve<ISettingsReader>();
            var scores = root.Resolve<IHighScoreReader>();
            Assert.That(child.Resolve<ISettingsReader>(), Is.SameAs(settings));
            Assert.That(child.Resolve<ISettingsWriter>(), Is.SameAs(settings));
            Assert.That(child.Resolve<IHighScoreReader>(), Is.SameAs(scores));
            Assert.That(child.Resolve<IHighScoreWriter>(), Is.SameAs(scores));
            Assert.That(child.Resolve<IHighScoreResetter>(), Is.SameAs(scores));
            Assert.That(child.Resolve<IAudioPlayer>(), Is.SameAs(root.Resolve<IAudioPlayer>()));
            Assert.That(child.Resolve<ISceneNavigator>(), Is.SameAs(root.Resolve<ISceneNavigator>()));
            Assert.That(child.Resolve<IGameRulesProvider>(), Is.SameAs(root.Resolve<IGameRulesProvider>()));
            Assert.That(child.Resolve<PresentationCatalog>(), Is.SameAs(root.Resolve<PresentationCatalog>()));
        }

        [Test]
        public void W31_01_RootUsesProductionRulesAndTheirPresentationCatalog()
        {
            var root = BuildRoot().Container;
            var provider = root.Resolve<IGameRulesProvider>();
            Assert.That(provider, Is.TypeOf<GameContent>());
            var catalog = root.Resolve<PresentationCatalog>();
            Assert.That(catalog, Is.SameAs(((GameContent)provider).Catalog));

            var rules = provider.GetRules();
            Assert.That(rules.Dishes.Count, Is.EqualTo(5));
            foreach (var id in rules.Dishes.Keys)
            {
                Assert.That(catalog.Names[id], Is.Not.Empty, id);
                Assert.That(catalog.Slots.ContainsKey(GameSlotIds.DishCooking(id)), Is.True, id);
            }
        }

        [Test]
        public void W31_01_RealContentRegistrationSharesRulesAndCatalogWithChildren()
        {
            // W38 の見本を指定した場合も子 Scope へ同じ登録を渡す。
            var builder = new ContainerBuilder();
            builder.RegisterContent("W38");
            builder.RegisterPresentationServices();
            using var root = builder.Build();
            using var game = root.CreateScope();
            using var result = root.CreateScope();
            var rules = game.Resolve<IGameRulesProvider>();
            var catalog = game.Resolve<PresentationCatalog>();
            Assert.That(result.Resolve<IGameRulesProvider>(), Is.SameAs(rules));
            Assert.That(result.Resolve<PresentationCatalog>(), Is.SameAs(catalog));
            var texts = game.Resolve<IUiTextReader>();
            Assert.That(result.Resolve<IUiTextReader>(), Is.SameAs(texts));
            Assert.That(texts.GetText(CommonUiTextKeys.HighScore), Is.EqualTo("最高得点"));
            Assert.That(game.Resolve<ISpriteResolver>(), Is.SameAs(result.Resolve<ISpriteResolver>()));
            Assert.That(catalog.Names[rules.GetRules().Dishes["fried_rice"].Id], Is.EqualTo("チャーハン"));
        }

        [Test]
        public void W31_02_ResultRemainsAvailableAfterTheGameScopeIsDisposed()
        {
            var root = BuildRoot();
            var game = BuildScene(root, "Assets/Scenes/Game.unity");
            var registry = game.Container.Resolve<IGameSessionRegistry>();
            var sink = game.Container.Resolve<IGameResultSink>();
            Assert.That(sink, Is.TypeOf<ResultApplication>());
            Assert.That(registry, Is.SameAs(sink));
            var sessionId = System.Guid.NewGuid();
            var finished = CreateFinishedResult();
            registry.Begin(sessionId);
            sink.Submit(new GameOutcome(sessionId, finished));
            registry.End(sessionId);
            CloseScene(game);

            var result = BuildScene(root, "Assets/Scenes/Result.unity").Container;
            var query = result.Resolve<IResultQuery>();
            Assert.That(query, Is.SameAs(sink));
            Assert.That(query.TryGetLatest(out var snapshot), Is.True);
            Assert.That(snapshot.Result, Is.SameAs(finished));
            Assert.That(snapshot.HighScore.Current, Is.EqualTo(finished.Statistics.Score));
        }

        [Test]
        public void StageAndSimulationUseTheSameBoardDimensions()
        {
            var root = BuildRoot().Container;
            var rules = root.Resolve<IGameRulesProvider>().GetRules();
            var stage = root.Resolve<PresentationCatalog>().Stage;

            Assert.That(stage.BoardWidth, Is.EqualTo(rules.BoardWidth));
            Assert.That(stage.BoardDepth, Is.EqualTo(rules.BoardDepth));
        }

        [Test]
        public void RootProvidesDummySizesFromTheGraphicsOrder()
        {
            var slots = BuildRoot().Container.Resolve<PresentationCatalog>().Slots;
            // W80 で左の受け渡し口の箱、W81 で営業結果の背景、W66 で客の上半身16枚と氷の炎4枚、W87 で火力の案内の絵2つを足して 115。
            Assert.That(slots.Count, Is.EqualTo(115));
            Assert.That(slots["kitchen.pot"].DummyWidthPx, Is.EqualTo(650));
            Assert.That(slots["kitchen.pot"].DummyHeightPx, Is.EqualTo(260));
            Assert.That(slots["dish.fried_rice.cooking"].DummyWidthPx, Is.EqualTo(slots["kitchen.pot"].DummyWidthPx));
            Assert.That(slots["dish.fried_rice.ingredients"].DummyWidthPx, Is.EqualTo(140));
            Assert.That(slots["ui.thermometer"].DummyHeightPx, Is.EqualTo(790));
        }

        [Test]
        public void RootRejectsLateAndDuplicateResultsAndKeepsAcceptedResultWhenLoadFails()
        {
            var root = BuildRoot().Container;
            var registry = root.Resolve<IGameSessionRegistry>();
            var sink = root.Resolve<IGameResultSink>();
            var query = root.Resolve<IResultQuery>();
            var score = root.Resolve<IHighScoreReader>();
            Assert.That(sink, Is.SameAs(query));

            var result = CreateFinishedResult();
            var a = System.Guid.NewGuid();
            var b = System.Guid.NewGuid();
            registry.Begin(a);
            registry.End(a);
            registry.Begin(b);
            sink.Submit(new GameOutcome(a, result));
            Assert.That(query.TryGetLatest(out _), Is.False);
            Assert.That(score.Get(), Is.Zero);

            var accepted = new GameOutcome(b, result);
            sink.Submit(accepted);
            Assert.That(query.TryGetLatest(out var snapshot), Is.True);
            Assert.That(snapshot.Result, Is.SameAs(result));
            Assert.That(score.Get(), Is.EqualTo(result.Statistics.Score));
            root.Resolve<IHighScoreResetter>().Reset();
            sink.Submit(accepted);
            registry.End(b);
            Assert.That(query.TryGetLatest(out var retained), Is.True);
            Assert.That(retained, Is.SameAs(snapshot));
            Assert.That(score.Get(), Is.Zero);
            registry.Begin(System.Guid.NewGuid());
            Assert.That(query.TryGetLatest(out _), Is.False);
        }

        [TestCase("Assets/Scenes/Start.unity", typeof(StartLifetimeScope))]
        [TestCase("Assets/Scenes/Game.unity", typeof(GameLifetimeScope))]
        [TestCase("Assets/Scenes/Result.unity", typeof(ResultLifetimeScope))]
        public void SceneLifetimeScopeBuildsUnderRoot(string scenePath, System.Type scopeType)
        {
            var root = BuildRoot();
            var scope = BuildScene(root, scenePath);
            Assert.That(scope, Is.InstanceOf(scopeType));
            Assert.That(scope.Container, Is.Not.Null);
        }

        [Test]
        public void CancelledOrConsumedPracticeReservationDoesNotAffectNextNormalGameBuild()
        {
            var root = BuildRoot();
            var request = root.Container.Resolve<PracticeRequest>();

            // 予約して取り消した直後の Game 組み立ては通常営業になる（B5）。
            long cancelledToken = request.Reserve();
            Assert.That(request.Pending, Is.True);
            Assert.That(request.Cancel(cancelledToken), Is.True);
            Assert.That(request.Pending, Is.False);

            var normalAfterCancel = BuildScene(root, "Assets/Scenes/Game.unity");
            Assert.That(normalAfterCancel.Container.Resolve<GameSimulation>().Lesson, Is.Null);
            CloseScene(normalAfterCancel);

            // 予約した1回分だけが練習として消費され、次の Game 組み立ては通常営業に戻る。
            long reservedToken = request.Reserve();
            Assert.That(request.Cancel(cancelledToken), Is.False);
            Assert.That(request.Pending, Is.True);

            var practiceGame = BuildScene(root, "Assets/Scenes/Game.unity");
            Assert.That(practiceGame.Container.Resolve<GameSimulation>().Lesson, Is.Not.Null);
            Assert.That(request.Pending, Is.False);
            Assert.That(request.Cancel(reservedToken), Is.False);
            CloseScene(practiceGame);

            var nextNormal = BuildScene(root, "Assets/Scenes/Game.unity");
            Assert.That(nextNormal.Container.Resolve<GameSimulation>().Lesson, Is.Null);
            CloseScene(nextNormal);
        }

        static GameResult CreateFinishedResult()
        {
            // 確定値は必ず Core の Finished 遷移から得る。EditMode では実ロードできない。
            var shape = HitShape.Circle(0.5f);
            var simulation = new GameSimulation(new GameRules(1, "none", 16, 6),
                new HitShapeSet(shape, shape, shape, shape, shape, shape),
                new LayoutRule(new[] { new Vec2(0, 0), new Vec2(16, 0), new Vec2(16, 6), new Vec2(0, 6) },
                    new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(6, 3), [SpawnIds.Fire] = new Vec2(10, 3) },
                    new[] { new Vec2(0, 3), new Vec2(16, 3) }), seed: 1);
            return simulation.Step(new InputFrame(new PotInput(default, true), default)).Result;
        }

        LifetimeScope BuildScene(RootLifetimeScope root, string scenePath)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            _openedScenes.Add(scene);

            var scopes = FindScopes(scene);
            Assert.That(scopes, Has.Count.EqualTo(1), $"{scenePath} には LifetimeScope を1つだけ置く");

            // 実行時は VContainerSettings が Root を親にする。Edit モードではそれが動かないので、親を直接渡す
            scopes[0].parentReference.Object = root;
            scopes[0].Build();

            return scopes[0];
        }

        void CloseScene(LifetimeScope scope)
        {
            var scene = scope.gameObject.scene;
            scope.DisposeCore();
            EditorSceneManager.CloseScene(scene, true);
            _openedScenes.Remove(scene);
        }

        RootLifetimeScope BuildRoot()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RootPrefabPath);
            Assert.That(prefab, Is.Not.Null, $"{RootPrefabPath} が見つからない");

            // Edit モードでは Awake が呼ばれないので、自動では組み立てられない
            var instance = Object.Instantiate(prefab);
            _createdObjects.Add(instance);
            var root = instance.GetComponent<RootLifetimeScope>();
            Assert.That(root, Is.Not.Null, $"{RootPrefabPath} に RootLifetimeScope がない");

            // 設定と記録の実サービスを使い、保存先だけをテストごとに隔離する。
            var storage = new InMemoryStorage();
            using (LifetimeScope.Enqueue(builder =>
            {
                Assert.That(builder.Exists(typeof(ISettingsStore), true), Is.True);
                Assert.That(builder.Exists(typeof(IHighScoreStore), true), Is.True);
                builder.RegisterInstance(storage).As<ISettingsStore, IHighScoreStore>();
            }))
                root.Build();
            Assert.That(root.Container.Resolve<ISettingsStore>(), Is.SameAs(storage));
            Assert.That(root.Container.Resolve<IHighScoreStore>(), Is.SameAs(storage));
            return root;
        }

        sealed class InMemoryStorage : ISettingsStore, IHighScoreStore
        {
            StoredSettings settings = new StoredSettings();
            int score;

            StoredSettings ISettingsStore.Load() => settings;
            int IHighScoreStore.Load() => score;
            public bool TrySave(StoredSettings value) { settings = value; return true; }
            public bool TrySave(int value) { score = value; return true; }
        }

        static List<LifetimeScope> FindScopes(Scene scene)
        {
            var scopes = new List<LifetimeScope>();
            foreach (var go in scene.GetRootGameObjects())
            {
                scopes.AddRange(go.GetComponentsInChildren<LifetimeScope>(true));
            }
            return scopes;
        }
    }
}
