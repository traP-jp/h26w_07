using System;
using System.IO;
using System.Linq;

namespace Hackathon26Win07.Infrastructure.Content.Tool
{
    // 使い方: dotnet run --project Tools/ContentTool -- validate [リポジトリのルート]
    // エラーがあれば終了コード 1。GitHub Actions の中では、結果を PR の注釈の形で出す。
    public static class Program
    {
        public static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                Console.Error.WriteLine("使い方: validate [リポジトリのルート]");
                return 2;
            }
            switch (args[0])
            {
                case "validate":
                    return Validate(args.Length > 1 ? args[1] : ".");
                case "format":
                case "fix":
                case "prune":
                case "schema":
                    // 仮: B06（#23）で DTO と一緒に作る
                    Console.Error.WriteLine($"{args[0]} はまだない（B06 で作る）");
                    return 2;
                default:
                    Console.Error.WriteLine($"知らないコマンド: {args[0]}");
                    return 2;
            }
        }

        static int Validate(string root)
        {
            var directory = Path.Combine(root, ContentFiles.ResourcesDirectory);
            var issues = ContentValidator.Validate(file =>
            {
                var path = Path.Combine(directory, file);
                return File.Exists(path) ? File.ReadAllText(path) : null;
            });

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
