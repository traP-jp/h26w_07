using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using UnityEngine;

namespace Hackathon26Win07.CompositionRoot
{
    sealed class StubResultApplication : IGameSessionRegistry, IGameResultSink, IResultQuery
    {
        readonly IHighScoreWriter highScore;
        readonly ISceneNavigator navigator;
        Guid currentSessionId;
        bool accepting;
        ResultSnapshot latest;

        public StubResultApplication(IHighScoreWriter highScore, ISceneNavigator navigator)
        {
            this.highScore = highScore;
            this.navigator = navigator;
        }

        public void Begin(Guid sessionId)
        {
            if (sessionId == Guid.Empty) throw new ArgumentException("営業IDが空です。", nameof(sessionId));
            if (sessionId == currentSessionId) return;
            currentSessionId = sessionId;
            accepting = true;
            latest = null;
        }

        public void End(Guid sessionId)
        {
            if (currentSessionId == sessionId) accepting = false;
        }

        public void Submit(GameOutcome outcome)
        {
            if (outcome == null) throw new ArgumentNullException(nameof(outcome));
            if (!accepting || currentSessionId != outcome.SessionId) return;

            // 外部に処理を渡す前に受理を締め切り、Game の破棄前に結果を確定する。
            accepting = false;
            var update = highScore.Submit(outcome.Result.Statistics.Score);
            latest = new ResultSnapshot(outcome.Result, update);
            ShowResultAsync().Forget();
        }

        public bool TryGetLatest(out ResultSnapshot snapshot)
        {
            snapshot = latest;
            return snapshot != null;
        }

        async UniTask ShowResultAsync()
        {
            var status = await navigator.GoToResultAsync(CancellationToken.None);
            if (status != SceneTransitionResult.Success)
                Debug.LogWarning($"[B10] Result への遷移は {status} です。記録を更新せずに遷移を再試行できます。");
        }
    }
}
