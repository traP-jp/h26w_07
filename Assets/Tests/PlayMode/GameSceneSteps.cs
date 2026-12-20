using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeI;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using Hackathon26Win07.Settings;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // 本番の Game シーンを操作する、テスト用の共通の手順（W45）。
    internal static class GameSceneSteps
    {
        // W38 の見本（一品・妨害なし・受取口は固定）。毎回読み込むので、呼び出し側で値を変えてよい
        internal static ContentData SampleData() => ContentData.Read(file =>
            Resources.Load<TextAsset>("W38/" + System.IO.Path.GetFileNameWithoutExtension(file)).bytes);

        // W38 の見本の営業の長さだけを変える
        internal static GameContent SampleContent(decimal durationSec)
        {
            var data = SampleData();
            data.Balance.Core.Session.DurationSec = durationSec;
            return new GameContent(data, "normal");
        }

        // 後片付け。失敗したテストの後でも呼ばれるので、待ちきれなくても Assert しない。
        // 代わりに作る空のシーンは、次のテストが Single でシーンを読み込むときに消える
        internal static IEnumerator CloseScenes()
        {
            IEnumerable<Scene> Scenes() => Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i));
            float deadline = Time.realtimeSinceStartup + 10;
            while (Scenes().Any(scene => !scene.isLoaded) && Time.realtimeSinceStartup < deadline) yield return null;
            SceneManager.SetActiveScene(SceneManager.CreateScene($"GameSceneSteps.Empty-{Guid.NewGuid():N}"));
            var closing = Scenes().Where(s => s.isLoaded && (s.name is "Start" or "Game" or "Result")).ToArray();
            PlaceTestListener(closing);
            foreach (var scene in closing)
                yield return SceneManager.UnloadSceneAsync(scene);
        }

        // 空のシーンには AudioListener が無く、次のテストがシーンを読み込むまでに音が鳴っていると、
        // Unity が不在のログを出して後のテストのログ検査（W30-02 など）を落とす。その間だけ試験用のものを置く。
        // 閉じるシーンのものは先に無効にし、同じフレームで入れ替える。不在にも2つにもならない
        internal static void PlaceTestListener(Scene[] closing)
        {
            AudioListener[] Active() => Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)
                .Where(listener => listener.isActiveAndEnabled).ToArray();

            var active = Active();
            if (active.Any(listener => !closing.Contains(listener.gameObject.scene))) return;
            foreach (var listener in active) listener.enabled = false;
            // アクティブな空のシーンに作られるので、Single の読み込みでは空のシーンと一緒に消える
            var testListener = new GameObject("GameSceneSteps.Listener", typeof(AudioListener)).GetComponent<AudioListener>();
            SceneManager.sceneLoaded += RemoveTestListener;

            // Additive では空のシーンが残るので、ほかの有効なリスナーができたら消す
            void RemoveTestListener(Scene scene, LoadSceneMode mode)
            {
                if (testListener != null)
                {
                    if (!Active().Any(listener => listener != testListener)) return;
                    testListener.enabled = false; // Destroy はフレームの終わりまで効かない
                    Object.Destroy(testListener.gameObject);
                }
                SceneManager.sceneLoaded -= RemoveTestListener;
            }
        }

        internal static IEnumerator WaitUntil(Func<bool> condition, string message)
        {
            float deadline = Time.realtimeSinceStartup + 30;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), message);
                yield return null;
            }
        }

        internal static IEnumerator WaitForGame() => WaitUntil(() =>
        {
            if (SceneManager.GetActiveScene().name != "Game") return false;
            var scope = Object.FindFirstObjectByType<GameLifetimeScope>();
            return scope != null && scope.Container != null &&
                   scope.Container.Resolve<IGameOutput>().World.CurrentValue.Statistics.PlayedTicks >= 1;
        }, "Game シーンの営業が始まりません。");

        // 開店前（W56、仕様書 12.3）を実 Driver で終わらせる。営業は1 Tick も進めない。開店済みなら何もしない。
        // Driver は Scope を作った次のフレームから動くので、作ったら1フレーム待ってから呼ぶ
        internal static void OpenShop(IObjectResolver game)
        {
            var driver = game.Resolve<FixedTickDriver>();
            OpenShop(() => game.Resolve<IGameOutput>().World.CurrentValue,
                () => driver.Advance(1d / GameRules.TicksPerSecond));
        }

        // 配信を省いて Core を直接進めるテスト用
        internal static void OpenShop(GameSimulation simulation) =>
            OpenShop(() => simulation.Current, () => simulation.Step(default));

        static void OpenShop(Func<WorldState> world, Action tick)
        {
            long played = world().Statistics.PlayedTicks;
            for (long left = world().OpeningTicks; left > 0; left--) tick();
            Assert.That(world().OpeningTicks, Is.Zero, "開店しません。");
            Assert.That(world().Statistics.PlayedTicks, Is.EqualTo(played), "開店前に営業が進みました。");
        }

        internal static IEnumerator OpenPauseMenu(IObjectResolver game)
        {
            var status = game.Resolve<IGameStatusReader>().Status;
            var menu = game.Resolve<PauseMenuView>();
            game.Resolve<IGameInputHandler>().OnTogglePause();
            yield return WaitUntil(() => status.CurrentValue == GameStatus.Paused && menu.IsVisible &&
                                         menu.ResumeButton.IsInteractable(), "停止メニューが開きません。");
            yield return null; // 表示した直後は描画順が未定でレイキャストに当たらない
        }

        // StartSceneTests.ClickAtCenter と同じ。別の Canvas の透明な要素に入力を奪われていないことも確かめる
        internal static void ClickAtCenter(Button button)
        {
            string name = button.name;
            Assert.That(button.IsInteractable(), Is.True, name);
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var camera = button.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            Assert.That(camera != null, Is.True, $"{name} のルート Canvas にカメラが設定されていません");
            var events = EventSystem.current;
            Assert.That(events != null, Is.True, "EventSystem がありません");
            var pointer = new PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, $"{name} center={pointer.position}, camera={camera.pixelRect}");
            var target = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            Assert.That(target, Is.SameAs(button.gameObject), name);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
        }

        internal static Button SettingsButton(IObjectResolver game, string name) =>
            game.Resolve<SettingsView>().GetComponentsInChildren<Button>(true).Single(b => b.name == name);

        // 1フレームの中で実 Driver を1 Tick ずつ進め、受け取り→加熱→完成→納品を行う。SampleContent の営業で使う
        internal static void DeliverOneDish(IObjectResolver game)
        {
            var driver = game.Resolve<FixedTickDriver>();
            var writer = game.Resolve<IInputSessionWriter>();
            var output = game.Resolve<IGameOutput>();
            var layout = game.Resolve<LayoutRule>();
            var ports = layout.Ports;
            // 口には移動可能範囲の左右の端で触れる。範囲は #76 で調整するので、値は配置から取る
            float leftEnd = layout.MovableArea.Min(vertex => vertex.X);
            float rightEnd = layout.MovableArea.Max(vertex => vertex.X);
            WorldState World() => output.World.CurrentValue;

            void Advance(Func<bool> done, int limit, string message)
            {
                for (int i = 0; i < limit && !done(); i++) driver.Advance(1d / GameRules.TicksPerSecond);
                Assert.That(done(), Is.True, message);
            }

            void MovePot(float x, float z)
            {
                const float tolerance = 0.06f; // 1 Tick の移動量は0.1
                bool Near(float a, float b) => Mathf.Abs(a - b) <= tolerance;
                void Axis(Func<bool> done, Vector2F direction)
                {
                    writer.SetPotMove(direction);
                    Advance(done, 300, $"鍋が ({x}, {z}) に届きません。");
                }
                if (!Near(World().Pot.Position.X, x))
                    Axis(() => Near(World().Pot.Position.X, x),
                        new Vector2F(Mathf.Sign(x - World().Pot.Position.X), 0));
                if (!Near(World().Pot.Position.Z, z))
                    Axis(() => Near(World().Pot.Position.Z, z),
                        new Vector2F(0, Mathf.Sign(z - World().Pot.Position.Z)));
                writer.SetPotMove(default);
            }

            OpenShop(game);
            bool completed = false;
            using var events = output.Events.Subscribe(e => completed |= e is DishCompleted);

            Advance(() => World().Order.Arrived, 60, "注文が届きません。");
            MovePot(leftEnd, ports[World().Order.PickupPortIndex].Z);
            writer.PressInteract();
            Advance(() => World().Pot.HasOrder, 3, "料理を受け取れません。");

            // 火に重ねて火力50%にすると137.5℃で、見本の中火の帯（120〜145℃）に入る
            MovePot(World().Fire.Position.X, World().Fire.Position.Z);
            writer.SetPowerTarget(0.5f);
            Advance(() => completed, 5 * GameRules.TicksPerSecond, "料理が完成しません。");
            writer.SetPowerTarget(0f);

            MovePot(rightEnd, ports[World().Order.DeliveryPortIndex].Z);
            writer.PressInteract();
            Advance(() => World().Statistics.SuccessCount == 1, 3, "料理を納品できません。");
        }
    }
}
