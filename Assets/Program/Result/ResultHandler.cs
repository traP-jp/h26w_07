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

    // 結果画面の2人に共通の表情。
    public enum ResultFace
    {
        Calm,
        Happy,
        Sad
    }

    public sealed class ResultDisplay
    {
        public GameStatistics Statistics { get; }
        public HighScoreUpdate HighScore { get; }
        public ResultFace Face { get; }
        public string AverageQualityText => Statistics.AverageQuality?.ToString("0%", CultureInfo.InvariantCulture) ?? "--%";

        public ResultDisplay(GameStatistics statistics, HighScoreUpdate highScore, ResultFace face = ResultFace.Calm)
        {
            Statistics = statistics;
            HighScore = highScore;
            Face = face;
        }
    }

    sealed class ResultHandler : IResultHandler
    {
        readonly IResultQuery results;
        readonly ISceneNavigator scenes;
        readonly PresentationRules rules;

        public ResultHandler(IResultQuery results, ISceneNavigator scenes, PresentationCatalog catalog)
        {
            this.results = results;
            this.scenes = scenes;
            rules = catalog.Rules;
        }

        public bool TryGetLatest(out ResultDisplay display)
        {
            if (!results.TryGetLatest(out var snapshot))
            {
                display = null;
                return false;
            }

            var statistics = snapshot.Result.Statistics;
            display = new ResultDisplay(statistics, snapshot.HighScore, FaceOf(statistics.Score, rules));
            return true;
        }

        // 喜ぶを先に調べる。2つの境目が同じ値のときは、ふだんの表情にならない。
        static ResultFace FaceOf(int score, PresentationRules rules)
        {
            if (score >= rules.ResultHappyScore) return ResultFace.Happy;
            if (score < rules.ResultSadScore) return ResultFace.Sad;
            return ResultFace.Calm;
        }

        public UniTask<SceneTransitionResult> ReturnToStartAsync(CancellationToken ct) => scenes.GoToStartAsync(ct);
    }
}
