using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Result
{
    public static class ResultPresentationRegistration
    {
        public static void RegisterResultPresentation(this IContainerBuilder builder)
        {
            builder.Register<ResultHandler>(Lifetime.Scoped).As<IResultHandler>();
        }

        public static void RegisterResultView(this IContainerBuilder builder, ResultView view)
        {
            builder.RegisterComponent(view);
            builder.RegisterEntryPoint<ResultPresenter>(Lifetime.Scoped);
        }
    }
}
