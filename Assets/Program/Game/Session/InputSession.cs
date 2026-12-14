using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.Session
{
    internal sealed class OfflineInputSession : IInputSessionWriter, IInputSessionReader
    {
        // 書き込みと停止・再開が、2人分の取得と消費の間に割り込まないようにする。
        private readonly object _gate = new object();
        private PotInput _pot;
        private FireInput _fire;
        private bool _suspended;

        public void SetPotMove(Vector2F move)
        {
            lock (_gate)
                _pot = new PotInput(move, _pot.Interact);
        }

        public void PressInteract()
        {
            lock (_gate)
            {
                if (!_suspended)
                    _pot = new PotInput(_pot.Move, true);
            }
        }

        public void SetFireMove(Vector2F move)
        {
            lock (_gate)
                _fire = new FireInput(move, _fire.PowerTarget, _fire.PowerDelta);
        }

        public void SetPowerTarget(float? target)
        {
            // FireInput は指定があるとき（0も含む）未消費の差分を捨てる。
            lock (_gate)
                _fire = new FireInput(_fire.Move, target, _fire.PowerDelta);
        }

        public void AddPowerDelta(float delta)
        {
            lock (_gate)
            {
                if (!_suspended && !_fire.PowerTarget.HasValue)
                    _fire = new FireInput(_fire.Move, null, _fire.PowerDelta + delta);
            }
        }

        public bool TryTake(out InputFrame frame)
        {
            lock (_gate)
            {
                if (_suspended)
                {
                    frame = default;
                    return false;
                }

                frame = new InputFrame(_pot, _fire);
                ClearTransientInput();
                return true;
            }
        }

        public void Suspend()
        {
            lock (_gate)
            {
                _suspended = true;
                ClearTransientInput();
            }
        }

        public void Resume()
        {
            lock (_gate)
                _suspended = false;
        }

        private void ClearTransientInput()
        {
            _pot = new PotInput(_pot.Move, false);
            _fire = new FireInput(_fire.Move, _fire.PowerTarget, 0f);
        }
    }
}
