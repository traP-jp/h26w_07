using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    static class StubGameRegistration
    {
        public static void RegisterStubSession(this IContainerBuilder builder)
        {
            builder.Register<StubInputSession>(Lifetime.Scoped)
                .As<IInputSessionWriter, IInputSessionReader>();
        }

        public static void RegisterStubTypeI(this IContainerBuilder builder)
        {
            builder.RegisterEntryPoint<StubTypeI>(Lifetime.Scoped);
        }

        public static void RegisterStubTypeII(this IContainerBuilder builder)
        {
            builder.Register(resolver => new GameSimulation(
                resolver.Resolve<IGameRulesProvider>().GetRules(),
                resolver.Resolve<HitShapeSet>(), resolver.Resolve<LayoutRule>(), seed: 1), Lifetime.Scoped);
            builder.Register<StubGameOutput>(Lifetime.Scoped)
                .AsSelf().As<IGameStatusReader, IGameOutput>();
            builder.RegisterEntryPoint<StubGameDriver>(Lifetime.Scoped);
        }
    }
}
