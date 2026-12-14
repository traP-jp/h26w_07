using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Start
{
    public static class StartRegistration
    {
        public static void RegisterStart(this IContainerBuilder builder)
        {
            builder.Register<StartHandler>(Lifetime.Scoped).As<IStartHandler>();
        }

        public static void RegisterStartView(this IContainerBuilder builder, StartView view)
        {
            builder.RegisterComponent(view);
            builder.RegisterEntryPoint<StartPresenter>(Lifetime.Scoped);
        }
    }
}
