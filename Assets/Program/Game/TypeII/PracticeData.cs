using System;
using Hackathon26Win07.Contracts.Game;

namespace Hackathon26Win07.Game.TypeII
{
    public sealed class PracticeData : IGameResultSink
    {
        public void Submit(GameOutcome outcome) => throw new InvalidOperationException("Practice cannot score.");
    }
}
