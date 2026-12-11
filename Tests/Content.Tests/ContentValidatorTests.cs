using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    public sealed class JsonSyntaxGuardTests
    {
        static readonly int[] LinesAfterBlockComment = { 2, 4 };

        static IReadOnlyList<ContentIssue> Check(string text) => JsonSyntaxGuard.Check("balance.json", text);

        [Test]
        public void ValidJsonHasNoIssues()
        {
            Assert.That(Check("{\n  \"a\": [1, 2],\n  \"b\": { \"c\": \"x\" }\n}\n"), Is.Empty);
        }

        [TestCase("{}")]
        [TestCase("[]")]
        [TestCase("\uFEFF{ }")]
        [TestCase("[-0.5e+10, 0, 12, 3.25E-2, true, false, null]")]
        [TestCase("{ \"s\": \"\\u00e9\\n\\t\\\\\\/\\\"\", \"k\": { \"x\": [[], {}] } }")]
        public void ValidJsonVariantsHaveNoIssues(string text)
        {
            Assert.That(Check(text), Is.Empty);
        }

        // コメントと末尾のカンマ以外の構文エラーは、最初の1件だけを報告する
        [TestCase("", 1)]
        [TestCase("  \n  ", 2)]
        [TestCase("{\"cost\":", 1)]
        [TestCase("{broken}", 1)]
        [TestCase("{ 'a': 1 }", 1)]
        [TestCase("{ \"a\" 1 }", 1)]
        [TestCase("{\n  \"a\": 1\n  \"b\": 2\n}", 3)]
        [TestCase("[1,,2]", 1)]
        [TestCase("[1 2]", 1)]
        [TestCase("{ \"a\": 01 }", 1)]
        [TestCase("{ \"a\": 1. }", 1)]
        [TestCase("{ \"a\": .5 }", 1)]
        [TestCase("{ \"a\": - }", 1)]
        [TestCase("{ \"a\": 1e }", 1)]
        [TestCase("{ \"a\": tru }", 1)]
        [TestCase("{ \"a\": True }", 1)]
        [TestCase("{ \"a\": \"\\x\" }", 1)]
        [TestCase("{ \"a\": \"\\u12\" }", 1)]
        [TestCase("{ \"a\": \"abc }", 1)]
        [TestCase("{ \"a\": \"ab\ncd\" }", 1)]
        [TestCase("{}\n{}", 2)]
        [TestCase("[\n  [1,\n  2\n", 4)]
        public void MalformedJsonIsSyntaxError(string text, int line)
        {
            var issues = Check(text);

            Assert.That(issues, Has.Count.EqualTo(1), string.Join("\n", issues.Select(i => i.Message)));
            Assert.That(issues[0].Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issues[0].Code, Is.EqualTo("syntax"));
            Assert.That(issues[0].Line, Is.EqualTo(line));
        }

        [Test]
        public void SyntaxErrorReportsColumn()
        {
            var issues = Check("{\n  \"a\": tru\n}");

            Assert.That(issues[0].Message, Does.EndWith("（8 文字目）"));
        }

        [Test]
        public void CommentLikeTextInsideStringIsAllowed()
        {
            Assert.That(Check("{ \"url\": \"http://example.com/*x*/\", \"q\": \"a\\\"//b\" }"), Is.Empty);
        }

        [TestCase("{\n  // コメント\n  \"a\": 1\n}", 2)]
        [TestCase("{\n  \"a\": 1 /* コメント\n  続き */\n}", 2)]
        public void CommentIsSyntaxError(string text, int line)
        {
            var issues = Check(text);

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issues[0].Code, Is.EqualTo("syntax"));
            Assert.That(issues[0].Line, Is.EqualTo(line));
        }

        [Test]
        public void LineCountContinuesAfterBlockComment()
        {
            var issues = Check("{\n  /* a\n  b */\n  \"a\": [1,\n  ]\n}");

            Assert.That(issues.Select(i => i.Line), Is.EqualTo(LinesAfterBlockComment));
        }

        [TestCase("{ \"a\": 1, }", 1)]
        [TestCase("{\n  \"a\": [1, 2,\n  ]\n}", 2)]
        [TestCase("[\n  1,\n\n]", 2)]
        public void TrailingCommaIsSyntaxError(string text, int line)
        {
            var issues = Check(text);

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].Code, Is.EqualTo("syntax"));
            Assert.That(issues[0].Line, Is.EqualTo(line));
        }
    }

    public sealed class ContentValidatorTests
    {
        [Test]
        public void MissingFilesAreWarnings()
        {
            var issues = ContentValidator.Validate(_ => null);

            Assert.That(issues.Select(i => i.File), Is.EquivalentTo(ContentFiles.All));
            Assert.That(issues.Select(i => i.Code), Is.All.EqualTo("missing-file"));
            Assert.That(issues.Select(i => i.Severity), Is.All.EqualTo(ContentSeverity.Warning));
        }

        [Test]
        public void SyntaxErrorNamesTheFile()
        {
            var files = new Dictionary<string, string>
            {
                [ContentFiles.Balance] = "{}",
                [ContentFiles.Visuals] = "{ \"a\": 1, }",
                [ContentFiles.Text] = "{}",
            };

            var issues = ContentValidator.Validate(f => files[f]);

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].File, Is.EqualTo(ContentFiles.Visuals));
            Assert.That(issues[0].Severity, Is.EqualTo(ContentSeverity.Error));
        }

        // JSON として読めないファイルを、ファイルごとにエラーにする（レビューで見つかった例）
        [Test]
        public void UnparsableFilesAreErrors()
        {
            var files = new Dictionary<string, string>
            {
                [ContentFiles.Balance] = "{\"cost\":",
                [ContentFiles.Visuals] = "",
                [ContentFiles.Text] = "{broken}",
            };

            var issues = ContentValidator.Validate(f => files[f]);

            Assert.That(issues.Select(i => i.File), Is.EquivalentTo(ContentFiles.All));
            Assert.That(issues.Select(i => i.Severity), Is.All.EqualTo(ContentSeverity.Error));
            Assert.That(issues.Select(i => i.Code), Is.All.EqualTo("syntax"));
        }

        // リポジトリにある実際の制作データに、検証エラーがないこと（15.2）
        [Test]
        public void RepositoryContentHasNoErrors()
        {
            var directory = Path.Combine(FindRepositoryRoot(), ContentFiles.ResourcesDirectory);
            var issues = ContentValidator.Validate(file =>
            {
                var path = Path.Combine(directory, file);
                return File.Exists(path) ? File.ReadAllText(path) : null;
            });

            var errors = issues.Where(i => i.Severity == ContentSeverity.Error)
                .Select(i => $"{i.File}:{i.Line}: [{i.Code}] {i.Message}");
            Assert.That(errors, Is.Empty);
        }

        static string FindRepositoryRoot()
        {
            var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (directory != null && !Directory.Exists(Path.Combine(directory.FullName, "Assets")))
            {
                directory = directory.Parent;
            }
            Assert.That(directory, Is.Not.Null, "Assets フォルダのあるリポジトリのルートが見つからない");
            return directory.FullName;
        }
    }
}
