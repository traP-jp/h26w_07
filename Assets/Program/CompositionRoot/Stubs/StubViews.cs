using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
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

    sealed class StubResultView : IStartable
    {
        readonly StubPanel panel;
        readonly ISceneNavigator scenes;
        readonly IResultQuery query;

        public StubResultView(StubPanel panel, ISceneNavigator scenes, IResultQuery query)
        {
            this.panel = panel;
            this.scenes = scenes;
            this.query = query;
        }

        public void Start()
        {
            panel.Mount();
            if (query.TryGetLatest(out var latest))
            {
                var stats = latest.Result.Statistics;
                var quality = stats.AverageQuality?.ToString("0%") ?? "--%";
                panel.Main.Add(StubPanel.Title($"Score   {stats.Score}"));
                panel.Main.Add(new Label($"Served   {stats.SuccessCount}     Failed   {stats.FailureCount}     Quality   {quality}"));
                panel.Main.Add(new Label($"Best score   {latest.HighScore.Current}"));
            }
            else panel.Main.Add(StubPanel.Title("No result yet"));
            panel.Main.Add(StubPanel.ActionButton("return-start", "Back to title", () => panel.Navigate(scenes.GoToStartAsync).Forget()));
        }
    }
}
