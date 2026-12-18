using Hackathon26Win07.Contracts.Game;
using VContainer;

namespace Hackathon26Win07.Result
{
    public static class ResultApplicationRegistration
    {
        public static void RegisterResultApplication(this IContainerBuilder builder)
        {
            builder.Register<ResultApplication>(Lifetime.Singleton)
                .AsSelf().As<IGameSessionRegistry, IGameResultSink, IResultQuery>()
                .As<IResultTransitionRetry>();
        }
    }
}
