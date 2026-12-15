using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // 調整ウィンドウ（制作データ管理設計書 13.4）。今は未保存の変更の一覧と、保存・取り消しだけを持つ。
    // 料理の数値・画像の割り当て・文言を編集するタブは W39（#79）で足す
    public sealed class ContentWindow : EditorWindow
    {
        public const string MenuRoot = "パラメータ・画像の調整/";
        const string Title = "パラメータ・画像・文言";

        Vector2 scroll;

        [MenuItem(MenuRoot + "調整ウィンドウを開く", priority = 0)]
        public static void Open()
        {
            GetWindow<ContentWindow>(Title).Show();
        }

        void OnEnable() => ContentStore.Changed += Repaint;

        void OnDisable() => ContentStore.Changed -= Repaint;

        void OnGUI()
        {
            if (ContentStore.Current == null)
            {
                EditorGUILayout.HelpBox("制作データを読めない: " + ContentStore.LoadError, MessageType.Error);
                if (GUILayout.Button("読み込み直す")) ContentStore.Reload();
                return;
            }
            if (ContentStore.HasExternalChange)
            {
                EditorGUILayout.HelpBox("未保存の変更があるあいだに、ファイルが外部で変更された。" +
                    "このまま保存すると外部の変更を上書きするので、保存は止めている。", MessageType.Warning);
                if (GUILayout.Button("ファイルから読み込み直す（未保存の変更は捨てる）") && ConfirmDiscard())
                    ContentStore.Reload();
            }

            var changes = ContentStore.PendingChanges;
            EditorGUILayout.LabelField($"未保存の変更 {changes.Count} 件", EditorStyles.boldLabel);
            PendingChange save = null;
            PendingChange revert = null;
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                foreach (var change in changes)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(change.ToString());
                        if (GUILayout.Button("保存", GUILayout.Width(48))) save = change;
                        if (GUILayout.Button("戻す", GUILayout.Width(48))) revert = change;
                    }
                }
            }
            using (new EditorGUI.DisabledScope(changes.Count == 0))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("すべて保存")) ContentStore.SaveAll();
                if (GUILayout.Button("すべて取り消し") && ConfirmDiscard()) ContentStore.Reload();
            }
            // 一覧を描き終えてから変える
            if (save != null) ContentStore.SaveChange(save);
            if (revert != null) ContentStore.RevertChange(revert);
        }

        public static bool ConfirmDiscard()
        {
            return EditorUtility.DisplayDialog("未保存の変更を取り消す",
                $"未保存の変更 {ContentStore.PendingChanges.Count} 件を取り消して、ファイルの内容に戻しますか？",
                "取り消す", "キャンセル");
        }
    }
}
