using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;

namespace Hackathon26Win07.CompositionRoot
{
    // W12 の仮配信元。初期値は各購読時に届き、事象は再送しない。
    sealed class StubGameOutput : IGameOutput, IDisposable
    {
        readonly ReactiveProperty<WorldState> world;
        readonly ReactiveProperty<GameStatus> status;
        readonly Subject<GameEvent> events = new Subject<GameEvent>();

        public StubGameOutput(GameSimulation simulation)
        {
            world = new ReactiveProperty<WorldState>(simulation.Current);
            status = new ReactiveProperty<GameStatus>(simulation.Current.Status);
        }

        public ReadOnlyReactiveProperty<WorldState> World => world;
        public ReadOnlyReactiveProperty<GameStatus> Status => status;
        public Observable<GameEvent> Events => events;

        public void Publish(TransitionResult transition)
        {
            world.Value = transition.State;
            status.Value = transition.State.Status;
            foreach (var gameEvent in transition.Events) events.OnNext(gameEvent);
        }

        public void Dispose()
        {
            events.Dispose();
            status.Dispose();
            world.Dispose();
        }
    }
}
