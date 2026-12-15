using System;
using System.Linq;
using Hackathon26Win07.Infrastructure.Content;
using UnityEditor;

namespace Hackathon26Win07.EditorTools
{
    // 制作データのファイルが外から変わったら知らせる（制作データ管理設計書 13.8）。
    // 未保存の変更が無ければ読み直し、あれば警告だけを出す。AI が Unity の外で編集したときは、Unity に戻ったときに届く
    public sealed class ContentAssetPostprocessor : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            var prefix = ContentFiles.ResourcesDirectory + "/";
            bool changed = imported.Concat(deleted).Concat(moved).Concat(movedFrom)
                .Any(path => path.StartsWith(prefix, StringComparison.Ordinal) &&
                    path.EndsWith(".json", StringComparison.Ordinal));
            if (!changed) return;
            HitShapeStage.Invalidate();
            ContentStore.OnFilesChanged();
        }
    }
}
