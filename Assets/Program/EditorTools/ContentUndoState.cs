using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // 制作データの編集を Unity の Undo（Ctrl+Z、Mac では Cmd+Z）に載せる入れ物（制作データ管理設計書 13.5）。
    // 編集中の3ファイルを整形した文字列を持つ。アセットとしては保存しない（HideFlags.HideAndDontSave）
    public sealed class ContentUndoState : ScriptableObject
    {
        public string Balance = "";
        public string Visuals = "";
        public string Text = "";
    }
}
