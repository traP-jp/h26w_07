using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    // 【マージしない】Unity CI がテストの失敗を検出するかを確かめるための、わざと壊した版
    public sealed class GameLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterEntryPoint<BreakTestEntryPoint>();
        }
    }

    // 壊し方 B: 依存は解決できるが、営業の開始時（IStartable.Start）に例外を投げる。
    // Build は通るので EditMode は通り、シーンを実際に動かす PlayMode だけが落ちるはず
    public sealed class BreakTestEntryPoint : IStartable
    {
        public void Start()
        {
            throw new System.InvalidOperationException("壊れ検出の確認 B: 開始時の例外");
        }
    }
}
