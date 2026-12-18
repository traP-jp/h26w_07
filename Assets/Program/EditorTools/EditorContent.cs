using System;
using System.Collections.Generic;
using System.IO;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // プレビューは編集中の内容（未保存の変更を含む）を使う。読めないときは、最後にエラーなく読めた内容を使う（制作データ管理設計書 13.2）。
    // 絵・受け渡し口（EditorPreview）と、判定輪郭・ハンドルの逆投影（HitShapeStage）は、ここで持つ同じ Catalog と投影を共有する。
    //
    //   ContentStore.Current → new GameContent(data, "normal").Catalog（実行時と同じ検証）→ new StageProjection(catalog.Stage)
    //
    // 読み直しは遅延で行う。ContentStore.Changed（Edit・Undo/Redo・Reload・RevertChange・保存・外部変更）と
    // ContentAssetPostprocessor で無効にし、次に読んだときに作り直す。ContentStore.Current の参照が変わったとき
    // （テスト用フォルダの切り替えなど、Changed が来ないことがある）も作り直す
    [InitializeOnLoad]
    static class EditorContent
    {
        // 読めないことの警告。読めたら忘れ、次に読めなくなったときにまた知らせる
        static readonly HashSet<string> WarnedUnreadable = new HashSet<string>(StringComparer.Ordinal);

        // 最後にエラーなく読めた内容と、そこから作った投影。いつも1組で替える
        static PresentationCatalog catalog;
        static StageProjection projection;
        static bool stale = true;
        static ContentData source;

        static EditorContent()
        {
            ContentStore.Changed += OnContentChanged;
        }

        // 最後にエラーなく読めた内容。一度も読めていなければ null
        public static PresentationCatalog Catalog
        {
            get
            {
                EnsureRead();
                return catalog;
            }
        }

        // Catalog.Stage から作った投影。Catalog と同時にだけ替わる。一度も読めていなければ null
        public static StageProjection Projection
        {
            get
            {
                EnsureRead();
                return projection;
            }
        }

        // 次に読むときに作り直す
        public static void Invalidate() => stale = true;

        internal static void ResetForTests()
        {
            catalog = null;
            projection = null;
            source = null;
            stale = true;
            WarnedUnreadable.Clear();
        }

        // Undo や調整ウィンドウからの破棄の後も、マウスを動かさずに判定輪郭を描き直す
        static void OnContentChanged()
        {
            Invalidate();
            SceneView.RepaintAll();
        }

        // 編集中の内容を、実行時と同じ検証と変換に通す。読めなければ、最後に読めた内容を使い続ける
        static void EnsureRead()
        {
            var data = ContentStore.Current;
            if (!stale && ReferenceEquals(data, source)) return;
            stale = false;
            source = data;
            if (data == null)
            {
                WarnUnreadable(ContentStore.LoadError);
                return;
            }
            try
            {
                var next = new GameContent(data, "normal").Catalog;
                var nextProjection = new StageProjection(next.Stage);
                catalog = next;
                projection = nextProjection;
                WarnedUnreadable.Clear();
            }
            // 捕まえるのは検証の誤り（InvalidData・Argument）だけにする。ツールの経路（TryMove は EditorStage.TryCreate を通し、
            // ファイルの null は DTO の Required で LoadError になる）からほかの例外は来ないので、来たらコードの誤りとして
            // その場で例外を出す（stale は先に下ろしてあるので、その後は警告なしに最後に読めた内容を使う。main の EditorPreview と同じ形）
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException)
            {
                WarnUnreadable(e.Message);
            }
        }

        // 同じ文は1回だけ出す
        static void WarnUnreadable(string reason)
        {
            var message = catalog == null
                ? "[Preview] 制作データを読めないので、画像を表示できません: " + reason
                : "[Preview] 制作データを読めないので、最後に読めた内容で表示しています: " + reason;
            if (WarnedUnreadable.Add(message)) Debug.LogWarning(message);
        }
    }
}
