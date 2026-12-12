using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    // 1回の営業の寿命。Session、Type I〜III（Core は Type II の一部）、Settings UI・一時停止 UI を登録する。
    // 編集するのは統合担当だけ（team-development-supplement.md 8.4）。
    // 各パッケージの登録メソッド（builder.Register〜()）を呼ぶだけにする。
    public sealed class GameLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterStubLayout();
            builder.RegisterStubSession();
            builder.RegisterStubTypeI();
            builder.RegisterStubTypeII();
            builder.RegisterStubGameView();
        }
    }
}
