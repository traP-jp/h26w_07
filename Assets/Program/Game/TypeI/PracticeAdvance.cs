using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Contracts.Game;
using UnityEngine.InputSystem;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeI
{
    public sealed class PracticeAdvance : ITickable
    {
        readonly IGameOutput game;
        public PracticeAdvance(IObjectResolver resolver)
        {
            resolver.TryResolve<IGameOutput>(out game);
        }

        public void Tick()
        {
            if (game is IPracticeOutput practice && practice.Lesson != null &&
                game.World.CurrentValue.Status == GameStatus.Running &&
                Keyboard.current?.enterKey.wasPressedThisFrame == true)
                practice.RequestNext();
        }
    }
}
