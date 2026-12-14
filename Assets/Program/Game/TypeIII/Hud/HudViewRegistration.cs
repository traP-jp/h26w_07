using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // HUD と一時停止メニューの View・Presenter を Game Scope に登録する（W16）。
    // 呼ぶのは Game の配線（W33 #73）。IHudHandler は RegisterTypeIII()（W15）で登録されている前提。
    // HudView・PauseMenuView は Game のシーンに1つだけ置く Prefab のインスタンスなので、Scope と同じシーンから探す（補足 8.4）。
    // シーンから探すには LifetimeScope が要るので、Scope なしで組み立てる RegisterTypeIII() には入れない
    public static class HudViewRegistration
    {
        public static void RegisterHudView(this IContainerBuilder builder)
        {
            builder.RegisterComponentInHierarchy<HudView>();
            builder.RegisterComponentInHierarchy<PauseMenuView>();
            builder.RegisterEntryPoint<HudPresenter>().AsSelf();
            builder.RegisterEntryPoint<PauseMenuPresenter>().AsSelf();
        }
    }
}
