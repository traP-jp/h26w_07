using System.IO;
using System.Linq;
using System.Text;
using Hackathon26Win07.Contracts.Game;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    public sealed class EndSignalDataTests
    {
        const string Section = "presentation.endSignal";
        const string Seconds = Section + ".finishSec";

        static System.Func<string, byte[]> Reader(string folder) =>
            ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, folder));

        static System.Func<string, byte[]> Modified(string path, string json)
        {
            var read = Reader("W38");
            var balance = JObject.Parse(Encoding.UTF8.GetString(read(ContentFiles.Balance)));
            var field = balance.SelectToken(path);
            if (json == null) field.Parent.Remove();
            else field.Replace(JToken.Parse(json));
            return file => file == ContentFiles.Balance ? Encoding.UTF8.GetBytes(balance.ToString()) : read(file);
        }

        [TestCase("Production", 1.5f)]
        [TestCase("W38", 0f)]
        public void FinishUsesTheCatalogTextAndSeconds(string folder, float seconds)
        {
            var catalog = new GameContent(ContentData.Read(Reader(folder)), "normal").Catalog;
            Assert.That(catalog.Rules.EndFinishSeconds, Is.EqualTo(seconds));
            Assert.That(catalog.UiTexts[GameUiTextKeys.SignalFinish], Is.EqualTo("Finish!"));
            Assert.That(GameUiTextKeys.Required, Has.Count.EqualTo(14));
            Assert.That(GameUiTextKeys.Required, Does.Contain(GameUiTextKeys.NewRecord));
            Assert.That(GameUiTextKeys.Required, Does.Contain(GameUiTextKeys.SignalFinish));
        }

        [TestCase(Section)]
        [TestCase(Seconds)]
        public void OmittedSignalFormatsAsZero(string path)
        {
            var read = Modified(path, null);
            Assert.That(ContentValidator.ValidateCatalog(read), Is.Empty);
            var data = ContentData.Read(read);
            Assert.That(new GameContent(data, "normal").Catalog.Rules.EndFinishSeconds, Is.Zero);
            var formatted = JObject.Parse(ContentJson.Format(data.Balance));
            Assert.That((decimal)formatted.SelectToken(Seconds), Is.Zero);
        }

        [TestCase(Section, "null", Section)]
        [TestCase(Section, "{'ticks':1}", Section + ".ticks")]
        [TestCase(Seconds, "null", Seconds)]
        [TestCase(Seconds, "'1'", Seconds)]
        [TestCase(Seconds, "true", Seconds)]
        public void InvalidFieldsKeepTheirPaths(string path, string json, string expected)
        {
            var issue = ContentValidator.ValidateCatalog(Modified(path, json)).Single();
            Assert.That(issue.File, Is.EqualTo(ContentFiles.Balance));
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Key, Is.EqualTo(expected));
        }
    }
}
