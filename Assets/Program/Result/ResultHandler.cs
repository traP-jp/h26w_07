using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Result
{
    public interface IResultHandler
    {
        bool TryGetLatest(out ResultDisplay display);
        UniTask<SceneTransitionResult> ReturnToStartAsync(CancellationToken ct);
    }

    public sealed class ResultDisplay
    {
        public GameStatistics Statistics { get; }
        public HighScoreUpdate HighScore { get; }
        public string AverageQualityText => Statistics.AverageQuality?.ToString("0%", CultureInfo.InvariantCulture) ?? "--%";

        public ResultDisplay(GameStatistics statistics, HighScoreUpdate highScore)
        {
            Statistics = statistics;
            HighScore = highScore;
        }
    }

    sealed class ResultHandler : IResultHandler
    {
        readonly IResultQuery results;
        readonly ISceneNavigator scenes;

        public ResultHandler(IResultQuery results, ISceneNavigator scenes)
        {
            this.results = results;
            this.scenes = scenes;
        }

        public bool TryGetLatest(out ResultDisplay display)
        {
            if (!results.TryGetLatest(out var snapshot))
            {
                display = null;
                return false;
            }

            display = new ResultDisplay(snapshot.Result.Statistics, snapshot.HighScore);
            return true;
        }

        public UniTask<SceneTransitionResult> ReturnToStartAsync(CancellationToken ct) => scenes.GoToStartAsync(ct);
    }
}
