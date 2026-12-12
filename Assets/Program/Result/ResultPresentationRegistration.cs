using VContainer;

namespace Hackathon26Win07.Result
{
    public static class ResultPresentationRegistration
    {
        public static void RegisterResultPresentation(this IContainerBuilder builder)
        {
            builder.Register<ResultHandler>(Lifetime.Scoped).As<IResultHandler>();
        }
    }
}
