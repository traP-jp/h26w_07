using System;
using Hackathon26Win07.Game.Session;
using Hackathon26Win07.Game.TypeI;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Settings;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    public sealed class GameLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            var id = Guid.NewGuid();
            // 営業の Seed。Core の乱数（Type II）と客の並び（Type III）に同じ値を渡す（仕様書 12.1）
            var seed = id.GetHashCode();
            builder.RegisterSession();
            builder.RegisterTypeI();
            builder.RegisterTypeII(id, seed);
            builder.RegisterTypeIII(seed);
            builder.RegisterBoard();
            builder.RegisterHudView();
            builder.RegisterSettingsUI();
            builder.RegisterEffects();
            builder.RegisterEntryPoint<GameSessionLifetime>(Lifetime.Scoped).WithParameter("sessionId", id);
        }
    }
}
