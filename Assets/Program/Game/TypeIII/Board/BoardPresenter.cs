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
    public sealed class BoardPresenter : IInitializable, ITickable, IDisposable
    {
        readonly IBoardHandler _handler;
        readonly IGameStatusReader _game;
        readonly BoardView _view;
        readonly PresentationCatalog _catalog;
        readonly ISpriteResolver _sprites;
        readonly HitShapeSet _shapes;
        readonly StageProjection _projection;
        readonly ShadowSprites _shadowSprites = new ShadowSprites();
        readonly Dictionary<string, EntityView> _views;
        readonly List<Entry> _entries = new List<Entry>();
        readonly HashSet<string> _keys = new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> _released = new List<string>();

        // 指定口の▼ごとの、動きが始まってからの時間。▼が出たときに 0 から数え、消えたら忘れる
        readonly Dictionary<string, MarkerPlay> _markers = new Dictionary<string, MarkerPlay>(StringComparer.Ordinal);
        readonly Color _chillTint;

        IDisposable _subscription;
        BoardDisplay _current;

        public BoardPresenter(
            IBoardHandler handler,
            IGameStatusReader game,
            BoardView view,
            PresentationCatalog catalog,
            ISpriteResolver sprites,
            HitShapeSet shapes)
        {
            _handler = handler ?? throw new ArgumentNullException(nameof(handler));
            _game = game ?? throw new ArgumentNullException(nameof(game));
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
            _views = _view.Entities;
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _sprites = sprites ?? throw new ArgumentNullException(nameof(sprites));
            _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));
            _projection = new StageProjection(catalog.Stage);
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

        // 一時停止は Core の確定した状態（Paused）で判断し、その間は進めない（architecture.md 8.2、EffectPresenter と同じ）
        public void Tick()
        {
            if (_game.Status.CurrentValue != GameStatus.Paused)
            {
                Advance(Time.deltaTime);
            }
        }

        // 指定口の▼のパンチの動きを seconds だけ進めて描き直す。
        public void Advance(float seconds)
        {
            if (!(seconds > 0f) || _markers.Count == 0)
            {
                return;
            }
            foreach (var play in _markers.Values)
            {
                play.Advance(seconds);
            }
            foreach (var pair in _markers)
            {
                if (_views.TryGetValue(pair.Key, out var view) && view != null)
                {
                    Render(view, pair.Value.Entry);
                }
            }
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
                _markers.Remove(key);
            }

            foreach (var entry in _entries)
            {
                if (!_views.TryGetValue(entry.Key, out var view) || view == null)
                {
                    view = _view.CreateEntity(entry.Key);
                    _views[entry.Key] = view;
                }
                if (entry.Marker)
                {
                    if (!_markers.TryGetValue(entry.Key, out var play))
                    {
                        play = new MarkerPlay();
                        _markers[entry.Key] = play;
                    }
                    play.Show(entry);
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
            // 青い炎の絵（FireIce）には色を掛けない。掛けるのは、絵が無くて弱体の絵を重ねるときだけ（仕様書 12.2）
            var tinted = display.FireChilled && display.Fire.OverlaySlotId == GameSlotIds.Chill;
            _entries.Add(new Entry("fire", display.Fire, shadow: _shapes.Fire,
                scale: display.FireChilled ? rules.ChillFlameScale : 1f,
                color: tinted ? _chillTint : (Color?)null));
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
                var left = _projection.IsLeftHalf(new Vector2(port.Position.X, port.Position.Z));
                // 口ごとにまっすぐなベルトを1本、口の足元に置く（W80）。その側のベルトがシーンにあるときだけ出す。
                // 太さは、つながる箱の口の幅に合わせて口ごとに縮め、箱の口の中心の高さへ持ち上げる（W86）
                var beltSlot = left ? GameSlotIds.LeftBelt : GameSlotIds.RightBelt;
                if (_view.TryGetFixed(beltSlot, out _))
                {
                    var fit = BeltMotion.Fit(_catalog, _projection, new Vector2(port.Position.X, port.Position.Z));
                    _entries.Add(new Entry("belt." + i, new BoardItem(port.Position, beltSlot), belt: fit));
                }
                _entries.Add(new Entry("port." + i, new BoardItem(port.Position, PortSlot(port.Position))));
                if (port.IsHighlighted)
                {
                    // 箱には光を重ねず、左右の口に対応する▼だけを出す。
                    _entries.Add(new Entry("port." + i + ".marker",
                        new BoardItem(port.Position, left ? GameSlotIds.PortMarkerLeft : GameSlotIds.PortMarker),
                        marker: true, completedDish: port.CompletedDish));
                }
            }

            foreach (var hazard in display.Hazards)
            {
                var key = "hazard." + hazard.Id;
                _entries.Add(new Entry(key, hazard.Item, shadow: ShapeFor(hazard.Item.SlotId)));
                if (hazard.Falling != null)
                {
                    _entries.Add(new Entry(key + ".falling", hazard.Falling.Value,
                        shadow: ShapeFor(hazard.Falling.Value.SlotId)));
                }
            }
        }

        // 口の箱の絵。左半分の口は、左用の絵（port_left）があればそれ、無ければ右の絵（port）を裏返して使う。
        // 左用の項目が無い・image が null のときも、今までどおり port に戻す（Slot() は項目が無いと例外になるので使わない）
        string PortSlot(Vec2 position)
        {
            return BeltMotion.PortSlotId(_catalog, _projection.IsLeftHalf(new Vector2(position.X, position.Z)));
        }

        static BoardItem Overlay(BoardItem owner) => new BoardItem(owner.Position, owner.OverlaySlotId);

        HitShape ShapeFor(string slotId)
        {
            switch (slotId)
            {
                case GameSlotIds.Bug: return _shapes.Bug;
                case GameSlotIds.Ice: return _shapes.Ice;
                case GameSlotIds.Oil: return _shapes.Oil;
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

            var sprite = _sprites.GetSprite(item.SlotId);
            view.SlotId = item.SlotId;
            view.Show(new EntityVisual(sprite, slot.Scale * entry.Scale,
                new Vector2(slot.Pivot.X, slot.Pivot.Y), elevation, layer, color));

            var logical = new Vector2(item.Position.X, item.Position.Z);
            var foot = _projection.ToWorld(logical);
            // ベルトは奥行きによる変形をかけず、口ごとに太さ（縦）だけを縮め、口の足元から持ち上げて置く（D07 1章、W86）
            var distortion = entry.Belt.HasValue
                ? Linear2.Scale(1f, entry.Belt.Value.Squash)
                : _projection.Distortion(item.SlotId, logical);
            var position = entry.Belt.HasValue ? foot + Vector2.up * entry.Belt.Value.Lift : foot;
            if (entry.Marker && sprite != null)
            {
                // ▼は絵の接地点ではなく、▼の枠の下の中央を軸に拡大し、上下に動かす。軸が動かないよう足元をずらす
                var unitsPerPixel = slot.Scale * entry.Scale / sprite.pixelsPerUnit;
                var axisOffset = Vector2.Scale(PortMarkerMotion.AxisUv(item.SlotId == GameSlotIds.PortMarkerLeft)
                    - new Vector2(slot.Pivot.X, slot.Pivot.Y), sprite.rect.size / sprite.pixelsPerUnit) * (slot.Scale * entry.Scale)
                    + Vector2.up * elevation;
                var pose = PortMarkerMotion.Evaluate(_markers.TryGetValue(entry.Key, out var play) ? play.Elapsed : 0f);
                var placement = PortMarkerMotion.Place(pose, distortion, axisOffset, unitsPerPixel);
                distortion = placement.Distortion;
                position = foot + placement.FootShift;
            }
            _view.Place(view, position);
            view.SetDistortion(distortion);
            view.SetSortingOrder(SortingLayers.OrderFor(layer, item.Position.Z, elevation, slot.Order));

            if (entry.ContentSlotId != null)
            {
                view.ShowContent(_sprites.GetSprite(entry.ContentSlotId));
            }
            else
            {
                view.HideContent();
            }

            BoardShadow.Draw(view, _shadowSprites, _catalog.Stage, _projection, slot.Shadow ? entry.Shadow : null,
                logical, foot, elevation, false);
        }

        // シーン所有者がシーンに置いた固定の絵（調理台・背景）。変形させず、置いた位置のまま描く。
        // 左右のベルトは、シーンではその側にベルトがある印としてだけ使い、絵は口ごとに Collect が出す（W80）ので、ここでは描かない
        void ShowFixedViews()
        {
            foreach (var view in _view.FixedViews)
            {
                if (view == null || string.IsNullOrEmpty(view.SlotId))
                {
                    continue;
                }
                if (view.SlotId == GameSlotIds.LeftBelt || view.SlotId == GameSlotIds.RightBelt)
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
            _markers.Clear();
        }

        readonly struct Entry
        {
            public Entry(string key, BoardItem item, HitShape shadow = null, string contentSlotId = null,
                float extraElevation = 0f, float scale = 1f, Color? color = null, bool marker = false,
                bool completedDish = false, BeltMotion.BeltFit? belt = null)
            {
                Belt = belt;
                Marker = marker;
                CompletedDish = completedDish;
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

            // 口ごとのベルトの合わせ方。奥行きの歪みをかけず、太さを縮めて持ち上げて置く
            public BeltMotion.BeltFit? Belt { get; }

            // 指定口の▼。動きの時間を持つ
            public bool Marker { get; }
            public bool CompletedDish { get; }
        }

        // 指定口の▼の動き。完成する前は周期でくり返し、完成したら一度だけ跳ねて止まる（仕様書9章）
        sealed class MarkerPlay
        {
            // 完成したときに沈み終えていて、今の動きが元に戻ってから跳ねる1回が残っているか
            bool _pending;

            public Entry Entry { get; private set; }
            public float Elapsed { get; private set; }

            // 完成した瞬間に、静止中ならすぐ跳ねる。動いている途中なら姿勢を飛ばさずにつなぐ。
            // これから沈むならその1回を完成の跳ねとし、もう沈んでいれば元に戻ってから1回跳ねる。
            // 同じ完成状態の再通知では何もしない
            public void Show(Entry entry)
            {
                if (entry.CompletedDish && !Entry.CompletedDish)
                {
                    if (Elapsed >= PortMarkerMotion.SettleSeconds) Elapsed = 0f;
                    else _pending = Elapsed >= PortMarkerMotion.PunchSeconds;
                }
                else if (!entry.CompletedDish)
                {
                    _pending = false;
                }
                Entry = entry;
            }

            public void Advance(float seconds)
            {
                Elapsed += seconds;
                if (!Entry.CompletedDish)
                {
                    Elapsed = Mathf.Repeat(Elapsed, PortMarkerMotion.Period);
                    return;
                }
                if (_pending && Elapsed >= PortMarkerMotion.SettleSeconds)
                {
                    _pending = false;
                    Elapsed -= PortMarkerMotion.SettleSeconds;
                }
                // 跳ね終えた姿勢で止める
                Elapsed = Mathf.Min(Elapsed, PortMarkerMotion.SettleSeconds);
            }
        }
    }
}
