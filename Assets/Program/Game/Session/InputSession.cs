using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.Session
{
    internal sealed class OfflineInputSession : IInputSessionWriter, IInputSessionReader
    {
        private readonly object _gate = new object();
        private Vector2F _potMove;
        private Vector2F _fireMove;
        private float? _powerTarget;
        private float _powerDelta;
        private bool _interact;
        private bool _suspended;

        public void SetPotMove(Vector2F move)
        {
            lock (_gate)
            {
                _potMove = move;
            }
        }

        public void SetFireMove(Vector2F move)
        {
            lock (_gate)
            {
                _fireMove = move;
            }
        }

        public void PressInteract()
        {
            lock (_gate)
            {
                if (!_suspended)
                    _interact = true;
            }
        }

        public void SetPowerTarget(float? target)
        {
            lock (_gate)
            {
                _powerTarget = target;
                if (target.HasValue)
                    _powerDelta = 0f;
            }
        }

        public void AddPowerDelta(float delta)
        {
            lock (_gate)
            {
                if (!_suspended && !_powerTarget.HasValue)
                    _powerDelta += delta;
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

                frame = new InputFrame(
                    new PotInput(_potMove, _interact),
                    new FireInput(_fireMove, _powerTarget, _powerDelta));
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
            {
                _suspended = false;
            }
        }

        private void ClearTransientInput()
        {
            _powerDelta = 0f;
            _interact = false;
        }
    }
}
