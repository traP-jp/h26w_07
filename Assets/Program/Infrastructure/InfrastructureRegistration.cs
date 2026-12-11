using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Infrastructure
{
    // Infrastructure の登録メソッド。RootLifetimeScope から呼ぶ（team-development-supplement.md 8.3）。
    public static class InfrastructureRegistration
    {
        public static void RegisterInfrastructure(this IContainerBuilder builder)
        {
            builder.RegisterEntryPoint<Letterbox>();
        }
    }
}
