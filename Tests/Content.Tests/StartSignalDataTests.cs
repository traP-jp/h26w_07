using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // W56：開店前の長さと、開始の合図を出す時間（仕様書 12.3、制作データ管理設計書 8.2・8章）。
    [Category("B06"), Category("W56")]
    public sealed class StartSignalDataTests
    {
        const string Opening = "core.opening.sec";
        const string Ready = "presentation.startSignal.readySec";
        const string Go = "presentation.startSignal.goSec";

        static string W38Directory => Path.Combine(TestContext.CurrentContext.TestDirectory, "W38");

        static string ProductionDirectory => Path.Combine(TestContext.CurrentContext.TestDirectory, "Production");

        static JObject ReadBalance() =>
            JObject.Parse(Encoding.UTF8.GetString(ContentFiles.ReadFrom(W38Directory)(ContentFiles.Balance)));

        static JObject Balance(object opening, object ready, object go)
        {
            var balance = ReadBalance();
            foreach (var (path, value) in new[] { (Opening, opening), (Ready, ready), (Go, go) })
                balance.SelectToken(path).Replace(value == null ? JValue.CreateNull() : new JValue(value));
            return balance;
        }

        static System.Func<string, byte[]> With(JObject balance)
        {
            var read = ContentFiles.ReadFrom(W38Directory);
            return file => file == ContentFiles.Balance ? Encoding.UTF8.GetBytes(balance.ToString()) : read(file);
        }

        static (long OpeningTicks, float Ready, float Go) Load(JObject balance)
        {
            Assert.That(ContentValidator.ValidateCatalog(With(balance)), Is.Empty);
            return Values(new GameContent(ContentData.Read(With(balance)), "normal"));
        }

        static (long, float, float) Values(GameContent content)
        {
            var rules = content.Catalog.Rules;
            return (content.GetRules().OpeningTicks, rules.StartReadySeconds, rules.StartGoSeconds);
        }

        static void CheckRejected(JObject balance, string key)
        {
            var issue = ContentValidator.ValidateCatalog(With(balance)).Single();
            Assert.That(issue.File, Is.EqualTo(ContentFiles.Balance));
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Key, Is.EqualTo(key));
        }

        // 2.5 秒の開店前のうち、最後の 1.5 秒に「Ready?」を出し、「GO!」を 0.8 秒出す。営業の長さには含めない。
        [Test, Category("W35-01"), Description("W56-09")]
        public void ProductionValuesReachTheRulesAndTheCatalog()
        {
            var content = new GameContent(ContentData.Read(ContentFiles.ReadFrom(ProductionDirectory)), "normal");
            Assert.That(Values(content), Is.EqualTo((150L, 1.5f, 0.8f)));
            Assert.That(content.GetRules().DurationTicks, Is.EqualTo(10800));
        }

        [TestCase("core", "opening", 0L, 0f, 3f)]
        [TestCase("core.opening", "sec", 0L, 0f, 3f)]
        [TestCase("presentation", "startSignal", 240L, 0f, 0.8f)]
        [TestCase("presentation.startSignal", "readySec", 240L, 0f, 3f)]
        [TestCase("presentation.startSignal", "goSec", 240L, 2f, 0.8f)]
        [Description("W56-09")]
        public void MissingValuesUseTheDefaults(string parent, string key, long opening, float ready, float go)
        {
            // 省いたキーだけが既定になることを見分けるため、残りは既定と違う値にする。
            // 開店前を省くと 0 秒になり、readySec はそれ以下にしかできない。
            var balance = Balance(4, parent.StartsWith("core", System.StringComparison.Ordinal) ? 0 : 2, 3);
            ((JObject)balance.SelectToken(parent)).Remove(key);
            Assert.That(Load(balance), Is.EqualTo((opening, ready, go)));
        }

        [Test, Description("W56-09")]
        public void OmittedValuesKeepTheOldStart()
        {
            var balance = ReadBalance();
            ((JObject)balance["core"]).Remove("opening");
            ((JObject)balance["presentation"]).Remove("startSignal");
            Assert.That(Load(balance), Is.EqualTo((0L, 0f, 0.8f)));
            // 整形は省いたキーも既定の値で書き出す。
            var formatted = JObject.Parse(ContentJson.Format(ContentData.Read(With(balance)).Balance));
            Assert.That(new[] { Opening, Ready, Go }.Select(path => (decimal)formatted.SelectToken(path)),
                Is.EqualTo(new[] { 0m, 0m, 0.8m }));
        }

        [TestCase(0, 0, 0.8, 0L)]
        [TestCase(10, 0, 5, 600L)]
        [TestCase(10, 10, 0.1, 600L)]
        [TestCase(1.5, 1.5, 5, 90L)]
        [Description("W56-09")]
        public void AcceptsTheLimits(double opening, double ready, double go, long ticks)
        {
            Assert.That(Load(Balance(opening, ready, go)), Is.EqualTo((ticks, (float)ready, (float)go)));
        }

        [TestCase(-0.1, 0, 0.8, Opening)]
        [TestCase(10.1, 0, 0.8, Opening)]
        [TestCase(2.5, -0.1, 0.8, Ready)]
        [TestCase(2.5, 2.6, 0.8, Ready)]
        [TestCase(0, 0.1, 0.8, Ready)]
        [TestCase(2.5, 1.5, 0, Go)]
        [TestCase(2.5, 1.5, -0.1, Go)]
        [TestCase(2.5, 1.5, 5.1, Go)]
        [Description("W56-09")]
        public void RejectsValuesOutsideTheLimits(double opening, double ready, double go, string key)
        {
            CheckRejected(Balance(opening, ready, go), key);
        }

        [Test, Description("W56-09")]
        public void WrongTypesAndNullsAreRejected(
            [Values(Opening, Ready, Go)] string path, [Values("1", true, null)] object value)
        {
            var balance = ReadBalance();
            balance.SelectToken(path).Replace(value == null ? JValue.CreateNull() : new JValue(value));
            CheckRejected(balance, path);
        }

        [TestCase("core.opening")]
        [TestCase("presentation.startSignal")]
        [Description("W56-09")]
        public void UnknownKeysAndNullSectionsAreRejected(string parent)
        {
            var unknown = ReadBalance();
            ((JObject)unknown.SelectToken(parent)).Add("ticks", 1);
            CheckRejected(unknown, parent + ".ticks");

            var none = ReadBalance();
            none.SelectToken(parent).Replace(JValue.CreateNull());
            CheckRejected(none, parent);
        }
    }
}
