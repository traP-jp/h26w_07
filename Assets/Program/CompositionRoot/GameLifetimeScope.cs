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
            // W33 移行中。シーン所有者が同じ GameObject に StageLayout を配置したら実経路を使う。
            // 配置後の参照漏れや不正値はそのまま初期化エラーにする。
            if (!TryGetComponent<StageLayout>(out var stage))
            {
                builder.RegisterStubLayout();
                builder.RegisterStubSession();
                builder.RegisterStubTypeI();
                builder.RegisterStubTypeII();
                builder.RegisterStubGameView();
                return;
            }

            var id = Guid.NewGuid();
            builder.RegisterInstance(stage.ToRule());
            builder.RegisterInstance(stage.ToShapeSet());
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
