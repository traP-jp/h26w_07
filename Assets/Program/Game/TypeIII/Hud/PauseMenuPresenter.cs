using System;
using R3;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // 一時停止メニューの Presenter（W16）。
    // 開閉は IHudHandler.MenuOpen（確定した営業状態）だけで決める。再開を押しただけでは閉じない（W15-03）。
    // 設定画面を開いている間はメニューの3つのボタンを押せなくし、閉じたら停止中のメニューに戻る。
    // これはこの PR（W16）で決めた UI の扱い。HudHandler の Resume()・ExitToTitle() は設定画面の開閉を見ないので、
    // その間の守りは View の interactable だけになる（扱いは moppu599 の確認待ち）。
    // ボタンの押下は IHudHandler の3つの操作だけに渡す（View → Presenter → Handler）。
    public sealed class PauseMenuPresenter : IInitializable, IDisposable
    {
        readonly IHudHandler _handler;
        readonly PauseMenuView _view;
        readonly CompositeDisposable _subscriptions = new CompositeDisposable();

        public PauseMenuPresenter(IHudHandler handler, PauseMenuView view)
        {
            _handler = handler ?? throw new ArgumentNullException(nameof(handler));
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
        }

        public void Initialize()
        {
            _handler.MenuOpen.Subscribe(open => _view.SetVisible(open)).AddTo(_subscriptions);
            _handler.SettingsOpen.Subscribe(open => _view.SetInteractable(!open)).AddTo(_subscriptions);
            _view.BindResume(_handler.Resume).AddTo(_subscriptions);
            _view.BindSettings(_handler.OpenSettings).AddTo(_subscriptions);
            _view.BindExit(_handler.ExitToTitle).AddTo(_subscriptions);
        }

        public void Dispose()
        {
            _subscriptions.Dispose();
        }
    }
}
