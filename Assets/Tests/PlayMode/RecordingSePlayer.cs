using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;

namespace Hackathon26Win07.Tests.PlayMode
{
    // UI の操作が音声サービスに届いた回数を、実際の再生から独立して確認する。
    sealed class RecordingSePlayer : IAudioPlayer
    {
        public readonly List<string> Played = new List<string>();
        public void PlaySe(string id) => Played.Add(id);
        public void PlayBgm(string id) { }
        public void StopBgm() { }
        public void StartLoopSe(string id) { }
        public void StopLoopSe(string id) { }
    }
}
