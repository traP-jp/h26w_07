using System;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W66：氷で弱った炎の見せ方（仕様書 12.2）。どの絵を選ぶかは EditMode の IceFlameModelTests が確かめる
    public sealed class IceFlamePresenterTests
    {
        const float ChillFlameScale = 0.6f;
        const float Tolerance = 1e-4f;
        static readonly Color Tint = new Color(0f, 0.5f, 1f, 1f);

        ReactiveProperty<BoardDisplay> _board;
        ReactiveProperty<GameStatus> _status;
        StubSprites _sprites;
        BoardView _view;
        BoardPresenter _presenter;

        [SetUp]
        public void SetUp()
        {
            _board = new ReactiveProperty<BoardDisplay>(Normal());
            _status = new ReactiveProperty<GameStatus>(GameStatus.Running);
            _sprites = new StubSprites();
            _view = new GameObject("BoardView").AddComponent<BoardView>();
            _presenter = new BoardPresenter(new StubHandler(_board), new StubStatus(_status), _view, Catalog(), _sprites, Shapes());
            _presenter.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _presenter.Dispose();
            Object.Destroy(_view.gameObject);
            _sprites.Dispose();
            _status.Dispose();
            _board.Dispose();
        }

        [Test, Description("W66-37")]
        public void W66_37_青い炎は色を掛けず小さくし_絵が無いときだけ重ねて色を掛ける()
        {
            var normalScale = Art().transform.localScale.x;
            AssertFlame(GameSlotIds.Fire(1), normalScale, Color.white, overlaid: false, "通常");

            _board.Value = Display(new BoardItem(FireAt, GameSlotIds.FireIce(1)), chilled: true);
            AssertFlame(GameSlotIds.FireIce(1), normalScale * ChillFlameScale, Color.white, overlaid: false, "青い炎");

            _board.Value = Normal();
            AssertFlame(GameSlotIds.Fire(1), normalScale, Color.white, overlaid: false, "青い炎が解けた後");

            _board.Value = Display(new BoardItem(FireAt, GameSlotIds.Fire(1), GameSlotIds.Chill), chilled: true);
            AssertFlame(GameSlotIds.Fire(1), normalScale * ChillFlameScale, Tint, overlaid: true, "絵が無いとき");

            _board.Value = Normal();
            AssertFlame(GameSlotIds.Fire(1), normalScale, Color.white, overlaid: false, "重ね絵が解けた後");
        }

        void AssertFlame(string slotId, float scale, Color color, bool overlaid, string label)
        {
            var art = Art();
            Assert.That(art.sprite, Is.SameAs(_sprites.GetSprite(slotId)), label);
            Assert.That(art.transform.localScale.x, Is.EqualTo(scale).Within(Tolerance), label);
            Assert.That(art.color.r, Is.EqualTo(color.r).Within(0.01f), label + " の色（赤）");
            Assert.That(art.color.g, Is.EqualTo(color.g).Within(0.01f), label + " の色（緑）");
            Assert.That(art.color.b, Is.EqualTo(color.b).Within(0.01f), label + " の色（青）");
            Assert.That(art.color.a, Is.EqualTo(color.a).Within(0.01f), label + " の不透明度");
            Assert.That(_presenter.TryGetView("fire.overlay", out var overlay), Is.EqualTo(overlaid), label + " の重ね絵");
            if (overlaid) Assert.That(overlay.SlotId, Is.EqualTo(GameSlotIds.Chill), label);
        }

        SpriteRenderer Art()
        {
            Assert.That(_presenter.TryGetView("fire", out var view), Is.True);
            return view.transform.Find(EntityView.VisualName).Find(EntityView.ArtName).GetComponent<SpriteRenderer>();
        }

        static readonly Vec2 FireAt = new Vec2(6, 3);

        static BoardDisplay Normal() => Display(new BoardItem(FireAt, GameSlotIds.Fire(1)), chilled: false);

        static BoardDisplay Display(BoardItem fire, bool chilled) => new BoardDisplay(
            new BoardItem(new Vec2(4, 2), GameSlotIds.Pot), null, fire, chilled, null,
            Array.Empty<PortDisplay>(), Array.Empty<HazardDisplay>());

        static PresentationCatalog Catalog()
        {
            var slot = new SlotVisual(null, 1f, new Vector2F(0.5f, 0f), 0, 0f, false, 100, 100);
            var slots = new Dictionary<string, SlotVisual>
            {
                [GameSlotIds.Pot] = slot,
                [GameSlotIds.Fire(1)] = slot,
                [GameSlotIds.FireIce(1)] = slot,
                [GameSlotIds.Chill] = slot,
            };
            var empty = new Dictionary<string, string>();
            return new PresentationCatalog(
                new StageVisualRule(new GameRules(1, "none", 12, 6), new Vector2F(-8, -4), new Vector2F(8, -4),
                    new Vector2F(5.6f, 0.4f), new Vector2F(-5.6f, 0.4f), new Vec2(6, 3), 0.4f, 2f),
                new PresentationRules(0.9f, 0.7f, 0.8f, ChillFlameScale, "#0080FF", 0.5f, 0.5f, 3f),
                slots, empty, empty, new Dictionary<string, IReadOnlyList<string>>());
        }

        static HitShapeSet Shapes() => new HitShapeSet(HitShape.Ellipse(new Vec2(2, 1)), HitShape.Circle(0.4f),
            HitShape.Circle(0.3f), HitShape.Circle(0.5f), HitShape.Circle(0.5f), HitShape.Box(new Vec2(0.6f, 0.6f)));

        sealed class StubHandler : IBoardHandler
        {
            public StubHandler(ReactiveProperty<BoardDisplay> board) => Board = board;
            public ReadOnlyReactiveProperty<BoardDisplay> Board { get; }
        }

        sealed class StubStatus : IGameStatusReader
        {
            public StubStatus(ReactiveProperty<GameStatus> status) => Status = status;
            public ReadOnlyReactiveProperty<GameStatus> Status { get; }
        }
    }
}
