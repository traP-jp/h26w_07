using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    // B05（#22）。配置の誤りを Inspector に出すための検査（制作データ管理設計書 11.5）
    [TestFixture, Category("B05")]
    public sealed class LayoutRuleTests
    {
        const float Width = 12f;
        const float Depth = 6f;

        // D09 2章の検証用の配置（幅12・奥行き6）
        static readonly Vec2[] Area =
        {
            new Vec2(0.5f, 0.5f), new Vec2(11.5f, 0.5f), new Vec2(11.5f, 5.5f), new Vec2(0.5f, 5.5f)
        };

        static readonly Vec2[] Ports =
        {
            new Vec2(0f, 5f), new Vec2(0f, 3f), new Vec2(0f, 1f),
            new Vec2(12f, 5f), new Vec2(12f, 3f), new Vec2(12f, 1f)
        };

        static Dictionary<string, Vec2> Spawns(Vec2 pot, Vec2 fire) =>
            new Dictionary<string, Vec2> { [SpawnIds.Pot] = pot, [SpawnIds.Fire] = fire };

        static IReadOnlyList<string> Problems(IEnumerable<Vec2> area = null,
            IReadOnlyDictionary<string, Vec2> spawns = null, IEnumerable<Vec2> ports = null)
        {
            var rule = new LayoutRule(area ?? Area, spawns ?? Spawns(new Vec2(5f, 3f), new Vec2(7f, 3f)), ports ?? Ports);
            return rule.FindProblems(Width, Depth);
        }

        [Test]
        public void D09ExampleHasNoProblems()
        {
            Assert.That(Problems(), Is.Empty);
        }

        [Test]
        public void RejectsSelfIntersectingStarWithPositiveLocalTurns()
        {
            var star = new[] { new Vec2(6, 6), new Vec2(4, 0), new Vec2(9, 4), new Vec2(3, 4), new Vec2(8, 0) };
            Assert.That(Problems(star, Spawns(new Vec2(6, 3), new Vec2(6, 3))), Is.Not.Empty);
        }

        [Test]
        public void BoundaryValuesAreAllowed()
        {
            // 範囲の頂点・受け渡し口が調理台の辺上、初期位置が範囲の辺上
            var area = new[] { new Vec2(0f, 0f), new Vec2(12f, 0f), new Vec2(12f, 6f), new Vec2(0f, 6f) };
            var spawns = Spawns(new Vec2(0f, 3f), new Vec2(12f, 6f));
            Assert.That(Problems(area, spawns), Is.Empty);
        }

        [Test]
        public void ClockwiseAreaIsAProblem()
        {
            var problems = Problems(Area.Reverse());
            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.Contain("移動可能範囲").And.Contain("反時計回り"));
        }

        [Test]
        public void ConcaveAreaIsAProblem()
        {
            var concave = new[]
            {
                new Vec2(1f, 1f), new Vec2(11f, 1f), new Vec2(11f, 5f), new Vec2(6f, 2f), new Vec2(1f, 5f)
            };
            Assert.That(Problems(concave, Spawns(new Vec2(3f, 2f), new Vec2(9f, 2f))),
                Has.Exactly(1).Contains("へこみ"));
        }

        [Test]
        public void AreaWithFewerThanThreeVerticesIsAProblem()
        {
            var line = new[] { new Vec2(1f, 1f), new Vec2(11f, 1f) };
            Assert.That(Problems(line), Has.Exactly(1).Contains("移動可能範囲"));
        }

        [Test]
        public void AreaVertexOutsideTheBoardIsAProblem()
        {
            var area = new[] { new Vec2(0.5f, 0.5f), new Vec2(12.5f, 0.5f), new Vec2(11.5f, 5.5f), new Vec2(0.5f, 5.5f) };
            var problems = Problems(area);
            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.Contain("移動可能範囲の頂点 2").And.Contain("調理台の外"));
        }

        [Test]
        public void PortOutsideTheBoardIsAProblem()
        {
            var ports = Ports.Select((p, i) => i == 4 ? new Vec2(12.01f, 3f) : p);
            var problems = Problems(ports: ports);
            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.Contain("受け渡し口 5").And.Contain("調理台の外"));
        }

        [Test]
        public void NonFinitePortIsOutsideTheBoard()
        {
            var ports = Ports.Select((p, i) => i == 0 ? new Vec2(float.NaN, 5f) : p);
            Assert.That(Problems(ports: ports), Has.Exactly(1).Contains("受け渡し口 1"));
        }

        [Test]
        public void MissingSpawnIsAProblem()
        {
            var spawns = new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(5f, 3f) };
            var problems = Problems(spawns: spawns);
            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.Contain(SpawnIds.Fire).And.Contain("初期位置がない"));
        }

        [Test]
        public void SpawnOutsideTheAreaIsAProblem()
        {
            var problems = Problems(spawns: Spawns(new Vec2(0.49f, 3f), new Vec2(7f, 3f)));
            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.Contain(SpawnIds.Pot).And.Contain("移動可能範囲の外"));
        }

        [Test]
        public void NoPortIsAProblem()
        {
            Assert.That(Problems(ports: new Vec2[0]), Has.Exactly(1).Contains("受け渡し口が1つもない"));
        }

        [Test]
        public void ReportsEveryKindOfProblemAtOnce()
        {
            var area = new[] { new Vec2(0.5f, 0.5f), new Vec2(0.5f, 5.5f), new Vec2(13f, 5.5f) };
            var spawns = new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(5f, 3f) };
            var problems = Problems(area, spawns, new Vec2[0]);
            Assert.That(problems, Has.Count.EqualTo(4));
        }
    }
}
