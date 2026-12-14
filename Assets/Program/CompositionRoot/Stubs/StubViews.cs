using System;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Result;
using R3;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    static class StubViews
    {
        public static void RegisterStubStartView(this IContainerBuilder builder)
        {
            builder.Register<StubPanel>(Lifetime.Scoped);
            builder.Register<StubSettingsScreen>(Lifetime.Scoped).As<ISettingsScreen>();
            builder.RegisterEntryPoint<StubStartView>();
        }

        public static void RegisterStubGameView(this IContainerBuilder builder)
        {
            builder.Register<StubPanel>(Lifetime.Scoped);
            builder.Register<StubSettingsScreen>(Lifetime.Scoped).As<ISettingsScreen>();
            builder.RegisterEntryPoint<StubGameView>();
        }

        public static void RegisterStubResultView(this IContainerBuilder builder)
        {
            builder.Register<StubPanel>(Lifetime.Scoped);
            builder.RegisterEntryPoint<StubResultView>();
        }
    }

    sealed class StubStartView : IStartable, IDisposable
    {
        readonly StubPanel panel;
        readonly ISceneNavigator scenes;
        readonly ISettingsScreen settings;
        readonly IHighScoreReader record;
        IDisposable onClose;

        public StubStartView(StubPanel panel, ISceneNavigator scenes, ISettingsScreen settings, IHighScoreReader record)
        {
            this.panel = panel;
            this.scenes = scenes;
            this.settings = settings;
            this.record = record;
        }

        public void Start()
        {
            panel.Mount();
            var score = new Label();
            onClose?.Dispose();
            onClose = settings.IsOpen.Subscribe(_ => score.text = $"Best score   {record.Get()}");
            panel.Main.Add(StubPanel.Title("Kitchen • B10"));
            panel.Main.Add(score);
            panel.Main.Add(StubPanel.ActionButton("start-game", "Start service", () => panel.Navigate(scenes.GoToGameAsync).Forget()));
            panel.Main.Add(StubPanel.ActionButton("open-settings", "Settings", settings.Open));
        }

        public void Dispose() => onClose?.Dispose();
    }

    sealed class StubResultView : IStartable, IDisposable
    {
        readonly StubPanel panel;
        readonly IResultHandler handler;
        Button back;

        public StubResultView(StubPanel panel, IResultHandler handler)
        {
            this.panel = panel;
            this.handler = handler;
        }

        public void Start()
        {
            panel.Mount();
            if (handler.TryGetLatest(out var display))
            {
                var stats = display.Statistics;
                panel.Main.Add(StubPanel.Title($"Score   {stats.Score}"));
                panel.Main.Add(new Label($"Served   {stats.SuccessCount}     Failed   {stats.FailureCount}     Quality   {display.AverageQualityText}"));
                panel.Main.Add(new Label($"Best score   {display.HighScore.Current}"));
            }
            else panel.Main.Add(StubPanel.Title("No result yet"));
            back = StubPanel.ActionButton("return-start", "Back to title", ReturnToStart);
            panel.Main.Add(back);
        }

        void ReturnToStart() => panel.Navigate(handler.ReturnToStartAsync).Forget();

        public void Dispose()
        {
            if (back != null) back.clicked -= ReturnToStart;
        }
    }
}
