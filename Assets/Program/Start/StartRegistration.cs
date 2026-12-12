using VContainer;

namespace Hackathon26Win07.Start
{
    public static class StartRegistration
    {
        public static void RegisterStart(this IContainerBuilder builder)
        {
            builder.Register<StartHandler>(Lifetime.Scoped).As<IStartHandler>();
        }
    }
}
