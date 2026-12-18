using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // 加熱しすぎの表示（煙・振動）を始める進捗。balance.json の presentation.overheatDisplayPct（%）で調整する。
    [Category("B06")]
    public sealed class OverheatDisplayTests
    {
        const string Key = "presentation.overheatDisplayPct";

        // W38 の見本の overcook.limitPct
        const double SampleOvercookLimitPct = 125;

        static string W38Directory => Path.Combine(TestContext.CurrentContext.TestDirectory, "W38");

        static JObject ReadBalance(string directory) =>
            JObject.Parse(Encoding.UTF8.GetString(ContentFiles.ReadFrom(directory)(ContentFiles.Balance)));

        static System.Func<string, byte[]> With(JObject balance, string directory)
        {
            var read = ContentFiles.ReadFrom(directory);
            return file => file == ContentFiles.Balance ? Encoding.UTF8.GetBytes(balance.ToString()) : read(file);
        }

        static ContentIssue[] Validate(JObject balance) =>
            ContentValidator.ValidateCatalog(With(balance, W38Directory)).ToArray();

        // 0〜1 の倍率に直すのは読み込みの1か所だけ。製品の値は 115%。
        [Test]
        public void ProductionValueBecomesAFractionOnTheCatalog()
        {
            var production = Path.Combine(TestContext.CurrentContext.TestDirectory, "Production");
            var data = ContentData.Read(ContentFiles.ReadFrom(production));

            Assert.That(data.Balance.Presentation.OverheatDisplayPct, Is.EqualTo(115f));
            Assert.That(new GameContent(data, "normal").Catalog.Rules.OverheatDisplayThreshold, Is.EqualTo(1.15f));
        }

        [Test]
        public void MissingValueDefaultsToExactlyOneHundredPercent()
        {
            var balance = ReadBalance(W38Directory);
            ((JObject)balance["presentation"]).Remove("overheatDisplayPct");

            Assert.That(Validate(balance), Is.Empty);
            var data = ContentData.Read(With(balance, W38Directory));
            Assert.That(data.Balance.Presentation.OverheatDisplayPct, Is.EqualTo(100f));
            Assert.That(new GameContent(data, "normal").Catalog.Rules.OverheatDisplayThreshold, Is.EqualTo(1f));
        }

        // 下限は 100 以上、上限は焦げの限界（overcook.limitPct）より小さい。1e30 などは decimal に直す前に弾く。
        [TestCase(99.9999, false, TestName = "100の直前は弾く")]
        [TestCase(100, true, TestName = "ちょうど100は通す")]
        [TestCase(124.9999, true, TestName = "焦げの限界の直前は通す")]
        [TestCase(SampleOvercookLimitPct, false, TestName = "焦げの限界ちょうどは弾く")]
        [TestCase(125.0001, false, TestName = "焦げの限界を超えたら弾く")]
        [TestCase(1001, false, TestName = "上限の1000を超えたら弾く")]
        [TestCase(1e30, false, TestName = "decimalに収まらない大きな値は例外にせず弾く")]
        public void ValueMustBeAtLeast100AndBelowTheOvercookLimit(double value, bool valid)
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken(Key).Replace(new JValue(value));

            var issues = Validate(balance);

            if (valid)
            {
                Assert.That(issues.Select(i => i.Message), Is.Empty);
                return;
            }
            var issue = issues.Single();
            Assert.That(issue.File, Is.EqualTo(ContentFiles.Balance));
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Key, Is.EqualTo(Key));
        }

        // 焦げの限界を表示の境目以下にすると、煙も振動も出ないまま失敗する。
        [TestCase(115, 115, TestName = "焦げの限界を境目と同じにしたら弾く")]
        [TestCase(110, 115, TestName = "焦げの限界を境目より下にしたら弾く")]
        // 実行時は float で比べる。decimal では差があっても、float で同じ値になる組み合わせも弾く。
        [TestCase(115.000001, 115, TestName = "floatで同じ値になる限界も弾く")]
        public void LoweringTheOvercookLimitToTheDisplayStartIsRejected(double limitPct, double displayPct)
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken("core.overcook.limitPct").Replace(new JValue(limitPct));
            balance.SelectToken(Key).Replace(new JValue(displayPct));

            var issue = Validate(balance).Single();

            Assert.That(issue.Key, Is.EqualTo(Key));
        }

        [Test]
        public void LoweringTheOvercookLimitIsAcceptedWhileItStaysAboveTheDisplayStart()
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken("core.overcook.limitPct").Replace(new JValue(115.5));
            balance.SelectToken(Key).Replace(new JValue(115));

            Assert.That(Validate(balance).Select(i => i.Message), Is.Empty);
        }

        // ゲームの読み込み（GameContent）でも、Editor の検証を通さずに同じ検証が働く。
        [TestCase(99f, TestName = "100の直前は読み込みで弾く")]
        [TestCase(125f, TestName = "焦げの限界ちょうどは読み込みで弾く")]
        [TestCase(1e30f, TestName = "大きすぎる値は読み込みで弾く")]
        [TestCase(float.NaN, TestName = "NaNは読み込みで弾く")]
        [TestCase(float.PositiveInfinity, TestName = "正の無限大は読み込みで弾く")]
        [TestCase(float.NegativeInfinity, TestName = "負の無限大は読み込みで弾く")]
        public void GameContentRejectsInvalidValueBeforeRegistration(float value)
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(W38Directory));
            data.Balance.Presentation.OverheatDisplayPct = value;

            var error = Assert.Throws<InvalidDataException>(() => new GameContent(data, "normal"));

            Assert.That(error.Message, Does.Contain(Key));
        }

        [Test]
        public void ProductionValueIsBelowItsOvercookLimit()
        {
            var production = Path.Combine(TestContext.CurrentContext.TestDirectory, "Production");
            var data = ContentData.Read(ContentFiles.ReadFrom(production));

            Assert.That((decimal)data.Balance.Presentation.OverheatDisplayPct,
                Is.GreaterThanOrEqualTo(100m).And.LessThan(data.Balance.Core.Overcook.LimitPct));
        }
    }
}
