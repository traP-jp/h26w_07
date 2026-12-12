using System;
using Hackathon26Win07.Contracts.Common;
using R3;
using UnityEngine;

namespace Hackathon26Win07.CompositionRoot
{
    sealed class StubSettings : ISettingsReader, ISettingsWriter, IDisposable
    {
        readonly ReactiveProperty<float> wheelSensitivity = new ReactiveProperty<float>(1f);
        readonly ReactiveProperty<float> bgmVolume = new ReactiveProperty<float>(1f);
        readonly ReactiveProperty<float> seVolume = new ReactiveProperty<float>(1f);

        public ReadOnlyReactiveProperty<float> WheelSensitivity => wheelSensitivity;
        public ReadOnlyReactiveProperty<float> BgmVolume => bgmVolume;
        public ReadOnlyReactiveProperty<float> SeVolume => seVolume;

        public void SetWheelSensitivity(float value) => wheelSensitivity.Value = Mathf.Max(0f, value);
        public void SetBgmVolume(float value) => bgmVolume.Value = Mathf.Clamp01(value);
        public void SetSeVolume(float value) => seVolume.Value = Mathf.Clamp01(value);
        public bool Save() => true; // B10 は Root の生存中だけ保持する。

        public void Dispose()
        {
            wheelSensitivity.Dispose();
            bgmVolume.Dispose();
            seVolume.Dispose();
        }
    }

    sealed class StubHighScore : IHighScoreReader, IHighScoreWriter, IHighScoreResetter
    {
        int highScore;

        public int Get() => highScore;

        public HighScoreUpdate Submit(int score)
        {
            int previous = highScore;
            highScore = Math.Max(previous, score);
            return new HighScoreUpdate(previous, highScore, highScore > previous, false);
        }

        public bool Reset()
        {
            highScore = 0;
            return true;
        }
    }

    sealed class StubAudioPlayer : IAudioPlayer
    {
        public void PlayBgm(string id) => Debug.Log($"[B10] BGM再生 {id}");
        public void StopBgm() => Debug.Log("[B10] BGM停止");
        public void PlaySe(string id) => Debug.Log($"[B10] SE再生 {id}");
    }
}
