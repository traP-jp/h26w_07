using System;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using R3;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // 一時停止メニューの Presenter（W16）。
    // 開閉は IHudHandler.MenuOpen（確定した営業状態）だけで決める。再開を押しただけでは閉じない（W15-03）。
    // 設定画面を開いている間はメニューの3つのボタンを押せなくし、閉じたら停止中のメニューに戻る。
    // その間の再開・設定・途中退出を受け付けないのは HudHandler（W15）で、View の interactable は見た目の上での二重の守り。
    // ボタンの押下は IHudHandler の3つの操作だけに渡す（View → Presenter → Handler）。
    public sealed class PauseMenuPresenter : IInitializable, IDisposable
    {
        readonly IHudHandler _handler;
        readonly PauseMenuView _view;
        readonly IUiTextReader _texts;
        readonly IAudioPlayer _audio;
        readonly CompositeDisposable _subscriptions = new CompositeDisposable();
        bool _exitStarted;

        public PauseMenuPresenter(IHudHandler handler, PauseMenuView view, IUiTextReader texts, ISpriteResolver images,
            IAudioPlayer audio)
        {
            // 絵は View が実行時に作る（W74）ので、共有の画像は受け取るだけで使わない
            if (images == null) throw new ArgumentNullException(nameof(images));
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _handler = handler ?? throw new ArgumentNullException(nameof(handler));
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
        }

        public void Initialize()
        {
            _view.ShowArtwork();
            _view.SetLabels(_texts.GetText(GameUiTextKeys.Pause), _texts.GetText(GameUiTextKeys.Resume),
                _texts.GetText(CommonUiTextKeys.Settings), _texts.GetText(GameUiTextKeys.ReturnToTitle));
            _handler.MenuOpen.Subscribe(open => _view.SetVisible(open)).AddTo(_subscriptions);
            _handler.SettingsOpen.Subscribe(open =>
            {
                if (!_exitStarted) _view.SetInteractable(!open);
            }).AddTo(_subscriptions);
            _view.BindResume(() => Confirm(_handler.Resume)).AddTo(_subscriptions);
            _view.BindSettings(() => Confirm(_handler.OpenSettings)).AddTo(_subscriptions);
            _view.BindExit(() => Confirm(_handler.ExitToTitle)).AddTo(_subscriptions);
        }

        void Confirm(Action operation)
        {
            _audio.PlaySe(AudioIds.UiConfirm);
            operation();
        }

        // Driver の停止後は設定の開閉で再開ボタンを有効に戻さない。
        public void ShowExit(bool canRetry)
        {
            _exitStarted = true;
            _view.ShowExitOnly(canRetry);
        }

        public void Dispose()
        {
            _subscriptions.Dispose();
        }
    }
}
