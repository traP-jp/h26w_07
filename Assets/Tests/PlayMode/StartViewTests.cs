using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Start;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class StartViewTests
    {
        GameObject cameraObject;
        StartView view;

        [SetUp]
        public void SetUp()
        {
            if (Camera.main == null)
                cameraObject = new GameObject("Start Test Camera", typeof(Camera)) { tag = "MainCamera" };
        }

        [TearDown]
        public void TearDown()
        {
            if (view != null) Object.Destroy(view.gameObject);
            if (cameraObject != null) Object.Destroy(cameraObject);
        }

        [UnityTest]
        public IEnumerator W20_01_SettingsReturnReplacesTheDisplayedScore()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            Assert.That(Score(), Is.EqualTo("850"));
            Click("Settings");
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
            handler.Score.Value = 0;
            yield return null;
            Assert.That(Score(), Is.EqualTo("0"));
            Assert.That(view.GetComponentsInChildren<Text>().Any(text => text.text == "850"), Is.False);
        }

        [UnityTest]
        public IEnumerator SettingsReturnWithTheSameScoreRestoresTheMenu()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            Click("Settings");
            Assert.That(view.GetComponentsInChildren<Button>(), Is.Empty);
            handler.Score.ForceNotify();
            yield return null;
            Assert.That(Score(), Is.EqualTo("850"));
            Click("Play");
            Assert.That(handler.StartCalls, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator PendingTransitionBlocksBothButtonsUntilFailure()
        {
            var transition = new UniTaskCompletionSource<SceneTransitionResult>();
            using var handler = new Handler(850) { Pending = transition };
            using var scope = Mount(handler);
            yield return null;
            Click("Play");
            Click("Play");
            Click("Settings");
            Assert.That(handler.StartCalls, Is.EqualTo(1));
            Assert.That(handler.OpenCalls, Is.Zero);

            handler.Pending = null;
            transition.TrySetResult(SceneTransitionResult.Failed);
            yield return null;
            Click("Play");
            Click("Settings");
            Assert.That(handler.StartCalls, Is.EqualTo(2));
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator W20_02_RecreatingThePrefabDisconnectsThePreviousHandler()
        {
            using var first = new Handler(850);
            using var oldScope = Mount(first);
            yield return null;
            Click("Play");
            Click("Settings");
            Assert.That(first.StartCalls, Is.EqualTo(1));
            Assert.That(first.OpenCalls, Is.EqualTo(1));
            Object.Destroy(view.gameObject);
            yield return null;

            // Scope が残っていても、破棄された画面への配信は終わる。
            first.Score.Value = 12;
            Assert.That(first.Deliveries, Is.EqualTo(1));
            using var second = new Handler(200);
            using var newScope = Mount(second);
            yield return null;
            Assert.That(Score(), Is.EqualTo("200"));
            Click("Play");
            Click("Settings");
            Assert.That(first.StartCalls, Is.EqualTo(1));
            Assert.That(first.OpenCalls, Is.EqualTo(1));
            Assert.That(second.StartCalls, Is.EqualTo(1));
            Assert.That(second.OpenCalls, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CameraCanvasUsesTheReferenceLayoutAndLabeledArtSlots()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            var canvas = view.GetComponent<Canvas>();
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
            Assert.That(canvas.worldCamera, Is.SameAs(Camera.main));
            var scaler = view.GetComponent<CanvasScaler>();
            Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(3840, 2160)));
            Assert.That(scaler.matchWidthOrHeight, Is.EqualTo(0.5f));
            var labels = view.GetComponentsInChildren<Text>().Select(text => text.text).ToList();
            Assert.That(labels, Does.Contain("title.logo"));
            Assert.That(labels, Does.Contain("character.pot.standing"));
            Assert.That(labels, Does.Contain("character.fire.standing"));
            Assert.That(labels.Count(label => label == "title.button"), Is.EqualTo(2));
            Assert.That(labels, Does.Contain("開始"));
            Assert.That(labels, Does.Contain("設定"));
        }

        IObjectResolver Mount(IStartHandler handler)
        {
            var prefab = Resources.Load<StartView>("StartView");
            Assert.That(prefab, Is.Not.Null);
            view = Object.Instantiate(prefab);
            var builder = new ContainerBuilder();
            builder.RegisterInstance(handler);
            builder.RegisterStartView(view);
            return builder.Build();
        }

        string Score() => view.GetComponentsInChildren<Text>().Single(text => text.name == "Score").text;

        void Click(string name)
        {
            var button = view.GetComponentsInChildren<Button>().Single(item => item.name == name);
            var rect = (RectTransform)button.transform;
            var camera = view.GetComponent<Canvas>().worldCamera;
            var center = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            Assert.That(camera.pixelRect.Contains(center), Is.True, name);
            var pointer = new PointerEventData(EventSystem.current) { position = center };
            var hits = new List<RaycastResult>();
            view.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            Assert.That(hits, Is.Not.Empty, name);
            Assert.That(hits[0].gameObject, Is.SameAs(button.gameObject));
            ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        sealed class Handler : IStartHandler, IDisposable
        {
            public readonly ReactiveProperty<int> Score;
            public Observable<int> HighScore => Score.Select(value =>
            {
                Deliveries++;
                return value;
            });
            public UniTaskCompletionSource<SceneTransitionResult> Pending;
            public int Deliveries;
            public int OpenCalls;
            public int StartCalls;

            public Handler(int score) => Score = new ReactiveProperty<int>(score);
            public void OpenSettings() => OpenCalls++;

            public UniTask<SceneTransitionResult> StartGameAsync(CancellationToken ct)
            {
                StartCalls++;
                if (Pending != null) return Pending.Task;
                // 失敗から戻った同じ画面で設定も押せる。
                return UniTask.FromResult(SceneTransitionResult.Failed);
            }

            public void Dispose() => Score.Dispose();
        }
    }
}
