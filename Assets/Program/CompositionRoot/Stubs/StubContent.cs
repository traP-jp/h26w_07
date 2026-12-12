using System.Collections.Generic;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using VContainer;

namespace Hackathon26Win07.CompositionRoot
{
    static class StubContent
    {
        // W38 で制作データの読み込みに、W33 で StageLayout に切り替える。
        public static void RegisterStubContent(this IContainerBuilder builder)
        {
            builder.Register<StubRulesProvider>(Lifetime.Singleton).As<IGameRulesProvider>();
            builder.RegisterInstance(new PresentationCatalog(
                new StageVisualRule(new Vector2F(0, 0), new Vector2F(16, 0),
                    new Vector2F(13.6f, 3.6f), new Vector2F(2.4f, 3.6f), new Vec2(8, 3), 0.35f, 3),
                new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2),
                new Dictionary<string, SlotVisual>(), new Dictionary<string, string>(),
                new Dictionary<string, string>(), new Dictionary<string, IReadOnlyList<string>>()));
        }

        public static void RegisterStubLayout(this IContainerBuilder builder)
        {
            builder.RegisterInstance(new LayoutRule(
                new[] { new Vec2(0, 0), new Vec2(16, 0), new Vec2(16, 6), new Vec2(0, 6) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(6, 3), [SpawnIds.Fire] = new Vec2(10, 3) },
                new[] { new Vec2(4, 6), new Vec2(12, 6) }));
            builder.RegisterInstance(new HitShapeSet(HitShape.Circle(0.5f), HitShape.Circle(0.5f),
                HitShape.Circle(0.2f), HitShape.Circle(0.3f), HitShape.Circle(0.6f)));
        }
    }

    sealed class StubRulesProvider : IGameRulesProvider
    {
        readonly GameRules rules = new GameRules(10 * GameRules.TicksPerSecond, "none", 16, 6);
        public GameRules GetRules() => rules;
    }
}
