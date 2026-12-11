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

    public interface IBreakTestMissing
    {
    }

    // 壊し方 A: 登録されていない依存を受け取る。Build で VContainerException になる
    public sealed class BreakTestEntryPoint : IStartable
    {
        public BreakTestEntryPoint(IBreakTestMissing missing)
        {
        }

        public void Start()
        {
        }
    }
}
