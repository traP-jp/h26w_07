using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;

namespace Hackathon26Win07.Result
{
    public sealed class ResultApplication : IGameSessionRegistry, IGameResultSink, IResultQuery, IResultTransitionRetry
    {
        readonly IHighScoreWriter scores;
        readonly ISceneNavigator scenes;
        Guid currentSession;
        bool accepting;
        ResultSnapshot latest;

        public SceneTransitionResult? LastTransition { get; private set; }

        public ResultApplication(IHighScoreWriter scores, ISceneNavigator scenes)
        {
            this.scores = scores;
            this.scenes = scenes;
        }

        public void Begin(Guid sessionId)
        {
            if (sessionId == Guid.Empty) throw new ArgumentException("営業IDが空です。", nameof(sessionId));
            if (sessionId == currentSession) return;
            currentSession = sessionId;
            accepting = true;
            latest = null;
            LastTransition = null;
        }

        public void End(Guid sessionId)
        {
            // Game Scope の破棄後も Result Scene が確定結果を参照する。
            if (sessionId == currentSession) accepting = false;
        }

        public void Submit(GameOutcome outcome)
        {
            if (outcome == null) throw new ArgumentNullException(nameof(outcome));
            if (!accepting || outcome.SessionId != currentSession) return;

            // 外部呼び出しから再入しても、同じ営業の得点を二重に送らない。
            accepting = false;
            var update = scores.Submit(outcome.Result.Statistics.Score);
            if (outcome.SessionId != currentSession) return;
            latest = new ResultSnapshot(outcome.Result, update);
            ShowResultAsync(currentSession).Forget();
        }

        public bool TryGetLatest(out ResultSnapshot snapshot)
        {
            snapshot = latest;
            return snapshot != null;
        }

        public bool TryRetryTransition(Guid sessionId)
        {
            if (sessionId != currentSession ||
                LastTransition is not (SceneTransitionResult.Failed or SceneTransitionResult.Canceled))
                return false;
            ShowResultAsync(sessionId).Forget();
            return true;
        }

        async UniTask ShowResultAsync(Guid sessionId)
        {
            // Single ロードで Game が破棄されても、Root が遷移完了まで見届ける。
            LastTransition = null;
            var result = await scenes.GoToResultAsync(CancellationToken.None);
            if (sessionId == currentSession) LastTransition = result;
        }
    }
}
