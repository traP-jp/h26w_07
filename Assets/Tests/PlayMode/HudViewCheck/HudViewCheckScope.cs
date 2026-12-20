using System.Collections.Generic;
using Hackathon26Win07.Game.Core;
using R3;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    sealed class PauseMenuTexts : IUiTextReader
    {
        public string GetText(string key) => key switch
        {
            GameUiTextKeys.Pause => "ゲームを中断中",
            GameUiTextKeys.Resume => "再開",
            CommonUiTextKeys.Settings => "設定",
            GameUiTextKeys.ReturnToTitle => "タイトルへ戻る",
            GameUiTextKeys.TimeLeft => "残り時間",
            GameUiTextKeys.Score => "得点",
            GameUiTextKeys.SignalReady => "Ready?",
            GameUiTextKeys.SignalGo => "GO!",
            _ => throw new System.ArgumentException(key)
        };
    }

    // W16 の手動確認用の Scope（HudViewCheck.unity）。代役の IHudHandler と、本物の HUD・停止メニューの View・Presenter を組む。
    // 本番の Game Scope への配線は W33 #73。
    public sealed class HudViewCheckScope : LifetimeScope
    {
        [SerializeField] HudViewCheck check;

        public HudViewCheck Check => check;

        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance<IHudHandler>(check);
            builder.RegisterInstance<IAudioPlayer>(new RecordingSePlayer());
            // 絵と文言は本番の制作データから出す
            builder.RegisterContent();
            builder.RegisterPresentationServices();
            builder.RegisterHudView(Speech(check.Events));
        }

        internal static PotSpeechSource Speech(Observable<GameEvent> events)
        {
            return new PotSpeechSource(events, new Dictionary<string, IReadOnlyList<string>>
            {
                [GameLineKeys.PotDone] = new[] { "できた！" },
                [GameLineKeys.PotBurnWarning] = new[] { "焦げそう！" },
                [GameLineKeys.PotFailed] = new[] { "ああ〜っ！" }
            });
        }
    }
}
