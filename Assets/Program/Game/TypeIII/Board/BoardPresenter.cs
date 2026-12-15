using System;
using System.Collections.Generic;
using System.IO;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // 盤面の表示一覧（W13）を EntityView に反映する（W14）。
    // 表示するものごとにキーを決め、今の一覧のキー集合と管理中の View のキー集合の差分で
    // 生成・更新・破棄する（architecture.md 8.1）。Dispose するまでは、最新の一覧だけから組み直せる。
    // 投影・倍率・接地点・重なり順・影はここで決め、画像の取得とダミーは共通サービス（ISpriteResolver）に任せる。
    public sealed class BoardPresenter : IInitializable, IDisposable
    {
        readonly IBoardHandler _handler;
        readonly BoardView _view;
        readonly PresentationCatalog _catalog;
        readonly ISpriteResolver _sprites;
        readonly HitShapeSet _shapes;
        readonly StageProjection _projection;
        readonly ShadowSprites _shadowSprites = new ShadowSprites();
        readonly Dictionary<string, EntityView> _views = new Dictionary<string, EntityView>(StringComparer.Ordinal);
        readonly List<Entry> _entries = new List<Entry>();
        readonly HashSet<string> _keys = new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> _released = new List<string>();
        readonly Color _chillTint;

        // 調理台の絵（四隅）を囲む四角の大きさ。影がこれより大きければ、輪郭が地平線の近くまではみ出している
        readonly Vector2 _stageSize;

        IDisposable _subscription;
        BoardDisplay _current;

        public BoardPresenter(
            IBoardHandler handler,
            BoardView view,
            PresentationCatalog catalog,
            ISpriteResolver sprites,
            HitShapeSet shapes)
        {
            _handler = handler ?? throw new ArgumentNullException(nameof(handler));
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _sprites = sprites ?? throw new ArgumentNullException(nameof(sprites));
            _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));
            _projection = new StageProjection(catalog.Stage);
            _stageSize = Vector2.Max(Vector2.Max(_projection.FrontLeft, _projection.FrontRight), Vector2.Max(_projection.BackRight, _projection.BackLeft))
                - Vector2.Min(Vector2.Min(_projection.FrontLeft, _projection.FrontRight), Vector2.Min(_projection.BackRight, _projection.BackLeft));
            _chillTint = ColorUtility.TryParseHtmlString(catalog.Rules.ChillFlameTint, out var tint) ? tint : Color.white;
        }

        // 管理中の View のキー。テストと検証用のシーンが使う
        public IEnumerable<string> Keys => _views.Keys;

        public bool TryGetView(string key, out EntityView view) => _views.TryGetValue(key, out view);

        public void Initialize()
        {
            ShowFixedViews();
            _subscription?.Dispose();
            _subscription = _handler.Board.Subscribe(Apply);
        }

        // 管理中の View をすべて消し、最新の一覧から作り直す。Dispose の後は一覧を持たないので、何も作らない
        public void Rebuild()
        {
            ReleaseAll();
            if (_current != null)
            {
                Apply(_current);
            }
        }

        public void Dispose()
        {
            _subscription?.Dispose();
            _subscription = null;
            // 最新の一覧も手放し、Dispose の後に Rebuild されても管理から外れた View や影の画像を作らない
            _current = null;
            ReleaseAll();
            _shadowSprites.Dispose();
        }

        void Apply(BoardDisplay display)
        {
            _current = display;
            _entries.Clear();
            Collect(display);

            _keys.Clear();
            foreach (var entry in _entries)
            {
                _keys.Add(entry.Key);
            }
            _released.Clear();
            foreach (var key in _views.Keys)
            {
                if (!_keys.Contains(key))
                {
                    _released.Add(key);
                }
            }
            foreach (var key in _released)
            {
                _view.Release(_views[key]);
                _views.Remove(key);
            }

            foreach (var entry in _entries)
            {
                if (!_views.TryGetValue(entry.Key, out var view) || view == null)
                {
                    view = _view.CreateEntity(entry.Key);
                    _views[entry.Key] = view;
                }
                Render(view, entry);
            }
        }

        // 表示一覧を、表示するものごとのキーと見た目に分ける。
        // 料理は鍋の EntityView の中に重ね（12.4）、煙・弱体の絵・落下物は同じ足元に別の EntityView で重ねる
        void Collect(BoardDisplay display)
        {
            var potElevation = Slot(GameSlotIds.Pot).Elevation;
            _entries.Add(new Entry("pot", display.Pot, shadow: _shapes.Pot, contentSlotId: display.Dish?.SlotId));
            if (display.Dish?.OverlaySlotId != null)
            {
                var dish = display.Dish.Value;
                _entries.Add(new Entry("pot.overlay", Overlay(dish), extraElevation: potElevation));
            }

            var rules = _catalog.Rules;
            _entries.Add(new Entry("fire", display.Fire, shadow: _shapes.Fire,
                scale: display.FireChilled ? rules.ChillFlameScale : 1f,
                color: display.FireChilled ? _chillTint : (Color?)null));
            if (display.Fire.OverlaySlotId != null)
            {
                _entries.Add(new Entry("fire.overlay", Overlay(display.Fire)));
            }

            if (display.Ingredients != null)
            {
                _entries.Add(new Entry("ingredients", display.Ingredients.Value));
            }

            for (var i = 0; i < display.Ports.Count; i++)
            {
                var port = display.Ports[i];
                _entries.Add(new Entry("port." + i, new BoardItem(port.Position, port.SlotId)));
                if (port.IsHighlighted)
                {
                    _entries.Add(new Entry("port." + i + ".highlight", new BoardItem(port.Position, port.HighlightSlotId)));
                }
            }

            foreach (var hazard in display.Hazards)
            {
                var key = "hazard." + hazard.Id;
                _entries.Add(new Entry(key, hazard.Item, shadow: ShapeFor(hazard.Item.SlotId)));
                if (hazard.Falling != null)
                {
                    _entries.Add(new Entry(key + ".falling", hazard.Falling.Value, shadow: _shapes.Falling));
                }
            }
        }

        static BoardItem Overlay(BoardItem owner) => new BoardItem(owner.Position, owner.OverlaySlotId);

        HitShape ShapeFor(string slotId)
        {
            switch (slotId)
            {
                case GameSlotIds.Bug: return _shapes.Bug;
                case GameSlotIds.Ice:
                case GameSlotIds.Oil: return _shapes.Falling;
                default: return null;
            }
        }

        void Render(EntityView view, Entry entry)
        {
            var item = entry.Item;
            var slot = Slot(item.SlotId);
            var layer = SortingLayers.ForSlot(item.SlotId);
            var elevation = slot.Elevation + item.Elevation + entry.ExtraElevation;
            var color = entry.Color ?? Color.white;
            color.a *= item.Opacity;

            view.SlotId = item.SlotId;
            view.Show(new EntityVisual(_sprites.GetSprite(item.SlotId), slot.Scale * entry.Scale,
                new Vector2(slot.Pivot.X, slot.Pivot.Y), elevation, layer, color));

            var logical = new Vector2(item.Position.X, item.Position.Z);
            var foot = _projection.ToWorld(logical);
            view.transform.position = new Vector3(foot.x, foot.y, _view.transform.position.z);
            view.SetDistortion(item.SlotId == GameSlotIds.Port || item.SlotId == GameSlotIds.PortHighlight
                ? _projection.PortDistortion(logical)
                : _projection.Distortion(logical));
            view.SetSortingOrder(SortingLayers.OrderFor(layer, item.Position.Z, elevation, slot.Order));

            if (entry.ContentSlotId != null)
            {
                view.ShowContent(_sprites.GetSprite(entry.ContentSlotId));
            }
            else
            {
                view.HideContent();
            }

            ShowShadow(view, entry.Shadow, slot, logical, foot, elevation);
        }

        // 判定の輪郭（形状のずれを含む）を1点ずつ投影し、囲む四角に影を描く（12.3・12.5）。
        // 輪郭の点は、地平線にちょうど乗る（射影の分母が 0）と無限大に、越えると裏返った点になり、地平線のすぐ手前でも巨大になる。
        // 輪郭の点が1つでも地平線の手前に無いとき、または影が調理台の絵全体より大きくなるときは、影を出さない
        void ShowShadow(EntityView view, HitShape shape, SlotVisual slot, Vector2 logical, Vector2 foot, float elevation)
        {
            var stage = _catalog.Stage;
            if (shape == null || !slot.Shadow || !(stage.ShadowOpacity > 0f))
            {
                view.HideShadow();
                return;
            }
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var point in shape.Outline())
            {
                var offset = new Vector2(point.X, point.Z);
                if (!_projection.CanProject(logical + offset))
                {
                    view.HideShadow();
                    return;
                }
                var world = _projection.LocalToWorld(offset, foot, false);
                if (!IsFinite(world))
                {
                    view.HideShadow();
                    return;
                }
                min = Vector2.Min(min, world);
                max = Vector2.Max(max, world);
            }
            var size = max - min;
            if (size.x > _stageSize.x || size.y > _stageSize.y)
            {
                view.HideShadow();
                return;
            }
            var fade = stage.ShadowFadeElevation > 0f ? Mathf.Clamp01(1f - elevation / stage.ShadowFadeElevation) : 1f;
            view.ShowShadow(_shadowSprites.For(shape.Type), stage.ShadowOpacity * fade,
                (Vector3)((min + max) / 2f - foot), size);
        }

        static bool IsFinite(Vector2 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x) && !float.IsNaN(v.y) && !float.IsInfinity(v.y);
        }

        // シーン所有者がシーンに置いた固定の絵（調理台・ベルト・背景）。変形させず、置いた位置のまま描く
        void ShowFixedViews()
        {
            foreach (var view in _view.FixedViews)
            {
                if (view == null || string.IsNullOrEmpty(view.SlotId))
                {
                    continue;
                }
                var slot = Slot(view.SlotId);
                var layer = SortingLayers.ForSlot(view.SlotId);
                view.Show(new EntityVisual(_sprites.GetSprite(view.SlotId), slot.Scale,
                    new Vector2(slot.Pivot.X, slot.Pivot.Y), slot.Elevation, layer));
                view.SetSortingOrder(SortingLayers.OrderFor(layer, 0f, slot.Elevation, slot.Order));
            }
        }

        SlotVisual Slot(string slotId)
        {
            if (!_catalog.Slots.TryGetValue(slotId, out var slot))
            {
                throw new InvalidDataException($"visuals.json: スロット {slotId} がありません");
            }
            return slot;
        }

        void ReleaseAll()
        {
            foreach (var view in _views.Values)
            {
                _view.Release(view);
            }
            _views.Clear();
        }

        readonly struct Entry
        {
            public Entry(string key, BoardItem item, HitShape shadow = null, string contentSlotId = null,
                float extraElevation = 0f, float scale = 1f, Color? color = null)
            {
                Key = key;
                Item = item;
                Shadow = shadow;
                ContentSlotId = contentSlotId;
                ExtraElevation = extraElevation;
                Scale = scale;
                Color = color;
            }

            public string Key { get; }
            public BoardItem Item { get; }
            public HitShape Shadow { get; }
            public string ContentSlotId { get; }
            public float ExtraElevation { get; }
            public float Scale { get; }
            public Color? Color { get; }
        }
    }
}
