using System;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Settings;
using NUnit.Framework;
using R3;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class SettingsHandlerTests
    {
        RecordingServices services;
        IObjectResolver scope;
        ISettingsScreen screen;
        ISettingsHandler handler;

        [SetUp]
        public void SetUp()
        {
            services = new RecordingServices();
            var builder = new ContainerBuilder();
            builder.RegisterInstance<ISettingsReader>(services);
            builder.RegisterInstance<ISettingsWriter>(services);
            builder.RegisterInstance<IHighScoreResetter>(services);
            builder.RegisterSettingsModel();
            scope = builder.Build();
            screen = scope.Resolve<ISettingsScreen>();
            handler = scope.Resolve<ISettingsHandler>();
        }

        [TearDown]
        public void TearDown()
        {
            scope.Dispose();
            services.Dispose();
        }

        [Test(Description = "W24-01 変更ごとに該当項目だけ更新し、閉じるときだけ一括保存する")]
        public void AppliesEditsImmediatelyAndSavesOnceOnClose()
        {
            var opened = new List<bool>();
            using var subscription = screen.IsOpen.Subscribe(opened.Add);
            screen.Open();
            screen.Open();
            Assert.That(handler.IsOpen.CurrentValue, Is.True);
            AssertValues(0.2f, 0.8f, 1f);
            handler.SetBgmVolume(0.3f);
            AssertValues(0.3f, 0.8f, 1f);
            handler.SetSeVolume(0.7f);
            AssertValues(0.3f, 0.7f, 1f);
            handler.SetWheelSensitivity(1.5f);
            AssertValues(0.3f, 0.7f, 1.5f);
            handler.SetBgmVolume(0f);
            AssertValues(0f, 0.7f, 1.5f);
            handler.SetSeVolume(1f);
            AssertValues(0f, 1f, 1.5f);
            handler.SetWheelSensitivity(2f);
            AssertValues(0f, 1f, 2f);
            Assert.That(services.Saves, Is.Zero);

            handler.Close();
            handler.Close();
            handler.SetBgmVolume(1f);
            Assert.That(services.Saves, Is.EqualTo(1));
            Assert.That(opened, Is.EqualTo(new[] { false, true, false }));
            screen.Open();
            AssertValues(0f, 1f, 2f);
            Assert.That(services.Changes, Is.EqualTo(6));
        }

        [Test(Description = "W24-02 取消と確認なしの承認を無視し、再要求した承認だけを一度処理する")]
        public void RequiresAnExplicitAnswerToEachRequest()
        {
            screen.Open();
            handler.AnswerReset(true);
            handler.RequestReset();
            Assert.That(handler.Dialog.CurrentValue, Is.EqualTo(SettingsDialog.ConfirmReset));
            handler.AnswerReset(false);
            Assert.That(handler.Dialog.CurrentValue, Is.EqualTo(SettingsDialog.None));
            handler.AnswerReset(true);
            Assert.That(services.Resets, Is.Zero);

            handler.RequestReset();
            handler.AnswerReset(true);
            handler.AnswerReset(true);
            Assert.That(services.Resets, Is.EqualTo(1));
            Assert.That(handler.Dialog.CurrentValue, Is.EqualTo(SettingsDialog.None));
            Assert.That(services.Saves, Is.Zero);
        }

        [Test(Description = "W24-02 確認中に閉じた場合は再表示後も旧回答を受け付けない")]
        public void ClosingClearsThePendingConfirmation()
        {
            screen.Open();
            handler.RequestReset();
            handler.Close();
            handler.RequestReset();
            handler.AnswerReset(true);
            screen.Open();
            handler.AnswerReset(true);
            Assert.That(handler.Dialog.CurrentValue, Is.EqualTo(SettingsDialog.None));
            Assert.That(services.Resets, Is.Zero);
        }

        [Test(Description = "W24-03 保存失敗を表示し、再試行が成功してから閉じる")]
        public void ReportsSaveFailureWithoutClosing()
        {
            screen.Open();
            services.SaveSucceeds = false;
            var shown = new List<SettingsDialog>();
            using var subscription = handler.Dialog.Subscribe(dialog =>
            {
                shown.Add(dialog);
                if (dialog == SettingsDialog.SaveFailed) handler.Close();
            });
            handler.Close();
            Assert.That(shown, Is.EqualTo(new[] { SettingsDialog.None, SettingsDialog.SaveFailed }));
            Assert.That(screen.IsOpen.CurrentValue, Is.True);
            Assert.That(services.Saves, Is.EqualTo(1));
            Assert.That(services.Resets, Is.Zero);

            services.SaveSucceeds = true;
            handler.Close();
            Assert.That(screen.IsOpen.CurrentValue, Is.False);
            Assert.That(handler.Dialog.CurrentValue, Is.EqualTo(SettingsDialog.None));
            Assert.That(services.Saves, Is.EqualTo(2));
        }

        [Test(Description = "W24-03 リセット失敗を表示し、再度の承認なしではやり直さない")]
        public void ReportsResetFailureAndConsumesTheConfirmation()
        {
            screen.Open();
            services.ResetSucceeds = false;
            var shown = new List<SettingsDialog>();
            using var subscription = handler.Dialog.Subscribe(shown.Add);
            handler.RequestReset();
            handler.AnswerReset(true);
            handler.AnswerReset(true);
            Assert.That(shown[shown.Count - 1], Is.EqualTo(SettingsDialog.ResetFailed));
            Assert.That(handler.IsOpen.CurrentValue, Is.True);
            Assert.That(services.Resets, Is.EqualTo(1));
            Assert.That(services.Saves, Is.Zero);
        }

        void AssertValues(float bgm, float se, float sensitivity)
        {
            Assert.That(handler.Values.BgmVolume.CurrentValue, Is.EqualTo(bgm));
            Assert.That(handler.Values.SeVolume.CurrentValue, Is.EqualTo(se));
            Assert.That(handler.Values.WheelSensitivity.CurrentValue, Is.EqualTo(sensitivity));
        }

        sealed class RecordingServices : ISettingsReader, ISettingsWriter, IHighScoreResetter, IDisposable
        {
            readonly ReactiveProperty<float> bgm = new ReactiveProperty<float>(0.2f);
            readonly ReactiveProperty<float> se = new ReactiveProperty<float>(0.8f);
            readonly ReactiveProperty<float> wheel = new ReactiveProperty<float>(1f);

            public ReadOnlyReactiveProperty<float> BgmVolume => bgm;
            public ReadOnlyReactiveProperty<float> SeVolume => se;
            public ReadOnlyReactiveProperty<float> WheelSensitivity => wheel;
            public int Changes;
            public int Saves;
            public int Resets;
            public bool SaveSucceeds = true;
            public bool ResetSucceeds = true;

            public void SetBgmVolume(float value) { Changes++; bgm.Value = value; }
            public void SetSeVolume(float value) { Changes++; se.Value = value; }
            public void SetWheelSensitivity(float value) { Changes++; wheel.Value = value; }
            public bool Save() { Saves++; return SaveSucceeds; }
            public bool Reset() { Resets++; return ResetSucceeds; }

            public void Dispose()
            {
                bgm.Dispose();
                se.Dispose();
                wheel.Dispose();
            }
        }
    }
}
