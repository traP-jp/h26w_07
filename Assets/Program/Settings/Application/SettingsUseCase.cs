using System;
using Hackathon26Win07.Contracts.Common;
using R3;

namespace Hackathon26Win07.Settings
{
    public enum SettingsDialog { None, ConfirmReset, ResetFailed, SaveFailed }

    sealed class SettingsUseCase : IDisposable
    {
        readonly ISettingsWriter writer;
        readonly IHighScoreResetter scores;
        readonly ReactiveProperty<SettingsDialog> dialog = new ReactiveProperty<SettingsDialog>(SettingsDialog.None);

        public ISettingsReader Values { get; }
        public ReadOnlyReactiveProperty<SettingsDialog> Dialog => dialog;

        public SettingsUseCase(ISettingsReader values, ISettingsWriter writer, IHighScoreResetter scores)
        {
            Values = values;
            this.writer = writer;
            this.scores = scores;
        }

        public void SetBgmVolume(float value) => writer.SetBgmVolume(value);
        public void SetSeVolume(float value) => writer.SetSeVolume(value);
        public void SetWheelSensitivity(float value) => writer.SetWheelSensitivity(value);

        public void RequestReset() => dialog.Value = SettingsDialog.ConfirmReset;

        public void AnswerReset(bool approved)
        {
            if (dialog.Value != SettingsDialog.ConfirmReset) return;

            // 同じ確認への二重回答を防ぐため、リセット前に確認待ちを解除する。
            dialog.Value = SettingsDialog.None;
            if (approved && !scores.Reset())
                dialog.Value = SettingsDialog.ResetFailed;
        }

        public bool TrySave()
        {
            bool saved = writer.Save();
            dialog.Value = saved ? SettingsDialog.None : SettingsDialog.SaveFailed;
            return saved;
        }

        public void Dispose() => dialog.Dispose();
    }
}
