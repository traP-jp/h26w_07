using System;
using Hackathon26Win07.Contracts.Common;
using R3;
using VContainer;

namespace Hackathon26Win07.Infrastructure
{
    public static class SettingsRegistration
    {
        public static void RegisterSettingsService(this IContainerBuilder builder, string key = "Settings")
        {
            builder.RegisterInstance<ISettingsStore>(new PlayerPrefsSettingsStore(key));
            builder.Register<SettingsService>(Lifetime.Singleton).As<ISettingsReader, ISettingsWriter>();
        }
    }

    public sealed class SettingsService : ISettingsReader, ISettingsWriter, IDisposable
    {
        // タイトルと一時停止メニューの共通スライダーに合わせる。
        const float MaxSensitivity = 2f;

        readonly ISettingsStore store;
        readonly ReactiveProperty<float> bgmVolume;
        readonly ReactiveProperty<float> seVolume;
        readonly ReactiveProperty<float> wheelSensitivity;

        public SettingsService(ISettingsStore store)
        {
            this.store = store;
            var saved = store.Load();
            bgmVolume = new ReactiveProperty<float>(Limit(saved.BgmVolume, 1f));
            seVolume = new ReactiveProperty<float>(Limit(saved.SeVolume, 1f));
            wheelSensitivity = new ReactiveProperty<float>(Limit(saved.WheelSensitivity, MaxSensitivity));
        }

        public ReadOnlyReactiveProperty<float> BgmVolume => bgmVolume;
        public ReadOnlyReactiveProperty<float> SeVolume => seVolume;
        public ReadOnlyReactiveProperty<float> WheelSensitivity => wheelSensitivity;

        public void SetBgmVolume(float value) => bgmVolume.Value = Limit(value, 1f);
        public void SetSeVolume(float value) => seVolume.Value = Limit(value, 1f);
        public void SetWheelSensitivity(float value) => wheelSensitivity.Value = Limit(value, MaxSensitivity);

        public bool Save() => store.TrySave(new StoredSettings
        {
            BgmVolume = bgmVolume.Value,
            SeVolume = seVolume.Value,
            WheelSensitivity = wheelSensitivity.Value
        });

        public void Dispose()
        {
            bgmVolume.Dispose();
            seVolume.Dispose();
            wheelSensitivity.Dispose();
        }

        static float Limit(float value, float max) => float.IsNaN(value) ? 1f : Math.Clamp(value, 0f, max);
    }
}
