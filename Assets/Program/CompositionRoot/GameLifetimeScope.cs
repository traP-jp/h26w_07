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
            builder.RegisterSession();
            builder.RegisterTypeI();
            builder.RegisterTypeII(id, id.GetHashCode());
            builder.RegisterTypeIII();
            builder.RegisterBoard();
            builder.RegisterHudView();
            builder.RegisterSettingsUI();
            builder.RegisterEffects();
            builder.RegisterEntryPoint<GameSessionLifetime>(Lifetime.Scoped).WithParameter("sessionId", id);
        }
    }
}
