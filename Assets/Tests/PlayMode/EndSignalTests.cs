#if UNITY_EDITOR
using System;
using System.Collections;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class EndSignalTests
    {
        sealed class Output : IGameOutput, IDisposable
        {
            public readonly ReactiveProperty<WorldState> State = new ReactiveProperty<WorldState>(EndSignalTests.World(GameStatus.Running));
            public readonly Subject<GameEvent> Source = new Subject<GameEvent>();
            public ReadOnlyReactiveProperty<WorldState> World => State;
            public ReadOnlyReactiveProperty<GameStatus> Status => throw new NotSupportedException();
            public Observable<GameEvent> Events => Source;

            public void Dispose()
            {
                State.Dispose();
                Source.Dispose();
            }
        }

        sealed class Texts : IUiTextReader
        {
            public int Reads;

            public string GetText(string key)
            {
                Reads++;
                return key switch
                {
                    GameUiTextKeys.SignalFinish => "Finish!",
                    GameUiTextKeys.SignalReady => "Ready?",
                    GameUiTextKeys.SignalGo => "GO!",
                    _ => throw new ArgumentException(key)
                };
            }
        }

        static WorldState World(GameStatus status, long ticks = 0) =>
            new WorldState(status, new GameStatistics(0, 0, 0, null, ticks), 0, default, default, default, default,
                Array.Empty<HazardState>());

        HudView _hud;
        EndSignalView _view;
        EndSignalPresenter _presenter;
        Texts _texts;
        Output _output;

        TMP_Text Label => _view.FinishText;
        bool Visible => Label.isActiveAndEnabled;
        CanvasGroup Group => _view.GetComponent<CanvasGroup>();
        float Scale => Label.rectTransform.localScale.x;

        [SetUp]
        public void SetUp()
        {
            _hud = HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            _view = _hud.GetComponentInChildren<EndSignalView>();
            _output = new Output();
            _texts = new Texts();
        }

        [TearDown]
        public void TearDown()
        {
            _presenter?.Dispose();
            _presenter = null;
            _output.Dispose();
            Object.Destroy(_hud.gameObject);
        }

        PresentationCatalog Begin(float seconds = 1.5f)
        {
            var source = HudPresenterTests.Catalog();
            var catalog = new PresentationCatalog(source.Stage,
                new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2, 0, 200, 1f,
                    endFinishSeconds: seconds), source.Slots, source.Names, source.UiTexts, source.Lines);
            _presenter?.Dispose();
            _presenter = new EndSignalPresenter(_output, _view, _texts, catalog);
            _presenter.Initialize();
            return catalog;
        }

        void Finish(long ticks = 1) => _output.State.Value = World(GameStatus.Finished, ticks);

        [Test]
        public void OnlyTheFirstFinishedStateReplacesGo()
        {
            var catalog = Begin();
            var start = _hud.GetComponentInChildren<StartSignalView>();
            using var presenter = new StartSignalPresenter(_output, start, _texts, catalog);
            presenter.Initialize();
            _output.Source.OnNext(new ShopOpened(0));
            Assert.That(start.GoText.isActiveAndEnabled, Is.True);
            Assert.That(Visible, Is.False);
            _output.State.Value = World(GameStatus.Paused);
            Assert.That(Visible, Is.False);
            Finish();
            Assert.That(start.GoText.isActiveAndEnabled || start.ReadyText.isActiveAndEnabled, Is.False);
            Assert.That(Visible, Is.True);
            Assert.That(Label.text, Is.EqualTo("Finish!"));
            _view.Advance(1.375f);
            Finish(2);
            Assert.That(Group.alpha, Is.EqualTo(0.5f).Within(0.001f));
            _view.Advance(0.125f);
            Assert.That(Visible, Is.False);
            Finish(3);
            Assert.That(Visible, Is.False);
        }

        [Test]
        public void ZeroSecondsSkipsTextAndDisplay()
        {
            _view.ShowFinish(1f);
            Begin(0f);
            Finish();
            Assert.That(_texts.Reads, Is.Zero);
            Assert.That(Visible, Is.False);
            _view.ShowFinish(1f);
            _view.ShowFinish(0f);
            Assert.That(Visible, Is.False);
        }

        [Test]
        public void FlashSettlesToGoldBeforeTheLastQuarterSecondFade()
        {
            Begin();
            Finish();
            Assert.That(Label.color, Is.EqualTo(Color.white));
            Assert.That(Label.enableVertexGradient, Is.True);
            Assert.That(Label.colorGradient.topLeft, Is.EqualTo(Color.white));
            Assert.That(Label.colorGradient.bottomLeft, Is.EqualTo(Color.white));
            Assert.That(Scale, Is.EqualTo(1.35f));
            Assert.That(Mathf.DeltaAngle(0f, Label.rectTransform.localEulerAngles.z), Is.EqualTo(-3f).Within(0.001f));
            Assert.That(Group.alpha, Is.EqualTo(1f));
            _view.Advance(0.05f);
            Assert.That(Label.colorGradient.topLeft.b, Is.EqualTo((1f + 148f / 255f) / 2f).Within(0.001f));
            _view.Advance(0.0335f);
            Assert.That(Scale, Is.EqualTo(1.0875f).Within(0.001f));
            _view.Advance(0.0175f); // 丸め誤差を避け、フラッシュの終了を 1 ms 過ぎたところで確認する
            var gradient = Label.colorGradient;
            Assert.That(ColorUtility.ToHtmlStringRGBA(gradient.topLeft), Is.EqualTo("FFE994FF"));
            Assert.That(ColorUtility.ToHtmlStringRGBA(gradient.bottomLeft), Is.EqualTo("FFD056FF"));
            Assert.That(gradient.topRight, Is.EqualTo(gradient.topLeft));
            Assert.That(gradient.bottomRight, Is.EqualTo(gradient.bottomLeft));
            _view.Advance(0.066f);
            Assert.That(Scale, Is.EqualTo(1f).Within(0.001f));
            int dirty = 0;
            Label.RegisterDirtyVerticesCallback(() => dirty++);
            _view.Advance(1.083f);
            Assert.That(Group.alpha, Is.EqualTo(1f).Within(0.001f));
            _view.Advance(0.125f);
            Assert.That(Group.alpha, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(Label.colorGradient, Is.EqualTo(gradient));
            Assert.That(dirty, Is.Zero, "白フラッシュの後に文字メッシュを再生成しない");
            _view.Advance(0.126f);
            Assert.That(Visible, Is.False);
        }

        [Test]
        public void ShortSignalFadesThroughoutAndDisableStopsIt()
        {
            _view.ShowFinish(0.2f);
            Assert.That(Group.alpha, Is.EqualTo(1f));
            _view.Advance(0.1f);
            _view.Advance(-1f);
            Assert.That(Group.alpha, Is.EqualTo(0.5f));
            _view.Advance(0.1f);
            Assert.That(Visible, Is.False);
            _view.ShowFinish(1f);
            Assert.That(Label.colorGradient.bottomLeft, Is.EqualTo(Color.white));
            Assert.That(Group.alpha, Is.EqualTo(1f));
            _view.enabled = false;
            _view.enabled = true;
            _view.Advance(0.1f);
            Assert.That(Visible, Is.False);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DisposeHidesAndUnsubscribes(bool alreadyFinished)
        {
            if (alreadyFinished) Finish();
            Begin();
            Assert.That(Visible, Is.EqualTo(alreadyFinished));
            _presenter.Dispose();
            Finish(2);
            Assert.That(Visible, Is.False);
        }

        [UnityTest]
        public IEnumerator TheFirstFrameIsHeldAndTheClockIgnoresTimeScale()
        {
            var previous = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                Begin(0.2f);
                Finish();
                _view.SendMessage("Update");
                Assert.That(Scale, Is.EqualTo(1.35f));
                Assert.That(Visible, Is.True);
                yield return new WaitForSecondsRealtime(0.4f);
                Assert.That(Visible, Is.False);
            }
            finally
            {
                Time.timeScale = previous;
            }
        }

        [UnityTest]
        public IEnumerator SharedMaterialAndAllVisibleVerticesStayOnScreen()
        {
            Begin();
            yield return null;
            Canvas.ForceUpdateCanvases();
            var start = _hud.GetComponentInChildren<StartSignalView>();
            Assert.That(start.transform.GetSiblingIndex(), Is.EqualTo(_hud.transform.childCount - 1));
            Assert.That(_view.transform.GetSiblingIndex(), Is.EqualTo(_hud.transform.childCount - 2));
            Assert.That(Group.blocksRaycasts || Group.interactable || Label.raycastTarget, Is.False);
            var material = start.GoText.fontSharedMaterial;
            Assert.That(material, Is.Not.Null);
            Finish();
            var screen = (RectTransform)_hud.transform;
            foreach (float delta in new[] { 0f, 0.167f })
            {
                _view.Advance(delta);
                Label.ForceMeshUpdate();
                Assert.That(Label.fontSharedMaterial, Is.SameAs(material));
                var info = Label.textInfo;
                Assert.That(info.lineCount, Is.EqualTo(1));
                Assert.That(info.characterCount, Is.EqualTo("Finish!".Length));
                for (int i = 0; i < info.characterCount; ++i)
                {
                    var glyph = info.characterInfo[i];
                    Assert.That(glyph.isVisible, Is.True);
                    Assert.That(glyph.fontAsset.name, Is.EqualTo("HudNumber SDF"));
                    var vertices = info.meshInfo[glyph.materialReferenceIndex].vertices;
                    for (int j = 0; j < 4; ++j)
                    {
                        var point = Label.rectTransform.TransformPoint(vertices[glyph.vertexIndex + j]);
                        Assert.That(screen.rect.Contains((Vector2)screen.InverseTransformPoint(point)), Is.True,
                            $"{glyph.character} の頂点 {j} が画面外");
                    }
                }
            }
        }
    }
}
#endif
