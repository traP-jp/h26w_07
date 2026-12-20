using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using UnityEngine;
using VContainer.Unity;

namespace Hackathon26Win07.Result
{
    public sealed class ResultPresenter : IInitializable, IDisposable
    {
        readonly ResultView view;
        readonly IResultHandler handler;
        readonly IUiTextReader texts;
        readonly ISpriteResolver images;
        readonly IAudioPlayer audio;
        CancellationTokenRegistration onDestroy;
        bool initialized;
        bool disposed;

        public ResultPresenter(ResultView view, IResultHandler handler, IUiTextReader texts, ISpriteResolver images, IAudioPlayer audio)
        {
            this.view = view;
            this.handler = handler;
            this.texts = texts;
            this.images = images;
            this.audio = audio;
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
                returnToTitle: texts.GetText(GameUiTextKeys.ReturnToTitle),
                newRecord: texts.GetText(GameUiTextKeys.NewRecord));
            // 背景の絵は結果の値で変わらないので、ここで1回だけ読む。画像は Root が持つ共有のもので、ここでは破棄しない。
            var backdrop = images.GetSprite(CommonSlotIds.ResultBackdrop);
            view.ShowBackdrop(IsArt(backdrop, CommonSlotIds.ResultBackdrop) ? backdrop : null);
            Refresh();
            view.Back.onClick.AddListener(OnBack);
            onDestroy = view.destroyCancellationToken.Register(Dispose);
        }

        public void Refresh()
        {
            if (disposed) return;
            var display = handler.TryGetLatest(out var latest) ? latest : null;
            view.Show(display);
            // 結果が無いときはふだんの表情にする。画像は Root が持つ共有のもので、ここでは破棄しない。
            var slots = StandingSlots(display?.Face ?? ResultFace.Calm);
            view.ShowStandings(images.GetSprite(slots.Pot), images.GetSprite(slots.Fire));
        }

        // 絵が無いとき、ISpriteResolver はスロット ID を名前にしたダミーを返す（DummySprite）。
        // Resources から読んだ本物の絵はファイル名を名前に持つので、名前がスロット ID と同じなら絵ではない。
        internal static bool IsArt(Sprite sprite, string slotId) =>
            sprite != null && !string.Equals(sprite.name, slotId, StringComparison.OrdinalIgnoreCase);

        static (string Pot, string Fire) StandingSlots(ResultFace face)
        {
            switch (face)
            {
                case ResultFace.Happy: return (CommonSlotIds.PotStandingHappy, CommonSlotIds.FireStandingHappy);
                case ResultFace.Sad: return (CommonSlotIds.PotStandingSad, CommonSlotIds.FireStandingSad);
                default: return (CommonSlotIds.PotStanding, CommonSlotIds.FireStanding);
            }
        }

        void OnBack()
        {
            if (disposed || !view.Back.interactable) return;
            audio.PlaySe(AudioIds.UiConfirm);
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
