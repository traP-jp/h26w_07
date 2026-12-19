using System;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // 開始の合図の Presenter（W56、仕様書 12.3）。
    // 「Ready?」は公開状態の OpeningTicks だけで、「GO!」は事象 ShopOpened だけで出す。開店の時刻をここで数えない。
    // 同じ Tick の公開状態は事象より先に届くので、OpeningTicks が 0 になった状態で「Ready?」を消し、続く ShopOpened で「GO!」を出す。
    public sealed class StartSignalPresenter : IInitializable, IDisposable
    {
        readonly IGameOutput _output;
        readonly StartSignalView _view;
        readonly IUiTextReader _texts;
        readonly PresentationRules _rules;
        readonly long _readyTicks;
        readonly CompositeDisposable _subscriptions = new CompositeDisposable();
        long _previousOpening;
        bool _readyShown;

        public StartSignalPresenter(IGameOutput output, StartSignalView view, IUiTextReader texts,
            PresentationCatalog catalog)
        {
            _output = output ?? throw new ArgumentNullException(nameof(output));
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
            _rules = catalog?.Rules ?? throw new ArgumentNullException(nameof(catalog));
            _readyTicks = (long)Math.Round((double)_rules.StartReadySeconds * GameRules.TicksPerSecond,
                MidpointRounding.AwayFromZero);
        }

        public void Initialize()
        {
            _view.SetLabels(_texts.GetText(GameUiTextKeys.SignalReady), _texts.GetText(GameUiTextKeys.SignalGo));
            _view.Hide();
            _output.World.Subscribe(ShowOpening).AddTo(_subscriptions);
            _output.Events.Subscribe(gameEvent =>
            {
                if (gameEvent is ShopOpened) _view.ShowGo(_rules.StartGoSeconds);
            }).AddTo(_subscriptions);
        }

        void ShowOpening(WorldState world)
        {
            // 開店前に停止から再開すると、開店前が最初からやり直しになって残りが増える。
            // 「Ready?」を開店前のすべてで出す設定では範囲から出ないので、増えたことを見て出し直す
            long opening = world.OpeningTicks;
            bool restarted = opening > _previousOpening;
            _previousOpening = opening;

            _view.SetPaused(world.Status == GameStatus.Paused);
            if (world.Status == GameStatus.Finished)
            {
                _readyShown = false;
                _view.Hide();
            }
            else if (opening <= 0 || opening > _readyTicks)
            {
                _readyShown = false;
                _view.HideReady();
            }
            else if (!_readyShown || restarted)
            {
                _readyShown = true;
                _view.ShowReady(_rules.StartReadySeconds);
            }
        }

        public void Dispose()
        {
            _subscriptions.Dispose();
            if (_view != null) _view.Hide();
        }
    }
}
