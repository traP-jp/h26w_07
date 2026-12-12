using R3;

namespace Hackathon26Win07.Contracts.Common
{
    public interface ISettingsReader
    {
        ReadOnlyReactiveProperty<float> WheelSensitivity { get; }
        ReadOnlyReactiveProperty<float> BgmVolume { get; }
        ReadOnlyReactiveProperty<float> SeVolume { get; }
    }

    public interface ISettingsWriter
    {
        void SetWheelSensitivity(float value);
        void SetBgmVolume(float value);
        void SetSeVolume(float value);
        bool Save();
    }

    public interface ISettingsScreen
    {
        void Open();
        ReadOnlyReactiveProperty<bool> IsOpen { get; }
    }
}
