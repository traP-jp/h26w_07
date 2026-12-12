using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using R3;
using VContainer.Unity;

namespace Hackathon26Win07.Start
{
    sealed class StartPresenter : IInitializable, IDisposable
    {
        readonly StartView view;
        readonly IStartHandler handler;
        IDisposable scores;
        CancellationTokenRegistration onDestroy;
        bool disposed;

        public StartPresenter(StartView view, IStartHandler handler)
        {
            this.view = view;
            this.handler = handler;
        }

        public void Initialize()
        {
            scores = handler.HighScore.Subscribe(view.ShowScore);
            view.Play.onClick.AddListener(OnPlay);
            view.Settings.onClick.AddListener(OnSettings);
            onDestroy = view.destroyCancellationToken.Register(Dispose);
        }

        void OnSettings()
        {
            // 設定を閉じると、変更の有無にかかわらず最新の得点が届く。
            view.HideMenu();
            handler.OpenSettings();
        }

        void OnPlay() => StartGameAsync().Forget();

        async UniTask StartGameAsync()
        {
            view.SetInteractable(false);
            var result = await handler.StartGameAsync(view.destroyCancellationToken);
            if (!disposed && result != SceneTransitionResult.Success)
                view.SetInteractable(true);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onDestroy.Dispose();
            scores?.Dispose();
            if (view == null) return;
            view.Play.onClick.RemoveListener(OnPlay);
            view.Settings.onClick.RemoveListener(OnSettings);
        }
    }
}
