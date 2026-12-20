using System;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // 営業中の操作の案内（W87）の Presenter。公開状態（IGameOutput.World）と入力の様子（IInputActivityReader）を
    // InputHintModel に渡し、決まった案内を InputHintView に写す。口に触れているかは計算し直さず、CanInteract を使う。
    // 操作した瞬間に消すため、次の Tick を待たず、通知を受けるたびに写す。
    public sealed class InputHintPresenter : IInitializable, ITickable, IDisposable
    {
        readonly IGameOutput _output;
        // 無ければ、移動と火力の案内を出さない
        readonly IInputActivityReader _activity;
        // 無ければ、Shift の案内を出さない
        readonly LayoutRule _layout;
        readonly HudView _hud;
        readonly PresentationCatalog _catalog;
        readonly ISpriteResolver _images;
        readonly StageProjection _projection;
        readonly float _anchorLength;
        readonly InputHintModel _model = new InputHintModel();
        readonly HintIconArt _art = new HintIconArt();
        readonly CompositeDisposable _subscriptions = new CompositeDisposable();

        WorldState _world;
        (InputHintPort Port, int Index) _shownPort = (InputHintPort.None, -1);
        bool _knobConnected;
        bool _disposed;

        public InputHintPresenter(IGameOutput output, IInputActivityReader activity, LayoutRule layout, HudView hud,
            PresentationCatalog catalog, ISpriteResolver images)
        {
            _output = output ?? throw new ArgumentNullException(nameof(output));
            _activity = activity;
            _layout = layout;
            _hud = hud != null ? hud : throw new ArgumentNullException(nameof(hud));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _images = images ?? throw new ArgumentNullException(nameof(images));
            _projection = new StageProjection(catalog.Stage);
            _anchorLength = _projection.Jacobian(_projection.ArtAnchor).Column0Length;
        }

        public InputHintView View { get; private set; }

        public void Initialize()
        {
            // 練習は課題ごとに受け付ける操作が違うため、案内は PracticePresenter に任せる。
            if (_output is IPracticeOutput practice && practice.Lesson != null) return;

            var text = _hud.DishNameText;
            View = InputHintView.Create((RectTransform)_hud.Canvas.transform, text.font, text.fontSharedMaterial);
            if (_activity != null)
            {
                _activity.PotMoving.Subscribe(moving =>
                {
                    _model.SetPotMoving(moving);
                    Refresh();
                }).AddTo(_subscriptions);
                _activity.FireMoving.Subscribe(moving =>
                {
                    _model.SetFireMoving(moving);
                    Refresh();
                }).AddTo(_subscriptions);
                _activity.KnobConnected.Subscribe(connected =>
                {
                    _knobConnected = connected;
                    Refresh();
                }).AddTo(_subscriptions);
                _activity.PowerOperated.Subscribe(_ =>
                {
                    _model.OperatePower();
                    Refresh();
                }).AddTo(_subscriptions);
            }
            _output.World.Subscribe(world =>
            {
                _world = world;
                _model.Apply(world);
                Refresh();
            }).AddTo(_subscriptions);
        }

        public void Tick()
        {
            if (!_disposed && _model.Visible && View != null) View.Advance(Time.deltaTime);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _subscriptions.Dispose();
            // シーンの終了では、HUD と一緒に先に破棄されていることがある
            if (View != null) View.Release();
            _art.Dispose();
        }

        void Refresh()
        {
            if (_disposed || View == null) return;
            View.SetVisible(_model.Visible);
            // 隠している間は、出していた案内をそのまま残す。再開した時に、止まった所から続ける
            if (!_model.Visible) return;
            RefreshPort();
            RefreshPot();
            RefreshFire();
        }

        void RefreshPort()
        {
            var port = (_model.Port, _model.PortIndex);
            if (_layout == null || port.PortIndex < 0 || port.PortIndex >= _layout.Ports.Count)
                port = (InputHintPort.None, -1);
            bool moved = port != _shownPort;
            _shownPort = port;
            View.ShowPort(port.Port switch
            {
                InputHintPort.Pickup => Text(GameUiTextKeys.HintPickup),
                InputHintPort.Delivery => Text(GameUiTextKeys.HintDelivery),
                _ => null
            });
            if (port.Port == InputHintPort.None) return;
            if (moved) View.RestartPort();
            var position = _layout.Ports[port.PortIndex];
            if (TryGetFoot(position, out var foot, out float scale))
                View.PlacePort(InputHintLayout.Port(foot, scale, _projection.IsLeftHalf(ToLogical(position)),
                    View.Port.sizeDelta));
        }

        void RefreshPot()
        {
            bool show = _activity != null && _model.ShowPot;
            View.ShowPot(show ? Text(GameUiTextKeys.HintPotMove) : null);
            if (show && TryGetFoot(_world.Pot.Position, out var foot, out float scale))
                View.PlacePot(InputHintLayout.Pot(foot, scale, View.Pot.sizeDelta));
        }

        void RefreshFire()
        {
            if (_activity == null || !_model.ShowFire)
            {
                View.ShowFire(null, null, null);
                return;
            }
            View.ShowFire(Text(GameUiTextKeys.HintFireMove),
                PowerIcon(),
                Text(_knobConnected ? GameUiTextKeys.HintPowerKnob : GameUiTextKeys.HintPowerMouse));
            if (TryGetFoot(_world.Fire.Position, out var foot, out float scale))
                View.PlaceFire(InputHintLayout.Fire(foot, scale, View.Fire.sizeDelta));
        }

        // 任意のキーなので、無ければ null（その案内を出さない）
        string Text(string key) => _catalog.UiTexts.TryGetValue(key, out var text) ? text : null;

        // GetSprite は絵が無いとダミーを返すので、制作データに指定があり、その絵が読めたときだけ使う
        Sprite PowerIcon()
        {
            var slotId = _knobConnected ? GameSlotIds.HintController : GameSlotIds.HintMouse;
            if (_catalog.Slots.TryGetValue(slotId, out var slot) && !string.IsNullOrEmpty(slot.Image))
            {
                var sprite = _images.GetSprite(slotId);
                if (HudView.IsImageOf(sprite, slotId, slot.Image)) return sprite;
            }
            return _knobConnected ? _art.Controller : _art.Mouse;
        }

        static Vector2 ToLogical(Vec2 position) => new Vector2(position.X, position.Z);

        // 盤面の位置を、盤面の表示と同じ投影で HUD の Canvas の座標（左下が原点）と絵の倍率にする。
        // カメラが無ければ false（置き直さない）
        bool TryGetFoot(Vec2 position, out Vector2 foot, out float scale)
        {
            var logical = ToLogical(position);
            scale = _projection.Jacobian(logical).Column0Length / _anchorLength;
            foot = default;
            var canvas = _hud.Canvas;
            var camera = canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
            if (camera == null) return false;
            var screen = RectTransformUtility.WorldToScreenPoint(camera, _projection.ToWorld(logical));
            return RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)View.transform, screen,
                canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : camera, out foot);
        }
    }
}
