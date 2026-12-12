using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hackathon26Win07.CompositionRoot
{
    sealed class StubSceneNavigator : ISceneNavigator
    {
        bool loading;

        public UniTask<SceneTransitionResult> GoToStartAsync(CancellationToken ct) => LoadAsync("Start", ct);
        public UniTask<SceneTransitionResult> GoToGameAsync(CancellationToken ct) => LoadAsync("Game", ct);
        public UniTask<SceneTransitionResult> GoToResultAsync(CancellationToken ct) => LoadAsync("Result", ct);

        async UniTask<SceneTransitionResult> LoadAsync(string sceneName, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return SceneTransitionResult.Canceled;
            if (loading || !Application.isPlaying || !Application.CanStreamedLevelBeLoaded(sceneName))
                return SceneTransitionResult.Failed;

            loading = true;
            try
            {
                // Single ロードが始まると呼び出し元の Scene は破棄される。完了までは Root が見届ける。
                var operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
                if (operation == null) return SceneTransitionResult.Failed;
                await operation.ToUniTask();
                return SceneManager.GetActiveScene().name == sceneName
                    ? SceneTransitionResult.Success
                    : SceneTransitionResult.Failed;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[B10] {sceneName} のロードに失敗しました。{ex.Message}");
                return SceneTransitionResult.Failed;
            }
            finally
            {
                loading = false;
            }
        }
    }
}
