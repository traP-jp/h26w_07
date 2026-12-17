using System;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    public static class EffectRegistration
    {
        public static void RegisterEffects(this IContainerBuilder builder)
        {
            builder.Register<EffectView>(Lifetime.Scoped);
            builder.RegisterEntryPoint<EffectPresenter>(Lifetime.Scoped).AsSelf();
        }
    }

    public sealed class EffectPresenter : IInitializable, ITickable, IDisposable
    {
        readonly IEffectHandler handler;
        readonly IGameStatusReader game;
        readonly IBoardHandler board;
        readonly EffectView view;
        readonly IAudioPlayer audio;
        readonly CompositeDisposable subscriptions = new CompositeDisposable();
        bool looping;
        bool disposed;

        public EffectPresenter(IEffectHandler handler, IGameStatusReader game, IBoardHandler board,
            EffectView view, IAudioPlayer audio)
        {
            this.handler = handler;
            this.game = game;
            this.board = board;
            this.view = view;
            this.audio = audio;
        }

        public void Initialize()
        {
            handler.Effects.Subscribe(Play).AddTo(subscriptions);
            handler.CookingLoop.Subscribe(_ => RefreshLoop(), _ => Dispose()).AddTo(subscriptions);
            game.Status.Subscribe(_ => RefreshLoop()).AddTo(subscriptions);
        }

        // World の変化でループ条件が届いたあとに Status が届く。順序によらず両方が揃ったときだけ鳴らす。
        void RefreshLoop()
        {
            if (disposed) return;
            bool play = game.Status.CurrentValue == GameStatus.Running && handler.CookingLoop.CurrentValue;
            if (looping == play) return;
            looping = play;
            if (play) audio.StartLoopSe(EffectSeIds.CookingLoop);
            else audio.StopLoopSe(EffectSeIds.CookingLoop);
        }

        void Play(EffectRequest request)
        {
            // 最終 Tick でも Finished に続いて事象が届く。
            if (disposed || game.Status.CurrentValue == GameStatus.Paused) return;
            if (!string.IsNullOrEmpty(request.SeId)) audio.PlaySe(request.SeId);
            // 警告は HUD と盤面が最新の状態から描く。皿終了で消えた落下予告も再表示しない。
            if (request.Kind is EffectKind.NearBurnWarning or EffectKind.FallingWarned) return;

            // 盤面が先に更新される。鍋に残る完成料理は盤面に任せ、同じ Tick で納品したときは完成地点にも描く。
            if (request.Kind == EffectKind.DishCompleted &&
                board.Board.CurrentValue.Dish?.SlotId == GameSlotIds.DishDone(request.DishId)) return;

            // 既に消えた虫や空になった鍋は探さない。地点がない要求だけ発生時の盤面から補う。
            var position = request.Position ?? (request.PortIndex is int port
                ? board.Board.CurrentValue.Ports[port].Position
                : board.Board.CurrentValue.Pot.Position);
            view.Play(request, position);
        }

        public void Tick()
        {
            if (!disposed && game.Status.CurrentValue != GameStatus.Paused) view.Advance(Time.deltaTime);
        }

        public void Dispose() => Stop();

        public void Stop()
        {
            if (disposed) return;
            disposed = true;
            subscriptions.Dispose();
            if (looping) audio.StopLoopSe(EffectSeIds.CookingLoop);
            view.Clear();
        }
    }
}
