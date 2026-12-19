using System;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // W64：盤面の絵の歪みの強さ（制作データ管理設計書 8.4 の stage.distortionPct、12.2）。
    [Category("B06"), Category("W64")]
    public sealed class DistortionDataTests
    {
        const string Key = "stage.distortionPct";

        static string W38Directory => Path.Combine(TestContext.CurrentContext.TestDirectory, "W38");

        static string ProductionDirectory => Path.Combine(TestContext.CurrentContext.TestDirectory, "Production");

        static JObject ReadVisuals() =>
            JObject.Parse(Encoding.UTF8.GetString(ContentFiles.ReadFrom(W38Directory)(ContentFiles.Visuals)));

        static JObject Visuals(object pct)
        {
            var visuals = ReadVisuals();
            ((JObject)visuals["stage"])["distortionPct"] = pct == null ? JValue.CreateNull() : new JValue(pct);
            return visuals;
        }

        static JObject WithoutKey()
        {
            var visuals = ReadVisuals();
            ((JObject)visuals["stage"]).Remove("distortionPct");
            return visuals;
        }

        static Func<string, byte[]> With(JObject visuals)
        {
            var read = ContentFiles.ReadFrom(W38Directory);
            return file => file == ContentFiles.Visuals ? Encoding.UTF8.GetBytes(visuals.ToString()) : read(file);
        }

        static GameContent Load(JObject visuals)
        {
            Assert.That(ContentValidator.ValidateCatalog(With(visuals)), Is.Empty);
            return new GameContent(ContentData.Read(With(visuals)), "normal");
        }

        static void CheckRejected(JObject visuals)
        {
            var issue = ContentValidator.ValidateCatalog(With(visuals)).Single();
            Assert.That(issue.File, Is.EqualTo(ContentFiles.Visuals));
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Key, Is.EqualTo(Key));
        }

        // 書かなければ 100（計算どおり）。整形すると 100 が書き出される。
        [Test]
        public void MissingDistortionUsesOneHundred()
        {
            var visuals = WithoutKey();
            var content = Load(visuals);
            Assert.That(content.Catalog.Stage.DistortionStrength, Is.EqualTo(1f));
            var data = ContentData.Read(With(visuals));
            Assert.That(data.Visuals.Stage.DistortionPct, Is.EqualTo(100f));
            var formatted = JObject.Parse(ContentJson.Format(data.Visuals));
            Assert.That((float)formatted.SelectToken(Key), Is.EqualTo(100f));
        }

        [TestCase(0, 0f)]
        [TestCase(50, 0.5f)]
        [TestCase(100, 1f)]
        public void WrittenDistortionReachesTheCatalog(int pct, float strength)
        {
            var visuals = Visuals(pct);
            Assert.That(ContentData.Read(With(visuals)).Visuals.Stage.DistortionPct, Is.EqualTo((float)pct));
            Assert.That(Load(visuals).Catalog.Stage.DistortionStrength, Is.EqualTo(strength));
        }

        [TestCase(-1)]
        [TestCase(101)]
        public void RejectsDistortionOutsideTheRange(int pct)
        {
            CheckRejected(Visuals(pct));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void RejectsNonFiniteDistortion(float value)
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(W38Directory));
            data.Visuals.Stage.DistortionPct = value;
            var ex = Assert.Throws<InvalidDataException>(() => new GameContent(data, "normal"));
            Assert.That(ex.Data["Key"], Is.EqualTo(Key));
        }

        [Test]
        public void WrongTypesAndNullAreRejected([Values("50", true, null)] object value)
        {
            CheckRejected(Visuals(value));
        }

        [Test]
        public void DistortionSurvivesFormatting()
        {
            var data = ContentData.Read(With(Visuals(50)));
            var text = ContentJson.Format(data.Visuals);
            Assert.That(text, Does.Contain("\"distortionPct\": 50,"));
            Assert.That(text.IndexOf("\"artAnchor\"", StringComparison.Ordinal),
                Is.LessThan(text.IndexOf("\"distortionPct\"", StringComparison.Ordinal)));
            Assert.That(text.IndexOf("\"distortionPct\"", StringComparison.Ordinal),
                Is.LessThan(text.IndexOf("\"shadowOpacity\"", StringComparison.Ordinal)));

            var visuals = JObject.Parse(text);
            Assert.That(Load(visuals).Catalog.Stage.DistortionStrength, Is.EqualTo(0.5f));
            var again = ContentData.Read(With(visuals));
            Assert.That(again.Visuals.Stage.DistortionPct, Is.EqualTo(50f));
            Assert.That(ContentJson.Format(again.Visuals), Is.EqualTo(text));
        }

        [Test]
        public void DistortionIsOptionalInTheSchema()
        {
            var stage = JObject.Parse(ContentSchema.Generate(ContentFiles.Visuals))["definitions"]["StageData"];
            Assert.That(stage["required"].Values<string>(), Does.Not.Contain("distortionPct"));
            var property = stage["properties"]["distortionPct"];
            Assert.That((string)property["type"], Is.EqualTo("number"));
            Assert.That((string)property["description"], Is.Not.Empty);
        }

        // 本番は今の半分の歪み（2026-12-19、moppu599 の決定）。
        [Test, Category("W35-01")]
        public void ProductionDistortionIsHalf()
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(ProductionDirectory));
            Assert.That(data.Visuals.Stage.DistortionPct, Is.EqualTo(50f));
            var content = new GameContent(data, "normal");
            Assert.That(content.Catalog.Stage.DistortionStrength, Is.EqualTo(0.5f));
        }
    }
}
