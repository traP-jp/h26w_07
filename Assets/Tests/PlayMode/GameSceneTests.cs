#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W45：本番の Game.unity が、B10 の仮の部品ではなく実経路で組み上がり、画面を操作できること。
    // 保存された内容の検査は EditMode の GameSceneLayoutTests。
    public sealed class GameSceneTests
    {
        GameLifetimeScope _scope;

        IEnumerator LoadGame()
        {
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return GameSceneSteps.WaitForGame();
            _scope = Object.FindFirstObjectByType<GameLifetimeScope>();
        }

        T Get<T>() => _scope.Container.Resolve<T>();

        // 後のテストに本番シーンの営業と画面を残さない
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            var empty = SceneManager.CreateScene("GameSceneTests.Empty");
            var game = SceneManager.GetSceneByName("Game");
            SceneManager.SetActiveScene(empty);
            if (game.IsValid() && game.isLoaded) yield return SceneManager.UnloadSceneAsync(game);
        }

        [UnityTest]
        public IEnumerator W45_05_本番シーンは実経路で組み上がり配置と判定形状が渡る()
        {
            yield return LoadGame();
            var scene = _scope.gameObject.scene;

            Assert.That(Get<IGameControl>(), Is.SameAs(Get<FixedTickDriver>()));
            Assert.That(Get<ISettingsScreen>(), Is.SameAs(Get<ISettingsHandler>()));
            var board = Get<BoardView>();
            var hud = Get<HudView>();
            var menu = Get<PauseMenuView>();
            var settings = Get<SettingsView>();
            foreach (var view in new Component[] { board, hud, menu, settings })
                Assert.That(view.gameObject.scene, Is.EqualTo(scene), view.name);
            Assert.That(Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None),
                Is.Empty, "B10 の仮画面が残っていない");

            var stage = _scope.GetComponent<StageLayout>();
            Assert.That(stage != null, Is.True);
            var layout = Get<LayoutRule>();
            Assert.That(layout.Ports, Is.EqualTo(stage.Ports.Select(StageLayout.ToVec2)));
            Assert.That(layout.MovableArea, Is.EqualTo(stage.MovableArea.Select(StageLayout.ToVec2)));
            Assert.That(layout.Spawns[SpawnIds.Pot], Is.EqualTo(StageLayout.ToVec2(stage.PotSpawn)));
            Assert.That(layout.Spawns[SpawnIds.Fire], Is.EqualTo(StageLayout.ToVec2(stage.FireSpawn)));

            HitShape InScene(string name) => scene.GetRootGameObjects().Single(go => go.name == name)
                .GetComponent<HitShapeAuthoring>().ToShape();
            HitShape InPrefab(string name) => AssetDatabase
                .LoadAssetAtPath<GameObject>($"Assets/Prefabs/Game/{name}.prefab")
                .GetComponent<HitShapeAuthoring>().ToShape();
            var shapes = Get<HitShapeSet>();
            AssertSameShape(shapes.Pot, InScene("Pot"), "鍋");
            AssertSameShape(shapes.Fire, InScene("Fire"), "火");
            AssertSameShape(shapes.Bug, InPrefab("Bug"), "虫");
            AssertSameShape(shapes.Falling, InPrefab("Falling"), "落下物");
            AssertSameShape(shapes.Port, stage.PortShape.ToShape(), "受け渡し口");

            Assert.That(Camera.main != null, Is.True);
            foreach (var canvas in new[] { hud.Canvas, menu.Canvas, settings.GetComponent<Canvas>() })
                Assert.That(canvas.worldCamera, Is.SameAs(Camera.main), canvas.name);

            Assert.That(Get<BoardPresenter>().TryGetView("pot", out _), Is.True);
            var art = board.FixedViews.Single().transform.Find($"{EntityView.VisualName}/{EntityView.ArtName}");
            Assert.That(art != null, Is.True, "調理台の絵が表示されている");
            Assert.That(art.GetComponent<SpriteRenderer>().sprite != null, Is.True, "調理台の絵が表示されている");
        }

        [UnityTest]
        public IEnumerator W45_06_停止メニューと設定のボタンを画面上で押せる()
        {
            yield return LoadGame();
            var events = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(events, Has.Length.EqualTo(1));
            var module = events[0].GetComponent<InputSystemUIInputModule>();
            Assert.That(module != null, Is.True);
            Assert.That(module.actionsAsset != null, Is.True);
            // 下の操作はクリックの処理を直接呼ぶので、実際のマウスに必要な設定はここで確かめる
            Assert.That(module.point != null, Is.True, "マウスの位置のアクションが未設定");
            Assert.That(module.leftClick != null, Is.True, "左クリックのアクションが未設定");

            var output = Get<IGameOutput>();
            var menu = Get<PauseMenuView>();
            var screen = Get<ISettingsScreen>();
            yield return GameSceneSteps.OpenPauseMenu(_scope.Container);
            GameSceneSteps.ClickAtCenter(menu.SettingsButton);
            Assert.That(screen.IsOpen.CurrentValue, Is.True);
            Assert.That(menu.ResumeButton.interactable, Is.False);
            yield return null;
            GameSceneSteps.ClickAtCenter(GameSceneSteps.SettingsButton(_scope.Container, "Close"));
            Assert.That(screen.IsOpen.CurrentValue, Is.False);
            Assert.That(menu.IsVisible && menu.ResumeButton.IsInteractable(), Is.True);
            yield return null;

            long ticks = output.World.CurrentValue.Statistics.PlayedTicks;
            GameSceneSteps.ClickAtCenter(menu.ResumeButton);
            yield return GameSceneSteps.WaitUntil(() => output.Status.CurrentValue == GameStatus.Running &&
                output.World.CurrentValue.Statistics.PlayedTicks > ticks, "営業が再開しません。");
            Assert.That(menu.IsVisible, Is.False);
        }

        static void AssertSameShape(HitShape actual, HitShape expected, string label)
        {
            Assert.That(actual.Type, Is.EqualTo(expected.Type), label);
            Assert.That(actual.Radius, Is.EqualTo(expected.Radius), label);
            Assert.That(actual.Size, Is.EqualTo(expected.Size), label);
            Assert.That(actual.Offset, Is.EqualTo(expected.Offset), label);
        }
    }
}
#endif
