using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // 奥行きいっぱいの帯（仕様書 10.2）。balance.json の core.falling.fullDepth が true なら、
    // 落ちる地点の奥行きを調理台の中央にそろえ、左右だけを抽選する。省略時は false。
    [Category("B06")]
    public sealed class FallingFullDepthTests
    {
        const string Key = "core.falling.fullDepth";

        static string W38Directory => Path.Combine(TestContext.CurrentContext.TestDirectory, "W38");

        static string ProductionDirectory => Path.Combine(TestContext.CurrentContext.TestDirectory, "Production");

        static JObject ReadBalance(string directory) =>
            JObject.Parse(Encoding.UTF8.GetString(ContentFiles.ReadFrom(directory)(ContentFiles.Balance)));

        static System.Func<string, byte[]> With(JObject balance, string directory)
        {
            var read = ContentFiles.ReadFrom(directory);
            return file => file == ContentFiles.Balance ? Encoding.UTF8.GetBytes(balance.ToString()) : read(file);
        }

        static ContentIssue[] Validate(JObject balance, string directory = null) =>
            ContentValidator.ValidateCatalog(With(balance, directory ?? W38Directory)).ToArray();

        // 試遊の値（#75）。読み込みから Core のルールまで true が届く。
        [Test, Category("W35-01")]
        public void ProductionValueIsTrue()
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(ProductionDirectory));

            Assert.That(data.Balance.Core.Falling.FullDepth, Is.True);
            Assert.That(new GameContent(data, "normal").GetRules().FallingFullDepth, Is.True);
        }

        [Test]
        public void W38SampleWritesFalse()
        {
            var balance = ReadBalance(W38Directory);
            Assert.That(Validate(balance), Is.Empty);

            var data = ContentData.Read(ContentFiles.ReadFrom(W38Directory));
            Assert.That(data.Balance.Core.Falling.FullDepth, Is.False);
            Assert.That(new GameContent(data, "normal").GetRules().FallingFullDepth, Is.False);
        }

        [TestCase("core.falling", "fullDepth", TestName = "fullDepthを書かなければfalse")]
        [TestCase("core", "falling", TestName = "fallingごと書かなければfalse")]
        public void MissingValueDefaultsToFalse(string parent, string key)
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken(Key).Replace(new JValue(true));
            ((JObject)balance.SelectToken(parent)).Remove(key);

            Assert.That(Validate(balance), Is.Empty);
            var data = ContentData.Read(With(balance, W38Directory));
            Assert.That(new GameContent(data, "normal").GetRules().FallingFullDepth, Is.False);
            // 整形は省いたキーも既定の値で書き出す。
            var formatted = JObject.Parse(ContentJson.Format(data.Balance));
            Assert.That(formatted.SelectToken(Key).Type, Is.EqualTo(JTokenType.Boolean));
            Assert.That((bool)formatted.SelectToken(Key), Is.False);
        }

        [Test]
        public void ExplicitTrueIsRead()
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken(Key).Replace(new JValue(true));

            Assert.That(Validate(balance), Is.Empty);
            var data = ContentData.Read(With(balance, W38Directory));
            Assert.That(data.Balance.Core.Falling.FullDepth, Is.True);
            Assert.That(new GameContent(data, "normal").GetRules().FallingFullDepth, Is.True);
        }

        // 真偽だけを通す。文字列・数値を真偽に変換しない。null は「書かない（false）」とは別で、エラーにする。
        [TestCase("true", TestName = "文字列のtrueは弾く")]
        [TestCase(1, TestName = "数値の1は弾く")]
        [TestCase(0, TestName = "数値の0は弾く")]
        [TestCase(null, TestName = "nullは弾く")]
        public void WrongTypeIsRejected(object value)
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken(Key).Replace(value == null ? JValue.CreateNull() : new JValue(value));

            var issues = Validate(balance);

            Assert.That(issues, Has.Length.EqualTo(1));
            Assert.That(issues[0].File, Is.EqualTo(ContentFiles.Balance));
            Assert.That(issues[0].Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issues[0].Key, Is.EqualTo(Key));
        }

        [TestCase(true, "core.falling", TestName = "fallingがnullなら弾く")]
        [TestCase(false, "core.falling.depthPct", TestName = "fallingの知らないキーは弾く")]
        public void NullFallingAndUnknownKeyAreRejected(bool nullFalling, string expectedKey)
        {
            var balance = ReadBalance(W38Directory);
            if (nullFalling)
                balance.SelectToken("core.falling").Replace(JValue.CreateNull());
            else
                ((JObject)balance.SelectToken("core.falling")).Add("depthPct", 1);

            var issues = Validate(balance);

            Assert.That(issues, Has.Length.EqualTo(1));
            Assert.That(issues[0].File, Is.EqualTo(ContentFiles.Balance));
            Assert.That(issues[0].Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issues[0].Key, Is.EqualTo(expectedKey));
        }
    }
}
