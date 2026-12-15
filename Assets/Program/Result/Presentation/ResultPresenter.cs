using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using VContainer.Unity;

namespace Hackathon26Win07.Result
{
    public sealed class ResultPresenter : IInitializable, IDisposable
    {
        readonly ResultView view;
        readonly IResultHandler handler;
        readonly IUiTextReader texts;
        CancellationTokenRegistration onDestroy;
        bool initialized;
        bool disposed;

        public ResultPresenter(ResultView view, IResultHandler handler, IUiTextReader texts)
        {
            this.view = view;
            this.handler = handler;
            this.texts = texts;
        }

        public void Initialize()
        {
            if (disposed || initialized) return;
            initialized = true;
            view.ShowLabels(
                title: texts.GetText(GameUiTextKeys.ResultTitle),
                current: texts.GetText(GameUiTextKeys.Score),
                best: texts.GetText(CommonUiTextKeys.HighScore),
                successes: texts.GetText(GameUiTextKeys.SuccessCount),
                failures: texts.GetText(GameUiTextKeys.FailureCount),
                quality: texts.GetText(GameUiTextKeys.AverageQuality),
                warning: texts.GetText(GameUiTextKeys.HighScoreSaveFailed),
                returnToTitle: texts.GetText(GameUiTextKeys.ReturnToTitle));
            Refresh();
            view.Back.onClick.AddListener(OnBack);
            onDestroy = view.destroyCancellationToken.Register(Dispose);
        }

        public void Refresh()
        {
            if (!disposed) view.Show(handler.TryGetLatest(out var display) ? display : null);
        }

        void OnBack()
        {
            if (disposed || !view.Back.interactable) return;
            view.Back.interactable = false;
            ReturnAsync().Forget();
        }

        async UniTask ReturnAsync()
        {
            var result = await handler.ReturnToStartAsync(view.destroyCancellationToken);
            if (!disposed && result != SceneTransitionResult.Success)
                view.Back.interactable = true;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onDestroy.Dispose();
            if (view != null) view.Back.onClick.RemoveListener(OnBack);
        }
    }
}
