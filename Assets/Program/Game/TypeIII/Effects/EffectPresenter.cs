using System;
using System.Collections.Generic;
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
            // 食材が届く前に、左のベルトで運んでくる動き（納品後に右のベルトで運ぶ動きは EffectView が出す）
            builder.Register<BeltView>(Lifetime.Scoped);
            builder.RegisterEntryPoint<BeltPresenter>(Lifetime.Scoped).AsSelf();
            // 営業中の BGM
            builder.RegisterEntryPoint<GameBgmPresenter>(Lifetime.Scoped);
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
        // 着地を待つ納品。料理の絵が次の皿で打ち切られても、音と星は予定の時刻に出す。捨てるのは退出のときだけ
        readonly List<Landing> landings = new List<Landing>();
        bool looping;
        bool businessEndPlayed;
        bool disposed;

        // 納品の要求を受けた時点の値。着地のときに今の公開状態を見ない
        sealed class Landing
        {
            // 鳴らしたら null にする
            public string SeId;
            public ReactionKind? Reaction;
            public Vec2? Port;
            public float Elapsed;
        }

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
            // 購読開始時に営業終了済みなら、過去の終了音は再生しない。
            businessEndPlayed = game.Status.CurrentValue == GameStatus.Finished;
            game.Status.Subscribe(OnStatus).AddTo(subscriptions);
        }

        void OnStatus(GameStatus status)
        {
            RefreshLoop();
            if (disposed || status != GameStatus.Finished) return;
            // 結果画面への移動は着地を待たないので、音だけは先に鳴らし切る。星は予定の時刻のままにする
            foreach (var landing in landings) PlayLandingSe(landing);
            if (businessEndPlayed) return;
            businessEndPlayed = true;
            audio.PlaySe(AudioIds.BusinessEnded);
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
            // 納品成功の音だけは、料理が箱に着くまで待つ（仕様書 12.2）
            if (request.Kind == EffectKind.DeliverySucceeded) AddLanding(request);
            else if (!string.IsNullOrEmpty(request.SeId)) audio.PlaySe(request.SeId);
            // 警告は HUD と盤面が最新の状態から描く。皿終了で消えた落下予告も再表示しない。
            if (request.Kind is EffectKind.NearBurnWarning or EffectKind.FallingWarned) return;

            // 盤面が先に更新される。鍋に残る完成料理は盤面に任せ、同じ Tick で納品したときは完成地点にも描く。
            if (request.Kind == EffectKind.DishCompleted &&
                board.Board.CurrentValue.Dish?.SlotId == GameSlotIds.DishDone(request.DishId)) return;

            // 既に消えた虫や空になった鍋は探さない。地点がない要求だけ発生時の盤面から補う。
            var display = board.Board.CurrentValue;
            if (request.PortIndex is int port)
            {
                if (port < 0 || port >= display.Ports.Count) return;
                view.Play(request, display.Ports[port].Position, display.Pot.Position);
                return;
            }
            view.Play(request, request.Position ?? display.Pot.Position);
        }

        void AddLanding(EffectRequest request)
        {
            var ports = board.Board.CurrentValue.Ports;
            var landing = new Landing { SeId = request.SeId, Reaction = request.Reaction };
            if (request.PortIndex is int index && index >= 0 && index < ports.Count) landing.Port = ports[index].Position;
            landings.Add(landing);
            // 営業の最後の Tick では、Finished の後に納品の事象が届く
            if (game.Status.CurrentValue == GameStatus.Finished) PlayLandingSe(landing);
        }

        void PlayLandingSe(Landing landing)
        {
            if (string.IsNullOrEmpty(landing.SeId)) return;
            audio.PlaySe(landing.SeId);
            landing.SeId = null;
        }

        public void Tick() => Advance(Time.deltaTime);

        // 盤面の演出と着地待ちを同じ時間だけ進める。停止中はどちらも進まず、再開で続きから動く
        public void Advance(float seconds)
        {
            if (disposed || game.Status.CurrentValue == GameStatus.Paused) return;
            view.Advance(seconds, board.Board.CurrentValue.Pot.Position);
            for (int i = 0; i < landings.Count;)
            {
                var landing = landings[i];
                landing.Elapsed += seconds;
                if (landing.Elapsed < DeliveryTiming.LandingSeconds)
                {
                    i++;
                    continue;
                }
                PlayLandingSe(landing);
                if (landing.Port is Vec2 port)
                    view.PlayStars(port, landing.Reaction, landing.Elapsed - DeliveryTiming.LandingSeconds);
                landings.RemoveAt(i);
            }
        }

        public void Dispose() => Stop();

        public void Stop()
        {
            if (disposed) return;
            disposed = true;
            subscriptions.Dispose();
            if (looping) audio.StopLoopSe(EffectSeIds.CookingLoop);
            landings.Clear();
            view.Clear();
        }
    }
}
