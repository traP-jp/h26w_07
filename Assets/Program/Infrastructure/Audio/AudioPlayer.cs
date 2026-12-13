using Hackathon26Win07.Contracts.Common;
using UnityEngine;

namespace Hackathon26Win07.Infrastructure
{
    public interface IAudioOutput
    {
        void PlayBgm(AudioClip clip);
        void StopBgm();
        void PlaySe(AudioClip clip);
        void StartLoopSe(AudioClip clip);
        void StopLoopSe();
    }

    public sealed class AudioPlayer : IAudioPlayer
    {
        readonly IAudioOutput output;
        string loopSeId;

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

        public void StartLoopSe(string id)
        {
            if (loopSeId != null && id == loopSeId) return;
            var clip = LoadClip(id);
            if (clip == null) return;
            output.StartLoopSe(clip);
            loopSeId = id;
        }

        public void StopLoopSe(string id)
        {
            // 別の音に切り替えた後に、以前のIDの停止要求が届く場合がある。
            if (loopSeId == null || id != loopSeId) return;
            output.StopLoopSe();
            loopSeId = null;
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
