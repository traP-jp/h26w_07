namespace Hackathon26Win07.Contracts.Common
{
    public interface IAudioPlayer
    {
        void PlayBgm(string id);
        void StopBgm();
        void PlaySe(string id);
    }
}
