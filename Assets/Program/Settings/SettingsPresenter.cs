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
        readonly IAudioPlayer audio;
        readonly CompositeDisposable subscriptions = new CompositeDisposable();
        CancellationTokenRegistration onDestroy;
        bool initialized;
        bool disposed;

        public SettingsPresenter(SettingsView view, ISettingsHandler handler, IUiTextReader texts, IAudioPlayer audio)
        {
            this.view = view;
            this.handler = handler;
            this.texts = texts;
            this.audio = audio;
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
            view.Reset.onClick.AddListener(RequestReset);
            view.Confirm.onClick.AddListener(Confirm);
            view.Cancel.onClick.AddListener(Cancel);
            view.Close.onClick.AddListener(Close);
            view.CloseX.onClick.AddListener(Close);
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

        void RequestReset()
        {
            audio.PlaySe(AudioIds.UiConfirm);
            handler.RequestReset();
        }

        void Confirm()
        {
            audio.PlaySe(AudioIds.UiConfirm);
            handler.AnswerReset(true);
        }

        void Cancel()
        {
            audio.PlaySe(AudioIds.UiConfirm);
            handler.AnswerReset(false);
        }

        void Close()
        {
            audio.PlaySe(AudioIds.UiConfirm);
            handler.Close();
        }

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
            view.Reset.onClick.RemoveListener(RequestReset);
            view.Confirm.onClick.RemoveListener(Confirm);
            view.Cancel.onClick.RemoveListener(Cancel);
            view.Close.onClick.RemoveListener(Close);
            view.CloseX.onClick.RemoveListener(Close);
            view.Show(false);
        }
    }
}
