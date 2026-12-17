using System;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Contracts.Game
{
    // Game Scope が寿命を通知し、Root は営業の識別子と確定結果だけを保持する。
    public interface IGameSessionRegistry
    {
        void Begin(Guid sessionId);
        void End(Guid sessionId);
    }

    public sealed class GameOutcome
    {
        public Guid SessionId { get; }
        public GameResult Result { get; }

        public GameOutcome(Guid sessionId, GameResult result)
        {
            if (sessionId == Guid.Empty) throw new ArgumentException("営業IDが空です。", nameof(sessionId));
            SessionId = sessionId;
            Result = result ?? throw new ArgumentNullException(nameof(result));
        }
    }

    public interface IGameResultSink
    {
        void Submit(GameOutcome outcome);
    }

    // 受理済みの営業結果を再提出せず、失敗・キャンセルされた画面遷移だけを再試行する。
    public interface IResultTransitionRetry
    {
        bool TryRetryTransition(Guid sessionId);
    }

    public sealed class ResultSnapshot
    {
        public GameResult Result { get; }
        public HighScoreUpdate HighScore { get; }

        public ResultSnapshot(GameResult result, HighScoreUpdate highScore)
        {
            Result = result ?? throw new ArgumentNullException(nameof(result));
            HighScore = highScore ?? throw new ArgumentNullException(nameof(highScore));
        }
    }

    public interface IResultQuery
    {
        bool TryGetLatest(out ResultSnapshot snapshot);
    }
}
