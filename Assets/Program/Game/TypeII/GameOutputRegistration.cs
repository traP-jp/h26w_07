using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using VContainer;

namespace Hackathon26Win07.Game.TypeII
{
    public static class GameOutputRegistration
    {
        // Game Scope が Root に登録する営業IDと同じ値を受け取る。
        public static void RegisterGameOutput(this IContainerBuilder builder, Guid sessionId)
        {
            builder.Register(resolver => new GameOutput(resolver.Resolve<GameSimulation>().Current,
                    sessionId, resolver.Resolve<IGameResultSink>()), Lifetime.Scoped)
                .AsSelf().As<IGameStatusReader, IGameOutput>();
        }
    }
}
