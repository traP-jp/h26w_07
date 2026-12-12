using System;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    sealed class StubGameView : IInitializable, IStartable, IDisposable
    {
        readonly StubPanel panel;
        readonly IGameOutput output;
        readonly IGameControl control;
        readonly ISettingsScreen settings;
        readonly ISceneNavigator scenes;
        readonly CompositeDisposable subscriptions = new CompositeDisposable();
        readonly Label progress = new Label();
        readonly VisualElement actions = new VisualElement();

        public StubGameView(StubPanel panel, IGameOutput output, IGameControl control, ISettingsScreen settings, ISceneNavigator scenes)
        {
            this.panel = panel;
            this.output = output;
            this.control = control;
            this.settings = settings;
            this.scenes = scenes;
        }

        public void Initialize()
        {
            output.World.Subscribe(ShowWorld).AddTo(subscriptions);
            output.Status.Subscribe(ShowStatus).AddTo(subscriptions);
            output.Events.Subscribe(e => Debug.Log($"[B10] {e.GetType().Name} @ {e.Tick}")).AddTo(subscriptions);
        }

        public void Start()
        {
            panel.Mount();
            panel.Main.Add(progress);
            panel.Main.Add(actions);
        }

        void ShowWorld(WorldState world)
        {
            if (world == null) return;
            var seconds = world.RemainingTicks / (float)GameRules.TicksPerSecond;
            progress.text = $"Time left   {seconds:0.0}s       Score   {world.Statistics.Score}";
            if (world.Statistics.PlayedTicks % GameRules.TicksPerSecond == 0)
                Debug.Log($"[B10] World @ {world.Statistics.PlayedTicks}   {progress.text}");
        }

        void ShowStatus(GameStatus status)
        {
            Debug.Log($"[B10] Status {status}");
            actions.Clear();
            if (status == GameStatus.Finished)
            {
                actions.Add(StubPanel.Title("Service complete"));
                actions.Add(StubPanel.ActionButton("retry-result", "Show results", () => panel.Navigate(scenes.GoToResultAsync).Forget()));
                return;
            }
            if (status == GameStatus.Paused)
            {
                actions.Add(StubPanel.Title("Paused"));
                actions.Add(StubPanel.ActionButton("resume", "Resume", () => control.Request(ControlRequest.Resume)));
                actions.Add(StubPanel.ActionButton("open-settings", "Settings", settings.Open));
            }
            else
            {
                actions.Add(StubPanel.Title("Serving"));
                actions.Add(StubPanel.ActionButton("pause", "Pause", () => control.Request(ControlRequest.Pause)));
            }
            actions.Add(StubPanel.ActionButton("exit", "Leave service", Leave));
        }

        void Leave()
        {
            // 退出を決めた時点で Driver は停止する。ロードに失敗しても退出だけは再試行できる。
            actions.Clear();
            actions.Add(StubPanel.Title("Service stopped"));
            actions.Add(StubPanel.ActionButton("retry-exit", "Back to title", control.Exit));
            control.Exit();
        }

        public void Dispose() => subscriptions.Dispose();
    }
}
