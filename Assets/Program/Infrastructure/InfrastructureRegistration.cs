using Hackathon26Win07.Contracts.Common;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Infrastructure
{
    // Infrastructure の登録メソッド。RootLifetimeScope から呼ぶ（team-development-supplement.md 8.3）。
    public static class InfrastructureRegistration
    {
        public static void RegisterInfrastructure(this IContainerBuilder builder)
        {
            builder.RegisterSettingsService();
            builder.RegisterHighScore();
            builder.Register<UnityAudioOutput>(Lifetime.Singleton).As<IAudioOutput>();
            builder.Register<AudioPlayer>(Lifetime.Singleton).As<IAudioPlayer>();
            builder.RegisterEntryPoint<Letterbox>();
            builder.Register<UnitySceneLoader>(Lifetime.Singleton).As<ISceneLoader>();
            builder.Register<SceneNavigator>(Lifetime.Singleton).As<ISceneNavigator>();
        }
    }
}
