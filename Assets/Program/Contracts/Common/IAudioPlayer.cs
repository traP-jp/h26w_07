namespace Hackathon26Win07.Contracts.Common
{
    public interface IAudioPlayer
    {
        void PlayBgm(string id);
        void StopBgm();
        void PlaySe(string id);
        void StartLoopSe(string id);
        void StopLoopSe(string id);
    }
}
