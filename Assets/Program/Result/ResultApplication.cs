using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;

namespace Hackathon26Win07.Result
{
    public sealed class ResultApplication : IGameSessionRegistry, IGameResultSink, IResultQuery, IResultTransitionRetry, IDisposable
    {
        readonly IHighScoreWriter scores;
        readonly ISceneNavigator scenes;
        readonly float endFinishSeconds;
        CancellationTokenSource pendingDelay;
        int delayGeneration;
        Guid currentSession;
        bool disposed;
        bool active;
        bool accepting;
        ResultSnapshot latest;

        public SceneTransitionResult? LastTransition { get; private set; }

        public ResultApplication(IHighScoreWriter scores, ISceneNavigator scenes)
            : this(scores, scenes, 0f) { }

        public ResultApplication(IHighScoreWriter scores, ISceneNavigator scenes, float endFinishSeconds)
        {
            if (float.IsNaN(endFinishSeconds) || endFinishSeconds < 0f || endFinishSeconds > 5f)
                throw new ArgumentOutOfRangeException(nameof(endFinishSeconds));
            this.endFinishSeconds = endFinishSeconds;
            this.scores = scores;
            this.scenes = scenes;
        }

        public void Begin(Guid sessionId)
        {
            if (sessionId == Guid.Empty) throw new ArgumentException("営業IDが空です。", nameof(sessionId));
            if (disposed || sessionId == currentSession) return;
            CancelPendingDelay();
            active = true;
            currentSession = sessionId;
            accepting = true;
            latest = null;
            LastTransition = null;
        }

        public void End(Guid sessionId)
        {
            // Game Scope の破棄後も Result Scene が確定結果を参照する。
            if (sessionId != currentSession) return;
            accepting = false;
            active = false;
            CancelPendingDelay();
        }

        public void Submit(GameOutcome outcome)
        {
            if (outcome == null) throw new ArgumentNullException(nameof(outcome));
            if (disposed || !accepting || outcome.SessionId != currentSession) return;

            // 外部呼び出しから再入しても、同じ営業の得点を二重に送らない。
            accepting = false;
            var update = scores.Submit(outcome.Result.Statistics.Score);
            // 保存中に Game Scope が破棄された場合は、終了演出の待機も始めない。
            if (disposed || !active || outcome.SessionId != currentSession) return;
            latest = new ResultSnapshot(outcome.Result, update);
            if (endFinishSeconds <= 0f)
            {
                ShowResultAsync(currentSession).Forget();
                return;
            }

            CancelPendingDelay();
            int generation = ++delayGeneration;
            pendingDelay = new CancellationTokenSource();
            WaitThenShowResultAsync(currentSession, generation, pendingDelay.Token).Forget();
        }

        public bool TryGetLatest(out ResultSnapshot snapshot)
        {
            snapshot = latest;
            return snapshot != null;
        }

        public bool TryRetryTransition(Guid sessionId)
        {
            if (disposed || sessionId != currentSession ||
                LastTransition is not (SceneTransitionResult.Failed or SceneTransitionResult.Canceled))
                return false;
            ShowResultAsync(sessionId).Forget();
            return true;
        }

        void CancelPendingDelay()
        {
            delayGeneration++;
            if (pendingDelay == null) return;
            pendingDelay.Cancel();
            pendingDelay.Dispose();
            pendingDelay = null;
        }

        async UniTask WaitThenShowResultAsync(Guid sessionId, int generation, CancellationToken token)
        {
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(endFinishSeconds), DelayType.UnscaledDeltaTime,
                    PlayerLoopTiming.LastUpdate, token);
                if (disposed || token.IsCancellationRequested || sessionId != currentSession ||
                    generation != delayGeneration) return;

                pendingDelay?.Dispose();
                pendingDelay = null;
                await ShowResultAsync(sessionId);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // 待機中に営業が終了・切替された。
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            accepting = false;
            active = false;
            CancelPendingDelay();
        }

        async UniTask ShowResultAsync(Guid sessionId)
        {
            // Single ロードで Game が破棄されても、Root が遷移完了まで見届ける。
            LastTransition = null;
            var result = await scenes.GoToResultAsync(CancellationToken.None);
            if (!disposed && sessionId == currentSession) LastTransition = result;
        }
    }
}
