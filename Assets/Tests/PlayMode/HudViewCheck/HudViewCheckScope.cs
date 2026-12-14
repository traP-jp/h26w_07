using Hackathon26Win07.Game.TypeIII;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W16 の手動確認用の Scope（HudViewCheck.unity）。代役の IHudHandler と、本物の HUD・停止メニューの View・Presenter を組む。
    // 本番の Game Scope への配線は W33 #73。
    public sealed class HudViewCheckScope : LifetimeScope
    {
        [SerializeField] HudViewCheck check;

        public HudViewCheck Check => check;

        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance<IHudHandler>(check);
            builder.RegisterHudView();
        }
    }
}
