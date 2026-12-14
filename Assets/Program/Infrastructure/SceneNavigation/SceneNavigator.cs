using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hackathon26Win07.Infrastructure
{
    public interface ISceneLoader
    {
        UniTask<bool> LoadAsync(string sceneName);
    }

    internal sealed class UnitySceneLoader : ISceneLoader
    {
        public async UniTask<bool> LoadAsync(string sceneName)
        {
            if (!Application.isPlaying || !Application.CanStreamedLevelBeLoaded(sceneName))
                return false;

            var operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null) return false;
            await operation.ToUniTask();
            var active = SceneManager.GetActiveScene();
            return active.isLoaded && active.name == sceneName;
        }
    }

    public sealed class SceneNavigator : ISceneNavigator
    {
        readonly ISceneLoader loader;
        bool loading;

        public SceneNavigator(ISceneLoader loader) => this.loader = loader;

        public UniTask<SceneTransitionResult> GoToStartAsync(CancellationToken ct) => LoadAsync("Start", ct);
        public UniTask<SceneTransitionResult> GoToGameAsync(CancellationToken ct) => LoadAsync("Game", ct);
        public UniTask<SceneTransitionResult> GoToResultAsync(CancellationToken ct) => LoadAsync("Result", ct);

        async UniTask<SceneTransitionResult> LoadAsync(string sceneName, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return SceneTransitionResult.Canceled;
            if (loading) return SceneTransitionResult.Failed;

            loading = true;
            try
            {
                // Single ロードが始まると呼び出し元の Scene は破棄される。完了までは Root が見届ける。
                return await loader.LoadAsync(sceneName)
                    ? SceneTransitionResult.Success
                    : SceneTransitionResult.Failed;
            }
            catch (OperationCanceledException)
            {
                return SceneTransitionResult.Canceled;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"{sceneName} のロードに失敗しました。{ex.Message}");
                return SceneTransitionResult.Failed;
            }
            finally
            {
                loading = false;
            }
        }
    }
}
