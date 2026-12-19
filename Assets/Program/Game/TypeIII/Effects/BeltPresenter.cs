using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // 食材が届く前の、ベルトで運ぶ動き（仕様書 12.2）を出す。
    // 「注文が決まって、食材がまだ届いていない間」は HUD の表示（注文のカードがあり、指定口の強調がない）で分かる。
    // 受け取り口は HUD の PickupPortIndex、位置は盤面の口から得る。届く時刻は Core が決めたまま、何も変えない。
    // 営業の最初の注文は開店前から届いているので運ばない。Tick が進む前の最初の公開状態はまだ届いていないが、
    // 開店前なので出さない（仕様書 12.3）。
    // 一時停止（Core の確定した状態 Paused）の間は進めず、再開すると続きから動く
    public sealed class BeltPresenter : IInitializable, ITickable, IDisposable
    {
        readonly IHudHandler hud;
        readonly IBoardHandler board;
        readonly IGameStatusReader game;
        readonly BeltView view;
        readonly CompositeDisposable subscriptions = new CompositeDisposable();

        // 運んでいる注文。食材と受け取り口が同じ間は、同じ状態の再通知で運び直さない
        string carryingDish;
        int carryingPort = -1;

        public BeltPresenter(IHudHandler hud, IBoardHandler board, IGameStatusReader game, BeltView view)
        {
            this.hud = hud;
            this.board = board;
            this.game = game;
            this.view = view;
        }

        public void Initialize()
        {
            hud.Hud.Subscribe(OnHud).AddTo(subscriptions);
        }

        void OnHud(HudDisplay display)
        {
            // 開店した後で、注文が決まっていて（客の反応中でなく）、食材が届く前
            var card = display.Card;
            if (card == null || display.BeforeOpening || display.PortsHighlighted)
            {
                Stop();
                return;
            }
            if (carryingDish == card.DishId && carryingPort == display.PickupPortIndex)
            {
                return;
            }
            Stop();
            var ports = board.Board.CurrentValue.Ports;
            if (display.PickupPortIndex < 0 || display.PickupPortIndex >= ports.Count)
            {
                return;
            }
            carryingDish = card.DishId;
            carryingPort = display.PickupPortIndex;
            view.Begin(card.DishId, ports[carryingPort].Position);
        }

        public void Tick()
        {
            if (game.Status.CurrentValue != GameStatus.Paused)
            {
                view.Advance(Time.deltaTime);
            }
        }

        public void Dispose()
        {
            subscriptions.Dispose();
            Stop();
        }

        void Stop()
        {
            carryingDish = null;
            carryingPort = -1;
            view.End();
        }
    }
}
