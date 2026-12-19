using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // W52：虫の出現の予告の長さ・受け渡し口を避ける距離・予告の不透明度（仕様書 10.1、制作データ管理設計書 8.2）。
    [Category("B06"), Category("W52")]
    public sealed class BugFlowDataTests
    {
        const string WarningSec = "core.bug.warningSec";
        const string PortClearance = "core.bug.portClearance";
        const string Opacity = "presentation.bug.warningOpacityPct";

        static string W38Directory => Path.Combine(TestContext.CurrentContext.TestDirectory, "W38");

        static string ProductionDirectory => Path.Combine(TestContext.CurrentContext.TestDirectory, "Production");

        static JObject ReadBalance() =>
            JObject.Parse(Encoding.UTF8.GetString(ContentFiles.ReadFrom(W38Directory)(ContentFiles.Balance)));

        static System.Func<string, byte[]> With(JObject balance)
        {
            var read = ContentFiles.ReadFrom(W38Directory);
            return file => file == ContentFiles.Balance ? Encoding.UTF8.GetBytes(balance.ToString()) : read(file);
        }

        static (long WarningTicks, float PortClearance, float Opacity) Load(JObject balance)
        {
            Assert.That(ContentValidator.ValidateCatalog(With(balance)), Is.Empty);
            return Values(new GameContent(ContentData.Read(With(balance)), "normal"));
        }

        static (long, float, float) Values(GameContent content)
        {
            var bug = content.GetRules().Bug;
            return (bug.WarningTicks, bug.PortClearance, content.Catalog.Rules.BugWarningOpacity);
        }

        static void CheckRejected(JObject balance, string key)
        {
            var issue = ContentValidator.ValidateCatalog(With(balance)).Single();
            Assert.That(issue.File, Is.EqualTo(ContentFiles.Balance));
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Key, Is.EqualTo(key));
        }

        // 1秒前に予告し、口から 1.5 ユニットを避け、50% の濃さで描く。
        [Test, Category("W35-01")]
        public void ProductionValuesReachTheRulesAndTheCatalog()
        {
            var content = new GameContent(ContentData.Read(ContentFiles.ReadFrom(ProductionDirectory)), "normal");
            Assert.That(Values(content), Is.EqualTo((60L, 1.5f, 0.5f)));
        }

        [Test]
        public void ExplicitValuesAreRead()
        {
            var balance = ReadBalance();
            balance.SelectToken(WarningSec).Replace(new JValue(0.75));
            balance.SelectToken(PortClearance).Replace(new JValue(2.25));
            balance.SelectToken(Opacity).Replace(new JValue(40));
            Assert.That(Load(balance), Is.EqualTo((45L, 2.25f, 0.4f)));
        }

        [TestCase("core.bug", "warningSec", 0L, 3f, 0.8f)]
        [TestCase("core.bug", "portClearance", 120L, 0f, 0.8f)]
        [TestCase("presentation.bug", "warningOpacityPct", 120L, 3f, 0.5f)]
        [TestCase("presentation", "bug", 120L, 3f, 0.5f)]
        public void MissingValuesUseTheDefaults(string parent, string key, long warningTicks, float clearance, float opacity)
        {
            // 省いたキーだけが既定になることを見分けるため、残りは既定と違う値にする。
            var balance = ReadBalance();
            balance.SelectToken(WarningSec).Replace(new JValue(2));
            balance.SelectToken(PortClearance).Replace(new JValue(3));
            balance.SelectToken(Opacity).Replace(new JValue(80));
            ((JObject)balance.SelectToken(parent)).Remove(key);

            Assert.That(Load(balance), Is.EqualTo((warningTicks, clearance, opacity)));
            // 整形は省いたキーも既定の値で書き出す。
            var formatted = JObject.Parse(ContentJson.Format(ContentData.Read(With(balance)).Balance));
            Assert.That((double)formatted.SelectToken(WarningSec), Is.EqualTo(warningTicks / 60d));
            Assert.That((float)formatted.SelectToken(PortClearance), Is.EqualTo(clearance));
            Assert.That((float)formatted.SelectToken(Opacity), Is.EqualTo(opacity * 100));
        }

        [Test]
        public void WrongTypesAndNullsAreRejected(
            [Values(WarningSec, PortClearance, Opacity)] string path, [Values("1", true, null)] object value)
        {
            var balance = ReadBalance();
            balance.SelectToken(path).Replace(value == null ? JValue.CreateNull() : new JValue(value));
            CheckRejected(balance, path);
        }

        [TestCase("core.bug")]
        [TestCase("presentation.bug")]
        public void UnknownKeysAreRejected(string parent)
        {
            var balance = ReadBalance();
            ((JObject)balance.SelectToken(parent)).Add("warningTicks", 1);
            CheckRejected(balance, parent + ".warningTicks");
        }

        [Test]
        public void NullPresentationIsRejected()
        {
            var balance = ReadBalance();
            balance.SelectToken("presentation.bug").Replace(JValue.CreateNull());
            CheckRejected(balance, "presentation.bug");
        }
    }
}
