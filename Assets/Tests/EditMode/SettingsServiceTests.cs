using System.Collections.Generic;
using Hackathon26Win07.Infrastructure;
using NUnit.Framework;
using R3;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class SettingsServiceTests
    {
        [Test(Description = "W26-01 各項目の変更を直ちにその購読者だけへ送る")]
        public void NotifiesChangesIndependently()
        {
            using var settings = new SettingsService(new RecordingStore());
            var music = new List<float>();
            var effects = new List<float>();
            var sensitivity = new List<float>();
            using var bgm = settings.BgmVolume.Subscribe(music.Add);
            using var se = settings.SeVolume.Subscribe(effects.Add);
            using var wheel = settings.WheelSensitivity.Subscribe(sensitivity.Add);

            settings.SetBgmVolume(0f);
            Assert.That(music, Is.EqualTo(new[] { 1f, 0f }));
            Assert.That(settings.SeVolume.CurrentValue, Is.EqualTo(1f));
            settings.SetSeVolume(0f);
            Assert.That(effects, Is.EqualTo(new[] { 1f, 0f }));
            settings.SetBgmVolume(1f);
            Assert.That(settings.SeVolume.CurrentValue, Is.Zero);
            settings.SetSeVolume(1f);
            Assert.That(settings.BgmVolume.CurrentValue, Is.EqualTo(1f));

            settings.SetWheelSensitivity(2f);
            Assert.That(sensitivity, Is.EqualTo(new[] { 1f, 2f }));
            Assert.That(music, Is.EqualTo(new[] { 1f, 0f, 1f }));
            Assert.That(effects, Is.EqualTo(new[] { 1f, 0f, 1f }));
        }

        [Test(Description = "W26-01 保存済みの値と変更値を同じ範囲に収める")]
        public void LimitsLoadedAndUpdatedValues()
        {
            var store = new RecordingStore();
            store.Saved.BgmVolume = -1f;
            store.Saved.SeVolume = 1.5f;
            store.Saved.WheelSensitivity = 3f;
            using var settings = new SettingsService(store);
            Assert.That(settings.BgmVolume.CurrentValue, Is.Zero);
            Assert.That(settings.SeVolume.CurrentValue, Is.EqualTo(1f));
            Assert.That(settings.WheelSensitivity.CurrentValue, Is.EqualTo(2f));

            settings.SetBgmVolume(2f);
            settings.SetSeVolume(-0.1f);
            settings.SetWheelSensitivity(-1f);
            Assert.That(settings.BgmVolume.CurrentValue, Is.EqualTo(1f));
            Assert.That(settings.SeVolume.CurrentValue, Is.Zero);
            Assert.That(settings.WheelSensitivity.CurrentValue, Is.Zero);
            settings.SetWheelSensitivity(float.NaN);
            Assert.That(settings.WheelSensitivity.CurrentValue, Is.EqualTo(1f));
        }

        [Test(Description = "W26-02 Save の呼び出しまで書き込まず、最新の3値をまとめて保存する")]
        public void SavesLatestSettingsOnlyOnRequest()
        {
            var store = new RecordingStore();
            using (var settings = new SettingsService(store))
            {
                settings.SetBgmVolume(0f);
                settings.SetBgmVolume(0.25f);
                settings.SetSeVolume(0.5f);
                settings.SetWheelSensitivity(1.5f);
                Assert.That(store.Writes, Is.Zero);
                Assert.That(store.Saved.BgmVolume, Is.EqualTo(1f));
                Assert.That(settings.Save(), Is.True);
                settings.SetBgmVolume(1f);
            }

            Assert.That(store.Writes, Is.EqualTo(1));
            Assert.That(store.Saved.BgmVolume, Is.EqualTo(0.25f));
            Assert.That(store.Saved.SeVolume, Is.EqualTo(0.5f));
            Assert.That(store.Saved.WheelSensitivity, Is.EqualTo(1.5f));
        }

        [Test(Description = "W26-02 保存失敗は false で通知し、変更値を維持して再試行できる")]
        public void KeepsCurrentValuesAfterFailedSave()
        {
            var store = new RecordingStore { Fail = true };
            using var settings = new SettingsService(store);
            settings.SetSeVolume(0.25f);
            Assert.That(settings.Save(), Is.False);
            Assert.That(store.Writes, Is.EqualTo(1));
            Assert.That(store.Saved.SeVolume, Is.EqualTo(1f));
            Assert.That(settings.SeVolume.CurrentValue, Is.EqualTo(0.25f));

            store.Fail = false;
            Assert.That(settings.Save(), Is.True);
            Assert.That(store.Saved.SeVolume, Is.EqualTo(0.25f));
        }

        sealed class RecordingStore : ISettingsStore
        {
            public StoredSettings Saved = new StoredSettings();
            public int Writes;
            public bool Fail;

            public StoredSettings Load() => Saved;

            public bool TrySave(StoredSettings settings)
            {
                Writes++;
                if (Fail) return false;
                Saved = settings;
                return true;
            }
        }
    }
}
