using System;
using UnityEngine.UIElements;

namespace Hackathon26Win07.EditorTools
{
    // 外部更新の通知と保存直前の拒否のどちらでも、該当ファイルにこの警告を置く。
    // 再読込を明示的に選ぶまでは、編集中の値にもディスクにも触れない。
    public sealed class ContentConflictNotice : VisualElement
    {
        public ContentConflictNotice(string file, Action reload)
        {
            Add(new HelpBox(
                $"{file} は外部で変更されました。上書きせず保存を保留しています。\n" +
                "再読込すると、料理・画像・文言のすべての未保存の編集を破棄し、全ファイルを読み直します。",
                HelpBoxMessageType.Warning));
            Add(new Button(RemoveFromHierarchy) { text = "再読込をキャンセル", name = "cancel" });
            Add(new Button(() =>
            {
                reload();
                RemoveFromHierarchy();
            }) { text = "未保存の編集をすべて破棄して再読込", name = "reload" });
        }
    }
}
