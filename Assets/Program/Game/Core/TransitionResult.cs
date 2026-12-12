#nullable enable
using System;
using System.Collections.Generic;

namespace Hackathon26Win07.Game.Core
{
    public sealed class TransitionResult
    {
        public WorldState State { get; }
        public IReadOnlyList<GameEvent> Events { get; }

        // Finished に遷移したときだけ返す。終了後の再呼び出しでは null。
        public GameResult? Result { get; }

        internal TransitionResult(WorldState state, IEnumerable<GameEvent> events, GameResult? result = null)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            Events = new SnapshotList<GameEvent>(events);
            Result = result;
        }
    }
}
