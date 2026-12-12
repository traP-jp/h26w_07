using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using UnityEngine;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    // W11 の仮 Driver。制御要求は配信中でも受け付け、次の入力取得より先に処理する。
    sealed class StubGameDriver : IGameControl, IInitializable, IStartable, ITickable, IDisposable
    {
        readonly Guid sessionId = Guid.NewGuid();
        readonly GameSimulation simulation;
        readonly IInputSessionReader input;
        readonly StubGameOutput output;
        readonly IGameSessionRegistry sessions;
        readonly IGameResultSink sink;
        readonly ISceneNavigator navigator;
        readonly Queue<ControlRequest> pending = new Queue<ControlRequest>();
        double elapsedTicks;
        bool started;
        bool ended;
        bool exiting;
        bool disposed;

        public StubGameDriver(GameSimulation simulation, IInputSessionReader input, StubGameOutput output,
            IGameSessionRegistry sessions, IGameResultSink sink, ISceneNavigator navigator)
        {
            this.simulation = simulation;
            this.input = input;
            this.output = output;
            this.sessions = sessions;
            this.sink = sink;
            this.navigator = navigator;
        }

        public void Initialize() => sessions.Begin(sessionId);

        // Type III の Initialize で初期状態が購読者に届いてから、通常更新を許可する。
        public void Start() => started = true;

        public void Request(ControlRequest request)
        {
            if (!ended) pending.Enqueue(request);
        }

        public void Tick()
        {
            if (!started || ended) return;
            if (pending.Count > 0)
            {
                elapsedTicks = 0;
                // 同じ Tick の制御を順番に確定する。配信中に増えた要求は次のフレームで扱う。
                for (int remaining = pending.Count; remaining > 0 && !ended; remaining--)
                {
                    var change = simulation.Apply(pending.Dequeue());
                    if (change.State.Status == GameStatus.Paused) input.Suspend();
                    else input.Resume();
                    output.Publish(change);
                }
                return;
            }

            if (simulation.Current.Status != GameStatus.Running) return;
            elapsedTicks += Time.deltaTime * GameRules.TicksPerSecond;
            while (elapsedTicks >= 1 && !ended && pending.Count == 0)
            {
                elapsedTicks--;
                if (!input.TryTake(out var frame)) continue;
                var change = simulation.Step(frame);
                if (change.Result != null) Stop();
                output.Publish(change);
                if (change.Result != null) sink.Submit(new GameOutcome(sessionId, change.Result));
            }
        }

        public void Exit()
        {
            if (disposed || exiting || simulation.Current.Status == GameStatus.Finished) return;
            Stop();
            sessions.End(sessionId);
            ReturnToStartAsync().Forget();
        }

        async UniTask ReturnToStartAsync()
        {
            exiting = true;
            var result = await navigator.GoToStartAsync(CancellationToken.None);
            if (result != SceneTransitionResult.Success)
            {
                exiting = false;
                Debug.LogWarning($"[B10] タイトルへの遷移は {result} です。退出を再試行できます。");
            }
        }

        void Stop()
        {
            ended = true;
            input.Suspend();
        }

        public void Dispose()
        {
            disposed = true;
            Stop();
            sessions.End(sessionId);
        }
    }
}
