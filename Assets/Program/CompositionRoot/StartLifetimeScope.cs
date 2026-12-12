using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    // Start Scene の寿命。Start と Settings UI を登録する。
    // 各パッケージの登録メソッド（builder.Register〜()）を呼ぶだけにする。
    public sealed class StartLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterStubStartView();
        }
    }
}
