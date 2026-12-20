using System.Collections.Generic;
using Hackathon26Win07.Game.Core;
using VContainer;

namespace Hackathon26Win07.CompositionRoot
{
    static class StubContent
    {
        // W33 で StageLayout に切り替える。
        public static void RegisterStubLayout(this IContainerBuilder builder)
        {
            builder.RegisterInstance(new LayoutRule(
                new[] { new Vec2(0, 0), new Vec2(16, 0), new Vec2(16, 6), new Vec2(0, 6) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(6, 3), [SpawnIds.Fire] = new Vec2(10, 3) },
                new[] { new Vec2(4, 6), new Vec2(12, 6) }));
            builder.RegisterInstance(new HitShapeSet(HitShape.Circle(0.5f), HitShape.Circle(0.5f),
                HitShape.Circle(0.2f), HitShape.Circle(0.3f), HitShape.Circle(0.3f), HitShape.Circle(0.6f)));
        }
    }
}
