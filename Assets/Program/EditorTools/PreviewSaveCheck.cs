using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hackathon26Win07.Game.TypeIII;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // プレビューの子がシーンと Prefab のファイルに保存されていないかを調べる（制作データ管理設計書 13.2）。
    // 保存済みのファイルから名前の候補を拾う。手動配置の同名オブジェクトも含む。
    static class PreviewSaveCheck
    {
        static readonly string[] Names = { EntityView.VisualName, EntityView.ShadowName, EditorPreview.PortPrefix };

        internal static IReadOnlyList<string> FindNames(string fileText) =>
            Names.Where(name => fileText.Contains(name, StringComparison.Ordinal)).ToList();

        // 見つかったものを「パス: 名前, 名前」の形で返す
        internal static IReadOnlyList<string> FindInProject(string folder = "Assets")
        {
            var found = new List<string>();
            var paths = AssetDatabase.FindAssets("t:Scene t:Prefab", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct()
                // t:Prefab はモデル（fbx など）も返す
                .Where(path => path.EndsWith(".unity", StringComparison.Ordinal) || path.EndsWith(".prefab", StringComparison.Ordinal));
            foreach (var path in paths)
            {
                var names = FindNames(File.ReadAllText(path));
                if (names.Count > 0) found.Add($"{path}: {string.Join(", ", names)}");
            }
            return found;
        }

        [MenuItem(ContentWindow.MenuRoot + "プレビューが保存されていないか確認")]
        static void Run()
        {
            const string title = "プレビューの保存の確認";
            var found = FindInProject();
            if (found.Count == 0)
            {
                const string message = "シーンと Prefab のファイルに、プレビューの絵は保存されていません。";
                Debug.Log("[Preview] " + message);
                EditorUtility.DisplayDialog(title, message, "OK");
                return;
            }
            var problem = "プレビューで使う名前を含むファイルがあります。\n" +
                "手で配置した同名のオブジェクトも検出します。名前だけで削除せず、配置元を確認してください。\n" +
                string.Join("\n", found);
            Debug.LogError("[Preview] " + problem);
            EditorUtility.DisplayDialog(title, problem, "OK");
        }
    }
}
