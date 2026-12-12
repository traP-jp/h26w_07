using UnityEngine;

namespace Hackathon26Win07.Infrastructure
{
    public interface IHighScoreStore
    {
        int Load();
        bool TrySave(int score);
    }

    internal sealed class PlayerPrefsHighScoreStore : IHighScoreStore
    {
        readonly string key;

        public PlayerPrefsHighScoreStore(string key) => this.key = key;

        public int Load() => PlayerPrefs.GetInt(key, 0);

        public bool TrySave(int score)
        {
            try
            {
                PlayerPrefs.SetInt(key, score);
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
