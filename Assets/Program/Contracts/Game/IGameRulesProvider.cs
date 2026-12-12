using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Contracts.Game
{
    public interface IGameRulesProvider
    {
        GameRules GetRules();
    }
}
