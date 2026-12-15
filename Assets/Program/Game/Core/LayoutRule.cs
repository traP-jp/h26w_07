using System.Collections.Generic;
using System.Globalization;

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

        // 配置の誤りを、人が読む文で返す。無ければ空（制作データ管理設計書 11.5）。
        // Editor の Inspector に出すためのもので、営業中の判定には使わない。
        // 境界上は中に含める。範囲がへこんでいるときは、初期位置が範囲の中かを調べない
        public IReadOnlyList<string> FindProblems(float boardWidth, float boardDepth)
        {
            var problems = new List<string>();
            bool areaIsValid = IsConvexCounterClockwise(MovableArea);
            if (!areaIsValid)
                problems.Add("移動可能範囲は、へこみのない多角形の頂点を反時計回りに3つ以上並べる");

            bool OnBoard(Vec2 point) =>
                point.X >= 0f && point.X <= boardWidth && point.Z >= 0f && point.Z <= boardDepth;

            for (int i = 0; i < MovableArea.Count; i++)
            {
                if (!OnBoard(MovableArea[i]))
                    problems.Add($"移動可能範囲の頂点 {i + 1} {Describe(MovableArea[i])} が調理台の外にある");
            }

            foreach (var id in new[] { SpawnIds.Pot, SpawnIds.Fire })
            {
                if (!Spawns.TryGetValue(id, out var spawn))
                    problems.Add($"{id} の初期位置がない");
                else if (areaIsValid && !Contains(MovableArea, spawn))
                    problems.Add($"{id} の初期位置 {Describe(spawn)} が移動可能範囲の外にある");
            }

            if (Ports.Count == 0)
                problems.Add("受け渡し口が1つもない");
            for (int i = 0; i < Ports.Count; i++)
            {
                if (!OnBoard(Ports[i]))
                    problems.Add($"受け渡し口 {i + 1} {Describe(Ports[i])} が調理台の外にある");
            }
            return problems;
        }

        static string Describe(Vec2 point) =>
            string.Format(CultureInfo.InvariantCulture, "({0}, {1})", point.X, point.Z);

        // 星形の自己交差も除くため、各辺の左側に他の全頂点があることを確かめる。
        static bool IsConvexCounterClockwise(IReadOnlyList<Vec2> polygon)
        {
            if (polygon.Count < 3) return false;
            for (int i = 0; i < polygon.Count; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Count];
                for (int j = 0; j < polygon.Count; j++)
                {
                    if (j == i || j == (i + 1) % polygon.Count) continue;
                    if (!(Cross(a, b, a, polygon[j]) > 0)) return false;
                }
            }
            return true;
        }

        // 反時計回りの凸多角形のすべての辺 a → b で cross(b − a, 点 − a) >= 0
        static bool Contains(IReadOnlyList<Vec2> polygon, Vec2 point)
        {
            for (int i = 0; i < polygon.Count; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Count];
                if (!(Cross(a, b, a, point) >= 0)) return false;
            }
            return true;
        }

        // (q1 − p1) × (q2 − p2)。精度のため double で計算する
        static double Cross(Vec2 p1, Vec2 q1, Vec2 p2, Vec2 q2)
        {
            double x1 = (double)q1.X - p1.X, z1 = (double)q1.Z - p1.Z;
            double x2 = (double)q2.X - p2.X, z2 = (double)q2.Z - p2.Z;
            return x1 * z2 - z1 * x2;
        }
    }
}
