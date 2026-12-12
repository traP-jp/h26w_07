using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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

            var issues = ContentValidator.Validate(FromStrings(files));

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

            var issues = ContentValidator.Validate(FromStrings(files));

            Assert.That(issues.Select(i => i.File), Is.EquivalentTo(ContentFiles.All));
            Assert.That(issues.Select(i => i.Severity), Is.All.EqualTo(ContentSeverity.Error));
            Assert.That(issues.Select(i => i.Code), Is.All.EqualTo("syntax"));
        }

        // リポジトリにある実際の制作データに、検証エラーがないこと（15.2）
        [Test]
        public void RepositoryContentHasNoErrors()
        {
            var directory = Path.Combine(FindRepositoryRoot(), ContentFiles.ResourcesDirectory);
            var issues = ContentValidator.Validate(ContentFiles.ReadFrom(directory));

            var errors = issues.Where(i => i.Severity == ContentSeverity.Error)
                .Select(i => $"{i.File}:{i.Line}: [{i.Code}] {i.Message}");
            Assert.That(errors, Is.Empty);
        }

        static Func<string, byte[]> FromStrings(IReadOnlyDictionary<string, string> files)
        {
            return f => Encoding.UTF8.GetBytes(files[f]);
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

    // ファイルから読むときの文字コードの検査。文字列を直接渡すテストでは、置換文字に変わった後しか試せないので、実際にファイルに書いて読む
    public sealed class ContentFileEncodingTests
    {
        string _directory;

        [SetUp]
        public void CreateDirectory()
        {
            _directory = Path.Combine(Path.GetTempPath(), "content-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            File.WriteAllText(Path.Combine(_directory, ContentFiles.Balance), "{}");
            File.WriteAllText(Path.Combine(_directory, ContentFiles.Visuals), "{}");
        }

        [TearDown]
        public void DeleteDirectory()
        {
            Directory.Delete(_directory, true);
        }

        IReadOnlyList<ContentIssue> ValidateWithText(params byte[] bytes)
        {
            File.WriteAllBytes(Path.Combine(_directory, ContentFiles.Text), bytes);
            return ContentValidator.Validate(ContentFiles.ReadFrom(_directory));
        }

        // レビューで見つかった例: {"a":"<FF>"}
        [Test]
        public void InvalidUtf8IsErrorWithFileName()
        {
            var issues = ValidateWithText(0x7B, 0x22, 0x61, 0x22, 0x3A, 0x22, 0xFF, 0x22, 0x7D);

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issues[0].Code, Is.EqualTo("encoding"));
            Assert.That(issues[0].File, Is.EqualTo(ContentFiles.Text));
            Assert.That(issues[0].Line, Is.EqualTo(1));
            Assert.That(issues[0].Message, Does.Contain("0xFF").And.Contain("7 バイト目"));
        }

        // Shift_JIS で保存した「あ」（82 A0）が2行目にある
        [Test]
        public void InvalidUtf8ReportsTheLine()
        {
            var issues = ValidateWithText(0x7B, 0x0A, 0x22, 0x82, 0xA0, 0x22, 0x3A, 0x31, 0x0A, 0x7D);

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].Code, Is.EqualTo("encoding"));
            Assert.That(issues[0].Line, Is.EqualTo(2));
        }

        [Test]
        public void ValidUtf8WithBomAndMultibyteHasNoIssues()
        {
            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("{ \"a\": \"あ🍳\" }")).ToArray();

            Assert.That(ValidateWithText(bytes), Is.Empty);
        }
    }
}
