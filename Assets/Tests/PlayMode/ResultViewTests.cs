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
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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
                GameUiTextKeys.NewRecord => "新しい記録",
                _ => throw new AssertionException(key)
            };
        }

        // スロット ID ごとに別の Sprite を作って覚える。名前はスロット ID にして、GeneratedArt の数え方に混ざらないようにする。
        sealed class Sprites : ISpriteResolver
        {
            public readonly Dictionary<string, Sprite> Made = new Dictionary<string, Sprite>();

            public Sprite GetSprite(string slotId)
            {
                if (Made.TryGetValue(slotId, out var made)) return made;
                var texture = new Texture2D(2, 2) { name = slotId };
                var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
                sprite.name = slotId;
                return Made[slotId] = sprite;
            }

            public void DestroyAll()
            {
                foreach (var sprite in Made.Values)
                {
                    if (sprite == null) continue;
                    var texture = sprite.texture;
                    Object.DestroyImmediate(sprite);
                    Object.DestroyImmediate(texture);
                }
                Made.Clear();
            }
        }

        ResultView view;
        Camera measure;
        RenderTexture screen;
        GameObject cameraObject;
        GameObject listenerObject;
        Sprites sprites;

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
            builder.RegisterInstance<IAudioPlayer>(new RecordingSePlayer());
            builder.RegisterInstance<IUiTextReader>(new Texts());
            sprites ??= new Sprites();
            builder.RegisterInstance<ISpriteResolver>(sprites);
            builder.RegisterResultView(view);
            return builder.Build();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (view != null) Object.Destroy(view.gameObject);
            if (measure != null)
            {
                measure.targetTexture = null;
                Object.Destroy(measure.gameObject);
            }
            if (screen != null)
            {
                screen.Release();
                Object.Destroy(screen);
            }
            measure = null;
            screen = null;
            if (cameraObject != null) Object.Destroy(cameraObject);
            if (listenerObject != null) Object.Destroy(listenerObject);
            yield return null;
            sprites?.DestroyAll();
            sprites = null;
        }

        static ResultDisplay First() => new(new GameStatistics(166, 2, 1, 0.55f, 300),
            new HighScoreUpdate(200, 200, false, false));

        static ResultDisplay Second() => new(new GameStatistics(381, 5, 0, 0.92f, 480),
            new HighScoreUpdate(200, 381, true, false));

        string Value(string name) => view.GetComponentsInChildren<TMP_Text>().Single(t => t.name == name).text;

        void Check(string score, string best, string success, string failure, string quality, bool warning = false)
        {
            Assert.That(Value("Score"), Is.EqualTo(score));
            Assert.That(Value("HighScore"), Is.EqualTo(best));
            Assert.That(Value("Success"), Is.EqualTo(success));
            Assert.That(Value("Failure"), Is.EqualTo(failure));
            Assert.That(Value("AverageQuality"), Is.EqualTo(quality));
            Assert.That(view.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "SaveWarning"), Is.EqualTo(warning));
        }

        [Test, Description("W23-01")]
        public void PrefabLeavesCatalogLabelsEmpty()
        {
            var labels = Resources.Load<ResultView>("ResultView").GetComponentsInChildren<TMP_Text>(true);
            foreach (var name in new[] { "Title", "ScoreLabel", "HighScoreLabel", "SuccessLabel",
                         "FailureLabel", "AverageQualityLabel", "SaveWarning", "BackLabel" })
                Assert.That(labels.Single(t => t.name == name).text, Is.Empty, name);
        }

        // W82（#218）：ボタンの文字の字間は、表示する文字数で決める。2〜3字は 12、4字は 8、5字以上は 5、0〜1字は 0。⚠ は数えない。
        [TestCase("", 0f)]
        [TestCase("あ", 0f)]
        [TestCase("戻る", 12f)]
        [TestCase("あいう", 12f)]
        [TestCase("あいうえ", 8f)]
        [TestCase("あいうえお", 5f)]
        [TestCase("タイトルへ戻る", 5f)]
        [TestCase("最高得点をリセット", 5f)]
        [TestCase("\u26A0最高得点をリセット", 5f)]
        [TestCase("\u26A0あい", 12f)]
        [TestCase("\u26A0あいう", 12f)]
        [TestCase("\u26A0あいうえ", 8f)]
        [TestCase("\u26A0あ", 0f)]
        [TestCase("\u26A0\uFE0Fあいう", 12f)]
        [TestCase("\uD83D\uDE00\uD83D\uDE00\uD83D\uDE00\uD83D\uDE00", 8f)]
        public void W82_ButtonSpacingFollowsTheCharacterCount(string text, float expected)
        {
            Assert.That(ResultView.ButtonSpacing(text), Is.EqualTo(expected), text);
        }

        [Test, Description("W82")]
        public void BackButtonGetsItsSpacingAndStaysInsideTheButton()
        {
            using var scope = Mount(new Handler { Latest = First() });
            var presenter = (ResultPresenter)scope.Resolve<IInitializable>();
            presenter.Initialize();
            var back = view.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "BackLabel");
            // この試験の文言は「戻る」（2字）
            Assert.That(back.characterSpacing, Is.EqualTo(12f));
            // 実際の文言「タイトルへ戻る」（7字）。入れ直しても決まりどおり。
            view.ShowLabels("集計", "今回", "記録", "成功した件数", "失敗した件数", "品質の平均", "記録の保存に失敗", "タイトルへ戻る", "新しい記録");
            Canvas.ForceUpdateCanvases();
            Assert.That(back.text, Is.EqualTo("タイトルへ戻る"));
            Assert.That(back.characterSpacing, Is.EqualTo(5f));
            back.ForceMeshUpdate();
            Assert.That(back.textInfo.lineCount, Is.EqualTo(1));
            Assert.That(back.textBounds.size.x, Is.LessThanOrEqualTo(back.rectTransform.rect.width + 0.01f));
            view.ShowLabels("集計", "今回", "記録", "成功した件数", "失敗した件数", "品質の平均", "記録の保存に失敗", "戻る", "新しい記録");
            Assert.That(back.characterSpacing, Is.EqualTo(12f));
            // ボタン以外の文字は Prefab のまま。
            var prefab = Resources.Load<ResultView>("ResultView");
            var others = view.GetComponentsInChildren<TMP_Text>(true).Where(t => t.name != "BackLabel").ToArray();
            var originals = prefab.GetComponentsInChildren<TMP_Text>(true).Where(t => t.name != "BackLabel").ToArray();
            Assert.That(others.Select(t => t.name), Is.EqualTo(originals.Select(t => t.name)));
            for (var i = 0; i < others.Length; i++)
                Assert.That(others[i].characterSpacing, Is.EqualTo(originals[i].characterSpacing), others[i].name);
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

        // W55：数字は、表示した次のフレーム以降に数え上がる。text は動きの間も最終の値のままで、画面に出る文字だけが変わる
        CanvasGroup NumberGroup(string name) =>
            view.GetComponentsInChildren<TMP_Text>().Single(t => t.name == name).GetComponent<CanvasGroup>();

        // 画面に出る文字（textPreprocessor を通した後）。text とは別
        string Shown(string name)
        {
            var label = view.GetComponentsInChildren<TMP_Text>().Single(t => t.name == name);
            label.ForceMeshUpdate(false, true);
            return label.GetParsedText();
        }

        // 最後の行の動き（はねまで）が終わると、元の大きさ・位置に戻る
        bool MotionFinished() => NumberGroup("AverageQuality").alpha == 1f &&
                                 NumberGroup("AverageQuality").transform.localScale == Vector3.one &&
                                 Shown("AverageQuality") == Value("AverageQuality");

        [UnityTest, Description("W55")]
        public IEnumerator NumbersCountUpAfterShowAndEndOnTheFinalValues()
        {
            using var scope = Mount(new Handler { Latest = First() });
            Check("166", "200", "2", "1", "55%");
            Assert.That(Shown("Score"), Is.EqualTo("166"));
            Assert.That(NumberGroup("Score").alpha, Is.Zero, "表示した直後の数字は隠れている");

            bool counting = false;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                Check("166", "200", "2", "1", "55%");
                counting |= Shown("Score") != "166" && Shown("AverageQuality") != "55%";
                if (MotionFinished()) break;
            }
            Assert.That(counting, Is.True, "数え上げの途中の値が見えなかった");
            Assert.That(MotionFinished(), Is.True, "動きが終わらない");
            // 数え上げが終わるときは、必ず最終の値の表示に戻っている
            foreach (var (name, final) in new[] { ("Score", "166"), ("HighScore", "200"), ("Success", "2"), ("Failure", "1"), ("AverageQuality", "55%") })
            {
                Assert.That(Shown(name), Is.EqualTo(final), name);
                Assert.That(NumberGroup(name).alpha, Is.EqualTo(1f), name);
                Assert.That(NumberGroup(name).transform.localScale.x, Is.EqualTo(1f).Within(1e-4f), name);
            }
        }

        [UnityTest, Description("W55")]
        public IEnumerator MissingAverageQualityStaysDashesWhileOtherNumbersCount()
        {
            // 注文が無いと平均品質は null で、「--%」のまま数え上げない
            using var scope = Mount(new Handler
            {
                Latest = new ResultDisplay(new GameStatistics(0, 0, 0, null, 30), new HighScoreUpdate(200, 200, false, false))
            });
            bool counting = false;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline && !MotionFinished())
            {
                yield return null;
                Assert.That(Shown("AverageQuality"), Is.EqualTo("--%"));
                counting |= Shown("HighScore") != "200";
            }
            Assert.That(counting, Is.True);
            Assert.That(MotionFinished(), Is.True);
            Check("0", "200", "0", "0", "--%");
            Assert.That(Shown("HighScore"), Is.EqualTo("200"));
        }

        [UnityTest, Description("W55")]
        public IEnumerator BackButtonWorksWhileNumbersAreStillCounting()
        {
            var handler = new Handler { Latest = First() };
            using var scope = Mount(handler);
            yield return null;
            yield return null;
            Assert.That(Shown("Score"), Is.Not.EqualTo("166"), "数え上げの途中のはず");
            ClickBack();
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [UnityTest, Description("W55")]
        public IEnumerator RefreshRestartsTheMotionAndEndsOnTheNewValues()
        {
            var handler = new Handler { Latest = First() };
            using var scope = Mount(handler);
            var presenter = (ResultPresenter)scope.Resolve<IInitializable>();
            yield return null;
            yield return null;
            handler.Latest = Second();
            presenter.Refresh();
            Check("381", "381", "5", "0", "92%");
            Assert.That(NumberGroup("Score").alpha, Is.Zero, "表示し直した直後は、また隠れて動きが始まる");
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!MotionFinished() && Time.realtimeSinceStartup < deadline) yield return null;
            Check("381", "381", "5", "0", "92%");
            Assert.That(Shown("AverageQuality"), Is.EqualTo("92%"));
        }

        [UnityTest, Description("W55")]
        public IEnumerator DestroyingTheViewDuringTheMotionLeavesNoGeneratedArtOrErrors()
        {
            int before = GeneratedArt();
            var handler = new Handler { Latest = First() };
            using (var scope = Mount(handler))
            {
                yield return null;
                yield return null;
                Assert.That(GeneratedArt(), Is.GreaterThan(before), "背景や札の絵が作られている");
                Object.Destroy(view.gameObject);
                yield return null;
            }
            yield return null;
            Assert.That(view == null, Is.True);
            Assert.That(GeneratedArt(), Is.EqualTo(before), "作った Texture2D・Sprite を破棄する");
            LogAssert.NoUnexpectedReceived();
        }

        static int GeneratedArt() =>
            Resources.FindObjectsOfTypeAll<Texture2D>().Count(t => t.name == "ResultView Generated") +
            Resources.FindObjectsOfTypeAll<Sprite>().Count(t => t.name == "ResultView Generated");

        [Test, Description("W55")]
        public void PrefabKeepsImageFilesOutAndOnlyTheButtonTakesPointerInput()
        {
            var prefab = Resources.Load<ResultView>("ResultView");
            foreach (var image in prefab.GetComponentsInChildren<Image>(true))
                Assert.That(image.sprite == null, Is.True, image.name + " が画像ファイルを直接参照している");
            foreach (var image in prefab.GetComponentsInChildren<RawImage>(true))
                Assert.That(image.texture == null, Is.True, image.name + " が画像ファイルを直接参照している");
            var targets = prefab.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).ToArray();
            Assert.That(targets.Select(g => g.gameObject), Is.EqualTo(new[] { prefab.GetComponentInChildren<Button>(true).gameObject }));
        }

        // W85（#218）：選択中は青緑の枠をやめ、持ち上がって呼吸する。長さは Canvas の単位
        const string ReturnPath = "Receipt/ReturnToTitle";
        static readonly string[] MovingParts = { "Face", "Stripes", "Border", "BackLabel" };

        PointerEventData LeftPointer() => new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };

        void AssertPose(float lift, float minScale, float maxScale, float shadow, string what)
        {
            var button = view.transform.Find(ReturnPath);
            float scale = button.Find("Face").localScale.x;
            Assert.That(scale, Is.InRange(minScale - 0.0001f, maxScale + 0.0001f), what + " の大きさ");
            foreach (var name in MovingParts)
            {
                var part = (RectTransform)button.Find(name);
                Assert.That(part.localScale.x, Is.EqualTo(scale).Within(0.0001f), what + " " + name + " の大きさ");
                Assert.That(part.localScale.y, Is.EqualTo(scale).Within(0.0001f), what + " " + name + " の縦の大きさ");
                Assert.That(part.anchoredPosition.x, Is.Zero.Within(0.001f), what + " " + name + " の横");
                Assert.That(part.anchoredPosition.y, Is.EqualTo(lift).Within(0.001f), what + " " + name + " の高さ");
            }
            var below = (RectTransform)button.Find("Shadow");
            Assert.That(below.localScale.x, Is.EqualTo(scale).Within(0.0001f), what + " 影の大きさ");
            Assert.That(below.anchoredPosition.x, Is.Zero.Within(0.001f), what + " の影は真下");
            Assert.That((lift - below.anchoredPosition.y) / scale, Is.EqualTo(shadow).Within(0.01f), what + " 影の幅");
            // 当たり判定を持つボタン自身は動かさない
            Assert.That(button.localScale, Is.EqualTo(Vector3.one), what + " ボタン自身の大きさ");
            Assert.That(((RectTransform)button).anchoredPosition, Is.EqualTo(Vector2.zero), what + " ボタン自身の位置");
        }

        void AssertLifted(string what) => AssertPose(12f, 1.05f * 0.985f, 1.05f * 1.015f, 24f, what);
        void AssertAtRest(string what) => AssertPose(0f, 1f, 1f, 16f, what);

        // PlayMode の試験は DOTween を参照しないので、名前で呼ぶ
        static bool HasTween(Component owner)
        {
            var type = System.Type.GetType("DG.Tweening.DOTween, DOTween");
            Assert.That(type, Is.Not.Null);
            var method = type.GetMethod("IsTweening", new[] { typeof(object), typeof(bool) });
            Assert.That(method, Is.Not.Null);
            return (bool)method.Invoke(null, new object[] { owner, false });
        }

        [UnityTest, Description("W75 / W85-12")]
        public IEnumerator ButtonReactsToHoverPressAndFocusByState()
        {
            using var scope = Mount(new Handler { Latest = First() });
            yield return null;
            var button = view.GetComponentInChildren<Button>();
            var go = button.gameObject;
            var feedback = go.GetComponent<PopFeedback>();
            var shadow = button.transform.Find("Shadow").GetComponent<Image>();
            var border = button.transform.Find("Border").GetComponent<Image>();
            var stripes = button.transform.Find("Stripes").GetComponent<RawImage>();
            var label = button.transform.Find("BackLabel").GetComponent<TMP_Text>();
            var tint = button.transform.Find("Face").GetComponent<GradientTint>();
            var normalBorder = border.sprite;

            // 色・縞・枠は、イベントを受けたその場で替わる
            void Expect(CapsuleState state, string what)
            {
                var style = CapsuleArt.StyleOf(state);
                Assert.That(feedback.State, Is.EqualTo(state), what);
                AssertColor(border.color, style.Border, what + " の枠の色");
                Assert.That(border.sprite == normalBorder, Is.EqualTo(state != CapsuleState.Disabled), what + " の枠の太さ");
                Assert.That(stripes.color.a, Is.EqualTo(style.StripeAlpha).Within(1e-4f), what + " の縞の濃さ");
                AssertColor(stripes.color, new Color(style.StripeBrightness, style.StripeBrightness, style.StripeBrightness, style.StripeAlpha), what + " の縞の色");
                Assert.That(stripes.enabled, Is.EqualTo(style.StripeAlpha > 0f), what + " の縞");
                Assert.That(shadow.enabled, Is.EqualTo(style.ShadowOffset > 0), what + " の影");
                AssertColor(label.color, style.Label, what + " の文字の色");
                AssertColor(tint.StartColor, style.FaceStart, what + " の面（左）");
                AssertColor(tint.EndColor, style.FaceEnd, what + " の面（右）");
            }

            Expect(CapsuleState.Normal, "通常");
            AssertAtRest("通常");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerEnterHandler);
            Expect(CapsuleState.Focus, "載せたとき");
            yield return new WaitForSecondsRealtime(0.3f);
            AssertLifted("載せたとき");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerDownHandler);
            Expect(CapsuleState.Pressed, "押下");
            AssertPose(-12f, 1f, 1f, 4f, "押した直後");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerUpHandler);
            Expect(CapsuleState.Focus, "離したとき");
            yield return new WaitForSecondsRealtime(0.25f);
            AssertLifted("離したとき");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerExitHandler);
            Expect(CapsuleState.Normal, "外したとき");
            yield return new WaitForSecondsRealtime(0.25f);
            AssertAtRest("外したとき");
            // 押したとき、Button が EventSystem の選択に入ることがある。次の確認のために外しておく
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.selectHandler);
            Expect(CapsuleState.Normal, "クリックで選ばれたときは選択中にしない");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.deselectHandler);
            ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.selectHandler);
            Expect(CapsuleState.Focus, "キーボードなどで選んだとき");
            yield return new WaitForSecondsRealtime(0.3f);
            AssertLifted("キーボードなどで選んだとき");
            ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.deselectHandler);
            Expect(CapsuleState.Normal, "選択を外したとき");
            yield return new WaitForSecondsRealtime(0.25f);
            AssertAtRest("選択を外したとき");

            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerEnterHandler);
            button.interactable = false;
            yield return null;
            Expect(CapsuleState.Disabled, "無効");
            AssertPose(0f, 1f, 1f, 0f, "無効");
            ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.selectHandler);
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(0.3f);
            Expect(CapsuleState.Disabled, "無効のまま押したとき");
            AssertPose(0f, 1f, 1f, 0f, "無効のまま押したとき");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.deselectHandler);
            button.interactable = true;
            yield return null;
            Expect(CapsuleState.Focus, "載せたまま押せるように戻したとき");
            yield return new WaitForSecondsRealtime(0.3f);
            AssertLifted("載せたまま押せるように戻したとき");
        }

        // W86・W88（#218）：押している間は、面・縞を選択中の色の 85%、文字を紺の 85% の明るさにする。
        // マウスで押すときは必ず先に載る（選択中になる）ので、押した色はいつも選択中の色の 85% の1つ。離すと選択中の色（載っている・選ばれている間）かふだんの色に戻る
        [UnityTest, Description("W86-04"), Category("W86")]
        public IEnumerator W86_PressedButtonIsEightyFivePercentOfTheSelectedColorsAndComesBack()
        {
            using var scope = Mount(new Handler { Latest = First() });
            yield return null;
            var button = view.GetComponentInChildren<Button>();
            var go = button.gameObject;
            var feedback = go.GetComponent<PopFeedback>();
            var tint = button.transform.Find("Face").GetComponent<GradientTint>();
            var stripes = button.transform.Find("Stripes").GetComponent<RawImage>();
            var label = button.transform.Find("BackLabel").GetComponent<TMP_Text>();
            var shadow = button.transform.Find("Shadow").GetComponent<Image>();

            void AssertNormal(string what)
            {
                Assert.That(feedback.State, Is.EqualTo(CapsuleState.Normal), what);
                AssertColor(tint.StartColor, new Color32(0xFF, 0xCA, 0x96, 255), what + " の面（左）");
                AssertColor(tint.EndColor, new Color32(0xF9, 0x9B, 0xB3, 255), what + " の面（右）");
                AssertColor(stripes.color, new Color(1f, 1f, 1f, 0.22f), what + " の縞");
                AssertColor(label.color, new Color32(0x3A, 0x22, 0xA6, 255), what + " の文字");
            }
            void AssertSelected(string what)
            {
                Assert.That(feedback.State, Is.EqualTo(CapsuleState.Focus), what);
                AssertColor(tint.StartColor, new Color32(0xFF, 0xD8, 0xA8, 255), what + " の面（左）");
                AssertColor(tint.EndColor, new Color32(0xFF, 0x9E, 0xB8, 255), what + " の面（右）");
                AssertColor(stripes.color, new Color(1f, 1f, 1f, 0.28f), what + " の縞");
                AssertColor(label.color, new Color32(0x3A, 0x22, 0xA6, 255), what + " の文字");
            }
            // 面と縞は選択中の色の 85%（縞は同じ濃さ 0.28 のまま、白が 85% の灰色になり、どの色も白にならない）。文字は紺の 85%
            void AssertPressed(string what)
            {
                Assert.That(feedback.State, Is.EqualTo(CapsuleState.Pressed), what);
                AssertColor(tint.StartColor, Dimmed(new Color32(0xFF, 0xD8, 0xA8, 255)), what + " の面（左）");
                AssertColor(tint.EndColor, Dimmed(new Color32(0xFF, 0x9E, 0xB8, 255)), what + " の面（右）");
                AssertColor(stripes.color, new Color(0.85f, 0.85f, 0.85f, 0.28f), what + " の縞");
                AssertColor(label.color, Dimmed(new Color32(0x3A, 0x22, 0xA6, 255)), what + " の文字");
                Assert.That(stripes.enabled, Is.True, what);
                // 沈む動きと影の縮みは W85 のまま
                AssertPose(-12f, 1f, 1f, 4f, what);
                Assert.That(shadow.enabled, Is.True, what);
            }
            AssertNormal("ふだん");

            // ① ホバーも選択も無いまま押しても、押した色は同じ（選択中の 85%）。離すとふだんの色
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerDownHandler);
            AssertPressed("何も無いまま押した直後");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerUpHandler);
            AssertNormal("何も無いまま離した後");
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

            // ② ホバー → 押す → 離す → 外す
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerEnterHandler);
            AssertSelected("載せたとき");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerDownHandler);
            AssertPressed("載せてから押した直後");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerUpHandler);
            AssertSelected("載せたまま離した後");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerExitHandler);
            AssertNormal("外したとき");
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

            // ③ キーボードなどで選ぶ → 押す → 離す → 選択を外す
            ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.selectHandler);
            AssertSelected("選んだとき");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerDownHandler);
            AssertPressed("選んでから押した直後");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerUpHandler);
            AssertSelected("選んだまま離した後");
            ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.deselectHandler);
            AssertNormal("選択を外したとき");
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

            // ④ 押したまま外れて離しても元に戻る
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerExitHandler);
            AssertPressed("押したまま外れたとき");
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerUpHandler);
            AssertNormal("外れて離した後");

            // 押している間に画面を閉じて開き直しても、ふだんの色から始まる
            ExecuteEvents.Execute(go, LeftPointer(), ExecuteEvents.pointerDownHandler);
            Assert.That(feedback.State, Is.EqualTo(CapsuleState.Pressed));
            go.SetActive(false);
            go.SetActive(true);
            AssertNormal("開き直した後");
            AssertAtRest("開き直した後");
        }

        [UnityTest, Description("W85-14"), Category("W85")]
        public IEnumerator W85_ReturnButtonBreathesWhileTimeIsStopped()
        {
            using var scope = Mount(new Handler { Latest = First() });
            yield return null;
            var button = view.GetComponentInChildren<Button>();
            var face = button.transform.Find("Face");
            float timeScale = Time.timeScale;
            Time.timeScale = 0f;
            try
            {
                ExecuteEvents.Execute(button.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.selectHandler);
                yield return new WaitForSecondsRealtime(0.3f);
                float min = float.MaxValue, max = float.MinValue, end = Time.realtimeSinceStartup + 1.4f;
                while (Time.realtimeSinceStartup < end)
                {
                    AssertLifted("呼吸");
                    min = Mathf.Min(min, face.localScale.x);
                    max = Mathf.Max(max, face.localScale.x);
                    yield return null;
                }
                Assert.That(max - min, Is.GreaterThan(0.02f), "呼吸の幅");
            }
            finally
            {
                Time.timeScale = timeScale;
            }
        }

        [UnityTest, Description("W85-15"), Category("W85")]
        public IEnumerator W85_ReturnButtonStaysInsideThePaperAtTheLargestPose()
        {
            var display = new ResultDisplay(First().Statistics, new HighScoreUpdate(12, 166, true, true));
            using var scope = Mount(new Handler { Latest = display });
            ((ResultPresenter)scope.Resolve<IInitializable>()).Initialize();
            yield return ShowAt4K();
            // 実際の文言（text.json）
            view.ShowLabels("営業結果", "得点", "最高得点", "成功数", "失敗数", "平均品質", "最高得点を保存できませんでした", "タイトルへ戻る", "新記録！");
            Canvas.ForceUpdateCanvases();

            // いちばん大きい姿（1.05×1.015 倍、上へ 12、影 24）が占める矩形。影の分も含む
            const float scale = 1.05f * 1.015f;
            var rest = PartRect(ReturnPath);
            float halfWidth = rest.width * 0.5f * scale, halfHeight = rest.height * 0.5f * scale;
            var largest = Rect.MinMaxRect(rest.center.x - halfWidth, rest.center.y + 12f - halfHeight - 24f * scale,
                rest.center.x + halfWidth, rest.center.y + 12f + halfHeight);
            var paper = PartRect("Receipt/Face");
            Assert.That(largest.xMin, Is.GreaterThanOrEqualTo(paper.xMin), "用紙の左");
            Assert.That(largest.xMax, Is.LessThanOrEqualTo(paper.xMax), "用紙の右");
            Assert.That(largest.yMin, Is.GreaterThanOrEqualTo(paper.yMin), "用紙の下");
            foreach (Transform rule in view.transform.Find("Receipt"))
                if (rule.name == "Rule")
                    Assert.That(largest.yMax, Is.LessThan(InView(view.transform, rule).yMin), "行の点線");

            // 保存失敗の文の、見えている字のいちばん上（textBounds は行の余白を含むので使わない）
            var warning = view.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "SaveWarning");
            warning.ForceMeshUpdate();
            float top = float.MinValue;
            for (int i = 0; i < warning.textInfo.characterCount; i++)
            {
                var info = warning.textInfo.characterInfo[i];
                if (!info.isVisible) continue;
                float y = info.baseLine + info.textElement.glyph.metrics.horizontalBearingY * info.scale;
                top = Mathf.Max(top, view.transform.InverseTransformPoint(warning.transform.TransformPoint(new Vector3(0f, y, 0f))).y);
            }
            Assert.That(top, Is.GreaterThan(float.MinValue), "保存失敗の文が出ている");
            Assert.That(largest.yMin, Is.GreaterThan(top), "保存失敗の文");

            ExecuteEvents.Execute(view.transform.Find(ReturnPath).gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.selectHandler);
            yield return new WaitForSecondsRealtime(0.3f);
            AssertLifted("選択中");
            var face = (RectTransform)view.transform.Find(ReturnPath + "/Face");
            var label = view.transform.Find(ReturnPath + "/BackLabel").GetComponent<TMP_Text>();
            Assert.That(label.text, Is.EqualTo("タイトルへ戻る"));
            label.ForceMeshUpdate();
            Assert.That(label.textInfo.lineCount, Is.EqualTo(1));
            Assert.That(face.InverseTransformPoint(label.transform.TransformPoint(label.textBounds.min)).x, Is.GreaterThanOrEqualTo(face.rect.xMin), "文字の左");
            Assert.That(face.InverseTransformPoint(label.transform.TransformPoint(label.textBounds.max)).x, Is.LessThanOrEqualTo(face.rect.xMax), "文字の右");
        }

        [UnityTest, Description("W85-16"), Category("W85")]
        public IEnumerator W85_ClosingTheResultLeavesNoTween()
        {
            using var scope = Mount(new Handler { Latest = First() });
            yield return null;
            var go = view.GetComponentInChildren<Button>().gameObject;
            var feedback = go.GetComponent<PopFeedback>();
            ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.selectHandler);
            yield return new WaitForSecondsRealtime(0.3f);
            AssertLifted("閉じる前");
            Assert.That(HasTween(feedback), Is.True, "呼吸している");

            view.gameObject.SetActive(false);
            Assert.That(HasTween(feedback), Is.False, "閉じた直後");
            Assert.That(feedback.State, Is.EqualTo(CapsuleState.Normal));
            AssertAtRest("閉じた直後");
            view.gameObject.SetActive(true);
            yield return null;
            Assert.That(feedback.State, Is.EqualTo(CapsuleState.Normal));
            Assert.That(HasTween(feedback), Is.False, "表示し直した後");
            AssertAtRest("表示し直した後");

            ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.selectHandler);
            yield return null;
            Assert.That(HasTween(feedback), Is.True, "破棄する前");
            Object.Destroy(view.gameObject);
            yield return null;
            yield return null;
            Assert.That(HasTween(feedback), Is.False, "破棄した後");
            LogAssert.NoUnexpectedReceived();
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
            var audio = (RecordingSePlayer)scope.Resolve<IAudioPlayer>();
            using (scope)
            {
                scope.Resolve<IInitializable>().Initialize();
                Assert.That(audio.Played, Is.Empty);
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
            Assert.That(audio.Played, Is.EqualTo(new[] { AudioIds.UiConfirm, AudioIds.UiConfirm }));
        }

        static ResultDisplay Face(ResultFace face) => new(new GameStatistics(166, 2, 1, 0.55f, 300),
            new HighScoreUpdate(200, 200, false, false), face);

        Image Standing(string name) => view.transform.Find(name).GetComponent<Image>();

        void CheckStandings(string pot, string fire)
        {
            Assert.That(Standing("PotStanding").sprite, Is.SameAs(sprites.Made[pot]), "鍋側");
            Assert.That(Standing("FireStanding").sprite, Is.SameAs(sprites.Made[fire]), "火側");
        }

        [Test, Description("W23-01")]
        public void StandingsFollowTheFaceAndReturnToCalmWithoutAResult()
        {
            var handler = new Handler { Latest = Face(ResultFace.Happy) };
            using var scope = Mount(handler);
            var presenter = (ResultPresenter)scope.Resolve<IInitializable>();
            presenter.Initialize();
            CheckStandings(CommonSlotIds.PotStandingHappy, CommonSlotIds.FireStandingHappy);

            handler.Latest = Face(ResultFace.Sad);
            presenter.Refresh();
            CheckStandings(CommonSlotIds.PotStandingSad, CommonSlotIds.FireStandingSad);

            handler.Latest = Face(ResultFace.Calm);
            presenter.Refresh();
            CheckStandings(CommonSlotIds.PotStanding, CommonSlotIds.FireStanding);

            handler.Latest = Face(ResultFace.Happy);
            presenter.Refresh();
            CheckStandings(CommonSlotIds.PotStandingHappy, CommonSlotIds.FireStandingHappy);

            // 結果が無いときは、前の表情を残さずふだんの2枚にする。
            handler.Latest = null;
            Assert.DoesNotThrow(presenter.Refresh);
            CheckStandings(CommonSlotIds.PotStanding, CommonSlotIds.FireStanding);
        }

        [Test, Description("W23-01")]
        public void StandingsSitBetweenTheBackgroundAndTheTicket()
        {
            var prefab = Resources.Load<ResultView>("ResultView");
            var root = prefab.transform;
            int Index(string name) => root.Find(name).GetSiblingIndex();
            var pot = root.Find("PotStanding");
            var fire = root.Find("FireStanding");
            foreach (var standing in new[] { pot, fire })
            {
                // 帯と線（Awning Line）は今は描かないが、部品は残してあり、背景の最後の部品として順番の目印になる（W86）
                Assert.That(standing.GetSiblingIndex(), Is.GreaterThan(Index("Awning Line")), standing.name);
                Assert.That(standing.GetSiblingIndex(), Is.LessThan(Index("Shadow")), standing.name);
                Assert.That(standing.GetSiblingIndex(), Is.LessThan(Index("Receipt")), standing.name);
            }
            Assert.That(pot.GetSiblingIndex(), Is.LessThan(fire.GetSiblingIndex()));

            // Figma の位置：鍋側は (-12,448) 520×632、火側は (1396,448) 542×632（1920×1080）。下の端は画面の下
            void CheckRect(Transform standing, Vector2 anchor, float centerX, Vector2 size)
            {
                var rect = (RectTransform)standing;
                Assert.That(rect.anchorMin, Is.EqualTo(anchor), standing.name);
                Assert.That(rect.anchorMax, Is.EqualTo(anchor), standing.name);
                Assert.That(rect.pivot, Is.EqualTo(new Vector2(0.5f, 0f)), standing.name + "（下の端にそろえる）");
                Assert.That(rect.sizeDelta, Is.EqualTo(size), standing.name);
                Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(centerX, 0f)), standing.name);
                var image = standing.GetComponent<Image>();
                Assert.That(image.preserveAspect, Is.True, standing.name);
                Assert.That(image.raycastTarget, Is.False, standing.name);
                Assert.That(image.sprite == null, Is.True, standing.name + " が画像ファイルを直接参照している");
            }
            CheckRect(pot, new Vector2(0f, 0f), 2f * (-12f + 260f), new Vector2(1040f, 1264f));
            CheckRect(fire, new Vector2(1f, 0f), 2f * (1396f + 271f - 1920f), new Vector2(1084f, 1264f));
        }

        // W81：営業結果の背景。絵（ui.result_backdrop）があればグラデーションの代わりに全面へ敷き、点の模様は出さない。
        const string BackdropName = "kitchen_background_closed";

        // 名前が絵のファイル名の Sprite（スロット ID と違う名前なので、ダミーとは見なされない）
        static Sprite BackdropSprite()
        {
            var texture = new Texture2D(32, 18) { name = BackdropName };
            var sprite = Sprite.Create(texture, new Rect(0, 0, 32, 18), new Vector2(0.5f, 0.5f));
            sprite.name = BackdropName;
            return sprite;
        }

        RawImage Raw(string name) => view.transform.Find(name).GetComponent<RawImage>();

        [Test, Description("W81-03")]
        public void BackdropArtReplacesThePaperAndDots()
        {
            var art = BackdropSprite();
            sprites = new Sprites();
            sprites.Made[CommonSlotIds.ResultBackdrop] = art;
            using var scope = Mount(new Handler { Latest = First() });
            scope.Resolve<IInitializable>().Initialize();

            Assert.That(Raw("Paper").texture, Is.SameAs(art.texture));
            Assert.That(Raw("Dots").enabled, Is.False, "点の模様は背景の一部なので、絵の上に残さない");
            var fitter = Raw("Paper").GetComponent<AspectRatioFitter>();
            Assert.That(fitter, Is.Not.Null);
            Assert.That(fitter.aspectMode, Is.EqualTo(AspectRatioFitter.AspectMode.EnvelopeParent));
            Assert.That(fitter.aspectRatio, Is.EqualTo(32f / 18f).Within(1e-4f));
            // 上下の帯は隠す（W86）。ほかの飾りは変えない
            Assert.That(view.BandsVisible, Is.False, "背景を入れても帯は出さない");
            Assert.That(Raw("Awning").enabled, Is.False);
            Assert.That(Raw("Checker").enabled, Is.False);
            Assert.That(view.transform.Find("Receipt").gameObject.activeSelf, Is.True);
            Assert.That(view.transform.Find("Clip").gameObject.activeSelf, Is.True);
            Assert.That(Standing("PotStanding").enabled, Is.True);
            Assert.That(Standing("FireStanding").enabled, Is.True);
            CheckStandings(CommonSlotIds.PotStanding, CommonSlotIds.FireStanding);
        }

        // 絵が無い（GetSprite が null）か、ダミー（名前がスロット ID）のときは、今のグラデーションと点の模様のまま
        [TestCase(true)]
        [TestCase(false)]
        [Description("W81-04")]
        public void MissingBackdropKeepsThePaperAndDots(bool resolverReturnsNull)
        {
            sprites = new Sprites();
            if (resolverReturnsNull) sprites.Made[CommonSlotIds.ResultBackdrop] = null;
            using var scope = Mount(new Handler { Latest = First() });
            scope.Resolve<IInitializable>().Initialize();

            Assert.That(Raw("Paper").texture != null, Is.True);
            Assert.That(Raw("Paper").texture.name, Is.EqualTo("ResultView Generated"));
            Assert.That(Raw("Dots").enabled, Is.True);
            Assert.That(Raw("Paper").GetComponent<AspectRatioFitter>() == null, Is.True);
        }

        public static readonly Vector2Int[] BackdropScreens =
            { new Vector2Int(3840, 2160), new Vector2Int(2560, 1080), new Vector2Int(1600, 1200) };

        // 画面比が 16:9 でなくても、隙間も歪みも出ない（縦横比は絵のまま、余りは画面の外へ切れる）
        [UnityTest, Description("W81-05")]
        public IEnumerator BackdropCoversTheScreenWithoutDistortion([ValueSource(nameof(BackdropScreens))] Vector2Int size)
        {
            sprites = new Sprites();
            sprites.Made[CommonSlotIds.ResultBackdrop] = BackdropSprite();
            using var scope = Mount(new Handler { Latest = First() });
            scope.Resolve<IInitializable>().Initialize();
            yield return ShowAt(size.x, size.y);

            var root = ((RectTransform)view.transform).rect;
            var paper = InView(view.transform, view.transform.Find("Paper"));
            const float Tolerance = 0.5f;
            Assert.That(paper.xMin, Is.LessThanOrEqualTo(root.xMin + Tolerance), "左に隙間");
            Assert.That(paper.xMax, Is.GreaterThanOrEqualTo(root.xMax - Tolerance), "右に隙間");
            Assert.That(paper.yMin, Is.LessThanOrEqualTo(root.yMin + Tolerance), "下に隙間");
            Assert.That(paper.yMax, Is.GreaterThanOrEqualTo(root.yMax - Tolerance), "上に隙間");
            Assert.That(paper.width / paper.height, Is.EqualTo(16f / 9f).Within(0.001f), "縦横比は絵のまま");
            Assert.That(paper.width - root.width < Tolerance || paper.height - root.height < Tolerance, Is.True,
                "必要以上に拡大しない（幅か高さのどちらかは画面と同じ）");
            Assert.That(paper.center.x, Is.EqualTo(root.center.x).Within(Tolerance), "中心");
            Assert.That(paper.center.y, Is.EqualTo(root.center.y).Within(Tolerance), "中心");
            Assert.That(Raw("Paper").uvRect, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)));
        }

        // 共有の絵は Root が持つので、View を破棄しても残す。View が作ったグラデーションは破棄する
        [UnityTest, Description("W81-06")]
        public IEnumerator DestroyingTheViewKeepsTheSharedBackdrop()
        {
            int before = GeneratedArt();
            var art = BackdropSprite();
            sprites = new Sprites();
            sprites.Made[CommonSlotIds.ResultBackdrop] = art;
            using (var scope = Mount(new Handler { Latest = First() }))
            {
                scope.Resolve<IInitializable>().Initialize();
                Assert.That(GeneratedArt(), Is.GreaterThan(before));
                Object.Destroy(view.gameObject);
                yield return null;
            }
            yield return null;
            Assert.That(view == null, Is.True);
            Assert.That(art != null, Is.True, "共有の Sprite を View と一緒に破棄しない");
            Assert.That(art.texture != null, Is.True, "共有の Texture2D を View と一緒に破棄しない");
            Assert.That(GeneratedArt(), Is.EqualTo(before), "作ったグラデーションなどは破棄する");
        }

        // 本物の絵は縮まず 3840×2160 で読め、ダミーとは見なされない（取り込み設定と名前の確認）
        [Test, Description("W81-07")]
        public void ClosedKitchenArtLoadsAtFullSizeAndIsNotTakenForADummy()
        {
            var sprite = Resources.Load<Sprite>("art/ui/" + BackdropName);
            Assert.That(sprite != null, Is.True);
            Assert.That(sprite.rect.width, Is.EqualTo(3840f));
            Assert.That(sprite.rect.height, Is.EqualTo(2160f));
            Assert.That(ResultPresenter.IsArt(sprite, CommonSlotIds.ResultBackdrop), Is.True);
            Assert.That(ResultPresenter.IsArt(null, CommonSlotIds.ResultBackdrop), Is.False);
        }

        // W68：最高得点を更新したときの演出（札・光る縁・紙吹雪）
        const string StampPath = "Receipt/NewRecordStamp";
        const string ScoreGlowPath = "Receipt/Total/ScoreGlow";
        const string HighScoreGlowPath = "Receipt/HighScoreGlow";
        const string ConfettiPath = "Confetti";

        float Alpha(string path) => view.transform.Find(path).GetComponent<CanvasGroup>().alpha;

        static Rect WorldBounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var min = corners[0];
            var max = corners[0];
            foreach (var corner in corners)
            {
                min = Vector3.Min(min, corner);
                max = Vector3.Max(max, corner);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static Rect TextBounds(TMP_Text text)
        {
            text.ForceMeshUpdate();
            var bounds = text.textBounds;
            var a = text.transform.TransformPoint(bounds.min);
            var b = text.transform.TransformPoint(bounds.max);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        [Test, Description("W68-01"), Category("W68")]
        public void NewRecordPlaysStampGlowAndConfettiThenSettles()
        {
            using var scope = Mount(new Handler { Latest = Second() });
            ((ResultPresenter)scope.Resolve<IInitializable>()).Initialize();
            float n = ResultMotion.End(5);

            // 予兆：数字が出そろっても、少しの間は何も出ない
            view.ApplyMotion(n + 0.1f);
            foreach (var path in new[] { StampPath, ScoreGlowPath, HighScoreGlowPath, ConfettiPath })
                Assert.That(Alpha(path), Is.Zero, path);

            // 開示と見返り：札が出て、縁が光り、紙吹雪が降り始める
            view.ApplyMotion(n + ResultRecordMotion.PayoffAt + 0.1f);
            Assert.That(Alpha(StampPath), Is.EqualTo(1f));
            Assert.That(Alpha(ScoreGlowPath), Is.GreaterThan(0f));
            Assert.That(Alpha(HighScoreGlowPath), Is.GreaterThan(0f));
            Assert.That(Alpha(ConfettiPath), Is.EqualTo(1f));

            view.ApplyMotion(n + ResultRecordMotion.PayoffAt + 1f);
            Assert.That(view.transform.Find(ConfettiPath).GetComponentsInChildren<Image>().Count(i => i.enabled), Is.GreaterThanOrEqualTo(1));

            // 落ち着き：札と数字が残り、縁と紙吹雪は消える
            view.ApplyMotion(ResultRecordMotion.End(5));
            Assert.That(Alpha(StampPath), Is.EqualTo(1f));
            var stamp = view.transform.Find(StampPath);
            Assert.That(stamp.localScale.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Mathf.DeltaAngle(stamp.localEulerAngles.z, -4f), Is.Zero.Within(1e-3f));
            Assert.That(Alpha(ScoreGlowPath), Is.Zero);
            Assert.That(Alpha(HighScoreGlowPath), Is.Zero);
            Assert.That(Alpha(ConfettiPath), Is.Zero);
            Assert.That(stamp.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("新しい記録"));
            Check("381", "381", "5", "0", "92%");
            Assert.That(Shown("Score"), Is.EqualTo("381"));
        }

        [Test, Description("W68-02"), Category("W68")]
        public void NoNewRecordKeepsTheOldMotionAndHidesThePreviousCelebration()
        {
            var handler = new Handler { Latest = First() };
            using var scope = Mount(handler);
            var presenter = (ResultPresenter)scope.Resolve<IInitializable>();
            presenter.Initialize();
            Assert.That(view.transform.Find(StampPath) == null, Is.True, "更新しなければ演出の物を作らない");
            Assert.That(view.transform.Find(ConfettiPath) == null, Is.True);
            view.ApplyMotion(ResultMotion.End(5));
            Assert.That(MotionFinished(), Is.True, "今までどおりの長さで数字の動きが終わる");
            Check("166", "200", "2", "1", "55%");

            handler.Latest = Second();
            presenter.Refresh();
            view.ApplyMotion(ResultRecordMotion.End(5));
            Assert.That(Alpha(StampPath), Is.EqualTo(1f));

            // 更新しなかった結果に出し直すと、前の札は残らない
            handler.Latest = First();
            presenter.Refresh();
            Assert.That(Alpha(StampPath), Is.Zero);
            view.ApplyMotion(ResultRecordMotion.End(5));
            Assert.That(Alpha(StampPath), Is.Zero);

            handler.Latest = Second();
            presenter.Refresh();
            view.ApplyMotion(ResultRecordMotion.End(5));
            Assert.That(Alpha(StampPath), Is.EqualTo(1f));
            handler.Latest = null;
            presenter.Refresh();
            Assert.That(Alpha(StampPath), Is.Zero);
            view.ApplyMotion(ResultRecordMotion.End(5));
            Assert.That(Alpha(StampPath), Is.Zero);
        }

        [Test, Description("W68-07"), Category("W68")]
        public void PressingTheScreenJumpsToTheFinalStateOnlyForANewRecord()
        {
            var input = new InputTestFixture();
            input.Setup();
            try
            {
                var mouse = InputSystem.AddDevice<Mouse>();

                using (var scope = Mount(new Handler { Latest = Second() }))
                {
                    ((ResultPresenter)scope.Resolve<IInitializable>()).Initialize();
                    view.Step(0f);
                    view.Step(0f);
                    view.Step(0.03f);
                    Assert.That(Alpha(StampPath), Is.Zero, "押す前は数え上げの途中");
                    input.Press(mouse.leftButton);
                    view.Step(0f);
                    Assert.That(Alpha(StampPath), Is.EqualTo(1f));
                    Assert.That(view.transform.Find(StampPath).localScale.x, Is.EqualTo(1f).Within(1e-4f));
                    Assert.That(Alpha(ConfettiPath), Is.Zero);
                    Assert.That(Alpha(ScoreGlowPath), Is.Zero);
                    Assert.That(Alpha(HighScoreGlowPath), Is.Zero);
                    Assert.That(Shown("Score"), Is.EqualTo("381"));
                    foreach (var name in new[] { "Score", "HighScore", "Success", "Failure", "AverageQuality" })
                        Assert.That(NumberGroup(name).alpha, Is.EqualTo(1f), name);
                    input.Release(mouse.leftButton);
                }
                Object.DestroyImmediate(view.gameObject);

                // 更新しなかったときは、押しても今までどおりで飛ばない
                using (var scope = Mount(new Handler { Latest = First() }))
                {
                    ((ResultPresenter)scope.Resolve<IInitializable>()).Initialize();
                    view.Step(0f);
                    view.Step(0f);
                    input.Press(mouse.leftButton);
                    view.Step(0f);
                    Assert.That(NumberGroup("Score").alpha, Is.Zero, "更新なしの動きは飛ばさない");
                }
            }
            finally
            {
                if (view != null) Object.DestroyImmediate(view.gameObject);
                input.TearDown();
            }
        }

        [UnityTest, Description("W68-08"), Category("W68")]
        public IEnumerator BackButtonReturnsAtOnceDuringTheCelebration()
        {
            var handler = new Handler { Latest = Second() };
            using var scope = Mount(handler);
            yield return null;
            view.ApplyMotion(ResultMotion.End(5) + ResultRecordMotion.PayoffAt + 0.5f);
            ClickBack();
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [Test, Description("W68-09"), Category("W68")]
        public void DisablingTheViewEndsTheCelebration()
        {
            using var scope = Mount(new Handler { Latest = Second() });
            ((ResultPresenter)scope.Resolve<IInitializable>()).Initialize();
            view.ApplyMotion(ResultMotion.End(5) + ResultRecordMotion.PayoffAt + 1f);
            Assert.That(Alpha(ConfettiPath), Is.EqualTo(1f));
            view.gameObject.SetActive(false);
            view.gameObject.SetActive(true);
            Assert.That(Alpha(ConfettiPath), Is.Zero);
            Assert.That(Alpha(ScoreGlowPath), Is.Zero);
            Assert.That(Alpha(HighScoreGlowPath), Is.Zero);
            Assert.That(Alpha(StampPath), Is.EqualTo(1f));
            Assert.That(Shown("Score"), Is.EqualTo("381"));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Description("W68-10"), Category("W68")]
        public IEnumerator DestroyingTheViewDuringTheCelebrationLeavesNoGeneratedArt()
        {
            int before = GeneratedArt();
            using (var scope = Mount(new Handler { Latest = Second() }))
            {
                yield return null;
                view.ApplyMotion(ResultMotion.End(5) + ResultRecordMotion.PayoffAt + 1f);
                Assert.That(GeneratedArt(), Is.GreaterThan(before));
                Object.Destroy(view.gameObject);
                yield return null;
            }
            yield return null;
            Assert.That(view == null, Is.True);
            Assert.That(GeneratedArt(), Is.EqualTo(before), "札・縁・星の Texture2D・Sprite も破棄する");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Description("W68-11"), Category("W68")]
        public IEnumerator SaveFailureWarningStaysVisibleWithTheStamp()
        {
            var display = new ResultDisplay(First().Statistics, new HighScoreUpdate(12, 166, true, true));
            using var scope = Mount(new Handler { Latest = display });
            ((ResultPresenter)scope.Resolve<IInitializable>()).Initialize();
            yield return null;
            view.ApplyMotion(ResultRecordMotion.End(5));
            Canvas.ForceUpdateCanvases();
            Assert.That(Alpha(StampPath), Is.EqualTo(1f), "保存に失敗しても札は出す");
            var texts = view.GetComponentsInChildren<TMP_Text>();
            var warning = texts.Single(t => t.name == "SaveWarning");
            Assert.That(warning.gameObject.activeInHierarchy, Is.True);
            Assert.That(warning.text, Is.EqualTo("記録の保存に失敗"));

            var stamp = WorldBounds((RectTransform)view.transform.Find(StampPath));
            Assert.That(stamp.Overlaps(WorldBounds(warning.rectTransform)), Is.False, "警告");
            Assert.That(stamp.Overlaps(TextBounds(texts.Single(t => t.name == "Title"))), Is.False, "見出しの文字");
            Assert.That(stamp.Overlaps(WorldBounds(texts.Single(t => t.name == "Score").rectTransform)), Is.False, "得点");
        }

        // W75：Figma「v2 カプセル統一」の営業結果に合わせた見た目。値は dump（1920×1080、左上が原点、下が正）の 2 倍
        static readonly Color Ink = new Color32(0x39, 0x23, 0x9E, 255);

        // ResultView の中の座標（Canvas の単位、中心が原点、上が正）での矩形
        static Rect InView(Transform root, Transform target)
        {
            var corners = new Vector3[4];
            ((RectTransform)target).GetWorldCorners(corners);
            var min = (Vector2)root.InverseTransformPoint(corners[0]);
            var max = min;
            foreach (var corner in corners)
            {
                var point = (Vector2)root.InverseTransformPoint(corner);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        // Figma の矩形（左上と右下）を ResultView の中の座標へ
        static Rect Figma(float x0, float y0, float x1, float y1) =>
            Rect.MinMaxRect((x0 - 960f) * 2f, (540f - y1) * 2f, (x1 - 960f) * 2f, (540f - y0) * 2f);

        static void AssertRect(Rect actual, Rect expected, string what)
        {
            const float Tolerance = 0.5f;
            Assert.That(actual.xMin, Is.EqualTo(expected.xMin).Within(Tolerance), what + " の左");
            Assert.That(actual.xMax, Is.EqualTo(expected.xMax).Within(Tolerance), what + " の右");
            Assert.That(actual.yMin, Is.EqualTo(expected.yMin).Within(Tolerance), what + " の下");
            Assert.That(actual.yMax, Is.EqualTo(expected.yMax).Within(Tolerance), what + " の上");
        }

        // 押している間の色。元の RGB に 0.85 を掛け、透明度は変えない（白を混ぜない）。元は面なら選択中の色、文字なら紺
        static Color Dimmed(Color color) => new Color(color.r * 0.85f, color.g * 0.85f, color.b * 0.85f, color.a);

        // 色は Prefab の小数と Color32 から変えた値が 1/255 未満ずれるので、成分ごとに 1/255 より小さい許容で比べる
        static void AssertColor(Color actual, Color expected, string what)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.003f), what + " の赤");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.003f), what + " の緑");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.003f), what + " の青");
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.003f), what + " の不透明度");
        }

        // 生成していない Prefab の部品。色・書体・角の半径の確認だけに使う（大きさ・位置は ShowAt4K の後に PartRect で測る）
        static Transform Part(string path) => Resources.Load<ResultView>("ResultView").transform.Find(path);

        // 描画しないカメラ（3840×2160 の RenderTexture 付き）に置いて、画面の実際の配置にする。
        // -nographics では描画先付きのカメラで描くと Unity が落ちるため、カメラは必ず enabled = false
        IEnumerator ShowAt4K()
        {
            yield return ShowAt(3840, 2160);
            var rect = ((RectTransform)view.transform).rect;
            Assert.That(rect.width, Is.EqualTo(3840f).Within(0.5f), "画面の幅");
            Assert.That(rect.height, Is.EqualTo(2160f).Within(0.5f), "画面の高さ");
        }

        // 指定の大きさの描画先を持つカメラに置いて、1 フレーム待つ（W81 の画面比の確認でも使う）
        IEnumerator ShowAt(int width, int height)
        {
            if (view == null) view = Object.Instantiate(Resources.Load<ResultView>("ResultView"));
            screen = new RenderTexture(width, height, 0);
            measure = new GameObject("Result Measure Camera", typeof(Camera)).GetComponent<Camera>();
            measure.enabled = false;
            measure.targetTexture = screen;
            view.GetComponent<GraphicRaycaster>().enabled = false;
            view.GetComponent<Canvas>().worldCamera = measure;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        // ShowAt4K で置いた画面の中での部品の矩形
        Rect PartRect(string path)
        {
            Assert.That(view, Is.Not.Null, "ShowAt4K を先に呼ぶ");
            var part = view.transform.Find(path);
            Assert.That(part, Is.Not.Null, path);
            return InView(view.transform, part);
        }

        // W86（#218）：上下の市松の帯と紺の線は、暗い厨房の背景だけにするため一時的に描かない。
        // 4つの部品（Awning・Awning Line・Checker・Checker Line）と絵の作り方は残し、ResultView の showBands を戻せば描かれる。
        // 部品の順番と大きさはそのままなので、背景・用紙・立ち絵・紙吹雪の位置と重なり順は変わらない。
        [UnityTest, Description("W75-01 / W86-05"), Category("W75"), Category("W86")]
        public IEnumerator W86_TopAndBottomBandsAreHiddenButTheirPartsRemainAndCanBeBroughtBack()
        {
            yield return ShowAt4K();
            // 画面に出した View の部品（Part は生成前の Prefab なので、描くかどうかは見ない）
            Transform Shown(string path) => view.transform.Find(path);
            var graphics = new Graphic[]
            {
                Shown("Awning").GetComponent<RawImage>(), Shown("Awning Line").GetComponent<Image>(),
                Shown("Checker").GetComponent<RawImage>(), Shown("Checker Line").GetComponent<Image>()
            };
            Assert.That(graphics, Is.All.Not.Null, "4つの部品は Prefab に残っている");
            // 既定では4つとも描かれない
            Assert.That(view.BandsVisible, Is.False);
            Assert.That(graphics.Select(graphic => graphic.enabled), Is.All.False, "既定では帯と線を描かない");

            // 部品の大きさ・色・絵は W75 のまま（高さ 64 の市松と下の線 6.4。下の帯は y982.8 の線から）
            Assert.That(PartRect("Awning").height, Is.EqualTo(128f).Within(0.01f));
            Assert.That(PartRect("Awning Line").height, Is.EqualTo(12.8f).Within(0.01f));
            Assert.That(PartRect("Checker").height, Is.EqualTo(184f).Within(0.01f));
            Assert.That(PartRect("Checker Line").height, Is.EqualTo(10.8f).Within(0.01f));
            foreach (var line in new[] { "Awning Line", "Checker Line" })
                AssertColor(Part(line).GetComponent<Image>().color, Ink, line);

            var awning = ResultArt.AwningPixels();
            var checker = ResultArt.CheckerPixels();
            Assert.That(awning[0], Is.EqualTo(new Color32(0xFF, 0x95, 0xA4, 255)), "上の帯の最初のマス");
            Assert.That(awning[awning.Length - 1], Is.EqualTo(new Color32(0xFF, 0xFD, 0xF7, 255)), "上の帯の次のマス");
            Assert.That(Part("Awning").GetComponent<RawImage>().uvRect.width, Is.EqualTo(3840f / 307.2f).Within(1e-3f), "1マス 153.6 で横に繰り返す");
            // 下の帯は 2 行。上の行は #FFFAF1 から、下の行は #FFDED6 から（画像は下の行から数える）
            Assert.That(checker[2], Is.EqualTo(new Color32(0xFF, 0xFA, 0xF1, 255)));
            Assert.That(checker[0], Is.EqualTo(new Color32(0xFF, 0xDE, 0xD6, 255)));
            Assert.That(((RawImage)graphics[0]).texture, Is.Not.Null, "絵は作ってある（戻したときにすぐ描ける）");
            Assert.That(((RawImage)graphics[2]).texture, Is.Not.Null);

            // 順番は変えない：帯2つ・線2つが、立ち絵・用紙より後ろの同じ場所に残っている
            int Index(string name) => Shown(name).GetSiblingIndex();
            foreach (var name in new[] { "Awning", "Awning Line", "Checker", "Checker Line" })
                Assert.That(Index(name), Is.LessThan(Index("PotStanding")), name + " は立ち絵より後ろ");
            Assert.That(Index("Awning Line"), Is.GreaterThan(Index("Awning")));
            Assert.That(Index("Checker Line"), Is.GreaterThan(Index("Checker")));

            // フラグを戻すと4つとも描かれ、もう一度止めると4つとも止まる
            view.SetBandsVisible(true);
            Assert.That(view.BandsVisible, Is.True);
            Assert.That(graphics.Select(graphic => graphic.enabled), Is.All.True, "戻すと帯と線を描く");
            view.SetBandsVisible(false);
            Assert.That(graphics.Select(graphic => graphic.enabled), Is.All.False);
        }

        [UnityTest, Description("W75-02"), Category("W75")]
        public IEnumerator PaperHasAShadowPlateAndAnInnerBorder()
        {
            yield return ShowAt4K();
            var prefab = Resources.Load<ResultView>("ResultView");
            // 用紙の外形は 960×948（枠は外形を変えずに内側へ 6.2）、影の板は同じ大きさを右下へ 10.5
            AssertRect(PartRect("Receipt"), Figma(480f, 78f, 1440f, 1026f), "用紙");
            AssertRect(PartRect("Shadow"), Figma(490.5f, 88.5f, 1450.5f, 1036.5f), "影の板");
            AssertRect(PartRect("Receipt/Face"), Figma(486.2f, 84.2f, 1433.8f, 1019.8f), "紙の面（枠の内側）");
            var shadow = Part("Shadow").GetComponent<Image>();
            var receipt = Part("Receipt").GetComponent<Image>();
            var face = Part("Receipt/Face").GetComponent<Image>();
            AssertColor(shadow.color, Ink, "影の板");
            AssertColor(receipt.color, Ink, "枠は #39239E");
            AssertColor(face.color, new Color32(0xFF, 0xFD, 0xFA, 255), "紙は #FFFDFA");
            Assert.That(prefab.RadiusOf(shadow), Is.EqualTo(54));
            Assert.That(prefab.RadiusOf(receipt), Is.EqualTo(54), "外形の角丸は 27");
            Assert.That(prefab.RadiusOf(face), Is.EqualTo(42), "枠の内側の角丸は 27 - 6.2 = 20.8");
            Assert.That(Part("Receipt/Stripe") == null, Is.True, "札の上端の縞はやめた");
        }

        [UnityTest, Description("W75-03"), Category("W75")]
        public IEnumerator ClipSitsOnTheTopEdgeOfThePaper()
        {
            yield return ShowAt4K();
            var prefab = Resources.Load<ResultView>("ResultView");
            var root = prefab.transform;
            var clip = root.Find("Clip");
            Assert.That(clip.GetSiblingIndex(), Is.GreaterThan(root.Find("Receipt").GetSiblingIndex()), "用紙より手前");
            AssertRect(PartRect("Clip/BoardBorder"), Figma(850f, 68f, 1070f, 116f), "金具の札（外形）");
            AssertRect(PartRect("Clip/BoardShadow"), Figma(850f, 74f, 1070f, 122f), "金具の影は真下 6");
            AssertRect(PartRect("Clip/BoardFace"), Figma(855.5f, 73.5f, 1064.5f, 110.5f), "金具の面（枠の内側）");
            AssertRect(PartRect("Clip/RingOuter"), Figma(928f, 42f, 992f, 86f), "楕円の輪");
            AssertRect(PartRect("Clip/HoleOuter"), Figma(947f, 53f, 973f, 69f), "輪の穴");
            Assert.That(prefab.RadiusOf(Part("Clip/BoardBorder").GetComponent<Image>()), Is.EqualTo(32));
            Assert.That(prefab.RadiusOf(Part("Clip/BoardFace").GetComponent<Image>()), Is.EqualTo(21));
            var tint = Part("Clip/BoardFace").GetComponent<GradientTint>();
            AssertColor(tint.StartColor, new Color32(0xFF, 0xEC, 0xAF, 255), "金具の面（上）");
            AssertColor(tint.EndColor, new Color32(0xFF, 0xD0, 0x56, 255), "金具の面（下）");
            AssertColor(Part("Clip/RingFill").GetComponent<Image>().color, new Color32(0xFF, 0xD0, 0x56, 255), "輪の色");
            // 留め具は dump の半径 6 の円（中心 (880,92) と (1040,92)）。Canvas では 2 倍の 24×24
            AssertRect(PartRect("Clip/RivetLeft"), Figma(874f, 86f, 886f, 98f), "左の留め具");
            AssertRect(PartRect("Clip/RivetRight"), Figma(1034f, 86f, 1046f, 98f), "右の留め具");
        }

        [UnityTest, Description("W75-04"), Category("W75")]
        public IEnumerator HeadingIsPopFontWithTwoPinkDottedLines()
        {
            yield return ShowAt4K();
            var title = Part("Receipt/Title").GetComponent<TMP_Text>();
            Assert.That(title.font.name, Is.EqualTo("Pop SDF"));
            AssertColor(title.color, Ink, "見出しの色");
            var lines = view.transform.Find("Receipt").Cast<Transform>().Where(t => t.name == "HeadingRule").ToArray();
            Assert.That(lines, Has.Length.EqualTo(2));
            // 太さ 3、線 10・間 8、色 #F27D9A（y222.5 と 232.5 の中心）
            AssertRect(InView(view.transform, lines[0]), Figma(553.3f, 221f, 1366.7f, 224f), "1本目の点線");
            AssertRect(InView(view.transform, lines[1]), Figma(553.3f, 231f, 1366.7f, 234f), "2本目の点線");
            foreach (var line in lines)
                AssertColor(line.GetComponent<RawImage>().color, new Color32(0xF2, 0x7D, 0x9A, 255), "点線の色");
        }

        [UnityTest, Description("W75-05"), Category("W75")]
        public IEnumerator ScoreBoxIsADiagonalGoldRoundedRectangle()
        {
            yield return ShowAt4K();
            var prefab = Resources.Load<ResultView>("ResultView");
            // 角丸四角（押せないもの）。外形 813.4×168、枠は外形を変えずに内側へ 4.8
            AssertRect(PartRect("Receipt/Total"), Figma(553.3f, 254f, 1366.7f, 422f), "得点の枠");
            AssertRect(PartRect("Receipt/Total/Face"), Figma(558.1f, 258.8f, 1361.9f, 417.2f), "得点の枠の面");
            AssertColor(Part("Receipt/Total").GetComponent<Image>().color, Ink, "得点の枠の色");
            Assert.That(prefab.RadiusOf(Part("Receipt/Total").GetComponent<Image>()), Is.EqualTo(50));
            Assert.That(prefab.RadiusOf(Part("Receipt/Total/Face").GetComponent<Image>()), Is.EqualTo(40));
            var tint = Part("Receipt/Total/Face").GetComponent<GradientTint>();
            AssertColor(tint.StartColor, new Color32(0xFF, 0xEC, 0xAF, 255), "得点の枠の面（上）");
            AssertColor(tint.EndColor, new Color32(0xFF, 0xD0, 0x56, 255), "得点の枠の面（下）");
            var label = Part("Receipt/Total/ScoreLabel").GetComponent<TMP_Text>();
            var score = Part("Receipt/Total/Score").GetComponent<TMP_Text>();
            Assert.That(label.font.name, Is.EqualTo("Pop SDF"));
            Assert.That(score.font.name, Is.EqualTo("HudNumber SDF"));
            Assert.That(label.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Left));
            Assert.That(score.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Right));
            Assert.That(PartRect("Receipt/Total/ScoreLabel").xMin, Is.LessThan(PartRect("Receipt/Total/Score").xMin));
        }

        [UnityTest, Description("W75-06"), Category("W75")]
        public IEnumerator FourRowsRunDownInOrderWithPopLabelsAndRightAlignedNumbers()
        {
            yield return ShowAt4K();
            var order = new[] { ("HighScoreLabel", "HighScore"), ("SuccessLabel", "Success"), ("FailureLabel", "Failure"), ("AverageQualityLabel", "AverageQuality") };
            float previous = float.MaxValue;
            foreach (var (labelName, valueName) in order)
            {
                var label = Part("Receipt/" + labelName).GetComponent<TMP_Text>();
                var value = Part("Receipt/" + valueName).GetComponent<TMP_Text>();
                Assert.That(label.font.name, Is.EqualTo("Pop SDF"), labelName);
                Assert.That(value.font.name, Is.EqualTo("HudNumber SDF"), valueName);
                Assert.That(label.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Left), labelName);
                Assert.That(value.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Right), valueName);
                var row = PartRect("Receipt/" + labelName);
                Assert.That(row.yMax, Is.LessThan(previous), "最高得点・成功数・失敗数・平均品質の順に下がる");
                Assert.That(PartRect("Receipt/" + valueName).center.y, Is.EqualTo(row.center.y).Within(0.5f), "項目名と数字は同じ高さ");
                Assert.That(PartRect("Receipt/" + valueName).xMax, Is.EqualTo(Figma(0f, 0f, 1366.7f, 0f).xMax).Within(0.5f), "数字の右端");
                previous = row.yMin;
            }
            // 行の間は 98 おき（y530・628・726・824）の薄紫の点線（太さ 4、線 8・間 8）
            var rules = view.transform.Find("Receipt").Cast<Transform>().Where(t => t.name == "Rule").ToArray();
            Assert.That(rules, Has.Length.EqualTo(4));
            for (int i = 0; i < rules.Length; i++)
            {
                AssertRect(InView(view.transform, rules[i]), Figma(553.3f, 528f + 98f * i, 1366.7f, 532f + 98f * i), "行の点線 " + i);
                AssertColor(rules[i].GetComponent<RawImage>().color, new Color32(0xE6, 0xDA, 0xF0, 255), "行の点線の色 " + i);
            }
        }

        [UnityTest, Description("W75-07"), Category("W75")]
        public IEnumerator ReturnButtonIsANormalCapsule()
        {
            yield return ShowAt4K();
            AssertRect(PartRect("Receipt/ReturnToTitle"), Figma(661.5f, 860f, 1258.5f, 966f), "タイトルへ戻る");
            var buttonSize = PartRect("Receipt/ReturnToTitle").size;
            Assert.That(buttonSize.x, Is.EqualTo(CapsuleArt.Width).Within(0.01f), "絵の大きさと同じ（幅）");
            Assert.That(buttonSize.y, Is.EqualTo(CapsuleArt.Height).Within(0.01f), "絵の大きさと同じ（高さ）");
            Assert.That(CapsuleArt.Radius * 2, Is.EqualTo(CapsuleArt.Height), "角の半径は高さの半分");
            var label = Part("Receipt/ReturnToTitle/BackLabel").GetComponent<TMP_Text>();
            Assert.That(label.font.name, Is.EqualTo("Pop SDF"));
            Assert.That(Part("Receipt/ReturnToTitle").Cast<Transform>().Select(t => t.name),
                Is.EqualTo(new[] { "Shadow", "Face", "Stripes", "Border", "BackLabel" }), "影・面・縞・枠・文字の順（別枠の光はやめた）");

            // 状態ごとの値（components）：通常・選択中・押下・無効
            var normal = CapsuleArt.StyleOf(CapsuleState.Normal);
            AssertColor(normal.FaceStart, new Color32(0xFF, 0xCA, 0x96, 255), "通常の面（左）");
            AssertColor(normal.FaceEnd, new Color32(0xF9, 0x9B, 0xB3, 255), "通常の面（右）");
            AssertColor(normal.Border, new Color32(0x3A, 0x22, 0xA6, 255), "通常の枠");
            Assert.That((normal.BorderWidth, normal.ShadowOffset, normal.StripeAlpha), Is.EqualTo((12, 16, 0.22f)));
            var focus = CapsuleArt.StyleOf(CapsuleState.Focus);
            AssertColor(focus.FaceStart, new Color32(0xFF, 0xD8, 0xA8, 255), "選択中の面（左）");
            AssertColor(focus.FaceEnd, new Color32(0xFF, 0x9E, 0xB8, 255), "選択中の面（右）");
            AssertColor(focus.Border, new Color32(0x3A, 0x22, 0xA6, 255), "選択中の枠（通常と同じ）");
            Assert.That((focus.BorderWidth, focus.ShadowOffset, focus.StripeAlpha), Is.EqualTo((12, 24, 0.28f)));
            // 押下（W86・W88）：選択中の面・縞と紺の文字を 85% の明るさにする。透明度は変えず、白は混ぜない。枠はふだんのまま、影の幅だけ 4 に縮む
            var pressed = CapsuleArt.StyleOf(CapsuleState.Pressed);
            AssertColor(pressed.FaceStart, Dimmed(new Color32(0xFF, 0xD8, 0xA8, 255)), "押下の面（左）");
            AssertColor(pressed.FaceEnd, Dimmed(new Color32(0xFF, 0x9E, 0xB8, 255)), "押下の面（右）");
            AssertColor(pressed.Label, Dimmed(new Color32(0x3A, 0x22, 0xA6, 255)), "押下の文字");
            AssertColor(pressed.Border, new Color32(0x3A, 0x22, 0xA6, 255), "押下の枠");
            Assert.That((pressed.BorderWidth, pressed.ShadowOffset, pressed.StripeAlpha), Is.EqualTo((12, 4, 0.28f)), "縞は選択中と同じ濃さ");
            Assert.That(pressed.StripeBrightness, Is.EqualTo(0.85f).Within(1e-6f), "縞の白も 85%");
            Assert.That(normal.StripeBrightness, Is.EqualTo(1f));
            Assert.That(focus.StripeBrightness, Is.EqualTo(1f));
            var disabled = CapsuleArt.StyleOf(CapsuleState.Disabled);
            AssertColor(disabled.FaceStart, new Color32(0xEA, 0xE7, 0xF4, 255), "無効の面（左）");
            AssertColor(disabled.FaceEnd, disabled.FaceStart, "無効は単色");
            AssertColor(disabled.Border, new Color32(0xA1, 0x9B, 0xC4, 255), "無効の枠");
            Assert.That((disabled.BorderWidth, disabled.ShadowOffset, disabled.StripeAlpha), Is.EqualTo((10, 0, 0f)), "無効は影も縞もない");
        }

        [Test, Description("W75-08"), Category("W75")]
        public void StripesAreClippedByTheCapsuleAndSlantedLikeTheMock()
        {
            int width = CapsuleArt.Width, height = CapsuleArt.Height;
            var pixels = CapsuleArt.StripePixels(width, height);
            float AlphaAt(int x, int row) => pixels[row * width + x].a / 255f;
            // 四隅はカプセルの外なので透明
            Assert.That(AlphaAt(0, 0), Is.Zero);
            Assert.That(AlphaAt(width - 1, height - 1), Is.Zero);
            float angle = CapsuleArt.StripeAngle * Mathf.Deg2Rad;
            float pitch = CapsuleArt.StripePitch * Mathf.Cos(angle);
            // 真ん中の高さで、4本目の縞の真ん中と、そのすぐ右の縞と縞の間
            float down = height * 0.5f;
            float XAt(float t, float y) => (t - Mathf.Sin(angle) * (y - CapsuleArt.StripeOrigin.y)) / Mathf.Cos(angle) + CapsuleArt.StripeOrigin.x;
            int onStripe = Mathf.RoundToInt(XAt(3 * pitch + CapsuleArt.StripeWidth * 0.5f, down) - 0.5f);
            int inGap = Mathf.RoundToInt(XAt(3 * pitch + CapsuleArt.StripeWidth + (pitch - CapsuleArt.StripeWidth) * 0.5f, down) - 0.5f);
            int row = height / 2;
            Assert.That(AlphaAt(onStripe, row), Is.EqualTo(1f).Within(0.02f), "縞の上");
            Assert.That(AlphaAt(inGap, row), Is.Zero.Within(0.02f), "縞と縞の間");
            // 縞は上ほど右へずれる（「/」の向き）。40 上の同じ縞は 40·tan26° 右
            int upper = Mathf.RoundToInt(XAt(3 * pitch + CapsuleArt.StripeWidth * 0.5f, down - 40f) - 0.5f);
            Assert.That(upper, Is.GreaterThan(onStripe));
            Assert.That(AlphaAt(upper, row + 40), Is.EqualTo(1f).Within(0.02f), "上へ 40 進むと縞は右へずれる");
        }

        [UnityTest, Description("W75-09"), Category("W75")]
        public IEnumerator NewRecordGlowsFollowTheScoreBoxAndTheHighScoreRow()
        {
            using var scope = Mount(new Handler { Latest = Second() });
            ((ResultPresenter)scope.Resolve<IInitializable>()).Initialize();
            yield return ShowAt4K();
            view.ApplyMotion(ResultMotion.End(5) + ResultRecordMotion.PayoffAt + 0.1f);
            Canvas.ForceUpdateCanvases();
            var root = view.transform;
            var total = InView(root, view.transform.Find("Receipt/Total"));
            var scoreGlow = InView(root, view.transform.Find(ScoreGlowPath));
            // 得点の枠の外へ 22 ずつ（外側の光る縁）
            AssertRect(scoreGlow, Rect.MinMaxRect(total.xMin - 22f, total.yMin - 22f, total.xMax + 22f, total.yMax + 22f), "得点の枠の光る縁");
            var label = InView(root, view.transform.Find("Receipt/HighScoreLabel"));
            var value = InView(root, view.transform.Find("Receipt/HighScore"));
            var highGlow = InView(root, view.transform.Find(HighScoreGlowPath));
            AssertRect(highGlow, Rect.MinMaxRect(label.xMin - 22f, label.yMin, value.xMax + 22f, value.yMax), "最高得点の行の光る縁");
            Assert.That(highGlow.yMin, Is.GreaterThanOrEqualTo(PartRect("Receipt/SuccessLabel").yMax - 0.5f), "次の行に食い込まない");
            // 札は用紙の右上で、見出しの文字・得点の枠と重ならない
            var stamp = InView(root, view.transform.Find(StampPath));
            var paper = Figma(480f, 78f, 1440f, 1026f);
            Assert.That(stamp.center.x, Is.GreaterThan(paper.center.x));
            Assert.That(stamp.center.y, Is.GreaterThan(paper.yMax - 300f));
            Assert.That(stamp.Overlaps(total), Is.False, "得点の枠");
            Assert.That(stamp.Overlaps(PartRect("Clip/BoardBorder")), Is.False, "金具");
        }

        [Test, Description("W75-10"), Category("W75")]
        public void DotsRepeatEvery108AndTheOldTicketStripeIsGone()
        {
            Assert.That(Resources.Load<ResultView>("ResultView").transform.Find("Dots").GetComponent<RawImage>().uvRect.width,
                Is.EqualTo(3840f / ResultArt.DotPitch).Within(1e-3f));
            Assert.That(typeof(ResultArt).GetMethod("TicketStripe", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic), Is.Null);
        }

        [UnityTest, Description("W75-11"), Category("W75")]
        public IEnumerator ButtonArtIsMadeWhenShownAndFreedWhenDestroyed()
        {
            int before = GeneratedArt();
            using (var scope = Mount(new Handler { Latest = First() }))
            {
                yield return null;
                var button = view.GetComponentInChildren<Button>();
                Assert.That(button.transform.Find("Face").GetComponent<Image>().sprite != null, Is.True, "面");
                Assert.That(button.transform.Find("Shadow").GetComponent<Image>().sprite != null, Is.True, "影");
                Assert.That(button.transform.Find("Border").GetComponent<Image>().sprite != null, Is.True, "枠");
                Assert.That(button.transform.Find("Stripes").GetComponent<RawImage>().texture != null, Is.True, "縞");
                foreach (var oval in view.transform.Find("Clip").GetComponentsInChildren<Image>().Where(i => i.name.StartsWith("Ring") || i.name.StartsWith("Hole") || i.name.StartsWith("Rivet")))
                    Assert.That(oval.sprite != null, Is.True, oval.name);
                foreach (var rule in view.transform.Find("Receipt").Cast<Transform>().Where(t => t.name == "Rule" || t.name == "HeadingRule"))
                    Assert.That(rule.GetComponent<RawImage>().texture != null, Is.True, rule.name);
                Assert.That(GeneratedArt(), Is.GreaterThan(before));
                Object.Destroy(view.gameObject);
                yield return null;
            }
            yield return null;
            Assert.That(view == null, Is.True);
            Assert.That(GeneratedArt(), Is.EqualTo(before), "作った Texture2D・Sprite をすべて破棄する");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Description("W23-03")]
        public IEnumerator DestroyingTheViewKeepsTheSharedStandingArt()
        {
            using (var scope = Mount(new Handler { Latest = Face(ResultFace.Happy) }))
            {
                scope.Resolve<IInitializable>().Initialize();
                var shown = new[] { Standing("PotStanding").sprite, Standing("FireStanding").sprite };
                Object.Destroy(view.gameObject);
                yield return null;
                Assert.That(view == null, Is.True);
                foreach (var sprite in shown)
                {
                    Assert.That(sprite != null, Is.True, "共有の Sprite を View と一緒に破棄しない");
                    Assert.That(sprite.texture != null, Is.True, "共有の Texture2D を View と一緒に破棄しない");
                }
            }
        }
    }
}
