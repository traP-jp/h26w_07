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
        readonly IAudioPlayer audio;
        readonly CompositeDisposable subscriptions = new CompositeDisposable();
        CancellationTokenRegistration onDestroy;
        bool initialized;
        bool disposed;
        enum Screen { Title, Settings, HowToPlay, Starting }
        Screen screen;

        public StartPresenter(StartView view, IStartHandler handler, ISpriteResolver images, IUiTextReader texts, IAudioPlayer audio)
        {
            this.view = view;
            this.handler = handler;
            this.images = images;
            this.texts = texts;
            this.audio = audio;
        }

        public void Initialize()
        {
            if (disposed || initialized) return;
            initialized = true;
            view.ShowArtwork(images.GetSprite(CommonSlotIds.TitleLogo), images.GetSprite(CommonSlotIds.PotStanding),
                images.GetSprite(CommonSlotIds.FireStanding), images.GetSprite(CommonSlotIds.TitleButton));
            view.ShowLabels(texts.GetText(CommonUiTextKeys.HighScore), texts.GetText(CommonUiTextKeys.Start),
                texts.GetText(CommonUiTextKeys.Settings), texts.GetText(CommonUiTextKeys.HowToPlay));
            handler.HighScore.Subscribe(OnScore).AddTo(subscriptions);
            view.Play.onClick.AddListener(OnPlay);
            view.PracticeSelected += OnPractice;
            view.Settings.onClick.AddListener(OnSettings);
            view.HowToPlay.onClick.AddListener(OnHowToPlay);
            onDestroy = view.destroyCancellationToken.Register(Dispose);
        }

        void OnHowToPlay()
        {
            if (disposed || screen != Screen.Title) return;
            screen = Screen.HowToPlay;
            audio.PlaySe(AudioIds.UiConfirm);
            view.ShowHowToPlay(texts.GetText, ConfirmCloseHowToPlay, CloseHowToPlay);
        }

        // 「閉じる」と「×」。Cancel 入力は音を鳴らさず CloseHowToPlay に直接入る。
        void ConfirmCloseHowToPlay()
        {
            if (disposed || screen != Screen.HowToPlay) return;
            audio.PlaySe(AudioIds.UiConfirm);
            CloseHowToPlay();
        }

        void CloseHowToPlay()
        {
            if (disposed || screen != Screen.HowToPlay) return;
            screen = Screen.Title;
            view.HideHowToPlay();
        }

        void OnSettings()
        {
            if (disposed || screen != Screen.Title) return;
            // 設定はタイトルの上に重なる。閉じると、変更の有無にかかわらず最新の得点が届き、そこで操作を戻す。
            screen = Screen.Settings;
            audio.PlaySe(AudioIds.UiConfirm);
            view.SetCovered(true);
            handler.OpenSettings();
        }

        void OnPractice()
        {
            if (disposed || screen != Screen.Title || !view.Play.interactable) return;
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
            if (screen != Screen.Settings) return;
            screen = Screen.Title;
            view.SetCovered(false);
            // 閉じた設定のボタンに選択を残さない。次の上入力で「設定」に戻る。
            if (view.Play.IsInteractable()) view.Play.Select();
        }

        void OnPlay() => StartGameAsync().Forget();

        async UniTask StartGameAsync()
        {
            if (disposed || screen != Screen.Title) return;
            screen = Screen.Starting;
            audio.PlaySe(AudioIds.UiConfirm);
            view.SetInteractable(false);
            var result = await handler.StartGameAsync(view.destroyCancellationToken);
            if (!disposed && result != SceneTransitionResult.Success)
            {
                if (view.PracticeRoute != null) view.PracticeRoute.Pending = false;
                screen = Screen.Title;
                view.SetInteractable(true);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onDestroy.Dispose();
            subscriptions.Dispose();
            if (view == null || !initialized) return;
            view.PracticeSelected -= OnPractice;
            view.Play.onClick.RemoveListener(OnPlay);
            view.Settings.onClick.RemoveListener(OnSettings);
            view.HowToPlay.onClick.RemoveListener(OnHowToPlay);
            if (screen == Screen.HowToPlay) view.HideHowToPlay();
        }
    }
}
