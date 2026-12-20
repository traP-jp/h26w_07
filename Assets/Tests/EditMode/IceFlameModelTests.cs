using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;

namespace Hackathon26Win07.Tests.EditMode
{
    // W66：氷で火が弱っている間の炎の絵（仕様書 12.2）。色と縮小は PlayMode の IceFlamePresenterTests が確かめる
    public sealed class IceFlameModelTests
    {
        static readonly int[] Stages = { 0, 1, 2, 3 };

        [Test, Description("W66-23")]
        public void W66_23_火が弱っている間だけその段階の青い炎を選ぶ()
        {
            var useCase = UseCase(Stages.ToDictionary(GameSlotIds.FireIce, _ => Slot("ice.png")));
            foreach (var stage in Stages)
            {
                foreach (var chilled in new[] { false, true, false })
                {
                    var board = useCase.Build(World(stage, chilled));
                    Assert.That(board.Fire.SlotId, Is.EqualTo(chilled ? $"kitchen.fire.{stage}.ice" : $"kitchen.fire.{stage}"));
                    Assert.That(board.Fire.OverlaySlotId, Is.Null, "青い炎には弱体の絵を重ねない");
                    Assert.That(board.FireChilled, Is.EqualTo(chilled));
                }
            }

            // 弱体中に火力の段階が変わると、絵も変わる
            Assert.That(useCase.Build(World(2, true)).Fire.SlotId, Is.EqualTo("kitchen.fire.2.ice"));
            Assert.That(useCase.Build(World(1, true)).Fire.SlotId, Is.EqualTo("kitchen.fire.1.ice"));

            // 鍋だけが冷えた：炎は変わらない
            var potOnly = useCase.Build(World(3, false, potTemperature: -10f));
            Assert.That(potOnly.Fire.SlotId, Is.EqualTo("kitchen.fire.3"));
            Assert.That(potOnly.Fire.OverlaySlotId, Is.Null);
        }

        [Test, Description("W66-24")]
        public void W66_24_氷の炎の絵が無ければ今までどおり重ねる()
        {
            // 省略したスロットは画像なしの既定値で補われるので、スロットが無いときと画像が無いときの両方を見る
            var missing = UseCase(new Dictionary<string, SlotVisual>());
            var withoutImage = UseCase(Stages.ToDictionary(GameSlotIds.FireIce, _ => Slot(null)));
            foreach (var stage in Stages)
            {
                AssertOverlaid(missing, stage, "スロットなし");
                AssertOverlaid(withoutImage, stage, "画像なし");
            }

            // 段階2だけ絵がある
            var partial = UseCase(Stages.ToDictionary(GameSlotIds.FireIce, stage => Slot(stage == 2 ? "ice.png" : null)));
            foreach (var stage in Stages.Where(stage => stage != 2)) AssertOverlaid(partial, stage, "段階2だけ絵がある");
            var replaced = partial.Build(World(2, true));
            Assert.That(replaced.Fire.SlotId, Is.EqualTo("kitchen.fire.2.ice"));
            Assert.That(replaced.Fire.OverlaySlotId, Is.Null);
        }

        static void AssertOverlaid(BoardUseCase useCase, int stage, string label)
        {
            var board = useCase.Build(World(stage, true));
            Assert.That(board.Fire.SlotId, Is.EqualTo($"kitchen.fire.{stage}"), label);
            Assert.That(board.Fire.OverlaySlotId, Is.EqualTo("effect.chill"), label);
            Assert.That(board.FireChilled, Is.True, label);
        }

        static SlotVisual Slot(string image) => new SlotVisual(image, 1f, new Vector2F(0.5f, 0f), 0, 0f, false, 220, 270);

        static BoardUseCase UseCase(IReadOnlyDictionary<string, SlotVisual> slots) => new BoardUseCase(
            new LayoutRule(new[] { new Vec2(0.5f, 0.5f), new Vec2(11.5f, 0.5f), new Vec2(11.5f, 5.5f), new Vec2(0.5f, 5.5f) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(4, 3), [SpawnIds.Fire] = new Vec2(6, 3) },
                new[] { new Vec2(0, 1), new Vec2(0, 3), new Vec2(0, 5), new Vec2(12, 1), new Vec2(12, 3), new Vec2(12, 5) }),
            new PresentationCatalog(
                new StageVisualRule(new GameRules(1, "none", 12, 6), new Vector2F(-6, -3), new Vector2F(6, -3),
                    new Vector2F(4, 2), new Vector2F(-4, 2), new Vec2(6, 3), 0.35f, 3),
                new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#ABCDEF", 0.5f, 0.5f, 3f), slots,
                new Dictionary<string, string>(), new Dictionary<string, string>(),
                new Dictionary<string, IReadOnlyList<string>>()));

        static WorldState World(int stage, bool chilled, float potTemperature = 20f) => new WorldState(GameStatus.Running,
            new GameStatistics(0, 0, 0, null, 0), 600, new PotState(new Vec2(4, 3), false, potTemperature),
            new FireState(new Vec2(6, 3), 1f, stage / 3f, stage, chilled), default, default, Array.Empty<HazardState>());
    }
}
