using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hackathon26Win07.Contracts.Common
{
    public enum SceneTransitionResult
    {
        Success,
        Failed,
        Canceled
    }

    public interface ISceneNavigator
    {
        UniTask<SceneTransitionResult> GoToStartAsync(CancellationToken ct);
        UniTask<SceneTransitionResult> GoToGameAsync(CancellationToken ct);
        UniTask<SceneTransitionResult> GoToResultAsync(CancellationToken ct);
    }
}
