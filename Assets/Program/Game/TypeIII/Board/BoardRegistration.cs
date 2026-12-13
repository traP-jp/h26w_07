using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // 盤面の Model・Presenter・View を Game Scope に登録する。
    // 呼ぶのは Game の配線（W33 #73）。LayoutRule・HitShapeSet・PresentationCatalog・ISpriteResolver・IGameOutput は
    // 呼び出し側の Scope か親の Scope に登録されている前提。
    public static class BoardRegistration
    {
        public static void RegisterBoard(this IContainerBuilder builder, BoardView view)
        {
            builder.Register<BoardUseCase>(Lifetime.Singleton);
            builder.Register<BoardHandler>(Lifetime.Singleton).As<IBoardHandler>();
            builder.RegisterComponent(view);
            builder.RegisterEntryPoint<BoardPresenter>().AsSelf();
        }
    }
}
