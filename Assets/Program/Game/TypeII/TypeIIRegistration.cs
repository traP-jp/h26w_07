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
            // シーンの営業では配置を必須とする。シーンを持たない単体試験では配置と形状を直接登録する。
            if (builder.ApplicationOrigin is LifetimeScope)
            {
                builder.RegisterComponentInHierarchy<StageLayout>();
                builder.Register(resolver => resolver.Resolve<StageLayout>().ToRule(), Lifetime.Scoped);
                builder.Register(resolver => resolver.Resolve<StageLayout>().ToShapeSet(), Lifetime.Scoped);
            }

            builder.Register(resolver =>
            {
                var simulation = new GameSimulation(resolver.Resolve<IGameRulesProvider>().GetRules(),
                    resolver.Resolve<HitShapeSet>(), resolver.Resolve<LayoutRule>(), seed);
                if (resolver.TryResolve<Hackathon26Win07.Contracts.Common.PracticeRequest>(out var request)
                    && request.Pending)
                {
                    request.Pending = false;
                    simulation.BeginPractice(PracticeData.Load());
                }
                return simulation;
            }, Lifetime.Scoped);
            builder.RegisterGameOutput(sessionId);
            builder.RegisterEntryPoint<FixedTickDriver>(Lifetime.Scoped).AsSelf();
        }
    }
}
