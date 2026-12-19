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

        [UnityTest, Description("W55")]
        public IEnumerator ButtonReactsToHoverPressAndFocusByShape()
        {
            using var scope = Mount(new Handler { Latest = First() });
            yield return null;
            var button = view.GetComponentInChildren<Button>();
            var go = button.gameObject;
            var border = button.transform.Find("Border");
            float rest = border.localPosition.y;
            PointerEventData Pointer() => new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };

            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerEnterHandler);
            Assert.That(go.transform.localScale.x, Is.EqualTo(1.055f).Within(1e-4f), "載せると大きくなる");
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerDownHandler);
            Assert.That(go.transform.localScale.x, Is.EqualTo(0.96f).Within(1e-4f), "押すと小さくなる");
            Assert.That(border.localPosition.y, Is.LessThan(rest), "押すと面が下がり、影が見える幅が縮む");
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerUpHandler);
            Assert.That(go.transform.localScale.x, Is.EqualTo(1.055f).Within(1e-4f));
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerExitHandler);
            Assert.That(go.transform.localScale.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(border.localPosition.y, Is.EqualTo(rest).Within(1e-3f));

            var ring = button.transform.Find("Ring").gameObject;
            Assert.That(ring.activeSelf, Is.False);
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.selectHandler);
            Assert.That(ring.activeSelf, Is.False, "クリックで選ばれたときは枠を出さない");
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.deselectHandler);
            ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.selectHandler);
            Assert.That(ring.activeSelf, Is.True, "キーボードなどで選んだときは枠（形）を出す");
            ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.deselectHandler);
            Assert.That(ring.activeSelf, Is.False);

            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerEnterHandler);
            button.interactable = false;
            yield return null;
            Assert.That(go.transform.localScale.x, Is.EqualTo(1f).Within(1e-4f), "押せないボタンは反応しない");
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
                Assert.That(standing.GetSiblingIndex(), Is.GreaterThan(Index("Awning Line")), standing.name);
                Assert.That(standing.GetSiblingIndex(), Is.LessThan(Index("Shadow")), standing.name);
                Assert.That(standing.GetSiblingIndex(), Is.LessThan(Index("Receipt")), standing.name);
            }
            Assert.That(pot.GetSiblingIndex(), Is.LessThan(fire.GetSiblingIndex()));

            void CheckRect(Transform standing, float minX, float maxX)
            {
                var rect = (RectTransform)standing;
                Assert.That(rect.anchorMin.x, Is.EqualTo(minX).Within(1e-4f), standing.name);
                Assert.That(rect.anchorMin.y, Is.EqualTo(-0.03f).Within(1e-4f), standing.name);
                Assert.That(rect.anchorMax.x, Is.EqualTo(maxX).Within(1e-4f), standing.name);
                Assert.That(rect.anchorMax.y, Is.EqualTo(0.74f).Within(1e-4f), standing.name);
                Assert.That(rect.pivot.x, Is.EqualTo(0.5f).Within(1e-4f), standing.name);
                // 縦横比を保つ余白は pivot に寄るので、下端にそろえるには 0 にする。
                Assert.That(rect.pivot.y, Is.EqualTo(0f).Within(1e-4f), standing.name);
                Assert.That(rect.sizeDelta, Is.EqualTo(Vector2.zero), standing.name);
                Assert.That(rect.anchoredPosition, Is.EqualTo(Vector2.zero), standing.name);
                var image = standing.GetComponent<Image>();
                Assert.That(image.preserveAspect, Is.True, standing.name);
                Assert.That(image.raycastTarget, Is.False, standing.name);
                Assert.That(image.sprite == null, Is.True, standing.name + " が画像ファイルを直接参照している");
            }
            CheckRect(pot, 0.015f, 0.355f);
            CheckRect(fire, 0.645f, 0.985f);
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
