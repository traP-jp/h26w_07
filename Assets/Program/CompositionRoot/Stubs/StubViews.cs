using Hackathon26Win07.Contracts.Common;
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
    }
}
