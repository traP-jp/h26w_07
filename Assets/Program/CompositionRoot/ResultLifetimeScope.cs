using Hackathon26Win07.Result;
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
            builder.RegisterResultPresentation();
            // W23 の実画面が揃うまでは B10 の仮画面で同じ Handler を使う。
            builder.RegisterStubResultView();
        }
    }
}
