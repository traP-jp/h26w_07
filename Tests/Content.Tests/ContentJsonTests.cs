using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // B13（#133）。決まった整形（制作データ管理設計書 8.3）で書き出す
    [Category("B13")]
    public sealed class ContentJsonTests
    {
        static string FixtureDirectory => Path.Combine(TestContext.CurrentContext.TestDirectory, "W38");

        static Func<string, byte[]> ReadFixture() => ContentFiles.ReadFrom(FixtureDirectory);

        static string FixtureText(string file) => Encoding.UTF8.GetString(ReadFixture()(file));

        // 1ファイルだけ差し替えて読む
        static ContentData ReadWith(string file, string text)
        {
            var read = ReadFixture();
            var bytes = Encoding.UTF8.GetBytes(text);
            return ContentData.Read(name => name == file ? bytes : read(name));
        }

        [Test]
        public void FormattedFilesRoundTripByteForByte()
        {
            var data = ContentData.Read(ReadFixture());
            var read = ReadFixture();
            Assert.That(ContentJson.ToBytes(data.Balance), Is.EqualTo(read(ContentFiles.Balance)));
            Assert.That(ContentJson.ToBytes(data.Visuals), Is.EqualTo(read(ContentFiles.Visuals)));
            Assert.That(ContentJson.ToBytes(data.Text), Is.EqualTo(read(ContentFiles.Text)));
        }

        [Test]
        public void IntegralNumbersAreWrittenWithoutDecimalPoint()
        {
            var data = ContentData.Read(ReadFixture());
            data.Balance.Core.Heat.MaxTemp = 180f;          // float
            data.Balance.Core.Session.DurationSec = 2.000m;  // decimal（桁を持つ）
            data.Balance.Core.Burn.LimitSec = 2.50m;
            data.Visuals.Stage.ShadowOpacity = 0.35f;

            var balance = ContentJson.Format(data.Balance);
            var visuals = ContentJson.Format(data.Visuals);

            Assert.That(balance, Does.Contain("\"maxTemp\": 180,"));
            Assert.That(balance, Does.Contain("\"durationSec\": 2\n"));
            Assert.That(balance, Does.Contain("\"limitSec\": 2.5,"));
            Assert.That(balance, Does.Not.Contain(".0,").And.Not.Contain(".0\n"));
            Assert.That(visuals, Does.Contain("\"shadowOpacity\": 0.35,"));
        }

        // float と double は別の経路で書くので、それぞれ確かめる
        [TestCase(180d, "180")]
        [TestCase(-3d, "-3")]
        [TestCase(1.5d, "1.5")]
        [TestCase(0.1d, "0.1")]
        [TestCase(999999999999999d, "999999999999999")]
        [TestCase(-999999999999999d, "-999999999999999")]
        [TestCase(1e15, "1000000000000000")]
        [TestCase(-1e15, "-1000000000000000")]
        [TestCase(1e20, "1E+20")]
        public void WritesDoubleIntegralWithoutDecimalPointAndKeepsFraction(double value, string expected)
        {
            Assert.That(ContentJson.Format(value), Is.EqualTo(expected + "\n"));
        }

        [TestCase(180f, "180")]
        [TestCase(1.5f, "1.5")]
        [TestCase(0.35f, "0.35")]
        [TestCase(1e20f, "1E+20")]
        public void WritesFloatIntegralWithoutDecimalPointAndKeepsFraction(float value, string expected)
        {
            Assert.That(ContentJson.Format(value), Is.EqualTo(expected + "\n"));
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void RefusesNaNAndInfinity(double value)
        {
            Assert.That(() => ContentJson.Format(value), Throws.InstanceOf<Newtonsoft.Json.JsonSerializationException>());
        }

        [Test]
        public void UsesLfTwoSpaceIndentAndOneTrailingNewline()
        {
            var text = ContentJson.Format(ContentData.Read(ReadFixture()).Visuals);
            Assert.That(text, Does.Not.Contain("\r"));
            Assert.That(text, Does.EndWith("}\n").And.Not.EndWith("\n\n"));
            Assert.That(text, Does.StartWith("{\n  \"$schema\": "));
            // 1行に値を1つ: 座標の配列も要素ごとに改行する
            Assert.That(text, Does.Contain("\"frontRight\": [\n        16,\n        0\n      ]"));
        }

        [Test]
        public void ReformatsCompactCrlfFileAndIsIdempotent()
        {
            var original = FixtureText(ContentFiles.Text);
            var messy = string.Join("\r\n", original.Split('\n').Select(line => line.Trim()));
            var first = ContentJson.Format(ReadWith(ContentFiles.Text, messy).Text);
            var second = ContentJson.Format(ReadWith(ContentFiles.Text, first).Text);
            Assert.That(first, Is.EqualTo(original));
            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void KeysFollowDeclarationOrderAndDictionariesAreOrdinal()
        {
            var data = ContentData.Read(ReadFixture());
            data.Text.Names["b_dish"] = "b";
            data.Text.Names["B_dish"] = "B";
            data.Text.Names["a_dish"] = "a";
            var text = ContentJson.Format(data.Text);

            var schema = text.IndexOf("\"$schema\"", StringComparison.Ordinal);
            var names = text.IndexOf("\"names\"", StringComparison.Ordinal);
            var ui = text.IndexOf("\"ui\"", StringComparison.Ordinal);
            var lines = text.IndexOf("\"lines\"", StringComparison.Ordinal);
            Assert.That(new[] { schema, names, ui, lines }, Is.Ordered.And.All.GreaterThanOrEqualTo(0));

            // ordinal では大文字が小文字より前
            var upper = text.IndexOf("\"B_dish\"", StringComparison.Ordinal);
            var lowerA = text.IndexOf("\"a_dish\"", StringComparison.Ordinal);
            var lowerB = text.IndexOf("\"b_dish\"", StringComparison.Ordinal);
            Assert.That(new[] { upper, lowerA, lowerB }, Is.Ordered);
        }

        [Test]
        public void KeepsNullImageAndWritesEnumsInCamelCase()
        {
            var data = ContentData.Read(ReadFixture());
            Assert.That(ContentJson.Format(data.Visuals), Does.Contain("\"image\": null,"));
            Assert.That(ContentJson.Format(data.Balance), Does.Match("\"heat\": \"(low|mid|high)\""));
        }

        [Test]
        public void WritesNonAsciiTextAsIs()
        {
            var text = ContentJson.Format(ContentData.Read(ReadFixture()).Text);
            Assert.That(text, Does.Contain("チャーハン").And.Not.Contain("\\u"));
        }

        [Test]
        public void FormatDirectoryRewritesOnlyFilesThatChange()
        {
            var directory = Path.Combine(Path.GetTempPath(), "b13-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                foreach (var file in ContentFiles.All)
                    File.Copy(Path.Combine(FixtureDirectory, file), Path.Combine(directory, file));
                var textPath = Path.Combine(directory, ContentFiles.Text);
                File.WriteAllText(textPath, File.ReadAllText(textPath).Replace("\n", "\r\n"), new UTF8Encoding(true));
                // 書き直されたことが時刻の細かさに関係なく分かるように、変わらないファイルの時刻を過去に戻す
                var past = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                var balancePath = Path.Combine(directory, ContentFiles.Balance);
                var visualsPath = Path.Combine(directory, ContentFiles.Visuals);
                File.SetLastWriteTimeUtc(balancePath, past);
                File.SetLastWriteTimeUtc(visualsPath, past);

                var changed = ContentJson.FormatDirectory(directory);

                Assert.That(changed, Is.EqualTo(new[] { ContentFiles.Text }));
                Assert.That(File.ReadAllBytes(textPath), Is.EqualTo(ReadFixture()(ContentFiles.Text)), "BOM と CRLF が消える");
                Assert.That(File.GetLastWriteTimeUtc(balancePath), Is.EqualTo(past));
                Assert.That(File.GetLastWriteTimeUtc(visualsPath), Is.EqualTo(past));
                Assert.That(ContentJson.FormatDirectory(directory), Is.Empty);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [Test]
        public void FormatDirectoryRefusesInvalidDataWithoutWriting()
        {
            var directory = Path.Combine(Path.GetTempPath(), "b13-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                foreach (var file in ContentFiles.All)
                    File.Copy(Path.Combine(FixtureDirectory, file), Path.Combine(directory, file));
                // 先に読む balance は整形で書き換わる状態にし、最後に読む text を壊す
                var balancePath = Path.Combine(directory, ContentFiles.Balance);
                File.WriteAllText(balancePath, File.ReadAllText(balancePath).Replace("\n", "\r\n"));
                var textPath = Path.Combine(directory, ContentFiles.Text);
                File.WriteAllText(textPath, File.ReadAllText(textPath).Replace("\n}", ",\n}") + "\r\n");
                var read = ContentFiles.ReadFrom(directory);
                var before = ContentFiles.All.Select(read).ToArray();

                Assert.Throws<InvalidDataException>(() => ContentJson.FormatDirectory(directory));
                Assert.That(ContentFiles.All.Select(read).ToArray(), Is.EqualTo(before));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }
    }
}
