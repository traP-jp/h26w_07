using System;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Result;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    static class StubViews
    {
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
