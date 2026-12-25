using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hackathon26Win07.Infrastructure.Content;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // Editor で制作データを編集・保存する窓口（制作データ管理設計書 13.4・13.5・13.8）。
    // 調整ウィンドウ・Scene ビューのバー・調理台の四隅のハンドルが共有する。
    // ハンドルや数値の編集はメモリ上の値を変えて「未保存の変更」にするだけで、保存は人が一覧を確かめてから行う。
    // 編集は Unity の Undo に載る。保存の直前に外からの変更を確かめ、変わっていれば書き込まない
    [InitializeOnLoad]
    public static class ContentStore
    {
        const string UndoLabel = "制作データの編集";

        static ContentDocument document;
        // false のときはテスト用の一時フォルダを読んでいる。AssetDatabase に知らせない
        static TestDirectory testDirectory;
        static bool ProjectDirectory => testDirectory == null;
        internal static bool IsProjectDirectory => ProjectDirectory;
        static ContentUndoState undoState;

        static ContentStore()
        {
            Undo.undoRedoPerformed += OnUndoRedo;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
        }

        public static event Action Changed;

        public static string Directory =>
            Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, ContentFiles.ResourcesDirectory);

        static ContentDocument Document
        {
            get
            {
                if (document == null)
                {
                    document = OpenDocument(Directory);
                    HasExternalChange = document.AnyDirty && document.HasExternalChange();
                    SyncUndoState();
                }
                return document;
            }
        }

        // 読み込み時の原文は Undo 対象に含めない。保存後の Undo でも外部変更を正しく判定する。
        const string SessionKey = "Hackathon26Win07.ContentStore.Pending.";

        static void BeforeReload()
        {
            var project = document;
            for (var scope = testDirectory; scope != null; scope = scope.Previous)
                project = scope.PreviousDocument;
            if (project != null) KeepEdits(project, Directory);
        }

        internal static void KeepEdits(ContentDocument source, string directory)
        {
            var key = SessionKey + directory;
            if (!source.AnyDirty)
            {
                SessionState.EraseBool(key);
                return;
            }
            var edits = source.Snapshot();
            foreach (var file in ContentFiles.All)
            {
                SessionState.SetString(key + ".original." + file, source.Original(file));
                SessionState.SetString(key + ".edit." + file, edits[file]);
            }
            SessionState.SetBool(key, true);
        }

        internal static ContentDocument OpenDocument(string directory)
        {
            var result = new ContentDocument(directory);
            var key = SessionKey + directory;
            if (!SessionState.GetBool(key, false)) return result;
            var originals = ContentFiles.All.ToDictionary(file => file,
                file => SessionState.GetString(key + ".original." + file, ""));
            var edits = ContentFiles.All.ToDictionary(file => file,
                file => SessionState.GetString(key + ".edit." + file, ""));
            try
            {
                result.ResumeEdits(originals, edits);
            }
            catch (InvalidDataException e)
            {
                // スキーマ変更で復元できないときも、ディスクの再読み込みは可能にする。
                // 復旧用の原文と編集内容は SessionState に残す。
                Debug.LogWarning("[Content] 未保存の編集を復元できませんでした。" + e.Message);
                return result;
            }
            SessionState.EraseBool(key);
            foreach (var file in ContentFiles.All)
            {
                SessionState.EraseString(key + ".original." + file);
                SessionState.EraseString(key + ".edit." + file);
            }
            return result;
        }

        // 編集中の内容。読めなかったときは null
        public static ContentData Current => Document.Current;

        public static string LoadError => Document.LoadError;

        // 未保存の編集があるあいだに、外からファイルが変わった
        public static bool HasExternalChange { get; private set; }

        public static bool AnyDirty => Document.AnyDirty;

        public static IReadOnlyList<PendingChange> PendingChanges => Document.PendingChanges;

        // ファイルにある内容（未保存の編集を含まない）。読めなければ null
        public static ContentData ReadSaved() => Document.ReadSaved();

        // Current の DTO を edit で書き換え、未保存にする。Undo に記録する
        public static void Edit(Action<ContentData> edit)
        {
            if (Current == null) return;
            // 入れ物はまだ変更前の内容を持っているので、ここで記録してから新しい内容にする
            RecordUndo();
            edit(Current);
            Document.MarkEdited();
            SyncUndoState();
            Changed?.Invoke();
        }

        // ファイルから読み直し、未保存の編集を捨てる。それより前の編集には Undo で戻れなくする（戻すとファイルと食い違うため）
        public static void Reload()
        {
            Document.Reload();
            HasExternalChange = false;
            Undo.ClearUndo(UndoState);
            SyncUndoState();
            Changed?.Invoke();
        }

        public static bool SaveAll() => SaveAll(null);

        internal static bool SaveAll(Action<string> onError) =>
            Write(() => Document.SaveAll(), Document.PendingChanges.Select(c => c.File), onError);

        public static bool SaveChange(PendingChange change) => SaveChange(change, null);

        internal static bool SaveChange(PendingChange change, Action<string> onError) =>
            Write(() => Document.SaveChange(change), new[] { change.File }, onError);

        public static void RevertChange(PendingChange change)
        {
            if (Current == null) return;
            RecordUndo();
            try
            {
                Document.RevertChange(change);
            }
            catch (InvalidDataException e)
            {
                Debug.LogWarning("[Content] 戻せませんでした。" + e.Message);
                return;
            }
            SyncUndoState();
            Changed?.Invoke();
        }

        // ファイルが変わったときに呼ぶ。未保存の編集が無ければ読み直し、あれば警告だけ出す
        public static void OnFilesChanged()
        {
            if (document == null || !document.HasExternalChange()) return;
            if (document.AnyDirty)
            {
                HasExternalChange = true;
                Debug.LogWarning("[Content] 未保存の変更があるあいだに、制作データのファイルが外部で変更されました。" +
                    "調整ウィンドウで、読み込み直すか、未保存の変更を残すかを選んでください。");
                Changed?.Invoke();
            }
            else
            {
                Reload();
            }
        }

        internal const string ReloadWarning =
            "再読込すると、料理・画像・文言のすべての未保存の編集を破棄し、全ファイルを読み直します。";

        internal static string ConflictMessage(ContentConflictException error) =>
            $"{error.Message}ため、保存しませんでした。\n\n{ReloadWarning}";

        static bool Write(Action save, IEnumerable<string> files, Action<string> onError)
        {
            var targets = files.Distinct().ToList();
            try
            {
                save();
            }
            catch (Exception e) when (e is InvalidDataException || e is IOException || e is UnauthorizedAccessException)
            {
                // 一括保存の途中で書き込みに失敗した場合、保存済みの項目は一覧から除く。
                if (e is IOException || e is UnauthorizedAccessException)
                {
                    Document.MarkEdited();
                    Changed?.Invoke();
                }
                Debug.LogWarning("[Content] 保存できませんでした。" + e.Message);
                onError?.Invoke(e.Message);
                return false;
            }
            catch (ContentConflictException e)
            {
                // 上書きを防ぐ。読み込み直すかを確かめる（W39 で画面を作り込む）
                HasExternalChange = true;
                Changed?.Invoke();
                // テスト用の一時フォルダではダイアログを開かず、キャンセルとして編集を残す。
                if (ProjectDirectory && EditorUtility.DisplayDialog("外部で変更されています",
                        ConflictMessage(e), "すべて破棄して再読込", "キャンセル"))
                {
                    Reload();
                }
                return false;
            }
            foreach (var file in targets)
            {
                if (ProjectDirectory)
                    AssetDatabase.ImportAsset($"{ContentFiles.ResourcesDirectory}/{file}", ImportAssetOptions.ForceUpdate);
                Debug.Log($"[Content] {file} を保存しました。");
            }
            if (!Document.AnyDirty) HasExternalChange = false;
            SyncUndoState();
            Changed?.Invoke();
            return true;
        }

        static ContentUndoState UndoState
        {
            get
            {
                if (undoState == null)
                {
                    // ドメインの再読み込みのあとは、残っている入れ物を使い続ける（Undo の履歴が指しているため）
                    undoState = Resources.FindObjectsOfTypeAll<ContentUndoState>().FirstOrDefault();
                    if (undoState == null)
                    {
                        undoState = ScriptableObject.CreateInstance<ContentUndoState>();
                        undoState.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                return undoState;
            }
        }

        static void RecordUndo()
        {
            // Unity の履歴は Editor 全体で共有する。通常のテストで新規記録すると編集中の Redo が失われる。
            if (ProjectDirectory || testDirectory.RecordUndo) Undo.RecordObject(UndoState, UndoLabel);
        }

        static void SyncUndoState()
        {
            if (document?.Current == null) return;
            var texts = document.Snapshot();
            var state = UndoState;
            state.Balance = texts[ContentFiles.Balance];
            state.Visuals = texts[ContentFiles.Visuals];
            state.Text = texts[ContentFiles.Text];
        }

        static void OnUndoRedo()
        {
            if (document?.Current == null || undoState == null) return;
            var texts = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [ContentFiles.Balance] = undoState.Balance,
                [ContentFiles.Visuals] = undoState.Visuals,
                [ContentFiles.Text] = undoState.Text
            };
            var current = document.Snapshot();
            if (ContentFiles.All.All(file => texts[file] == current[file])) return;
            try
            {
                document.Restore(texts);
            }
            catch (InvalidDataException e)
            {
                Debug.LogWarning("[Content] Undo した内容を読めませんでした: " + e.Message);
                return;
            }
            Changed?.Invoke();
        }

        // 本番の編集中データと Undo 対象はそのままにし、テストの間だけ別の組を使う。
        internal static IDisposable UseDirectoryForTests(string directory, bool recordUndo = false) =>
            new TestDirectory(new ContentDocument(directory), recordUndo);

        internal static IDisposable UseDocumentForTests(ContentDocument testDocument, bool recordUndo = false) =>
            new TestDirectory(testDocument, recordUndo);

        sealed class TestDirectory : IDisposable
        {
            internal readonly TestDirectory Previous = testDirectory;
            internal readonly ContentDocument PreviousDocument = document;
            readonly ContentUndoState previousUndo = undoState;
            readonly bool previousExternalChange = HasExternalChange;
            internal readonly bool RecordUndo;

            internal TestDirectory(ContentDocument temporary, bool recordUndo)
            {
                RecordUndo = recordUndo;
                var state = ScriptableObject.CreateInstance<ContentUndoState>();
                state.hideFlags = HideFlags.HideAndDontSave;
                if (recordUndo) Undo.IncrementCurrentGroup();
                testDirectory = this;
                document = temporary;
                undoState = state;
                HasExternalChange = false;
                SyncUndoState();
            }

            public void Dispose()
            {
                if (testDirectory != this) return;
                var temporary = undoState;
                testDirectory = Previous;
                document = PreviousDocument;
                undoState = previousUndo;
                HasExternalChange = previousExternalChange;
                if (RecordUndo)
                {
                    Undo.FlushUndoRecordObjects();
                    Undo.ClearUndo(temporary);
                    Undo.IncrementCurrentGroup();
                }
                UnityEngine.Object.DestroyImmediate(temporary);
                // テスト中の変更通知を受け取ったウィンドウも元の編集対象に戻す。
                Changed?.Invoke();
            }
        }
    }
}
