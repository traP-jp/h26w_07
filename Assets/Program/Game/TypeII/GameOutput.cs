using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;

namespace Hackathon26Win07.Game.TypeII
{
    public sealed class GameOutput : IGameOutput, IPracticeOutput, IDisposable
    {
        public PracticeLesson Lesson { get; internal set; }
        internal event Action<bool> Finished;
        bool finishRequested;

        public void RequestNext(int stepNumber, int pageIndex)
        {
            if (!disposed && status.CurrentValue == GameStatus.Running)
                Lesson?.Next(stepNumber, pageIndex);
        }

        public void Finish(bool play)
        {
            if (disposed || finishRequested || Lesson?.Phase != PracticePhase.Finished ||
                status.CurrentValue != GameStatus.Running) return;
            finishRequested = true;
            Finished?.Invoke(play);
        }
        readonly Guid sessionId;
        readonly IGameResultSink sink;
        readonly ReactiveProperty<WorldState> world;
        readonly ReactiveProperty<GameStatus> status;
        readonly Subject<GameEvent> events = new Subject<GameEvent>();
        bool disposed;

        public GameOutput(WorldState initial, Guid sessionId, IGameResultSink sink)
        {
            if (initial == null) throw new ArgumentNullException(nameof(initial));
            if (sessionId == Guid.Empty) throw new ArgumentException("営業IDが空です。", nameof(sessionId));
            this.sessionId = sessionId;
            this.sink = sink ?? throw new ArgumentNullException(nameof(sink));
            world = new ReactiveProperty<WorldState>(initial);
            status = new ReactiveProperty<GameStatus>(initial.Status);
        }

        public ReadOnlyReactiveProperty<WorldState> World => world;
        public ReadOnlyReactiveProperty<GameStatus> Status => status;
        public Observable<GameEvent> Events => events;

        // Driver が遷移を直列に渡す。最終遷移は通常更新と入力を止めてから渡す。
        public void Publish(TransitionResult transition)
        {
            if (disposed || world.CurrentValue.Status == GameStatus.Finished) return;
            if (transition == null) throw new ArgumentNullException(nameof(transition));

            world.Value = transition.State;
            status.Value = transition.State.Status;
            foreach (var gameEvent in transition.Events) events.OnNext(gameEvent);

            if (transition.Result != null)
                sink.Submit(new GameOutcome(sessionId, transition.Result));
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            events.Dispose();
            status.Dispose();
            world.Dispose();
        }
    }
}
