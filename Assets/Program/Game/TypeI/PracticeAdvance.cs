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
        PracticePhase observedPhase;
        int observedStep;
        int observedPage;
        bool initialized;

        public PracticeAdvance(IObjectResolver resolver)
        {
            resolver.TryResolve<IGameOutput>(out game);
        }

        public void Tick()
        {
            if (!(game is IPracticeOutput practice) || practice.Lesson == null) return;
            var lesson = practice.Lesson;
            if (!initialized)
            {
                observedPhase = lesson.Phase;
                observedStep = lesson.Number;
                observedPage = lesson.Page;
                initialized = true;
            }

            if (game.World.CurrentValue.Status == GameStatus.Running &&
                observedPhase == PracticePhase.Dialogue &&
                Keyboard.current?.enterKey.wasPressedThisFrame == true)
                practice.RequestNext(observedStep, observedPage);

            observedPhase = lesson.Phase;
            observedStep = lesson.Number;
            observedPage = lesson.Page;
        }
    }
}
