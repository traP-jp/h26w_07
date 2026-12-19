using System;
using System.Threading;
using Hackathon26Win07.Contracts.Common;
using R3;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Settings
{
    public static class SettingsUIRegistration
    {
        // Start と Game の各 Scope に、シーン所有者が配置した共用 Prefab を一つ登録する。
        public static void RegisterSettingsUI(this IContainerBuilder builder)
        {
            builder.RegisterSettingsModel();
            builder.RegisterComponentInHierarchy<SettingsView>();
            builder.RegisterEntryPoint<SettingsPresenter>(Lifetime.Scoped);
        }
    }

    public sealed class SettingsPresenter : IInitializable, IDisposable
    {
        readonly SettingsView view;
        readonly ISettingsHandler handler;
        readonly IUiTextReader texts;
        readonly CompositeDisposable subscriptions = new CompositeDisposable();
        CancellationTokenRegistration onDestroy;
        bool initialized;
        bool disposed;

        public SettingsPresenter(SettingsView view, ISettingsHandler handler, IUiTextReader texts)
        {
            this.view = view;
            this.handler = handler;
            this.texts = texts;
        }

        public void Initialize()
        {
            if (initialized || disposed) return;
            initialized = true;
            var values = handler.Values;
            values.BgmVolume.Subscribe(view.ShowBgm).AddTo(subscriptions);
            values.SeVolume.Subscribe(view.ShowSe).AddTo(subscriptions);
            values.WheelSensitivity.Subscribe(view.ShowWheel).AddTo(subscriptions);
            handler.Dialog.Subscribe(ShowDialog).AddTo(subscriptions);
            handler.IsOpen.Subscribe(ShowScreen).AddTo(subscriptions);
            view.Bgm.onValueChanged.AddListener(handler.SetBgmVolume);
            view.Se.onValueChanged.AddListener(handler.SetSeVolume);
            view.Wheel.onValueChanged.AddListener(handler.SetWheelSensitivity);
            view.Reset.onClick.AddListener(handler.RequestReset);
            view.Confirm.onClick.AddListener(Confirm);
            view.Cancel.onClick.AddListener(Cancel);
            view.Close.onClick.AddListener(handler.Close);
            view.CloseX.onClick.AddListener(handler.Close);
            onDestroy = view.destroyCancellationToken.Register(Dispose);
        }

        void ShowScreen(bool open)
        {
            if (open)
            {
                view.ShowLabels(texts.GetText(CommonUiTextKeys.Settings),
                    texts.GetText(CommonUiTextKeys.BgmVolume), texts.GetText(CommonUiTextKeys.SeVolume),
                    texts.GetText(CommonUiTextKeys.WheelSensitivity), texts.GetText(CommonUiTextKeys.ResetHighScore),
                    texts.GetText(CommonUiTextKeys.Close), texts.GetText(CommonUiTextKeys.ConfirmReset),
                    texts.GetText(CommonUiTextKeys.Confirm), texts.GetText(CommonUiTextKeys.Cancel));
            }
            view.Show(open);
        }

        void ShowDialog(SettingsDialog dialog)
        {
            var message = dialog switch
            {
                SettingsDialog.ResetFailed => texts.GetText(CommonUiTextKeys.ResetFailed),
                SettingsDialog.SaveFailed => texts.GetText(CommonUiTextKeys.SaveFailed),
                _ => string.Empty
            };
            view.ShowDialog(dialog == SettingsDialog.ConfirmReset, message);
        }

        void Confirm() => handler.AnswerReset(true);
        void Cancel() => handler.AnswerReset(false);

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onDestroy.Dispose();
            subscriptions.Dispose();
            if (view == null || !initialized) return;
            view.Bgm.onValueChanged.RemoveListener(handler.SetBgmVolume);
            view.Se.onValueChanged.RemoveListener(handler.SetSeVolume);
            view.Wheel.onValueChanged.RemoveListener(handler.SetWheelSensitivity);
            view.Reset.onClick.RemoveListener(handler.RequestReset);
            view.Confirm.onClick.RemoveListener(Confirm);
            view.Cancel.onClick.RemoveListener(Cancel);
            view.Close.onClick.RemoveListener(handler.Close);
            view.CloseX.onClick.RemoveListener(handler.Close);
            view.Show(false);
        }
    }
}
