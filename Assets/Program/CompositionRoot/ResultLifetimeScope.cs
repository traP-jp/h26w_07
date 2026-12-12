using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    // Result Scene の寿命。Result の Presentation 側を登録する。
    // 各パッケージの登録メソッド（builder.Register〜()）を呼ぶだけにする。
    public sealed class ResultLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterStubResultView();
        }
    }
}
