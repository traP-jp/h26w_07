using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.TypeI
{
    // Presenter は入力機器の値を正規化し、つまみの切断時だけ null を渡す。
    public interface IGameInputHandler
    {
        void OnPotMove(Vector2F direction);
        void OnFireMove(Vector2F direction);
        void OnInteract();
        void OnKnobPosition(float? normalizedPosition);
        void OnWheel(float normalizedDelta);
        void OnTogglePause();
    }

    public sealed class GameInputHandler : IGameInputHandler
    {
        readonly GameInputUseCase input;
        readonly IGameStatusReader status;
        readonly IGameControl control;
        readonly ISettingsScreen settings;

        public GameInputHandler(GameInputUseCase input, IGameStatusReader status, IGameControl control, ISettingsScreen settings)
        {
            this.input = input;
            this.status = status;
            this.control = control;
            this.settings = settings;
        }

        public void OnPotMove(Vector2F direction) => input.MovePot(direction);
        public void OnFireMove(Vector2F direction) => input.MoveFire(direction);
        public void OnInteract() => input.Interact();
        public void OnKnobPosition(float? normalizedPosition) => input.SetKnobPosition(normalizedPosition);
        public void OnWheel(float normalizedDelta) => input.TurnWheel(normalizedDelta);

        public void OnTogglePause()
        {
            // 要求の成否を先取りせず、Type II が最後に配信した状態に従う。
            switch (status.Status.CurrentValue)
            {
                case GameStatus.Running:
                    control.Request(ControlRequest.Pause);
                    break;
                case GameStatus.Paused when !settings.IsOpen.CurrentValue:
                    control.Request(ControlRequest.Resume);
                    break;
            }
        }
    }
}
