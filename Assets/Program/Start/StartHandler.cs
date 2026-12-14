using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using R3;

namespace Hackathon26Win07.Start
{
    public interface IStartHandler
    {
        Observable<int> HighScore { get; }
        void OpenSettings();
        UniTask<SceneTransitionResult> StartGameAsync(CancellationToken ct);
    }

    // タイトルの各操作は共通契約だけで完結するため、Handler が UseCase を兼ねる。
    sealed class StartHandler : IStartHandler
    {
        readonly ISettingsScreen settings;
        readonly ISceneNavigator scenes;

        public Observable<int> HighScore { get; }

        public StartHandler(IHighScoreReader scores, ISettingsScreen settings, ISceneNavigator scenes)
        {
            this.settings = settings;
            this.scenes = scenes;
            // IsOpen の購読時に現在値が届く。タイトルの初期表示と設定を閉じるたびに記録を読み直す。
            HighScore = settings.IsOpen.Where(open => !open).Select(_ => scores.Get());
        }

        public void OpenSettings() => settings.Open();

        public UniTask<SceneTransitionResult> StartGameAsync(CancellationToken ct) => scenes.GoToGameAsync(ct);
    }
}
