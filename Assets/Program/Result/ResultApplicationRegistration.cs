using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using VContainer;

namespace Hackathon26Win07.Result
{
    public static class ResultApplicationRegistration
    {
        public static void RegisterResultApplication(this IContainerBuilder builder)
        {
            builder.Register(resolver => new ResultApplication(
                    resolver.Resolve<IHighScoreWriter>(), resolver.Resolve<ISceneNavigator>(),
                    resolver.TryResolve<PresentationCatalog>(out var catalog) ? catalog.Rules.EndFinishSeconds : 0f),
                Lifetime.Singleton)
                .AsSelf().As<IGameSessionRegistry, IGameResultSink, IResultQuery>()
                .As<IResultTransitionRetry>();
        }
    }
}
