using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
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
        readonly CompositeDisposable subscriptions = new();
        bool registered;
        bool exiting;

        public GameSessionLifetime(Guid sessionId, FixedTickDriver driver, IGameSessionRegistry sessions,
            ISceneNavigator navigator, EffectPresenter effects, ISettingsScreen settings)
        {
            this.sessionId = sessionId;
            this.driver = driver;
            this.sessions = sessions;
            this.navigator = navigator;
            this.effects = effects;
            this.settings = settings;
        }

        public void Initialize()
        {
            sessions.Begin(sessionId);
            registered = true;
            driver.ExitRequested += Exit;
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
            effects.Stop();
            End();
            ReturnToStartAsync().Forget();
        }

        async UniTask ReturnToStartAsync()
        {
            var result = await navigator.GoToStartAsync(CancellationToken.None);
            if (result == SceneTransitionResult.Success) return;
            exiting = false;
            Debug.LogWarning($"[Game] タイトル遷移は {result} です。再度退出できます。");
        }

        public void Dispose()
        {
            driver.ExitRequested -= Exit;
            driver.Stop();
            End();
        }
    }
}
