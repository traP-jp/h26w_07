using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Start;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // タイトルの登場の動き（モック案F）の再生・入力・後始末。見た目の値（座標・色）は固定しない。
    // 待つときは実時間の固定待ちにせず、登場が終わる条件を1フレームずつ待つ（遅い環境でも落ちないように）。
    public sealed class StartIntroTests
    {
        const string GeneratedName = "StartView Generated";
        // 条件待ちの上限（実時間の秒）。超えたら固まったと見なして失敗にする。
        const float WaitLimitSeconds = 30f;

        static readonly string[] Pops = { "ScorePanel", "PracticePop", "PlayPop", "SettingsPop", "HowToPlayPop" };

        GameObject cameraObject;
        GameObject parent;
        StartView view;
        StartView prefab;
        StartViewTests.TitleContent content;
        IObjectResolver scope;

        [SetUp]
        public void SetUp()
        {
            if (Camera.main == null)
                cameraObject = new GameObject("Start Intro Test Camera", typeof(Camera)) { tag = "MainCamera" };
            prefab = Resources.Load<StartView>("StartView");
            Assert.That(prefab, Is.Not.Null);
        }

        [TearDown]
        public void TearDown()
        {
            if (parent != null) Object.Destroy(parent);
            scope?.Dispose();
            scope = null;
            content?.Dispose();
            content = null;
            if (cameraObject != null) Object.Destroy(cameraObject);
        }

        // Awake より前に登場の有無を決める（Start シーンの置き場所と同じ設定にする）。
        // handler を渡すと、本番と同じ Presenter をつなぐ（開始・設定の操作と、設定から戻るときの表示の入口を通すため）。
        void Mount(bool playIntro, IStartHandler handler = null)
        {
            parent = new GameObject("Inactive title");
            parent.SetActive(false);
            view = Object.Instantiate(prefab, parent.transform, false);
            typeof(StartView).GetField("playIntro", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(view, playIntro);
            if (handler != null)
            {
                content = new StartViewTests.TitleContent();
                var builder = new ContainerBuilder();
                builder.RegisterInstance(handler);
                builder.RegisterInstance<IAudioPlayer>(new RecordingSePlayer());
                builder.RegisterInstance(content).As<ISpriteResolver, IUiTextReader>();
                builder.RegisterStartView(view);
                scope = builder.Build();
            }
            parent.SetActive(true);
        }

        RectTransform Part(string name) => view.GetComponentsInChildren<RectTransform>(true).Single(item => item.name == name);
        RectTransform PrefabPart(string name) => prefab.GetComponentsInChildren<RectTransform>(true).Single(item => item.name == name);
        // 登場の後は Prefab の置き場所に戻る（小数の丸めは許す）。
        void AssertSamePosition(string name) =>
            Assert.That(Vector2.Distance(Part(name).anchoredPosition, PrefabPart(name).anchoredPosition), Is.LessThan(0.01f), name);

        CanvasGroup Group(string name) => Part(name).GetComponent<CanvasGroup>();

        // 出きった姿（透明でなく、元の大きさ）。行き過ぎて戻る途中の「ほぼ 1」を出きったと見なさないよう、厳密に比べる。
        bool IsShown(string name)
        {
            var scale = Group(name).transform.localScale;
            return Group(name).alpha == 1f && scale.x == 1f && scale.y == 1f;
        }

        bool AllShown() => Pops.All(IsShown);

        // 登場が終わるまで、1フレームずつ進めて待つ。
        IEnumerator WaitForIntroEnd()
        {
            float limit = Time.realtimeSinceStartup + WaitLimitSeconds;
            while (!AllShown())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit), "登場が終わりませんでした。");
                yield return null;
            }
        }

        void AssertFinalLayout()
        {
            foreach (var name in new[] { "LogoSlide", "FireDash", "PotDash" })
            {
                AssertSamePosition(name);
                Assert.That(Part(name).localRotation.eulerAngles.z % 360f, Is.EqualTo(0f).Within(0.01f), name);
            }
            foreach (var name in Pops)
            {
                Assert.That(Group(name).alpha, Is.EqualTo(1f), name);
                Assert.That(Group(name).transform.localScale, Is.EqualTo(Vector3.one), name);
            }
        }

        Button FindButton(string name) => view.GetComponentsInChildren<Button>(true).Single(item => item.name == name);

        // ボタンの中心に、実際のポインター操作が届くか（登場の途中は届かない）。
        bool Reaches(Button button, out PointerEventData pointer)
        {
            var rect = (RectTransform)button.transform;
            var camera = view.GetComponent<Canvas>().worldCamera;
            var center = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            Assert.That(camera.pixelRect.Contains(center), Is.True, button.name);
            pointer = new PointerEventData(EventSystem.current) { position = center };
            var hits = new List<RaycastResult>();
            view.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            return hits.Count > 0 && hits[0].gameObject == button.gameObject;
        }

        void Press(string name)
        {
            var button = FindButton(name);
            Assert.That(Reaches(button, out var pointer), Is.True, name);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        // 登場中にも設定の開閉通知が届いた場合の演出だけを調べる。
        void OpenSettingsDuringIntro()
        {
            var settings = FindButton("Settings");
            Assert.That(settings.IsInteractable(), Is.False);
            Assert.That(Group("SettingsPop").blocksRaycasts, Is.False);
            settings.onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator IntroStartsOffstageAndSettlesAtThePrefabLayout()
        {
            Mount(true);
            yield return null;
            var logoRest = PrefabPart("LogoSlide").anchoredPosition;
            Assert.That(Part("LogoSlide").anchoredPosition.x, Is.LessThan(logoRest.x - 1000f), "ロゴは左の外から入る");
            Assert.That(Group("ScorePanel").alpha, Is.Zero);
            Assert.That(Group("PracticePop").alpha, Is.Zero);
            Assert.That(Group("PlayPop").alpha, Is.Zero);
            Assert.That(Group("SettingsPop").alpha, Is.Zero);
            Assert.That(Group("HowToPlayPop").alpha, Is.Zero);

            yield return WaitForIntroEnd();
            AssertFinalLayout();
        }

        [UnityTest]
        public IEnumerator ButtonsCannotBePressedUntilTheyAreShown()
        {
            using var handler = new StartViewTests.Handler(850);
            Mount(true, handler);
            yield return null;
            Assert.That(Group("PlayPop").alpha, Is.Zero, "最初のフレームはまだ出ていない");

            int hidden = 0;
            float limit = Time.realtimeSinceStartup + WaitLimitSeconds;
            while (!AllShown())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit), "登場が終わりませんでした。");
                Assert.That(Group("HowToPlayPop").alpha, Is.EqualTo(Group("SettingsPop").alpha));
                Assert.That(Part("HowToPlayPop").localScale, Is.EqualTo(Part("SettingsPop").localScale));
                Assert.That(Group("PracticePop").alpha, Is.EqualTo(Group("SettingsPop").alpha));
                Assert.That(Part("PracticePop").localScale, Is.EqualTo(Part("SettingsPop").localScale));
                foreach (var name in new[] { "Play", "Settings", "HowToPlay", "Practice" })
                {
                    // 透明・縮小中のボタンは押せず、出きったら押せる。
                    bool shown = IsShown(name + "Pop");
                    Assert.That(Reaches(FindButton(name), out _), Is.EqualTo(shown), $"{name}（出きった: {shown}）");
                    var button = FindButton(name);
                    Assert.That(button.IsInteractable(), Is.EqualTo(shown), name);
                    if (shown) continue;
                    hidden++;
                    ExecuteEvents.Execute(button.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                    Assert.That(handler.OpenCalls, Is.Zero);
                    Assert.That(handler.StartCalls, Is.Zero);
                    Assert.That(view.transform.Find("HowToPlayOverlay"), Is.Null);
                }
                yield return null;
            }
            Assert.That(hidden, Is.Positive, "出る前のフレームを確かめられていない");

            // 出きった後は、本番の Presenter まで操作が届く。
            Press("HowToPlay");
            yield return null;
            Press("Close");
            yield return null;
            AssertFinalLayout();
            Press("Settings");
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
            handler.Score.ForceNotify();
            yield return null;
            Press("Play");
            Assert.That(handler.StartCalls, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MovingUpFromPlayWaitsUntilTheUpperButtonsAreReady()
        {
            Mount(true);
            var play = FindButton("Play");
            var settings = FindButton("Settings");
            var howToPlay = FindButton("HowToPlay");
            var practice = FindButton("Practice");
            var events = EventSystem.current;
            // 開始と上段の登場完了の差は約 0.06 秒。開始が押せる最初のフレームで移動を送る。
            float limit = Time.realtimeSinceStartup + WaitLimitSeconds;
            while (!play.IsInteractable())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit), "開始が押せる状態になりません。");
                yield return null;
            }
            Assert.That(settings.IsInteractable(), Is.False);
            Assert.That(howToPlay.IsInteractable(), Is.False);
            Assert.That(practice.IsInteractable(), Is.False);
            play.Select();
            MoveUp();
            Assert.That(events.currentSelectedGameObject, Is.SameAs(play.gameObject));

            yield return WaitForIntroEnd();
            Assert.That(settings.IsInteractable() && howToPlay.IsInteractable() && practice.IsInteractable(), Is.True);
            MoveUp();
            Assert.That(events.currentSelectedGameObject, Is.SameAs(settings.gameObject));
            Assert.That(settings.FindSelectableOnRight(), Is.SameAs(howToPlay));
            MoveUp();
            Assert.That(events.currentSelectedGameObject, Is.SameAs(practice.gameObject));

            void MoveUp()
            {
                var move = new AxisEventData(events) { moveDir = MoveDirection.Up, moveVector = Vector2.up };
                Assert.That(ExecuteEvents.Execute(events.currentSelectedGameObject, move, ExecuteEvents.moveHandler), Is.True);
            }
        }

        [UnityTest]
        public IEnumerator ClosingTheSettingsDoesNotReplayTheIntro()
        {
            using var handler = new StartViewTests.Handler(850);
            Mount(true, handler);
            yield return WaitForIntroEnd();

            // 実際に設定を開き、閉じたときと同じ入口（最高得点が届く）で操作を戻す。タイトルは設定中も消えない。
            Press("Settings");
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
            for (int i = 0; i < 3; i++)
            {
                yield return null;
                Assert.That(Part("Menu").gameObject.activeInHierarchy, Is.True);
                AssertFinalLayout();
            }
            handler.Score.ForceNotify();
            for (int i = 0; i < 3; i++)
            {
                yield return null;
                AssertFinalLayout();
            }
            Press("Play");
            Assert.That(handler.StartCalls, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator OpeningTheSettingsMidwayNeitherStopsNorRestartsTheIntro()
        {
            using var handler = new StartViewTests.Handler(850);
            Mount(true, handler);
            // 最高得点の帯が出始めた（登場の途中）。
            float limit = Time.realtimeSinceStartup + WaitLimitSeconds;
            while (Group("ScorePanel").alpha <= 0f)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit), "登場が進みませんでした。");
                yield return null;
            }
            Assert.That(AllShown(), Is.False, "途中で開くつもりが、登場が終わっている");

            OpenSettingsDuringIntro();
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
            yield return null;
            handler.Score.ForceNotify();
            yield return null;
            Assert.That(Group("ScorePanel").alpha, Is.Positive, "戻ったときに登場をやり直している");

            yield return WaitForIntroEnd();
            AssertFinalLayout();
        }

        [UnityTest]
        public IEnumerator WithoutTheIntroTheFinalLayoutShowsFromTheFirstFrame()
        {
            Mount(false);
            yield return null;
            AssertFinalLayout();
        }

        [UnityTest]
        public IEnumerator GeneratedArtIsDestroyedWithTheView()
        {
            // 他のテストや読み込み済みのシーンが作った同名の物があっても落ちないよう、前後の差で見る。
            int textures = CountTextures();
            int sprites = CountSprites();
            using var handler = new StartViewTests.Handler(850);
            Mount(false, handler);
            yield return null;
            Assert.That(CountTextures(), Is.GreaterThan(textures));
            Assert.That(CountSprites(), Is.GreaterThan(sprites));
            int beforePanel = CountSprites();
            Press("HowToPlay");
            yield return null;
            int withPanel = CountSprites();
            Assert.That(withPanel, Is.GreaterThan(beforePanel));
            Press("CloseX");
            Press("HowToPlay");
            Assert.That(CountSprites(), Is.EqualTo(withPanel));
            Object.Destroy(parent);
            yield return null;
            yield return null;
            Assert.That(CountTextures(), Is.EqualTo(textures));
            Assert.That(CountSprites(), Is.EqualTo(sprites));
        }

        static int CountTextures() => Resources.FindObjectsOfTypeAll<Texture2D>().Count(texture => texture.name == GeneratedName);
        static int CountSprites() => Resources.FindObjectsOfTypeAll<Sprite>().Count(sprite => sprite.name == GeneratedName);
    }
}
