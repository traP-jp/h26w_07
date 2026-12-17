using System;
using Hackathon26Win07.Game.Core;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeI
{
    // View の生の値を正規化して Handler へ渡す。Game Scope の開始で受付を始め、破棄で止める。
    public sealed class GameInputPresenter : IStartable, IDisposable
    {
        // 感度1のとき、ホイール1目盛りで変える設定火力。仮の値で、H01 #81 の実測で見直す。
        public const float PowerPerWheelNotch = 0.05f;

        readonly GameInputView view;
        readonly IGameInputHandler handler;
        readonly CompositeDisposable subscriptions = new CompositeDisposable();

        public GameInputPresenter(GameInputView view, IGameInputHandler handler)
        {
            this.view = view;
            this.handler = handler;
        }

        public void Start()
        {
            // スコープ初期化直後、Start より先に途中退出する場合がある。
            if (view.IsDisposed) return;
            view.PotMoved.Subscribe(move => handler.OnPotMove(ToDirection(move))).AddTo(subscriptions);
            view.FireMoved.Subscribe(move => handler.OnFireMove(ToDirection(move))).AddTo(subscriptions);
            view.Interacted.Subscribe(_ => handler.OnInteract()).AddTo(subscriptions);
            view.KnobChanged.Subscribe(OnKnob).AddTo(subscriptions);
            view.WheelTurned.Subscribe(OnWheel).AddTo(subscriptions);
            view.PauseToggled.Subscribe(_ => handler.OnTogglePause()).AddTo(subscriptions);
            view.Enable();
        }

        public void Dispose()
        {
            view.Disable();
            subscriptions.Dispose();
        }

        void OnKnob(float? position)
        {
            if (!position.HasValue)
            {
                handler.OnKnobPosition(null);
                return;
            }

            if (float.IsNaN(position.Value)) return;
            handler.OnKnobPosition(Mathf.Clamp01(position.Value));
        }

        void OnWheel(float notches)
        {
            if (float.IsNaN(notches) || float.IsInfinity(notches)) return;
            handler.OnWheel(notches * PowerPerWheelNotch);
        }

        static Vector2F ToDirection(Vector2 move) => new Vector2F(move.x, move.y);
    }
}
