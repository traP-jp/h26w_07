using System;
using UnityEngine;

namespace Hackathon26Win07.Infrastructure
{
    [Serializable]
    public sealed class StoredSettings
    {
        public float BgmVolume = 1f;
        public float SeVolume = 1f;
        public float WheelSensitivity = 1f;
    }

    public interface ISettingsStore
    {
        StoredSettings Load();
        bool TrySave(StoredSettings settings);
    }

    internal sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        readonly string key;

        public PlayerPrefsSettingsStore(string key) => this.key = key;

        public StoredSettings Load()
        {
            var settings = new StoredSettings();
            string json = PlayerPrefs.GetString(key);
            if (string.IsNullOrEmpty(json)) return settings;

            try
            {
                JsonUtility.FromJsonOverwrite(json, settings);
                return settings;
            }
            catch (ArgumentException)
            {
                // 読めない場合は初期値で起動し、次の Save まで元のデータは残す。
                return new StoredSettings();
            }
        }

        public bool TrySave(StoredSettings settings)
        {
            try
            {
                // 途中の項目で書き込みに失敗して新旧の値が混在しないよう、1キーにまとめる。
                PlayerPrefs.SetString(key, JsonUtility.ToJson(settings));
                PlayerPrefs.Save();
                return true;
            }
            catch (PlayerPrefsException)
            {
                return false;
            }
        }
    }
}
