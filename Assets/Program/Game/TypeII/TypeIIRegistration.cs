using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeII
{
    public static class TypeIIRegistration
    {
        // 営業IDの発行とRootへの登録は Game Scope が行う。
        public static void RegisterTypeII(this IContainerBuilder builder, Guid sessionId, int seed)
        {
            builder.Register(resolver => new GameSimulation(
                resolver.Resolve<IGameRulesProvider>().GetRules(),
                resolver.Resolve<HitShapeSet>(), resolver.Resolve<LayoutRule>(), seed), Lifetime.Scoped);
            builder.RegisterGameOutput(sessionId);
            builder.RegisterEntryPoint<FixedTickDriver>(Lifetime.Scoped).AsSelf();
        }
    }
}
