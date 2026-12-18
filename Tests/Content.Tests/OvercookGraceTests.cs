using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // 猶予の境目（C03-08）。balance.json の core.overcook.gracePct（%）で調整する。
    // 品質を下げ始める進捗と、加熱しすぎの演出（煙・振動）を始める進捗は、この1つの値にそろえる（仕様書 6.4・12.2）。
    [Category("B06")]
    public sealed class OvercookGraceTests
    {
        const string Key = "core.overcook.gracePct";

        // W38 の見本の overcook.limitPct
        const double SampleOvercookLimitPct = 125;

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

        // 1 以上の倍率（100% = 1）に直すのは読み込みの1か所だけ。Core の品質と、表示の境目に同じ値が入る。製品の値は 115%。
        [Test]
        public void ProductionValueBecomesTheSameFractionForScoringAndDisplay()
        {
            var production = Path.Combine(TestContext.CurrentContext.TestDirectory, "Production");
            var data = ContentData.Read(ContentFiles.ReadFrom(production));
            var content = new GameContent(data, "normal");

            Assert.That(data.Balance.Core.Overcook.GracePct, Is.EqualTo(115m));
            Assert.That(data.Balance.Core.Overcook.LimitPct, Is.EqualTo(150m));
            Assert.That(content.GetRules().OvercookGrace, Is.EqualTo(1.15m));
            Assert.That(content.Catalog.Rules.OverheatDisplayThreshold, Is.EqualTo(1.15f));
        }

        [Test]
        public void MissingValueDefaultsToExactlyOneHundredPercent()
        {
            var balance = ReadBalance(W38Directory);
            ((JObject)balance.SelectToken("core.overcook")).Remove("gracePct");

            Assert.That(Validate(balance), Is.Empty);
            var data = ContentData.Read(With(balance, W38Directory));
            var content = new GameContent(data, "normal");
            Assert.That(data.Balance.Core.Overcook.GracePct, Is.EqualTo(100m));
            Assert.That(content.GetRules().OvercookGrace, Is.EqualTo(1m));
            Assert.That(content.Catalog.Rules.OverheatDisplayThreshold, Is.EqualTo(1f));
        }

        // 下限は 100 以上、上限は焦げの限界（overcook.limitPct）より小さい。
        // W38 の料理は必要120Tick、限界125% は 150 Tick で失敗する。上限の細かい境目は下の Tick の検証で確かめる。
        [TestCase(99.9999, false, TestName = "100の直前は弾く")]
        [TestCase(100, true, TestName = "ちょうど100は通す")]
        [TestCase(110, true, TestName = "100と焦げの限界の間は通す")]
        [TestCase(SampleOvercookLimitPct, false, TestName = "焦げの限界ちょうどは弾く")]
        [TestCase(125.0001, false, TestName = "焦げの限界を超えたら弾く")]
        [TestCase(0, false, TestName = "0は弾く")]
        [TestCase(-5, false, TestName = "負の値は弾く")]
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

        // 焦げの限界を境目以下にすると、猶予の途中で失敗する（煙も振動も出ないまま失敗する）。
        [TestCase(115, 115, TestName = "焦げの限界を境目と同じにしたら弾く")]
        [TestCase(110, 115, TestName = "焦げの限界を境目より下にしたら弾く")]
        // 実行時は float で比べる。decimal では差があっても、float で同じ値になる組み合わせも弾く。
        [TestCase(115.000001, 115, TestName = "floatで同じ値になる限界も弾く")]
        public void LoweringTheOvercookLimitToTheGraceIsRejected(double limitPct, double gracePct)
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken("core.overcook.limitPct").Replace(new JValue(limitPct));
            balance.SelectToken(Key).Replace(new JValue(gracePct));

            var issue = Validate(balance).Single();

            Assert.That(issue.Key, Is.EqualTo(Key));
        }

        [Test]
        public void LoweringTheOvercookLimitIsAcceptedWhileItStaysAboveTheGrace()
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken("core.overcook.limitPct").Replace(new JValue(116));
            balance.SelectToken(Key).Replace(new JValue(115));

            Assert.That(Validate(balance).Select(i => i.Message), Is.Empty);
        }

        // 全料理で、焦げる（失敗する）前に加熱しすぎを少なくとも1 Tick は見せられる値に限る。
        // 進捗が境目を超える最初の Tick が、上限に達する Tick より前になければ、演出が0 Tick のまま失敗する。
        // 製品は上限150%。必要180・240・300 Tick の料理があり、180 Tick の料理がいちばん狭い（270 Tick で失敗）。
        [TestCase(115, true, TestName = "製品の値の115%は通す")]
        [TestCase(149.9, false, TestName = "境目149.9%と上限150%は演出が0 Tickなので弾く")]
        [TestCase(149.44, true, TestName = "境目と上限が1 Tickぶん離れた境界の値は通す")]
        [TestCase(149.45, false, TestName = "境目と上限が同じTickになる値は弾く")]
        public void EveryDishMustShowTheOverheatAtLeastOneTickBeforeItFails(double value, bool valid)
        {
            var balance = ReadBalance(ProductionDirectory);
            balance.SelectToken(Key).Replace(new JValue(value));

            var issues = Validate(balance, ProductionDirectory);

            if (valid)
            {
                Assert.That(issues.Select(i => i.Message), Is.Empty);
                return;
            }
            var issue = issues.Single();
            Assert.That(issue.Key, Is.EqualTo(Key));
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
        }

        // W38 の料理は必要120Tick、限界125%（150 Tick で失敗）。149 Tick 目に演出が出れば通る。
        [TestCase(124.16, true, TestName = "W38は124.16%なら149 Tick目に演出が出るので通す")]
        [TestCase(124.17, false, TestName = "W38は124.17%だと150 Tick目になり失敗と同じなので弾く")]
        public void TheTickBoundaryIsExactForASingleDish(double value, bool valid)
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken(Key).Replace(new JValue(value));

            var issues = Validate(balance);

            Assert.That(issues.Length, Is.EqualTo(valid ? 0 : 1));
            if (!valid) Assert.That(issues.Single().Key, Is.EqualTo(Key));
        }

        // 境目がちょうど Tick の比になる値。表示は「超えたら」（>）なので、ちょうどの Tick はまだ完成のまま見える。
        // 限界125.5% は 151 Tick 目に失敗する（150/120 = 125% は届かない）。境目125% なら150 Tick は境目ちょうどで、
        // 演出が出るのも151 Tick 目になり、失敗と同じなので弾く。「以上」で比べると150 Tick 目に出ると誤って通してしまう。
        [Test]
        public void AGraceExactlyOnATickRatioShowsNothingUntilTheNextTick()
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken("core.overcook.limitPct").Replace(new JValue(125.5));
            balance.SelectToken(Key).Replace(new JValue(125));

            var issue = Validate(balance).Single();

            Assert.That(issue.Key, Is.EqualTo(Key));
        }

        // 減点は読み込んだ decimal、表示は float の比で始まる。float では境目と同じ値になる進捗があると、
        // 減点だけが1 Tick 早く始まるので弾く。W38 は必要120Tick で、138 Tick 目がちょうど115%。
        // 114.9999999% は、138 Tick 目で減点が始まるのに、表示は139 Tick 目からになる。
        [TestCase("114.9999999", false, TestName = "減点の始まりが表示より1Tick早くなる値は弾く")]
        [TestCase("115", true, TestName = "境目ちょうどのTickがある値は通す")]
        [TestCase("114.99998", true, TestName = "floatでも区別できる小数の値は通す")]
        public void TheQualityAndTheDisplayMustStartOnTheSameTick(string value, bool valid)
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken(Key).Replace(new JValue(
                decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture)));

            var issues = Validate(balance);

            Assert.That(issues.Select(i => i.Key), Is.EqualTo(valid ? new string[0] : new[] { Key }));
        }

        // 小数の % も、採点には読み込んだ値のまま、表示にはその値を float にして渡す。
        [Test]
        public void AFractionalValueReachesTheScoringWithoutRounding()
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(ProductionDirectory));
            data.Balance.Core.Overcook.GracePct = 114.99998m;

            var content = new GameContent(data, "normal");

            Assert.That(content.GetRules().OvercookGrace, Is.EqualTo(1.1499998m));
            Assert.That(content.Catalog.Rules.OverheatDisplayThreshold, Is.EqualTo(1.1499998f));
        }

        // 失敗の Tick も Core と同じ float の比で求める。限界125.0000001% は float では125% と同じ値になり、
        // Core は150 Tick 目に失敗する（decimal の比では151 Tick 目）。境目124.17% の演出も150 Tick 目なので弾く。
        [Test]
        public void TheFailureTickUsesTheSameFloatRatioAsCore()
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken("core.overcook.limitPct").Replace(new JValue(125.0000001m));
            balance.SelectToken(Key).Replace(new JValue(124.17));

            var issue = Validate(balance).Single();

            Assert.That(issue.Key, Is.EqualTo(Key));
        }

        [Test]
        public void GameContentRejectsAValueThatNeverShowsTheOverheatBeforeItFails()
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(ProductionDirectory));
            data.Balance.Core.Overcook.GracePct = 149.9m;

            var error = Assert.Throws<InvalidDataException>(() => new GameContent(data, "normal"));

            Assert.That(error.Message, Does.Contain(Key));
        }

        // null は「書かない（既定100）」とは別で、エラーにする。
        [Test]
        public void NullIsRejectedUnlikeAMissingValue()
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken(Key).Replace(JValue.CreateNull());

            var issues = Validate(balance);

            Assert.That(issues, Has.Length.EqualTo(1));
            Assert.That(issues[0].File, Is.EqualTo(ContentFiles.Balance));
            Assert.That(issues[0].Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issues[0].Key, Does.Contain("gracePct"));
        }

        // ゲームの読み込み（GameContent）でも、Editor の検証を通さずに同じ検証が働く。
        [TestCase(99, TestName = "100の直前は読み込みで弾く")]
        [TestCase(125, TestName = "焦げの限界ちょうどは読み込みで弾く")]
        [TestCase(126, TestName = "焦げの限界を超えたら読み込みで弾く")]
        public void GameContentRejectsInvalidValueBeforeRegistration(int value)
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(W38Directory));
            data.Balance.Core.Overcook.GracePct = value;

            var error = Assert.Throws<InvalidDataException>(() => new GameContent(data, "normal"));

            Assert.That(error.Message, Does.Contain(Key));
        }

        [Test]
        public void ProductionValueIsBelowItsOvercookLimit()
        {
            var production = Path.Combine(TestContext.CurrentContext.TestDirectory, "Production");
            var data = ContentData.Read(ContentFiles.ReadFrom(production));

            Assert.That(data.Balance.Core.Overcook.GracePct,
                Is.GreaterThanOrEqualTo(100m).And.LessThan(data.Balance.Core.Overcook.LimitPct));
        }
    }
}
