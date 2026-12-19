using System;
using Hackathon26Win07.Game.Core;
using R3;

namespace Hackathon26Win07.Game.TypeIII
{
    // 加熱が進んでいるか（WorldState.Order.Heating）を HudPresenter へ渡す受け口。
    // HudDisplay には入っていないので、IGameOutput.World から Heating だけを読む（PotSpeechSource が Events を受けるのと同じ形）。
    // 意味は D03 の OrderState の行のとおり。値の増え方から「進んでいる」を推測しない
    public sealed class HeatingSource
    {
        public Observable<bool> Heating { get; }

        public HeatingSource(Observable<bool> heating)
        {
            Heating = heating ?? throw new ArgumentNullException(nameof(heating));
        }

        // 変わったときだけ流す。購読した時点の値もすぐ届く（World は最新値を持つ）
        public static HeatingSource FromWorld(ReadOnlyReactiveProperty<WorldState> world)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            return new HeatingSource(world.Select(state => state != null && state.Order.Heating).DistinctUntilChanged());
        }

        // World の無い組み立て（手動確認用のシーンなど）では加熱は進まない扱いにする
        public static HeatingSource None => new HeatingSource(Observable.Return(false));
    }
}
