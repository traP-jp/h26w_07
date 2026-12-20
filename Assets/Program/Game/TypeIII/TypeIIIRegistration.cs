using Hackathon26Win07.Contracts.Game;
using VContainer;

namespace Hackathon26Win07.Game.TypeIII
{
    // Type III の登録メソッド。GameLifetimeScope から呼ぶ（team-development-supplement.md 8.3）。
    // 盤面・演出の Model と View は、それぞれの作業でここに足す。
    public static class TypeIIIRegistration
    {
        // seed は営業の Seed（RegisterTypeII と同じ値）。客の見た目の並びだけに使う（仕様書 12.1、W66）
        public static void RegisterTypeIII(this IContainerBuilder builder, int seed = 0)
        {
            builder.Register(resolver => new CustomerSequence(resolver.Resolve<PresentationCatalog>().Customers, seed),
                Lifetime.Scoped);
            // HUD と一時停止メニュー（W15）
            builder.Register<HudUseCase>(Lifetime.Scoped);
            builder.Register<HudHandler>(Lifetime.Scoped).As<IHudHandler>();
            // 演出・SE の要求と調理ループ（W17）
            builder.Register<EffectUseCase>(Lifetime.Scoped);
            builder.Register<EffectHandler>(Lifetime.Scoped).As<IEffectHandler>();
        }
    }
}
