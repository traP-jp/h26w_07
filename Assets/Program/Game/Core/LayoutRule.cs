using System.Collections.Generic;

namespace Hackathon26Win07.Game.Core
{
    // 調理台の論理座標。手前左が原点で、右が +X、奥が +Z（D09）。
    public readonly struct Vec2
    {
        public float X { get; }
        public float Z { get; }

        public Vec2(float x, float z)
        {
            X = x;
            Z = z;
        }
    }

    public static class SpawnIds
    {
        public const string Pot = "pot";
        public const string Fire = "fire";
    }

    public sealed class LayoutRule
    {
        public IReadOnlyList<Vec2> MovableArea { get; }
        public IReadOnlyDictionary<string, Vec2> Spawns { get; }
        public IReadOnlyList<Vec2> Ports { get; }

        public LayoutRule(IEnumerable<Vec2> movableArea, IReadOnlyDictionary<string, Vec2> spawns,
            IEnumerable<Vec2> ports)
        {
            MovableArea = new SnapshotList<Vec2>(movableArea);
            Spawns = new SnapshotDictionary<Vec2>(spawns);
            Ports = new SnapshotList<Vec2>(ports);
        }
    }
}
