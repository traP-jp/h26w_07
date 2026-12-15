#if UNITY_EDITOR
using System.Collections;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    // 手動確認用のシーン（W16-03〜05）が、本物の HUD・停止メニューの Prefab と Presenter で組み上がること。
    public sealed class HudViewCheckSceneTests
    {
        const string ScenePath = "Assets/Tests/PlayMode/HudViewCheck/HudViewCheck.unity";

        [UnityTest]
        public IEnumerator 検証用シーンでHUDと停止メニューが組み上がり_代役の値が表示される()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            var scope = Object.FindAnyObjectByType<HudViewCheckScope>();
            Assert.That(scope, Is.Not.Null);
            Assert.That(scope.Container.Resolve<HudPresenter>(), Is.Not.Null);
            Assert.That(scope.Container.Resolve<PauseMenuPresenter>(), Is.Not.Null);

            var hud = scope.Container.Resolve<HudView>();
            Assert.That(hud.SetPowerText.text, Is.EqualTo("80%"), "代役の初期値（設定 80%）が出ている");
            Assert.That(hud.Card.activeSelf, Is.True);
            Assert.That(hud.ActiveRows().Count, Is.EqualTo(2));
            Assert.That(scope.Container.Resolve<PauseMenuView>().IsVisible, Is.False, "営業中はメニューを出さない");
            Assert.That(Camera.main, Is.Not.Null);
            Assert.That(hud.Canvas.worldCamera, Is.SameAs(Camera.main), "HUD のキャンバスにシーンのカメラが入る");
            Assert.That(scope.Container.Resolve<PauseMenuView>().Canvas.worldCamera, Is.SameAs(Camera.main));
            Assert.That(hud.Canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
        }

        // 後のテストに検証用シーンの HUD を残さない
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            var empty = SceneManager.CreateScene("HudViewCheckSceneTests.Empty");
            var check = SceneManager.GetSceneByPath(ScenePath);
            SceneManager.SetActiveScene(empty);
            if (check.IsValid() && check.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(check);
            }
        }
    }
}
#endif
