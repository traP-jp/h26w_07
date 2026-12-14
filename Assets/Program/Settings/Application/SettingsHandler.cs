using System;
using Hackathon26Win07.Contracts.Common;
using R3;
using VContainer;

namespace Hackathon26Win07.Settings
{
    public static class SettingsModelRegistration
    {
        // W25 の RegisterSettingsUI からシーンごとに呼び、Presenter は ISettingsHandler を受け取る。
        public static void RegisterSettingsModel(this IContainerBuilder builder)
        {
            builder.Register<SettingsUseCase>(Lifetime.Scoped);
            builder.Register<SettingsHandler>(Lifetime.Scoped).As<ISettingsScreen, ISettingsHandler>();
        }
    }

    public interface ISettingsHandler
    {
        ReadOnlyReactiveProperty<bool> IsOpen { get; }
        ReadOnlyReactiveProperty<SettingsDialog> Dialog { get; }
        ISettingsReader Values { get; }
        void SetBgmVolume(float value);
        void SetSeVolume(float value);
        void SetWheelSensitivity(float value);
        void RequestReset();
        void AnswerReset(bool approved);
        void Close();
    }

    sealed class SettingsHandler : ISettingsScreen, ISettingsHandler, IDisposable
    {
        readonly SettingsUseCase settings;
        readonly ReactiveProperty<bool> open = new ReactiveProperty<bool>(false);
        bool closing;
        bool disposed;

        public SettingsHandler(SettingsUseCase settings) => this.settings = settings;

        public ReadOnlyReactiveProperty<bool> IsOpen => open;
        public ReadOnlyReactiveProperty<SettingsDialog> Dialog => settings.Dialog;
        public ISettingsReader Values => settings.Values;

        bool CanInteract => !disposed && !closing && open.Value;

        public void Open()
        {
            if (!disposed && !closing) open.Value = true;
        }

        public void SetBgmVolume(float value)
        {
            if (CanInteract) settings.SetBgmVolume(value);
        }

        public void SetSeVolume(float value)
        {
            if (CanInteract) settings.SetSeVolume(value);
        }

        public void SetWheelSensitivity(float value)
        {
            if (CanInteract) settings.SetWheelSensitivity(value);
        }

        public void RequestReset()
        {
            if (CanInteract) settings.RequestReset();
        }

        public void AnswerReset(bool approved)
        {
            if (CanInteract) settings.AnswerReset(approved);
        }

        public void Close()
        {
            if (!CanInteract) return;
            // ダイアログの変更通知から再び Close されても二重保存しない。
            closing = true;
            try
            {
                // 失敗時は画面を開いたままにして再試行を受け付ける。
                if (settings.TrySave() && !disposed) open.Value = false;
            }
            finally
            {
                closing = false;
            }
        }

        public void Dispose()
        {
            disposed = true;
            open.Dispose();
        }
    }
}
