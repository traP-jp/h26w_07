using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hackathon26Win07.Infrastructure.Content;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hackathon26Win07.EditorTools
{
    // 未保存の変更の1件（制作データ管理設計書 13.4）。値は JSON の書き方で、無いときは null
    public sealed class PendingChange
    {
        public PendingChange(string file, string tokenPath, string before, string after)
        {
            File = file;
            TokenPath = tokenPath;
            Before = before;
            After = after;
        }

        public string File { get; }
        // JToken.Path の形（SelectToken で使う）。表示にもそのまま使う
        public string TokenPath { get; }
        public string Before { get; }
        public string After { get; }

        public override string ToString() => $"{File} {TokenPath}: {Before ?? "（なし）"} → {After ?? "（なし）"}";
    }

    // 保存しようとしたファイルが、読み込んだあとに外から変わっていた
    public sealed class ContentConflictException : Exception
    {
        public ContentConflictException(IReadOnlyList<string> files)
            : base($"{string.Join("、", files)} は、読み込んだあとに外部（AI・ほかのエディタ・git など）で変更されている")
        {
            Files = files;
        }

        public IReadOnlyList<string> Files { get; }
    }

    // 編集中の制作データ（3ファイル）。Unity の Undo・ダイアログ・AssetDatabase は扱わない（ContentStore が扱う）。
    // 編集は Current の DTO を直接書き換えてから MarkEdited を呼ぶ。ファイルに書くのは Save・SaveChange だけで、
    // 書く前に、読み込んだあとに外から変わっていないかを確かめる（改行の違いだけなら変わっていないとみなす）。
    public sealed class ContentDocument
    {
        const int MaxValueLength = 60;

        readonly string directory;
        readonly Action<string, string, string> replace;
        // 最後に読んだ、または保存したファイルの内容
        readonly Dictionary<string, string> loaded = new Dictionary<string, string>(StringComparer.Ordinal);
        // 差分用は DTO を通した表記、競合検知用の loaded はディスク原文を保持する。
        readonly Dictionary<string, string> baseline = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly HashSet<string> dirty = new HashSet<string>(StringComparer.Ordinal);
        List<PendingChange> pending;
        // ReadSaved の結果。loaded が変わったら捨てる
        ContentData saved;
        bool savedRead;

        public ContentDocument(string directory)
            : this(directory, ReplaceFile)
        {
        }

        internal ContentDocument(string directory, Action<string, string, string> replace)
        {
            this.directory = directory;
            this.replace = replace ?? throw new ArgumentNullException(nameof(replace));
            Reload();
        }

        // 編集中の内容。読めなかったときは null
        public ContentData Current { get; private set; }

        // 読めなかった理由。読めていれば null
        public string LoadError { get; private set; }

        public bool AnyDirty => dirty.Count > 0;

        public bool IsDirty(string file) => dirty.Contains(file);

        public IReadOnlyList<PendingChange> PendingChanges => pending ??= ComputePending();

        // ファイルから読み直す。未保存の編集は捨てる
        public void Reload()
        {
            dirty.Clear();
            pending = null;
            savedRead = false;
            foreach (var file in ContentFiles.All)
                loaded[file] = ReadDisk(file);
            try
            {
                Current = Parse(loaded);
                RememberBaseline(Current);
                LoadError = null;
            }
            catch (InvalidDataException e)
            {
                Current = null;
                LoadError = e.Message;
            }
        }

        void RememberBaseline(ContentData data)
        {
            foreach (var file in ContentFiles.All)
                baseline[file] = ContentJson.Format(Select(data, file));
        }

        internal string Original(string file) => loaded[file];

        internal void ResumeEdits(IReadOnlyDictionary<string, string> originals, IReadOnlyDictionary<string, string> edits)
        {
            var source = Parse(originals);
            var draft = Parse(edits);
            foreach (var file in ContentFiles.All) loaded[file] = originals[file];
            RememberBaseline(source);
            savedRead = false;
            Current = draft;
            LoadError = null;
            RecomputeDirty();
        }

        // ファイルにある内容（未保存の編集を含まない）。読めなければ null
        public ContentData ReadSaved()
        {
            if (savedRead) return saved;
            savedRead = true;
            try
            {
                saved = Parse(loaded);
            }
            catch (InvalidDataException)
            {
                saved = null;
            }
            return saved;
        }

        // Current の DTO を書き換えたあとに呼ぶ
        public void MarkEdited()
        {
            RecomputeDirty();
        }

        // 編集中の3ファイルを整形した文字列。Undo の記録に使う
        public IReadOnlyDictionary<string, string> Snapshot()
        {
            if (Current == null) throw new InvalidOperationException(LoadError);
            return ContentFiles.All.ToDictionary(file => file, Format, StringComparer.Ordinal);
        }

        // Snapshot の内容に戻す（Undo・Redo）。読めない内容なら InvalidDataException で、何も変えない
        public void Restore(IReadOnlyDictionary<string, string> texts)
        {
            Current = Parse(texts);
            RecomputeDirty();
        }

        // 読み込んだあとに外からファイルが変わったか
        public bool HasExternalChange() => ContentFiles.All.Any(ChangedOnDisk);

        public void SaveAll() => Save(dirty.ToArray());

        // files を決まった整形で書き込む。CLI と同じ .content-write.lock で排他し、3ファイル全体の外部変更を照合する。
        // 変更が0件でもロック取得と3ファイルの照合を行う（制作データ管理設計書 15.2）。途中失敗時はすべて元のバイト列へ復旧する。
        public void Save(IReadOnlyCollection<string> files)
        {
            if (Current == null) return;
            var requested = new HashSet<string>(files ?? Array.Empty<string>(), StringComparer.Ordinal);
            var targets = ContentFiles.All.Where(requested.Contains).ToList();
            var originalBytes = SnapshotAndCheckConflicts();
            if (targets.Count == 0)
            {
                ContentFileUpdate.Write(directory, originalBytes, originalBytes, Array.Empty<string>(), replace);
                return;
            }
            var candidate = new Dictionary<string, string>(loaded, StringComparer.Ordinal);
            foreach (var file in targets) candidate[file] = Format(file);
            ValidateProjection(Parse(candidate));
            ValidateCatalog(candidate);
            WriteTargets(originalBytes, candidate, targets);
        }

        // 1件だけを保存する。ほかの未保存の変更は残す。排他・3ファイル照合・復旧は Save と同じ経路を通る。
        public void SaveChange(PendingChange change)
        {
            if (Current == null) return;
            var originalBytes = SnapshotAndCheckConflicts();
            var saved = ReadObject(baseline[change.File]);
            CopyToken(ReadObject(Format(change.File)), saved, change.TokenPath);
            var texts = new Dictionary<string, string>(loaded, StringComparer.Ordinal)
            {
                [change.File] = saved.ToString()
            };
            // DTO を通して整形する（キーの順も DTO の宣言順にそろう）
            var data = Parse(texts);
            texts[change.File] = ContentJson.Format(Select(data, change.File));
            ValidateProjection(data);
            ValidateCatalog(texts);
            WriteTargets(originalBytes, texts, new[] { change.File });
        }

        // 1件だけをファイルの値に戻す
        public void RevertChange(PendingChange change)
        {
            if (Current == null) return;
            var current = ReadObject(Format(change.File));
            CopyToken(ReadObject(baseline[change.File]), current, change.TokenPath);
            var texts = ContentFiles.All.ToDictionary(file => file,
                file => file == change.File ? current.ToString() : Format(file), StringComparer.Ordinal);
            var data = Parse(texts);
            ValidateProjection(data);
            Current = data;
            RecomputeDirty();
        }

        // 個別保存では編集中の全項目を使わず、ディスクに残る値と保存対象を合わせて検査する。
        static void ValidateCatalog(IReadOnlyDictionary<string, string> candidate)
        {
            foreach (var issue in ContentValidator.ValidateCatalog(file => Encoding.UTF8.GetBytes(candidate[file])))
            {
                if (issue.Severity == ContentSeverity.Error)
                    throw new InvalidDataException($"{issue.File} {issue.Key} {issue.Message}");
            }
        }

        static void ValidateProjection(ContentData data)
        {
            if (!EditorStage.TryCreate(data.Balance.Core.Board, data.Visuals.Stage, out _, out var error))
                throw new InvalidDataException($"調理台を投影できません。関連する四隅をまとめて変更してください。{error}");
        }

        static JObject ReadObject(string text)
        {
            using var reader = new JsonTextReader(new StringReader(text))
            {
                FloatParseHandling = FloatParseHandling.Decimal,
                DateParseHandling = DateParseHandling.None
            };
            return JObject.Load(reader);
        }

        string Format(string file) => ContentJson.Format(Select(Current, file));

        static object Select(ContentData data, string file)
        {
            switch (file)
            {
                case ContentFiles.Balance: return data.Balance;
                case ContentFiles.Visuals: return data.Visuals;
                case ContentFiles.Text: return data.Text;
                default: throw new ArgumentOutOfRangeException(nameof(file), file, null);
            }
        }

        static ContentData Parse(IReadOnlyDictionary<string, string> texts)
        {
            return ContentData.Read(file => texts.TryGetValue(file, out var text) && text != null
                ? Encoding.UTF8.GetBytes(text)
                : null);
        }

        Dictionary<string, byte[]> SnapshotAndCheckConflicts()
        {
            var diskBytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var conflicts = new List<string>();
            foreach (var file in ContentFiles.All)
            {
                var path = Path.Combine(directory, file);
                if (!File.Exists(path))
                {
                    if (loaded[file] != null) conflicts.Add(file);
                    continue;
                }
                var bytes = File.ReadAllBytes(path);
                var text = DecodeDisk(bytes);
                if (NormalizeNewlines(text) != NormalizeNewlines(loaded[file]))
                    conflicts.Add(file);
                diskBytes[file] = bytes;
            }
            if (conflicts.Count > 0) throw new ContentConflictException(conflicts);
            return diskBytes;
        }

        bool ChangedOnDisk(string file) => NormalizeNewlines(ReadDisk(file)) != NormalizeNewlines(loaded[file]);

        static string NormalizeNewlines(string text) => text?.Replace("\r\n", "\n");

        static string DecodeDisk(byte[] bytes)
        {
            using var stream = new MemoryStream(bytes);
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }

        string ReadDisk(string file)
        {
            var path = Path.Combine(directory, file);
            return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
        }

        void WriteTargets(IReadOnlyDictionary<string, byte[]> originalBytes,
            IReadOnlyDictionary<string, string> candidateTexts, IReadOnlyList<string> targets)
        {
            var candidateBytes = new Dictionary<string, byte[]>(originalBytes, StringComparer.Ordinal);
            foreach (var file in targets)
                candidateBytes[file] = Encoding.UTF8.GetBytes(candidateTexts[file]);

            ContentFileUpdate.Write(directory, originalBytes, candidateBytes, targets, replace);

            foreach (var file in targets)
            {
                loaded[file] = candidateTexts[file];
                baseline[file] = candidateTexts[file];
            }
            savedRead = false;
            RecomputeDirty();
        }

        internal static IDisposable AcquireWriteLockForTests(string targetDirectory) =>
            ContentFileUpdate.AcquireWriter(targetDirectory);

        static void ReplaceFile(string source, string destination, string backup)
        {
            // Linux の Mono では File.Replace (rename) が FileShare.Read の占有を検出しない場合がある。
            // 切り詰めずに排他書き込みで開けることを先に確かめてから、原子的に差し替える。
            using (File.Open(destination, FileMode.Open, FileAccess.Write, FileShare.None)) { }
            File.Replace(source, destination, backup);
        }

        void RecomputeDirty()
        {
            dirty.Clear();
            pending = null;
            if (Current == null) return;
            foreach (var file in ContentFiles.All)
            {
                if (Format(file) != baseline[file])
                    dirty.Add(file);
            }
        }

        // source の path の値で target の同じ位置を置き換える。source に無ければ target から消し、target に無ければ足す
        static void CopyToken(JObject source, JObject target, string path)
        {
            var from = source.SelectToken(path);
            var to = target.SelectToken(path);
            if (from == null)
            {
                if (to?.Parent is JProperty property) property.Remove();
                else to?.Remove();
                return;
            }
            if (to != null)
            {
                to.Replace(from.DeepClone());
                return;
            }
            if (from.Parent is JProperty fromProperty && fromProperty.Parent is JObject fromParent)
            {
                var parent = string.IsNullOrEmpty(fromParent.Path) ? target : target.SelectToken(fromParent.Path) as JObject;
                parent?.Add(new JProperty(fromProperty.Name, from.DeepClone()));
            }
        }

        List<PendingChange> ComputePending()
        {
            var changes = new List<PendingChange>();
            if (Current == null) return changes;
            foreach (var file in ContentFiles.All.Where(dirty.Contains))
            {
                Diff(file, ReadObject(baseline[file]), ReadObject(Format(file)), changes);
            }
            return changes;
        }

        // 2つの JSON を上から比べる。オブジェクトはキーごと、同じ長さの配列は要素ごとに比べる。
        // 数だけの配列（座標など）と長さの違う配列は1つの値として扱う
        static void Diff(string file, JToken before, JToken after, List<PendingChange> changes)
        {
            if (JToken.DeepEquals(before, after)) return;
            if (before is JObject beforeObject && after is JObject afterObject)
            {
                var keys = afterObject.Properties().Select(p => p.Name)
                    .Concat(beforeObject.Properties().Select(p => p.Name))
                    .Distinct(StringComparer.Ordinal);
                foreach (var key in keys)
                    Diff(file, beforeObject[key], afterObject[key], changes);
                return;
            }
            if (before is JArray beforeArray && after is JArray afterArray &&
                beforeArray.Count == afterArray.Count && !afterArray.All(token =>
                    token.Type == JTokenType.Integer || token.Type == JTokenType.Float))
            {
                for (int i = 0; i < afterArray.Count; i++)
                    Diff(file, beforeArray[i], afterArray[i], changes);
                return;
            }
            changes.Add(new PendingChange(file, (after ?? before).Path, Describe(before), Describe(after)));
        }

        static string Describe(JToken token)
        {
            if (token == null) return null;
            var text = token.ToString(Formatting.None);
            return text.Length > MaxValueLength ? text.Substring(0, MaxValueLength) + "…" : text;
        }
    }
}
