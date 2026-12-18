using System.Collections;
using System.Linq;
using System.Reflection;
using Hackathon26Win07.Start;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // タイトルの登場の動き（モック案F）の再生と後始末。見た目の値（座標・色）は固定しない。
    public sealed class StartIntroTests
    {
        const string GeneratedName = "StartView Generated";

        GameObject cameraObject;
        GameObject parent;
        StartView view;
        StartView prefab;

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
            if (cameraObject != null) Object.Destroy(cameraObject);
        }

        // Awake より前に登場の有無を決める（Start シーンの置き場所と同じ設定にする）。
        void Mount(bool playIntro)
        {
            parent = new GameObject("Inactive title");
            parent.SetActive(false);
            view = Object.Instantiate(prefab, parent.transform, false);
            typeof(StartView).GetField("playIntro", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(view, playIntro);
            parent.SetActive(true);
        }

        RectTransform Part(string name) => view.GetComponentsInChildren<RectTransform>(true).Single(item => item.name == name);
        RectTransform PrefabPart(string name) => prefab.GetComponentsInChildren<RectTransform>(true).Single(item => item.name == name);
        // 登場の後は Prefab の置き場所に戻る（小数の丸めは許す）。
        void AssertSamePosition(string name) =>
            Assert.That(Vector2.Distance(Part(name).anchoredPosition, PrefabPart(name).anchoredPosition), Is.LessThan(0.01f), name);

        CanvasGroup Group(string name) => Part(name).GetComponent<CanvasGroup>();

        [UnityTest]
        public IEnumerator IntroStartsOffstageAndSettlesAtThePrefabLayout()
        {
            Mount(true);
            yield return null;
            var logoRest = PrefabPart("LogoSlide").anchoredPosition;
            Assert.That(Part("LogoSlide").anchoredPosition.x, Is.LessThan(logoRest.x - 1000f), "ロゴは左の外から入る");
            Assert.That(Group("ScorePanel").alpha, Is.Zero);
            Assert.That(Group("PlayPop").alpha, Is.Zero);
            Assert.That(Group("SettingsPop").alpha, Is.Zero);

            yield return new WaitForSecondsRealtime(2.2f);
            foreach (var name in new[] { "LogoSlide", "FireDash", "PotDash" })
            {
                AssertSamePosition(name);
                Assert.That(Part(name).localRotation.eulerAngles.z % 360f, Is.EqualTo(0f).Within(0.01f), name);
            }
            foreach (var name in new[] { "ScorePanel", "PlayPop", "SettingsPop" })
            {
                Assert.That(Group(name).alpha, Is.EqualTo(1f), name);
                Assert.That(Group(name).transform.localScale, Is.EqualTo(Vector3.one), name);
            }
        }

        [UnityTest]
        public IEnumerator ClosingTheSettingsDoesNotReplayTheIntro()
        {
            Mount(true);
            yield return new WaitForSecondsRealtime(2.2f);
            // 設定を開く間は表示を隠し、閉じると戻す。
            var menu = Part("Menu").gameObject;
            menu.SetActive(false);
            yield return null;
            menu.SetActive(true);
            yield return null;
            AssertSamePosition("LogoSlide");
            foreach (var name in new[] { "ScorePanel", "PlayPop", "SettingsPop" })
                Assert.That(Group(name).alpha, Is.EqualTo(1f), name);
        }

        [UnityTest]
        public IEnumerator WithoutTheIntroTheFinalLayoutShowsFromTheFirstFrame()
        {
            Mount(false);
            yield return null;
            AssertSamePosition("LogoSlide");
            foreach (var name in new[] { "ScorePanel", "PlayPop", "SettingsPop" })
                Assert.That(Group(name).alpha, Is.EqualTo(1f), name);
        }

        [UnityTest]
        public IEnumerator GeneratedArtIsDestroyedWithTheView()
        {
            int before = Resources.FindObjectsOfTypeAll<Texture2D>().Count(texture => texture.name == GeneratedName);
            Mount(false);
            yield return null;
            Assert.That(Resources.FindObjectsOfTypeAll<Texture2D>().Count(texture => texture.name == GeneratedName), Is.GreaterThan(before));
            Object.Destroy(parent);
            yield return null;
            Assert.That(Resources.FindObjectsOfTypeAll<Texture2D>().Count(texture => texture.name == GeneratedName), Is.EqualTo(before));
            Assert.That(Resources.FindObjectsOfTypeAll<Sprite>().Count(sprite => sprite.name == GeneratedName), Is.Zero);
        }
    }
}
