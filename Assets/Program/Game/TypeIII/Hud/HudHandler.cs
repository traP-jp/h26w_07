using System;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;

namespace Hackathon26Win07.Game.TypeIII
{
    // HUD と一時停止メニューの表示値・操作を Presenter（W16）へ渡す口。
    public interface IHudHandler
    {
        // 購読した時点で最新の表示値が届く。以後は公開状態が配信されるたびに届く
        ReadOnlyReactiveProperty<HudDisplay> Hud { get; }
        // Core が確定した営業状態が Paused の間だけ true
        ReadOnlyReactiveProperty<bool> MenuOpen { get; }
        // 設定画面が開いているか（ISettingsScreen.IsOpen をそのまま渡す）
        ReadOnlyReactiveProperty<bool> SettingsOpen { get; }

        // 次の3つは、破棄する前で MenuOpen が true の間だけ受け付ける。受け付けないときは何もしない
        // MenuOpen が true で SettingsOpen が false の間だけ、再開を要求する（閉じるのは Status が Running になってから）
        void Resume();
        // MenuOpen が true で SettingsOpen が false の間だけ、設定画面を開く（開いている間は重ねて開かない）
        void OpenSettings();
        // MenuOpen が true で SettingsOpen が false の間だけ、途中退出を要求する
        void ExitToTitle();
    }

    // IGameOutput を購読して HUD の表示値とメニューの開閉を保持し、メニューの操作を所定の契約へ渡す（W15）。
    // 購読は Game Scope の寿命に合わせ、Dispose でまとめて解除する。
    public sealed class HudHandler : IHudHandler, IDisposable
    {
        readonly IGameControl _control;
        readonly ISettingsScreen _settings;
        readonly ReactiveProperty<HudDisplay> _hud;
        readonly ReactiveProperty<bool> _menuOpen;
        readonly CompositeDisposable _subscriptions = new CompositeDisposable();
        // Dispose 後も _menuOpen は最後の値を保つため、操作の受付はこれで止める
        bool _disposed;

        public HudHandler(IGameOutput output, HudUseCase useCase, IGameControl control, ISettingsScreen settings)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }
            if (useCase == null)
            {
                throw new ArgumentNullException(nameof(useCase));
            }
            _control = control ?? throw new ArgumentNullException(nameof(control));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

            // 購読を始めた時点の最新状態から組み立てる。過去の事象は使わない
            _hud = new ReactiveProperty<HudDisplay>(useCase.Build(output.World.CurrentValue));
            _menuOpen = new ReactiveProperty<bool>(IsPaused(output.Status.CurrentValue));
            // 失敗理由は World の後に一度だけ届く。反応中の表情だけを Game Scope に残し、
            // Presenter の再購読時も台詞や SE の事象を再送せずに復元する。
            bool burnt = false;
            output.World.Subscribe(world =>
            {
                if (world.Customer.ReactionId == null || world.Customer.ReactionId == ReactionIds.Success)
                    burnt = false;
                _hud.Value = useCase.Build(world, burnt);
            }).AddTo(_subscriptions);
            output.Events.Subscribe(e =>
            {
                var world = output.World.CurrentValue;
                if (world.Customer.ReactionId == null || world.Customer.ReactionId == ReactionIds.Success) return;
                if (e is DishFailed failed &&
                    failed.Reason is DishFailureReason.Burn or DishFailureReason.Overcook or DishFailureReason.Oil)
                {
                    burnt = true;
                    _hud.Value = useCase.Build(world, burnt);
                }
            }).AddTo(_subscriptions);
            // 開閉は確定した Status だけで決める。再開を要求しただけでは閉じない（W15-03、architecture.md 6.2）
            output.Status.Subscribe(status => _menuOpen.Value = IsPaused(status)).AddTo(_subscriptions);
        }

        public ReadOnlyReactiveProperty<HudDisplay> Hud => _hud;
        public ReadOnlyReactiveProperty<bool> MenuOpen => _menuOpen;
        public ReadOnlyReactiveProperty<bool> SettingsOpen => _settings.IsOpen;

        // メニューの操作は、メニューが開いている（停止中）間だけ受け付ける。破棄した後は受け付けない。
        // 設定画面が開いている間は、再開と途中退出を受け付けない（設定画面を閉じてから操作する）
        public void Resume()
        {
            if (AcceptsMenuOperation() && !_settings.IsOpen.CurrentValue)
            {
                _control.Request(ControlRequest.Resume);
            }
        }

        // 設定画面は Settings の実装が開く（D04-4）。開いている間は重ねて開かない
        public void OpenSettings()
        {
            if (AcceptsMenuOperation() && !_settings.IsOpen.CurrentValue)
            {
                _settings.Open();
            }
        }

        // 途中退出は Type II に渡す。結果を作らずにタイトルへ戻すのは Type II の責務（D03-7、D04-1）
        public void ExitToTitle()
        {
            if (AcceptsMenuOperation() && !_settings.IsOpen.CurrentValue)
            {
                _control.Exit();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            // 先に購読を解除してから、Presenter へ渡している値を閉じる
            _subscriptions.Dispose();
            _hud.Dispose();
            _menuOpen.Dispose();
        }

        bool AcceptsMenuOperation()
        {
            return !_disposed && _menuOpen.Value;
        }

        static bool IsPaused(GameStatus status)
        {
            return status == GameStatus.Paused;
        }
    }
}
