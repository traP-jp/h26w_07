using Hackathon26Win07.Contracts.Common;
using VContainer;

namespace Hackathon26Win07.Infrastructure
{
    public static class HighScoreRegistration
    {
        public static void RegisterHighScore(this IContainerBuilder builder, string key = "HighScore")
        {
            builder.RegisterInstance<IHighScoreStore>(new PlayerPrefsHighScoreStore(key));
            builder.Register<HighScoreService>(Lifetime.Singleton)
                .As<IHighScoreReader, IHighScoreWriter, IHighScoreResetter>();
        }
    }

    public sealed class HighScoreService : IHighScoreReader, IHighScoreWriter, IHighScoreResetter
    {
        readonly IHighScoreStore store;
        int highScore;

        public HighScoreService(IHighScoreStore store)
        {
            this.store = store;
            highScore = store.Load();
        }

        public int Get() => highScore;

        public HighScoreUpdate Submit(int score)
        {
            int previous = highScore;
            if (score <= previous)
                return new HighScoreUpdate(previous, previous, false, false);

            // 保存に失敗しても、起動中の新記録と結果画面の得点は失わない。
            highScore = score;
            return new HighScoreUpdate(previous, score, true, !store.TrySave(score));
        }

        public bool Reset()
        {
            if (!store.TrySave(0))
                return false;

            highScore = 0;
            return true;
        }
    }
}
