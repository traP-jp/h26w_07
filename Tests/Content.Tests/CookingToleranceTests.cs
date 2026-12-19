using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // 適温から少し外れたときの調理（C02-07、仕様書 6.2）。balance.json の core.cooking で調整する。
    // 書かなければどれも0（適温の外では進まない、今までどおり）。
    [Category("B06")]
    public sealed class CookingToleranceTests
    {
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

        // core の overcook の直後に cooking を足す（仕様の表の並び）。
        static JObject WithCooking(JToken cooking)
        {
            var balance = ReadBalance(W38Directory);
            ((JObject)balance["core"]).Property("overcook").AddAfterSelf(new JProperty("cooking", cooking));
            return balance;
        }

        static void AssertTolerance(Hackathon26Win07.Game.Core.CookingToleranceRule rule, float low, decimal speed,
            float high)
        {
            Assert.That(rule.LowTemperature, Is.EqualTo(low));
            Assert.That(rule.LowSpeed, Is.EqualTo(speed));
            Assert.That(rule.HighTemperature, Is.EqualTo(high));
        }

        // 見本（W38）は cooking を書かない。省略しても format は cooking を書き足さず、整形の検査に通る。
        [Test, Category("C02-07")]
        public void MissingCookingKeepsTheRulesAndTheFormat()
        {
            var bytes = ContentFiles.ReadFrom(W38Directory)(ContentFiles.Balance);
            var core = (JObject)ReadBalance(W38Directory)["core"];
            Assert.That(core.ContainsKey("cooking"), Is.False);

            var data = ContentData.Read(ContentFiles.ReadFrom(W38Directory));
            Assert.That(data.Balance.Core.Cooking, Is.Null);
            AssertTolerance(new GameContent(data, "normal").GetRules().CookingTolerance, 0f, 0m, 0f);
            Assert.That(ContentJson.ToBytes(data.Balance), Is.EqualTo(bytes));
        }

        // 製品の値は低温側 15℃・50%、高温側 10℃（#75 の試遊用。moppu599 の決定）。
        [Test, Category("C02-07")]
        public void ProductionValuesBecomeTheRules()
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(ProductionDirectory));

            Assert.That(data.Balance.Core.Cooking, Is.Not.Null);
            Assert.That(data.Balance.Core.Cooking.LowToleranceTemp, Is.EqualTo(15f));
            Assert.That(data.Balance.Core.Cooking.LowSpeedPct, Is.EqualTo(50m));
            Assert.That(data.Balance.Core.Cooking.HighToleranceTemp, Is.EqualTo(10f));
            AssertTolerance(new GameContent(data, "normal").GetRules().CookingTolerance, 15f, 0.5m, 10f);
            Assert.That(ContentValidator.ValidateDirectory(ProductionDirectory).Where(i => i.Code == "format"),
                Is.Empty);
        }

        // % は読み込みで比（50% → 0.5）に直す。温度はそのまま℃で渡す。
        [Test, Category("C02-07")]
        public void PlaytestValuesBecomeTheRules()
        {
            var balance = WithCooking(new JObject
            {
                ["lowToleranceTemp"] = 15,
                ["lowSpeedPct"] = 50,
                ["highToleranceTemp"] = 10
            });

            Assert.That(Validate(balance).Select(i => i.Message), Is.Empty);
            var content = new GameContent(ContentData.Read(With(balance, W38Directory)), "normal");
            AssertTolerance(content.GetRules().CookingTolerance, 15f, 0.5m, 10f);
        }

        // cooking を書いたときも、中の3つは書かなければ0。
        [Test, Category("C02-07")]
        public void MissingFieldsDefaultToZero()
        {
            var balance = WithCooking(new JObject { ["lowToleranceTemp"] = 15 });

            Assert.That(Validate(balance).Select(i => i.Message), Is.Empty);
            var content = new GameContent(ContentData.Read(With(balance, W38Directory)), "normal");
            AssertTolerance(content.GetRules().CookingTolerance, 15f, 0m, 0f);
        }

        // 3つとも0〜100（両端を含む）。
        [TestCase("lowToleranceTemp", -0.1, false)]
        [TestCase("lowToleranceTemp", 0, true)]
        [TestCase("lowToleranceTemp", 100, true)]
        [TestCase("lowToleranceTemp", 100.1, false)]
        [TestCase("lowSpeedPct", -0.1, false)]
        [TestCase("lowSpeedPct", 0, true)]
        [TestCase("lowSpeedPct", 100, true)]
        [TestCase("lowSpeedPct", 100.1, false)]
        [TestCase("highToleranceTemp", -0.1, false)]
        [TestCase("highToleranceTemp", 0, true)]
        [TestCase("highToleranceTemp", 100, true)]
        [TestCase("highToleranceTemp", 100.1, false)]
        [Category("C02-07")]
        public void ValuesMustBeWithinZeroAndOneHundred(string key, double value, bool valid)
        {
            var cooking = new JObject
            {
                ["lowToleranceTemp"] = 0,
                ["lowSpeedPct"] = 0,
                ["highToleranceTemp"] = 0
            };
            cooking[key] = value;
            var issues = Validate(WithCooking(cooking));

            if (valid)
            {
                Assert.That(issues.Select(i => i.Message), Is.Empty);
                return;
            }
            var issue = issues.Single();
            Assert.That(issue.File, Is.EqualTo(ContentFiles.Balance));
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Key, Is.EqualTo("core.cooking." + key));
        }

        // null は「書かない（0）」とは別で、エラーにする。
        [Test, Category("C02-07")]
        public void NullCookingIsRejected()
        {
            var issues = Validate(WithCooking(JValue.CreateNull()));
            Assert.That(issues, Has.Length.EqualTo(1));
            Assert.That(issues[0].Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issues[0].Key, Does.Contain("cooking"));

            issues = Validate(WithCooking(new JObject { ["lowSpeedPct"] = null }));
            Assert.That(issues, Has.Length.EqualTo(1));
            Assert.That(issues[0].Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issues[0].Key, Does.Contain("lowSpeedPct"));
        }

        // ゲームの読み込み（GameContent）でも、Editor の検証を通さずに同じ検証が働く。
        [Test, Category("C02-07")]
        public void GameContentRejectsInvalidValueBeforeRegistration()
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(W38Directory));
            data.Balance.Core.Cooking = new CookingData { LowSpeedPct = 101 };

            var error = Assert.Throws<InvalidDataException>(() => new GameContent(data, "normal"));

            Assert.That(error.Message, Does.Contain("core.cooking.lowSpeedPct"));
        }

        [Test, Category("C02-07")]
        public void FormatWritesTheThreeKeysInOrder()
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(W38Directory));
            data.Balance.Core.Cooking = new CookingData { LowToleranceTemp = 15, LowSpeedPct = 50, HighToleranceTemp = 10 };

            var core = (JObject)JObject.Parse(ContentJson.Format(data.Balance))["core"];
            var cooking = (JObject)core["cooking"];

            Assert.That(cooking.Properties().Select(p => p.Name),
                Is.EqualTo(new[] { "lowToleranceTemp", "lowSpeedPct", "highToleranceTemp" }));
            Assert.That((double)cooking["lowToleranceTemp"], Is.EqualTo(15));
            Assert.That((double)cooking["lowSpeedPct"], Is.EqualTo(50));
            Assert.That((double)cooking["highToleranceTemp"], Is.EqualTo(10));
            var keys = core.Properties().Select(p => p.Name).ToList();
            Assert.That(keys.IndexOf("cooking"), Is.EqualTo(keys.IndexOf("overcook") + 1));
        }

        // Schema でも cooking と中の3つは書かなくてよい。本番データが Schema の検査で落ちないようにする。
        [Test, Category("C02-07")]
        public void SchemaKeepsCookingOptional()
        {
            var definitions = JObject.Parse(ContentSchema.Generate(ContentFiles.Balance))["definitions"];
            Assert.That(definitions["CoreData"]["required"].Values<string>(), Does.Not.Contain("cooking"));
            var cooking = definitions["CookingData"];
            foreach (var key in new[] { "lowToleranceTemp", "lowSpeedPct", "highToleranceTemp" })
            {
                Assert.That(cooking["properties"][key], Is.Not.Null, key);
                Assert.That((string)cooking["properties"][key]["description"], Is.Not.Empty, key);
            }
            var required = cooking["required"];
            Assert.That(required == null || !required.Values<string>().Any(), Is.True);
        }
    }
}
