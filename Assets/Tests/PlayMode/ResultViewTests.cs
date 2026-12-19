using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Result;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class ResultViewTests
    {
        sealed class Handler : IResultHandler
        {
            public ResultDisplay Latest;
            public int Calls;
            public UniTaskCompletionSource<SceneTransitionResult> Pending;
            public SceneTransitionResult Transition = SceneTransitionResult.Success;
            public CancellationToken LastToken;

            public bool TryGetLatest(out ResultDisplay display)
            {
                display = Latest;
                return display != null;
            }

            public UniTask<SceneTransitionResult> ReturnToStartAsync(CancellationToken ct)
            {
                Calls++;
                LastToken = ct;
                return Pending != null ? Pending.Task : UniTask.FromResult(Transition);
            }
        }

        sealed class Texts : IUiTextReader
        {
            public string GetText(string key) => key switch
            {
                GameUiTextKeys.ResultTitle => "集計",
                GameUiTextKeys.SuccessCount => "成功した件数",
                GameUiTextKeys.FailureCount => "失敗した件数",
                GameUiTextKeys.AverageQuality => "品質の平均",
                GameUiTextKeys.HighScoreSaveFailed => "記録の保存に失敗",
                GameUiTextKeys.Score => "今回",
                CommonUiTextKeys.HighScore => "記録",
                GameUiTextKeys.ReturnToTitle => "戻る",
                _ => throw new AssertionException(key)
            };
        }

        ResultView view;
        GameObject cameraObject;
        GameObject listenerObject;

        [SetUp]
        public void SetUp()
        {
            if (Camera.main == null)
                cameraObject = new GameObject("Result Test Camera", typeof(Camera)) { tag = "MainCamera" };
            // Game シーン破棄後も、リスナー不在のログで View のログ検査を妨げない。
            if (!Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Any(listener => listener.isActiveAndEnabled))
                listenerObject = new GameObject("Result Test Listener", typeof(AudioListener));
        }

        IObjectResolver Mount(Handler handler)
        {
            var prefab = Resources.Load<ResultView>("ResultView");
            Assert.That(prefab, Is.Not.Null);
            view = Object.Instantiate(prefab);
            var builder = new ContainerBuilder();
            builder.RegisterInstance<IResultHandler>(handler);
            builder.RegisterInstance<IUiTextReader>(new Texts());
            builder.RegisterResultView(view);
            return builder.Build();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (view != null) Object.Destroy(view.gameObject);
            if (cameraObject != null) Object.Destroy(cameraObject);
            if (listenerObject != null) Object.Destroy(listenerObject);
            yield return null;
        }

        static ResultDisplay First() => new(new GameStatistics(166, 2, 1, 0.55f, 300),
            new HighScoreUpdate(200, 200, false, false));

        static ResultDisplay Second() => new(new GameStatistics(381, 5, 0, 0.92f, 480),
            new HighScoreUpdate(200, 381, true, false));

        string Value(string name) => view.GetComponentsInChildren<Text>().Single(t => t.name == name).text;

        void Check(string score, string best, string success, string failure, string quality, bool warning = false)
        {
            Assert.That(Value("Score"), Is.EqualTo(score));
            Assert.That(Value("HighScore"), Is.EqualTo(best));
            Assert.That(Value("Success"), Is.EqualTo(success));
            Assert.That(Value("Failure"), Is.EqualTo(failure));
            Assert.That(Value("AverageQuality"), Is.EqualTo(quality));
            Assert.That(view.GetComponentsInChildren<Text>().Any(t => t.name == "SaveWarning"), Is.EqualTo(warning));
        }

        [Test, Description("W23-01")]
        public void PrefabLeavesCatalogLabelsEmpty()
        {
            var labels = Resources.Load<ResultView>("ResultView").GetComponentsInChildren<Text>(true);
            foreach (var name in new[] { "Title", "ScoreLabel", "HighScoreLabel", "SuccessLabel",
                         "FailureLabel", "AverageQualityLabel", "SaveWarning", "BackLabel" })
                Assert.That(labels.Single(t => t.name == name).text, Is.Empty, name);
        }

        [Test, Description("W23-01")]
        public void RefreshReplacesAllFieldsAndClearsMissingResults()
        {
            var handler = new Handler { Latest = First() };
            using var scope = Mount(handler);
            var presenter = (ResultPresenter)scope.Resolve<IInitializable>();
            presenter.Initialize();
            Assert.That(Value("Title"), Is.EqualTo("集計"));
            Assert.That(Value("SuccessLabel"), Is.EqualTo("成功した件数"));
            Assert.That(Value("FailureLabel"), Is.EqualTo("失敗した件数"));
            Assert.That(Value("AverageQualityLabel"), Is.EqualTo("品質の平均"));
            Assert.That(Value("ScoreLabel"), Is.EqualTo("今回"));
            Assert.That(Value("HighScoreLabel"), Is.EqualTo("記録"));
            Assert.That(Value("BackLabel"), Is.EqualTo("戻る"));
            Check("166", "200", "2", "1", "55%");
            handler.Latest = Second();
            presenter.Refresh();
            Check("381", "381", "5", "0", "92%");
            handler.Latest = null;
            presenter.Refresh();
            Check("--", "--", "--", "--", "--%");
        }

        [Test, Description("W23-02")]
        public void EmptyAndFailedOrdersDifferAndSaveFailureKeepsCurrentStatistics()
        {
            var handler = new Handler
            {
                Latest = new ResultDisplay(new GameStatistics(0, 0, 0, null, 30), new HighScoreUpdate(12, 12, false, false))
            };
            using var scope = Mount(handler);
            var presenter = (ResultPresenter)scope.Resolve<IInitializable>();
            presenter.Initialize();
            Check("0", "12", "0", "0", "--%");
            handler.Latest = new ResultDisplay(new GameStatistics(0, 0, 1, 0f, 100), new HighScoreUpdate(12, 12, false, false));
            presenter.Refresh();
            Check("0", "12", "0", "1", "0%");
            handler.Latest = new ResultDisplay(First().Statistics, new HighScoreUpdate(12, 166, true, true));
            presenter.Refresh();
            Check("166", "166", "2", "1", "55%", true);
            Assert.That(Value("SaveWarning"), Is.EqualTo("記録の保存に失敗"));
            handler.Latest = Second();
            presenter.Refresh();
            Check("381", "381", "5", "0", "92%");
        }

        [UnityTest, Description("W23-03")]
        public IEnumerator RecreatedViewReturnsThroughItsOwnHandlerOnly()
        {
            var a = new Handler { Latest = First() };
            using (var scope = Mount(a))
            {
                yield return null;
                Check("166", "200", "2", "1", "55%");
                ClickBack();
                Assert.That(a.Calls, Is.EqualTo(1));
                Object.Destroy(view.gameObject);
                yield return null;
                Assert.That(a.LastToken.IsCancellationRequested, Is.True);
            }

            var b = new Handler { Latest = Second() };
            using (var scope = Mount(b))
            {
                yield return null;
                Check("381", "381", "5", "0", "92%");
                ClickBack();
                Assert.That(b.Calls, Is.EqualTo(1));
                Assert.That(a.Calls, Is.EqualTo(1));
            }
        }

        void ClickBack()
        {
            Canvas.ForceUpdateCanvases();
            var button = view.GetComponentInChildren<Button>();
            var rect = (RectTransform)button.transform;
            var canvas = view.GetComponent<Canvas>();
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
            Assert.That(canvas.worldCamera, Is.SameAs(Camera.main));
            var scaler = view.GetComponent<CanvasScaler>();
            Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(3840, 2160)));
            Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight));
            Assert.That(scaler.matchWidthOrHeight, Is.EqualTo(0.5f));
            var camera = canvas.worldCamera;
            var center = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            Assert.That(camera.pixelRect.Contains(center), Is.True);
            var pointer = new PointerEventData(EventSystem.current) { position = center };
            var hits = new List<RaycastResult>();
            view.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            Assert.That(hits.First().gameObject, Is.EqualTo(button.gameObject));
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.That(button.interactable, Is.False);
        }

        [UnityTest, Description("W23-03")]
        public IEnumerator LateFailureAfterViewDestructionDoesNotAccessTheDestroyedButton()
        {
            var handler = new Handler { Latest = First(), Pending = new UniTaskCompletionSource<SceneTransitionResult>() };
            using var scope = Mount(handler);
            yield return null;
            ClickBack();
            Object.Destroy(view.gameObject);
            yield return null;
            Assert.That(view == null, Is.True);
            Assert.That(handler.LastToken.IsCancellationRequested, Is.True);

            // Scene の破棄後に遷移結果が届いても、残っている Scope から旧ボタンを操作しない。
            Assert.That(handler.Pending.TrySetResult(SceneTransitionResult.Failed), Is.True);
            yield return null;
            LogAssert.NoUnexpectedReceived();
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [UnityTest, Description("W23-03")]
        public IEnumerator LateFailureCannotReactivateTheButtonOfADisposedScope()
        {
            var handler = new Handler { Latest = First(), Pending = new UniTaskCompletionSource<SceneTransitionResult>() };
            Button previous;
            using (var scope = Mount(handler))
            {
                yield return null;
                previous = view.GetComponentInChildren<Button>();
                ClickBack();
                previous.onClick.Invoke();
                Assert.That(handler.Calls, Is.EqualTo(1));
            }

            // Scope だけが先に終了し、View が残っている間に旧要求の失敗が届く。
            Assert.That(handler.Pending.TrySetResult(SceneTransitionResult.Failed), Is.True);
            yield return null;
            Assert.That(previous.interactable, Is.False);
            previous.onClick.Invoke();
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [Test, Description("W23-03")]
        public void FailedTransitionAllowsRetryButSuccessAndDisposalBlockRepeatRequests()
        {
            var handler = new Handler { Latest = First(), Transition = SceneTransitionResult.Failed };
            var scope = Mount(handler);
            var button = view.GetComponentInChildren<Button>();
            using (scope)
            {
                scope.Resolve<IInitializable>().Initialize();
                button.onClick.Invoke();
                Assert.That(button.interactable, Is.True);
                handler.Transition = SceneTransitionResult.Success;
                button.onClick.Invoke();
                button.onClick.Invoke();
                Assert.That(handler.Calls, Is.EqualTo(2));
            }
            button.interactable = true;
            button.onClick.Invoke();
            Assert.That(handler.Calls, Is.EqualTo(2));
        }
    }
}
