using System;
using System.IO;
using System.Linq;

namespace Hackathon26Win07.Infrastructure.Content.Tool
{
    // 使い方: dotnet run --project Tools/ContentTool -- validate|format|schema|fix|prune|fix-and-prune [リポジトリのルート]
    // validate: エラーがあれば終了コード 1。GitHub Actions の中では、結果を PR の注釈の形で出す。
    // format: 3ファイルを決まった整形（制作データ管理設計書 8.3）で書き直す。読めなければ終了コード 1。
    public static class Program
    {
        public static int Main(string[] args)
        {
            if (args.Length == 0 || args.Length > 2)
            {
                Console.Error.WriteLine("使い方: validate|format|schema|fix|prune|fix-and-prune [リポジトリのルート]");
                return 2;
            }
            try
            {
                return Run(args[0], args.Length > 1 ? args[1] : ".");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"{args[0]}: {e.Message}");
                return 1;
            }
        }

        static int Run(string command, string root)
        {
            switch (command)
            {
                case "validate":
                    return Validate(root);
                case "format":
                    return Format(root);
                case "schema":
                    return GenerateSchemas(root);
                case "fix":
                case "prune":
                case "fix-and-prune":
                    return Edit(command, root);
                default:
                    Console.Error.WriteLine($"知らないコマンド: {command}");
                    return 2;
            }
        }

        static int Edit(string command, string root)
        {
            ContentEditing edit = null;
            try
            {
                edit = new ContentEditing(Path.Combine(root, ContentFiles.ResourcesDirectory));
                if (command == "fix" || command == "fix-and-prune") edit.Fix();
                if (command == "prune" || command == "fix-and-prune") edit.Prune();
                var changed = edit.Save();
                Console.WriteLine($"{command}: " + (changed.Count == 0 ? "変更なし" : string.Join("、", changed)));
                return 0;
            }
            // 案内のための検証に失敗しても、元のエラーをそのまま返す。
            catch (InvalidDataException e) when (edit != null && command != "fix-and-prune"
                && edit.CanCompleteRepair(prune: command == "fix"))
            {
                Console.Error.WriteLine($"{command}: {e.Message}");
                Console.Error.WriteLine("不足と余剰が混在しています。ID の変更には使わないでください。" +
                    "fix-and-prune は余剰を削除し、画像や文言を引き継ぎません。");
                return 1;
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException)
            {
                Console.Error.WriteLine($"{command}: {e.Message}");
                return 1;
            }
        }

        static int GenerateSchemas(string root)
        {
            var directory = Path.Combine(root, ContentSchema.DirectoryName);
            Directory.CreateDirectory(directory);
            foreach (var file in ContentFiles.All)
            {
                var path = Path.Combine(directory, ContentSchema.FileName(file));
                File.WriteAllText(path, ContentSchema.Generate(file));
                Console.WriteLine(path);
            }
            return 0;
        }

        static int Validate(string root)
        {
            var directory = Path.Combine(root, ContentFiles.ResourcesDirectory);
            var issues = ContentValidator.ValidateDirectory(directory);

            var inActions = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";
            foreach (var issue in issues)
            {
                Console.WriteLine(inActions ? ToAnnotation(issue) : ToText(issue));
            }
            var errors = issues.Count(i => i.Severity == ContentSeverity.Error);
            var warnings = issues.Count(i => i.Severity == ContentSeverity.Warning);
            Console.WriteLine($"content: エラー {errors} 件、警告 {warnings} 件");
            return errors > 0 ? 1 : 0;
        }

        static int Format(string root)
        {
            var directory = Path.Combine(root, ContentFiles.ResourcesDirectory);
            try
            {
                using var writer = ContentFileUpdate.AcquireWriter(directory);
                var changed = ContentJson.FormatDirectory(directory);
                foreach (var file in changed)
                    Console.WriteLine($"整形した: {ContentFiles.ResourcesDirectory}/{file}");
                Console.WriteLine(changed.Count == 0 ? "format: 変更なし" : $"format: {changed.Count} ファイルを整形した");
                return 0;
            }
            catch (InvalidDataException e)
            {
                // 壊れたファイルは整形しない。validate で場所を確かめて直す
                Console.Error.WriteLine($"format: 読めないので整形しなかった: {e.Message}");
                return 1;
            }
        }

        static string RepoPath(ContentIssue issue)
        {
            return $"{ContentFiles.ResourcesDirectory}/{issue.File}";
        }

        static string ToText(ContentIssue issue)
        {
            var location = issue.Line > 0 ? $"{RepoPath(issue)}:{issue.Line}" : RepoPath(issue);
            var key = issue.Key != null ? $" ({issue.Key})" : "";
            return $"{Level(issue)}: {location}: [{issue.Code}]{key} {issue.Message}";
        }

        // 注釈の形（workflow command）。info は notice にする
        static string ToAnnotation(ContentIssue issue)
        {
            var level = issue.Severity == ContentSeverity.Info ? "notice" : Level(issue);
            var props = $"file={RepoPath(issue)}" + (issue.Line > 0 ? $",line={issue.Line}" : "");
            return $"::{level} {props}::{Escape(ToText(issue))}";
        }

        static string Level(ContentIssue issue)
        {
            switch (issue.Severity)
            {
                case ContentSeverity.Error: return "error";
                case ContentSeverity.Warning: return "warning";
                default: return "info";
            }
        }

        static string Escape(string text)
        {
            return text.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");
        }
    }
}
