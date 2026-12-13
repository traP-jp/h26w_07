using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.TypeI
{
    public sealed class GameInputUseCase
    {
        readonly IInputSessionWriter writer;
        readonly ISettingsReader settings;
        bool hasKnobPosition;

        public GameInputUseCase(IInputSessionWriter writer, ISettingsReader settings)
        {
            this.writer = writer;
            this.settings = settings;
        }

        public void MovePot(Vector2F direction) => writer.SetPotMove(direction);
        public void MoveFire(Vector2F direction) => writer.SetFireMove(direction);
        public void Interact() => writer.PressInteract();

        public void SetKnobPosition(float? position)
        {
            // 0 も有効な絶対指定。静止中も切断まではホイールを無視する。
            writer.SetPowerTarget(position);
            hasKnobPosition = position.HasValue;
        }

        public void TurnWheel(float normalizedDelta)
        {
            if (hasKnobPosition) return;
            writer.AddPowerDelta(normalizedDelta * settings.WheelSensitivity.CurrentValue);
        }
    }
}
