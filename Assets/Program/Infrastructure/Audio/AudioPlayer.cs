using Hackathon26Win07.Contracts.Common;
using UnityEngine;

namespace Hackathon26Win07.Infrastructure
{
    public interface IAudioOutput
    {
        void PlayBgm(AudioClip clip);
        void StopBgm();
        void PlaySe(AudioClip clip);
    }

    public sealed class AudioPlayer : IAudioPlayer
    {
        readonly IAudioOutput output;

        public AudioPlayer(IAudioOutput output) => this.output = output;

        public void PlayBgm(string id)
        {
            var clip = LoadClip(id);
            if (clip != null) output.PlayBgm(clip);
        }

        public void StopBgm() => output.StopBgm();

        public void PlaySe(string id)
        {
            var clip = LoadClip(id);
            if (clip != null) output.PlaySe(clip);
        }

        // IDは Resources/Audio からの相対パス。拡張子は含めない。
        static AudioClip LoadClip(string id)
        {
            var clip = string.IsNullOrWhiteSpace(id) ? null : Resources.Load<AudioClip>("Audio/" + id);
            if (clip == null) Debug.LogWarning($"音声素材が見つかりません（ID {id}）。");
            return clip;
        }
    }
}
