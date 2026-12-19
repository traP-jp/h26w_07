using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.TypeI;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Hackathon26Win07.CompositionRoot
{
    // 営業 ID と Root の登録を対にする。通常終了時の結果提出は GameOutput が行う。
    sealed class GameSessionLifetime : IInitializable, IDisposable
    {
        readonly Guid sessionId;
        readonly FixedTickDriver driver;
        readonly IGameSessionRegistry sessions;
        readonly ISceneNavigator navigator;
        readonly EffectPresenter effects;
        readonly ISettingsScreen settings;
        readonly GameInputView input;
        readonly IResultTransitionRetry results;
        readonly PauseMenuPresenter menu;
        readonly CompositeDisposable subscriptions = new();
        bool registered;
        bool exiting;

        public GameSessionLifetime(Guid sessionId, FixedTickDriver driver, IGameSessionRegistry sessions,
            ISceneNavigator navigator, EffectPresenter effects, ISettingsScreen settings,
            GameInputView input, IResultTransitionRetry results, PauseMenuPresenter menu)
        {
            this.sessionId = sessionId;
            this.driver = driver;
            this.sessions = sessions;
            this.navigator = navigator;
            this.effects = effects;
            this.settings = settings;
            this.input = input;
            this.results = results;
            this.menu = menu;
        }

        public void Initialize()
        {
            sessions.Begin(sessionId);
            registered = true;
            driver.ExitRequested += Exit;
            // 終了後は通常入力を消費しない。失敗・キャンセル時だけ、同じ営業の結果を再提出せず遷移を再試行する。
            input.Interacted.Subscribe(_ => results.TryRetryTransition(sessionId)).AddTo(subscriptions);
            settings.IsOpen.Subscribe(driver.SetResumeBlocked).AddTo(subscriptions);
        }

        void End()
        {
            if (!registered) return;
            registered = false;
            subscriptions.Dispose();
            sessions.End(sessionId);
        }

        void Exit()
        {
            if (exiting) return;
            exiting = true;
            menu.ShowExit(canRetry: false);
            // 途中退出の再試行はメニューから行う。入力開始前の退出も含め、この営業の入力を終了する。
            input.Dispose();
            effects.Stop();
            End();
            ReturnToStartAsync().Forget();
        }

        async UniTask ReturnToStartAsync()
        {
            var result = driver.StartAfterPractice
                ? await navigator.GoToGameAsync(CancellationToken.None)
                : await navigator.GoToStartAsync(CancellationToken.None);
            if (result == SceneTransitionResult.Success || !exiting) return;
            exiting = false;
            menu.ShowExit(canRetry: true);
            Debug.LogWarning($"[Game] タイトル遷移は {result} です。再度退出できます。");
        }

        public void Dispose()
        {
            // 遷移結果が破棄後に届いても、以前の画面を操作しない。
            exiting = false;
            driver.ExitRequested -= Exit;
            driver.Stop();
            End();
        }
    }
}
