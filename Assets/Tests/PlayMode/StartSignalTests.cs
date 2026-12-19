#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W56：開始の合図「Ready?」「GO!」の表示（仕様書 12.3）。View は実 Prefab、営業は IGameOutput の代役で動かす。
    [Category("W56")]
    public sealed class StartSignalTests
    {
        const float Tolerance = 1e-3f;
        static readonly Color Gold = new Color32(0xFF, 0xD0, 0x56, 0xFF);

        sealed class StubOutput : IGameOutput, IDisposable
        {
            public readonly ReactiveProperty<WorldState> WorldValue;
            public readonly Subject<GameEvent> EventSource = new Subject<GameEvent>();

            public StubOutput(WorldState initial) => WorldValue = new ReactiveProperty<WorldState>(initial);

            public ReadOnlyReactiveProperty<WorldState> World => WorldValue;
            public ReadOnlyReactiveProperty<GameStatus> Status => throw new NotSupportedException();
            public Observable<GameEvent> Events => EventSource;

            public void Dispose()
            {
                WorldValue.Dispose();
                EventSource.Dispose();
            }
        }

        sealed class Texts : IUiTextReader
        {
            public string GetText(string key) => key switch
            {
                GameUiTextKeys.SignalReady => "Ready?",
                GameUiTextKeys.SignalGo => "GO!",
                _ => throw new ArgumentException(key)
            };
        }

        HudView _hud;
        StartSignalView _view;
        StubOutput _output;
        StartSignalPresenter _presenter;

        [SetUp]
        public void SetUp()
        {
            _hud = HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            _view = _hud.GetComponentInChildren<StartSignalView>(true);
            Assert.That(_view != null, Is.True, "Hud.prefab に開始の合図が無い");
        }

        [TearDown]
        public void TearDown()
        {
            _presenter?.Dispose();
            _presenter = null;
            _output?.Dispose();
            _output = null;
            Object.Destroy(_hud.gameObject);
        }

        static WorldState World(long opening, GameStatus status = GameStatus.Running, long played = 0) =>
            new WorldState(status, new GameStatistics(0, 0, 0, null, played), 600, default, default, default, default,
                Array.Empty<HazardState>(), openingTicks: opening);

        StartSignalPresenter CreatePresenter(float ready, float go = 0.8f)
        {
            var source = HudPresenterTests.Catalog();
            var catalog = new PresentationCatalog(source.Stage,
                new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2, 0, 200, 1f,
                    startReadySeconds: ready, startGoSeconds: go),
                source.Slots, source.Names, source.UiTexts, source.Lines);
            return new StartSignalPresenter(_output, _view, new Texts(), catalog);
        }

        void Begin(WorldState initial, float ready = 1.5f)
        {
            _output = new StubOutput(initial);
            _presenter = CreatePresenter(ready);
            _presenter.Initialize();
        }

        void Publish(long opening, GameStatus status = GameStatus.Running) => _output.WorldValue.Value = World(opening, status);

        // Type II と同じ順（公開状態 → 事象）で、開店した Tick を配信する
        void Open()
        {
            Publish(0);
            _output.EventSource.OnNext(new ShopOpened(0));
        }

        bool ReadyShown => _view.ReadyText.gameObject.activeInHierarchy;
        bool GoShown => _view.GoText.gameObject.activeInHierarchy;
        float Alpha => _view.GetComponent<CanvasGroup>().alpha;

        static float Scale(TMP_Text text) => text.rectTransform.localScale.x;

        static float Angle(TMP_Text text) => Mathf.DeltaAngle(0f, text.rectTransform.localEulerAngles.z);

        static void AssertColor(Color actual, Color expected)
        {
            for (int i = 0; i < 4; i++) Assert.That(actual[i], Is.EqualTo(expected[i]).Within(Tolerance), $"{actual}");
        }

        [Test, Description("W56-10")]
        public void ReadyShowsForTheLastSecondsAndGoReplacesItOnShopOpened()
        {
            Begin(World(150));
            Assert.That((ReadyShown, GoShown), Is.EqualTo((false, false)));
            Publish(91);
            Assert.That((ReadyShown, GoShown), Is.EqualTo((false, false)), "残り 91 Tick");
            Publish(90);
            Assert.That((ReadyShown, GoShown), Is.EqualTo((true, false)), "残り 90 Tick");
            Assert.That(_view.ReadyText.text, Is.EqualTo("Ready?"));
            _view.Advance(10f);
            Publish(1);
            Assert.That((ReadyShown, GoShown), Is.EqualTo((true, false)), "表示の時間が過ぎても、開店は自分で決めない");

            Publish(0);
            Assert.That((ReadyShown, GoShown), Is.EqualTo((false, false)), "状態だけでは GO! を出さない");
            _output.EventSource.OnNext(new OrderArrived(0, "rice", 0));
            Assert.That(GoShown, Is.False);
            _output.EventSource.OnNext(new ShopOpened(0));
            Assert.That((ReadyShown, GoShown), Is.EqualTo((false, true)));
            Assert.That(_view.GoText.text, Is.EqualTo("GO!"));

            _output.WorldValue.Value = World(0, played: 1);
            Assert.That(GoShown, Is.True, "営業が進んでも途中で消さない");
            _view.Advance(0.8f);
            Assert.That(GoShown, Is.False);
        }

        [Test, Description("W56-10")]
        public void ZeroReadySecondsShowsOnlyGo()
        {
            Begin(World(3), ready: 0f);
            foreach (long left in new[] { 2L, 1L })
            {
                Publish(left);
                Assert.That(ReadyShown, Is.False, $"残り {left} Tick");
            }
            Open();
            Assert.That((ReadyShown, GoShown), Is.EqualTo((false, true)));
        }

        [Test, Description("W56-11")]
        public void GoStampsFlashesOnceAndFadesInTheLastQuarterSecond()
        {
            _view.ShowGo(0.8f);
            Assert.That(Scale(_view.GoText), Is.EqualTo(1.35f).Within(Tolerance));
            Assert.That(Angle(_view.GoText), Is.EqualTo(-4f).Within(Tolerance));
            Assert.That(Alpha, Is.EqualTo(1f));
            AssertColor(_view.GoText.color, Color.white);

            // 0.01 秒ずつ進め、どの時点も決まった姿勢になることを見る
            const float step = 0.01f;
            float previousScale = 1.35f, previousBlue = 1f, previousAlpha = 1f;
            for (int i = 1; i < 80; i++)
            {
                _view.Advance(step);
                string at = $"{i * step:0.00} 秒";
                Assert.That(GoShown, Is.True, at);
                Assert.That(Scale(_view.GoText), Is.LessThanOrEqualTo(previousScale), at);
                Assert.That(_view.GoText.color.b, Is.LessThanOrEqualTo(previousBlue), at + "。光るのは1回だけ");
                Assert.That(Alpha, Is.LessThanOrEqualTo(previousAlpha), at);
                Assert.That(Angle(_view.GoText), Is.EqualTo(-4f).Within(Tolerance), at);
                if (i >= 17) Assert.That(Scale(_view.GoText), Is.EqualTo(1f).Within(Tolerance), at);
                if (i >= 11) AssertColor(_view.GoText.color, Gold);
                if (i <= 54) Assert.That(Alpha, Is.EqualTo(1f), at);
                if (i >= 56) Assert.That(Alpha, Is.LessThan(1f), at);
                previousScale = Scale(_view.GoText);
                previousBlue = _view.GoText.color.b;
                previousAlpha = Alpha;
            }
            Assert.That(Alpha, Is.EqualTo(0.04f).Within(0.01f));
            _view.Advance(2 * step);
            Assert.That(GoShown, Is.False);

            // 前の回の薄さや色が残らない
            _view.ShowGo(0.8f);
            Assert.That(Alpha, Is.EqualTo(1f));
            AssertColor(_view.GoText.color, Color.white);
        }

        [Test, Description("W56-11")]
        public void ReadyGrowsWithoutTiltAndSwellsOnce()
        {
            _view.ShowReady(1.5f);
            Assert.That(Scale(_view.ReadyText), Is.EqualTo(0.8f).Within(Tolerance));
            AssertColor(_view.ReadyText.color, Gold);
            var scales = new List<float>();
            for (int i = 1; i <= 150; i++)
            {
                _view.Advance(0.01f);
                scales.Add(Scale(_view.ReadyText));
                Assert.That(Angle(_view.ReadyText), Is.Zero);
                Assert.That(Alpha, Is.EqualTo(1f));
            }
            float At(int hundredths) => scales[hundredths - 1];
            Assert.That(At(10), Is.EqualTo(0.95f).Within(Tolerance), "OutQuad の中間");
            Assert.That(At(21), Is.EqualTo(1f).Within(Tolerance));
            Assert.That(At(54), Is.EqualTo(1f).Within(Tolerance));
            Assert.That(At(75), Is.EqualTo(1.04f).Within(Tolerance));
            Assert.That(At(96), Is.EqualTo(1f).Within(Tolerance));
            int peaks = Enumerable.Range(1, scales.Count - 2)
                .Count(i => scales[i] > 1.001f && scales[i] > scales[i - 1] && scales[i] >= scales[i + 1]);
            Assert.That(peaks, Is.EqualTo(1), "途中のふくらみは1回だけ");

            // 短く出すときは、ふくらませない
            _view.ShowReady(1.2f);
            for (int i = 0; i < 120; i++)
            {
                _view.Advance(0.01f);
                Assert.That(Scale(_view.ReadyText), Is.LessThanOrEqualTo(1f + Tolerance));
            }
        }

        [UnityTest, Description("W56-11")]
        public IEnumerator FirstFrameIsDrawnBeforeTheMotionStarts()
        {
            yield return null;
            _view.ShowGo(5f);
            _view.SendMessage("Update");
            Assert.That(Scale(_view.GoText), Is.EqualTo(1.35f), "出たコマを飛ばさない");
            yield return null;
            yield return null;
            Assert.That(Scale(_view.GoText), Is.LessThan(1.35f), "次のコマからは自分で動く");
        }

        // 2つ目は、開店前のすべてで Ready? を出す設定。再開しても範囲の中のままになる
        [UnityTest, Description("W56-12")]
        public IEnumerator PauseFreezesTheSignalAndResumeDuringOpeningShowsReadyAgain([Values(150L, 90L)] long opening)
        {
            Begin(World(opening));
            Publish(90);
            Publish(60);
            _view.Advance(0.1f);
            Publish(60, GameStatus.Paused);
            float paused = Scale(_view.ReadyText);
            Assert.That(paused, Is.EqualTo(0.95f).Within(Tolerance));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(ReadyShown, Is.True);
            Assert.That(Scale(_view.ReadyText), Is.EqualTo(paused), "停止中は動かない");

            Publish(opening);
            Assert.That(ReadyShown, Is.EqualTo(opening == 90));
            Publish(90);
            Assert.That(ReadyShown, Is.True);
            Assert.That(Scale(_view.ReadyText), Is.EqualTo(0.8f).Within(Tolerance), "出たコマからやり直す");
            Publish(89);
            _view.Advance(0.1f);
            Publish(88);
            Assert.That(Scale(_view.ReadyText), Is.EqualTo(0.95f).Within(Tolerance), "Tick ごとに出し直さない");
        }

        [UnityTest, Description("W56-12")]
        public IEnumerator PauseDuringGoContinuesFromTheSamePose()
        {
            Begin(World(1));
            Open();
            _view.Advance(0.6f);
            float alpha = Alpha;
            Assert.That(alpha, Is.EqualTo(0.8f).Within(Tolerance));
            Publish(0, GameStatus.Paused);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(GoShown, Is.True);
            Assert.That(Alpha, Is.EqualTo(alpha), "停止中は動かない");

            Publish(0);
            Assert.That(Alpha, Is.EqualTo(alpha), "再開で出し直さない");
            _view.Advance(0.1f);
            Assert.That(Alpha, Is.EqualTo(0.4f).Within(Tolerance));
            _view.Advance(0.11f);
            Assert.That(GoShown, Is.False);
        }

        [Test, Description("W56-13")]
        public void DisposeAndResubscribeLeaveNoSignal()
        {
            Begin(World(90));
            Assert.That(ReadyShown, Is.True);
            _presenter.Dispose();
            Assert.That((ReadyShown, GoShown), Is.EqualTo((false, false)));
            Publish(50);
            Open();
            Assert.That((ReadyShown, GoShown), Is.EqualTo((false, false)), "破棄した後は反応しない");

            // 開店済みの営業に後からつないでも、GO! は出ない
            _presenter = CreatePresenter(1.5f);
            _presenter.Initialize();
            Assert.That((ReadyShown, GoShown), Is.EqualTo((false, false)));

            _output.EventSource.OnNext(new ShopOpened(0));
            Assert.That(GoShown, Is.True);
            Publish(0, GameStatus.Finished);
            Assert.That(GoShown, Is.False, "営業が終われば消す");

            _output.EventSource.OnNext(new ShopOpened(0));
            _presenter.Dispose();
            Assert.That(GoShown, Is.False);
        }

        [UnityTest, Description("W56-14")]
        public IEnumerator SignalStaysInTheCenterWithoutACurtain()
        {
            _view.SetLabels("Ready?", "GO!");
            yield return null;
            Canvas.ForceUpdateCanvases();
            var screen = (RectTransform)_hud.transform;
            var corners = new Vector3[4];
            ((RectTransform)_view.transform).GetWorldCorners(corners);
            Vector2 Position(Vector3 corner) =>
                Rect.PointToNormalized(screen.rect, screen.InverseTransformPoint(corner));
            Assert.That(Vector2.Distance(Position(corners[0]), new Vector2(0.3f, 0.4f)), Is.LessThan(Tolerance));
            Assert.That(Vector2.Distance(Position(corners[2]), new Vector2(0.7f, 0.6f)), Is.LessThan(Tolerance));

            // 盤面を覆う物が無く、ボタンの操作も奪わない
            Assert.That(_view.GetComponentsInChildren<Graphic>(true),
                Is.EquivalentTo(new Graphic[] { _view.ReadyText, _view.GoText }));
            Assert.That(_view.GetComponentsInChildren<Graphic>(true).Any(graphic => graphic.raycastTarget), Is.False);
            Assert.That(_view.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            Assert.That(_view.transform.GetSiblingIndex(), Is.EqualTo(_hud.transform.childCount - 1), "HUD の一番上に描く");

            float width = ((RectTransform)_view.transform).rect.width;
            void AssertFits(TMP_Text text)
            {
                text.ForceMeshUpdate();
                Assert.That(text.textInfo.lineCount, Is.EqualTo(1), text.name);
                Assert.That(text.textBounds.size.x, Is.InRange(1f, width), text.name);
                Assert.That(text.textInfo.characterInfo.Take(text.textInfo.characterCount)
                    .All(c => c.fontAsset.name == "HudNumber SDF"), Is.True, text.name);
            }
            _view.ShowReady(1.5f);
            AssertFits(_view.ReadyText);
            _view.ShowGo(0.8f);
            AssertFits(_view.GoText);
        }
    }
}
#endif
