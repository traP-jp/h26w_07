using System;
using UnityEngine.UIElements;

namespace Hackathon26Win07.EditorTools
{
    // 外部更新の通知と保存直前の拒否のどちらでも、該当ファイルにこの警告を置く。
    // 再読込を明示的に選ぶまでは、編集中の値にもディスクにも触れない。
    public sealed class ContentConflictNotice : VisualElement
    {
        public ContentConflictNotice(string file, Action reload)
            : this(file, reload, null)
        {
        }

        public ContentConflictNotice(string file, Action reload, Func<bool> confirmDiscard)
        {
            Add(new HelpBox(
                $"{file} は外部で変更されました。上書きせず保存を保留しています。\n" +
                ContentStore.ReloadWarning,
                HelpBoxMessageType.Warning));
            var cancel = new Button { text = "再読込をキャンセル", name = "cancel" };
            cancel.clicked += () =>
            {
                // 警告と再読込の入口を残す。連続クリックで破棄ボタンを押さないよう位置も保つ。
                cancel.text = "再読込をキャンセルしました";
                cancel.SetEnabled(false);
            };
            Add(cancel);
            Add(new Button(() =>
            {
                if (confirmDiscard != null && !confirmDiscard()) return;
                reload();
                RemoveFromHierarchy();
            }) { text = "未保存の編集をすべて破棄して再読込", name = "reload" });
        }
    }
}
