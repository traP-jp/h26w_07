using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // 未保存の変更があるあいだ、Scene ビュー左上に件数と「一覧を開く」「すべて保存」「すべて取り消し」を出す（制作データ管理設計書 13.4）
    [InitializeOnLoad]
    public static class ContentSceneBar
    {
        static readonly Rect BarRect = new Rect(10f, 10f, 420f, 26f);

        static ContentSceneBar()
        {
            SceneView.duringSceneGui += OnSceneGUI;
        }

        static void OnSceneGUI(SceneView view)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !ContentStore.AnyDirty) return;
            Handles.BeginGUI();
            using (new GUILayout.AreaScope(BarRect, GUIContent.none, EditorStyles.helpBox))
            using (new GUILayout.HorizontalScope())
            {
                var style = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = Color.yellow } };
                GUILayout.Label($"未保存 {ContentStore.PendingChanges.Count} 件", style, GUILayout.Width(90));
                if (GUILayout.Button("一覧を開く", GUILayout.Width(80))) ContentWindow.Open();
                if (GUILayout.Button("すべて保存", GUILayout.Width(80))) ContentStore.SaveAll();
                if (GUILayout.Button("すべて取り消し", GUILayout.Width(100)) && ContentWindow.ConfirmDiscard())
                    ContentStore.Reload();
            }
            Handles.EndGUI();
        }
    }
}
