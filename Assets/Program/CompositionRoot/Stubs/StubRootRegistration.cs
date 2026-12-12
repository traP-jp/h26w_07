using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using VContainer;

namespace Hackathon26Win07.CompositionRoot
{
    static class StubRootRegistration
    {
        // W26〜W29 で RegisterInfrastructure に移した契約から仮登録を外す。
        public static void RegisterStubInfrastructure(this IContainerBuilder builder)
        {
            builder.Register<StubSettings>(Lifetime.Singleton)
                .As<ISettingsReader, ISettingsWriter>();
            builder.Register<StubHighScore>(Lifetime.Singleton)
                .As<IHighScoreReader, IHighScoreWriter, IHighScoreResetter>();
            builder.Register<StubSceneNavigator>(Lifetime.Singleton).As<ISceneNavigator>();
            builder.Register<StubAudioPlayer>(Lifetime.Singleton).As<IAudioPlayer>();
        }

        public static void RegisterStubResultApplication(this IContainerBuilder builder)
        {
            builder.Register<StubResultApplication>(Lifetime.Singleton)
                .As<IGameSessionRegistry, IGameResultSink, IResultQuery>();
        }
    }
}
