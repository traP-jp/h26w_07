using System;
using Hackathon26Win07.Contracts.Common;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // 営業中の BGM を鳴らす。営業の状態は見ない。Game の Scope の寿命がそのまま鳴らす期間になる
    public sealed class GameBgmPresenter : IInitializable, IDisposable
    {
        readonly IAudioPlayer audio;
        bool playing;

        public GameBgmPresenter(IAudioPlayer audio) => this.audio = audio;

        public void Initialize()
        {
            playing = true;
            audio.PlayBgm(AudioIds.KitchenBgm);
        }

        public void Dispose()
        {
            if (!playing) return;
            playing = false;
            audio.StopBgm();
        }
    }
}
