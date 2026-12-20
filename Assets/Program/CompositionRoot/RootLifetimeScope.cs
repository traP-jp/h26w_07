using Hackathon26Win07.Infrastructure;
using Hackathon26Win07.Infrastructure.Content;
using Hackathon26Win07.Result;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    // アプリケーション全体の寿命（architecture.md 12.2）。Infrastructure、制作データ、Result の Application 側を登録する。
    // VContainerSettings の Root LifetimeScope に指定し、起動時に1回だけ作る。
    // 各パッケージの登録メソッド（builder.Register〜()）を呼ぶだけにする。
    public sealed class RootLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            var practice = new PracticeRepository();
            builder.RegisterInstance(practice.Request);
            builder.RegisterInstance<Hackathon26Win07.Contracts.Game.IPracticeEntry>(practice);
            builder.RegisterInfrastructure();
            builder.RegisterContent();
            builder.RegisterPresentationServices();
            builder.RegisterResultApplication();
        }
    }
}
