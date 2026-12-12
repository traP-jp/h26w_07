using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Contracts.Game
{
    public interface IInputSessionWriter
    {
        void SetPotMove(Vector2F move);
        void PressInteract();
        void SetFireMove(Vector2F move);
        void SetPowerTarget(float? target);
        void AddPowerDelta(float delta);
    }

    public interface IInputSessionReader
    {
        // 成功したときだけ、押下と火力の差分を消費する。無操作でも取得成功になり得る。
        bool TryTake(out InputFrame frame);
        void Suspend();
        void Resume();
    }

    // 通常入力の消費を停止している間も、営業制御は受け付ける。
    public interface IGameControl
    {
        void Request(ControlRequest request);
        void Exit();
    }
}
