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
    // 手動確認用のシーン（W14-03・04）が、本物の Model・Presenter・View・画像取得サービスで組み上がること。
    public sealed class BoardViewCheckSceneTests
    {
        const string ScenePath = "Assets/Tests/PlayMode/BoardViewCheck/BoardViewCheck.unity";

        [UnityTest]
        public IEnumerator 検証用シーンで盤面が組み上がり_未納の画像はダミーで表示される()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            var scope = Object.FindAnyObjectByType<BoardViewCheckScope>();
            Assert.That(scope, Is.Not.Null);
            var presenter = scope.Container.Resolve<BoardPresenter>();

            Assert.That(presenter.TryGetView("pot", out var pot), Is.True);
            var art = pot.transform.Find(EntityView.VisualName).Find(EntityView.ArtName);
            Assert.That(art.GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("kitchen.pot"), "未割当の鍋はダミー");
            var content = art.Find(EntityView.ContentName).GetComponent<SpriteRenderer>();
            Assert.That(content.sprite.name, Is.EqualTo("dish.fried_rice.cooking"), "ファイルが無い料理はダミーで出る");
            Assert.That(presenter.TryGetView("fire", out _), Is.True);

            var field = Object.FindAnyObjectByType<FieldAuthoring>().GetComponent<EntityView>();
            var fieldArt = field.transform.Find(EntityView.VisualName).Find(EntityView.ArtName).GetComponent<SpriteRenderer>();
            Assert.That(fieldArt.sprite.name, Is.EqualTo("field.board"), "調理台は未割当なのでダミー");
            Assert.That(fieldArt.sortingLayerName, Is.EqualTo(SortingLayers.Field));
        }
    }
}
#endif
