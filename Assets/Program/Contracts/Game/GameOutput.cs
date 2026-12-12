using Hackathon26Win07.Game.Core;
using R3;

namespace Hackathon26Win07.Contracts.Game
{
    public interface IGameStatusReader
    {
        ReadOnlyReactiveProperty<GameStatus> Status { get; }
    }

    // World → Status → 発生順の Events。過去の事象は再送しない。
    public interface IGameOutput : IGameStatusReader
    {
        ReadOnlyReactiveProperty<WorldState> World { get; }
        Observable<GameEvent> Events { get; }
    }
}
