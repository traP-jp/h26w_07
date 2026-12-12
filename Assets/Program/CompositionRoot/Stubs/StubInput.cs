using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    // W08・W09 に差し替えるまでの固定入力。ステートは次の Tick 以降も保持される。
    sealed class StubTypeI : IStartable
    {
        readonly IInputSessionWriter writer;

        public StubTypeI(IInputSessionWriter writer) => this.writer = writer;

        public void Start()
        {
            writer.SetPotMove(new Vector2F(1, 0));
            writer.SetFireMove(new Vector2F(-1, 0));
            writer.SetPowerTarget(0.6f);
            writer.PressInteract();
        }
    }

    // W10 に差し替える。停止中も方向とつまみの最新値だけは更新する。
    sealed class StubInputSession : IInputSessionWriter, IInputSessionReader
    {
        Vector2F potMove;
        Vector2F fireMove;
        float? powerTarget;
        float powerDelta;
        bool interact;
        bool suspended;

        public void SetPotMove(Vector2F move) => potMove = move;
        public void SetFireMove(Vector2F move) => fireMove = move;

        public void PressInteract()
        {
            if (!suspended) interact = true;
        }

        public void SetPowerTarget(float? target)
        {
            powerTarget = target;
            if (target.HasValue) powerDelta = 0;
        }

        public void AddPowerDelta(float delta)
        {
            if (!suspended && !powerTarget.HasValue) powerDelta += delta;
        }

        public bool TryTake(out InputFrame frame)
        {
            if (suspended)
            {
                frame = default;
                return false;
            }

            frame = new InputFrame(new PotInput(potMove, interact), new FireInput(fireMove, powerTarget, powerDelta));
            ClearTransientInput();
            return true;
        }

        public void Suspend()
        {
            suspended = true;
            ClearTransientInput();
        }

        public void Resume() => suspended = false;

        void ClearTransientInput()
        {
            powerDelta = 0;
            interact = false;
        }
    }
}
