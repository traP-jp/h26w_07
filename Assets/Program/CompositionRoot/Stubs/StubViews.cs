using System;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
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
}
