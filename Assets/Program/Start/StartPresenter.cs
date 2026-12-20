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
        readonly ISpriteResolver images;
        readonly IUiTextReader texts;
        IDisposable scores;
        CancellationTokenRegistration onDestroy;
        bool disposed;
        bool settingsOpen;

        public StartPresenter(StartView view, IStartHandler handler, ISpriteResolver images, IUiTextReader texts)
        {
            this.view = view;
            this.handler = handler;
            this.images = images;
            this.texts = texts;
        }

        public void Initialize()
        {
            if (disposed || scores != null) return;
            view.ShowArtwork(images.GetSprite(CommonSlotIds.TitleLogo), images.GetSprite(CommonSlotIds.PotStanding),
                images.GetSprite(CommonSlotIds.FireStanding), images.GetSprite(CommonSlotIds.TitleButton));
            view.ShowLabels(texts.GetText(CommonUiTextKeys.HighScore), texts.GetText(CommonUiTextKeys.Start),
                texts.GetText(CommonUiTextKeys.Settings));
            scores = handler.HighScore.Subscribe(OnScore);
            view.Play.onClick.AddListener(OnPlay);
            view.PracticeSelected += OnPractice;
            view.Settings.onClick.AddListener(OnSettings);
            onDestroy = view.destroyCancellationToken.Register(Dispose);
        }

        void OnSettings()
        {
            // 設定はタイトルの上に重なる。閉じると、変更の有無にかかわらず最新の得点が届き、そこで操作を戻す。
            settingsOpen = true;
            view.SetCoveredBySettings(true);
            handler.OpenSettings();
        }

        void OnPractice()
        {
            if (!view.Play.interactable) return;
            try { view.PracticeRoute.Validate(); }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[Practice] " + e.Message);
                view.ShowPracticeError();
                return;
            }
            view.RestorePracticeLabel();
            view.PracticeRoute.Pending = true;
            OnPlay();
        }

        void OnScore(int value)
        {
            view.ShowScore(value);
            // 最初の表示や開始後の遷移中に届いた得点では、操作に触れない。
            if (!settingsOpen) return;
            settingsOpen = false;
            view.SetCoveredBySettings(false);
        }

        void OnPlay() => StartGameAsync().Forget();

        async UniTask StartGameAsync()
        {
            view.SetInteractable(false);
            var result = await handler.StartGameAsync(view.destroyCancellationToken);
            if (!disposed && result != SceneTransitionResult.Success)
            {
                if (view.PracticeRoute != null) view.PracticeRoute.Pending = false;
                view.SetInteractable(true);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onDestroy.Dispose();
            scores?.Dispose();
            if (view == null) return;
            view.PracticeSelected -= OnPractice;
            view.Play.onClick.RemoveListener(OnPlay);
            view.Settings.onClick.RemoveListener(OnSettings);
        }
    }
}
