using System;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using UnityEngine;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeII
{
    public sealed class FixedTickDriver : IGameControl, IPostStartable, ITickable, IDisposable
    {
        readonly GameSimulation simulation;
        readonly IInputSessionReader input;
        readonly GameOutput output;
        readonly Queue<(ControlRequest Request, uint ResumeVersion)> pending = new();
        uint resumeVersion;
        bool resumeBlocked;
        double elapsedTicks;
        bool started;
        int initialFrame;
        public event Action ExitRequested;
        bool advancing;
        bool stopped;

        public FixedTickDriver(GameSimulation simulation, IInputSessionReader input, GameOutput output)
        {
            this.simulation = simulation;
            this.input = input;
            this.output = output;
            if (simulation.Lesson != null) output.Finished += FinishPractice;
        }

        // 表示側の Initialize / Start で初期状態を購読してから通常更新を許可する。
        public void PostStart()
        {
            initialFrame = Time.frameCount;
            started = true;
        }

        public void Request(ControlRequest request)
        {
            if (stopped || (request == ControlRequest.Resume && resumeBlocked)) return;
            pending.Enqueue((request, resumeVersion));
        }

        // 設定を開く前の再開要求は、同じフレームで閉じても無効にする。
        // 配信中に呼ばれてもキューの件数や一時停止要求は変えない。
        public void SetResumeBlocked(bool blocked)
        {
            if (blocked && !resumeBlocked) resumeVersion++;
            resumeBlocked = blocked;
        }

        // 表示の時間倍率から独立させる。非スケール時間には長いフレームの上限を明示的に適用する。
        void ITickable.Tick()
        {
            // 初期表示フレームのロード時間は営業に算入しない。
            if (Time.frameCount != initialFrame) AdvanceFrame(Time.unscaledDeltaTime, Time.maximumDeltaTime);
        }

        internal void AdvanceFrame(float unscaledSeconds, float maximumSeconds) =>
            Advance(Math.Min(unscaledSeconds, maximumSeconds));

        public void Advance(double elapsedSeconds)
        {
            if (!started || stopped || advancing) return;
            // 1フレーム分だけを受け取り、入力未到着でも有限回で処理を終える。
            if (!(elapsedSeconds >= 0 && elapsedSeconds <= Time.maximumDeltaTime))
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));

            advancing = true;
            try
            {
                // 再開を確定したフレームの経過時間には停止中の時間が含まれ得る。
                if (ApplyPending() || simulation.Current.Status != GameStatus.Running) return;

                elapsedTicks += elapsedSeconds * GameRules.TicksPerSecond;
                while (elapsedTicks >= 1 && !stopped)
                {
                    elapsedTicks--;
                    bool available = input.TryTake(out var frame);
                    if (simulation.Lesson != null && !stopped)
                    {
                        var change = simulation.PracticeTick(frame, available);
                        if (change != null) output.Publish(change);
                    }
                    else if (available && !stopped)
                    {
                        var change = simulation.Step(frame);
                        if (change.State.Status == GameStatus.Finished) Stop();
                        output.Publish(change);
                    }

                    // 次の取得より先に制御を処理し、状態を変えない要求なら残りの周期を進める。
                    if (pending.Count > 0 && ApplyPending()) return;
                }
            }
            finally
            {
                advancing = false;
            }
        }

        bool ApplyPending()
        {
            bool changed = false;
            // 制御の配信からさらに届いた要求は次のフレームで扱う。
            for (int remaining = pending.Count; remaining > 0 && !stopped; remaining--)
            {
                var (request, version) = pending.Dequeue();
                if (request == ControlRequest.Resume && (resumeBlocked || version != resumeVersion)) continue;
                bool pause = request == ControlRequest.Pause;
                if (pause == (simulation.Current.Status == GameStatus.Paused)) continue;

                changed = true;
                elapsedTicks = 0;
                if (!pause) input.Resume();
                var change = simulation.Apply(request);
                if (pause) { simulation.Lesson?.Suspend(); input.Suspend(); }
                output.Publish(change);
            }
            return changed;
        }

        public void Exit()
        {
            if (simulation.Current.Status == GameStatus.Finished) return;
            Stop();
            // 遷移失敗後も停止を維持したまま再試行を受け付ける。
            ExitRequested?.Invoke();
        }
        public bool StartAfterPractice { get; private set; }
        void FinishPractice(bool play)
        {
            StartAfterPractice = play;
            Exit();
        }
        public void Dispose()
        {
            output.Finished -= FinishPractice;
            Stop();
        }

        public void Stop()
        {
            if (stopped) return;
            stopped = true;
            pending.Clear();
            if (simulation.Current.Status != GameStatus.Paused) input.Suspend();
        }
    }
}
