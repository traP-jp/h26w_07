using System;
using System.Linq;
using Hackathon26Win07.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.EditMode
{
    // B14（#134）。プレビューの子がシーンと Prefab のファイルに保存されていないかの検査（制作データ管理設計書 13.2）
    [Category("B14")]
    public sealed class PreviewSaveCheckTests
    {
        const string FolderPrefix = "Assets/Tests/EditMode/B14_";

        [TestCase("  m_Name: __visual\n", new[] { "__visual" })]
        [TestCase("  m_Name: __shadow\n", new[] { "__shadow" })]
        [TestCase("  m_Name: __port3\n", new[] { "__port" })]
        [TestCase("m_Name: __port0\nm_Name: __shadow\nm_Name: __visual\n", new[] { "__visual", "__shadow", "__port" })]
        [TestCase("  m_Name: Pot\n", new string[0])]
        [Description("B14-15")]
        public void 検査は3つの名前を見つける(string text, string[] expected)
        {
            Assert.That(PreviewSaveCheck.FindNames(text), Is.EquivalentTo(expected));
        }

        [Test, Description("B14-16")]
        public void 検査はシーンとPrefabのファイルを調べる()
        {
            // Test Runner が用意する空の無題シーンでは Additive で新規作成できない
            var active = SceneManager.GetActiveScene();
            bool empty = SceneManager.sceneCount == 1 && active.path == "" && !active.isDirty;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                empty ? NewSceneMode.Single : NewSceneMode.Additive);
            var folder = AssetDatabase.GUIDToAssetPath(
                AssetDatabase.CreateFolder("Assets/Tests/EditMode", "B14_" + Guid.NewGuid().ToString("N")));
            Assert.That(folder, Does.StartWith(FolderPrefix));
            try
            {
                GameObject Create(string name)
                {
                    var instance = new GameObject(name);
                    SceneManager.MoveGameObjectToScene(instance, scene);
                    return instance;
                }
                void SavePrefab(string childName, string path)
                {
                    var root = Create("Root");
                    Create(childName).transform.SetParent(root.transform, false);
                    Assert.That(PrefabUtility.SaveAsPrefabAsset(root, path), Is.Not.Null);
                    Object.DestroyImmediate(root);
                }
                SavePrefab("__visual", $"{folder}/bad.prefab");
                SavePrefab("Art", $"{folder}/good.prefab");
                Create("__port0");
                Assert.That(EditorSceneManager.SaveScene(scene, $"{folder}/bad.unity"), Is.True);

                Assert.That(PreviewSaveCheck.FindInProject(folder).OrderBy(x => x, StringComparer.Ordinal),
                    Is.EqualTo(new[] { $"{folder}/bad.prefab: __visual", $"{folder}/bad.unity: __port" }));
            }
            finally
            {
                if (SceneManager.sceneCount == 1)
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                else
                    EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.DeleteAsset(folder);
            }
        }
    }
}
