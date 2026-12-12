using System;

namespace Hackathon26Win07.Game.Core
{
    public readonly struct Vector2F
    {
        public float X { get; }
        public float Y { get; }

        public Vector2F(float x, float y)
        {
            X = x;
            Y = y;
        }
    }

    public readonly struct PotInput
    {
        public Vector2F Move { get; }
        public bool Interact { get; }

        public PotInput(Vector2F move, bool interact)
        {
            Move = move;
            Interact = interact;
        }
    }

    public readonly struct FireInput
    {
        public Vector2F Move { get; }
        public float? PowerTarget { get; }
        public float PowerDelta { get; }

        public FireInput(Vector2F move, float? powerTarget, float powerDelta)
        {
            if (powerTarget.HasValue && !(powerTarget >= 0f && powerTarget <= 1f))
                throw new ArgumentOutOfRangeException(nameof(powerTarget));
            if (!powerTarget.HasValue && (float.IsNaN(powerDelta) || float.IsInfinity(powerDelta)))
                throw new ArgumentOutOfRangeException(nameof(powerDelta));
            Move = move;
            // 0 は有効な指定値。絶対値がない場合だけ差分を適用する（D08）。
            PowerTarget = powerTarget;
            PowerDelta = powerTarget.HasValue ? 0f : powerDelta;
        }
    }

    public readonly struct InputFrame
    {
        public PotInput Pot { get; }
        public FireInput Fire { get; }

        public InputFrame(PotInput pot, FireInput fire)
        {
            Pot = pot;
            Fire = fire;
        }
    }

    public enum ControlRequest { Pause, Resume }
    public enum GameStatus { Running, Paused, Finished }
}
