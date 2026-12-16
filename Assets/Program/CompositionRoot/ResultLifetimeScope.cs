using Hackathon26Win07.Result;
using UnityEngine;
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
            var prefab = Resources.Load<ResultView>("ResultView");
            if (prefab == null)
                throw new MissingReferenceException("Resources/ResultView に ResultView がありません。");

            var view = Instantiate(prefab, transform);
            builder.RegisterResultView(view);
        }
    }
}
