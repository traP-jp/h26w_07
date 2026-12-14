using System;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    [Category("B06")]
    public sealed class ContentSchemaTests
    {
        static readonly string[] HeatNames = { "low", "mid", "high" };
        static readonly string[] ImageTypes = { "string", "null" };

        static string Root()
        {
            for (var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); dir != null; dir = dir.Parent)
                if (Directory.Exists(Path.Combine(dir.FullName, "Tools", "ContentTool"))) return dir.FullName;
            throw new DirectoryNotFoundException("ContentTool のあるリポジトリが見つかりません");
        }

        [TestCase(ContentFiles.Balance)]
        [TestCase(ContentFiles.Visuals)]
        [TestCase(ContentFiles.Text)]
        public void GeneratedSchemaIsCurrent(string file)
        {
            var path = Path.Combine(Root(), ContentSchema.DirectoryName, ContentSchema.FileName(file));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(Encoding.UTF8.GetBytes(ContentSchema.Generate(file))),
                $"{file} の DTO と不一致。dotnet run --project Tools/ContentTool -- schema で再生成してください");
        }

        [Test]
        public void ThermometerHasRequiredNumericEndpointsAndDescriptions()
        {
            var definitions = JObject.Parse(ContentSchema.Generate(ContentFiles.Balance))["definitions"];
            var presentation = definitions["PresentationData"];
            Assert.That(presentation["required"].Values<string>(), Does.Contain("thermometer"));
            Assert.That((string)presentation["properties"]["thermometer"]["allOf"][0]["$ref"],
                Is.EqualTo("#/definitions/HeatRangeData"));
            var range = definitions["HeatRangeData"];
            foreach (var key in new[] { "minTemp", "maxTemp" })
            {
                Assert.That(range["required"].Values<string>(), Does.Contain(key));
                var field = range["properties"][key];
                Assert.That((string)field["type"], Is.EqualTo("number"));
                Assert.That((double)field["minimum"], Is.EqualTo((double)float.MinValue));
                Assert.That((double)field["maximum"], Is.EqualTo((double)float.MaxValue));
                Assert.That((string)field["description"], Does.Contain("℃"));
            }
            Assert.That(definitions["CoreData"]["required"].Values<string>(), Does.Not.Contain("difficulty"));
            var step = definitions.Children<JProperty>().Single(p => p.Value["properties"]["requiredSec"] != null);
            Assert.That(step.Value["properties"]["heat"]["enum"].Values<string>(), Is.EqualTo(HeatNames));
        }

        [Test]
        public void MapsAllowKeysButSlotsRequireNullableImage()
        {
            var schema = JObject.Parse(ContentSchema.Generate(ContentFiles.Visuals));
            Assert.That((bool)schema["additionalProperties"], Is.False);
            var slot = schema["definitions"]["SlotData"];
            Assert.That(slot["required"].Values<string>(), Does.Contain("image"));
            Assert.That(slot["properties"]["image"]["anyOf"].Select(t => (string)t["type"]),
                Is.EquivalentTo(ImageTypes));
            Assert.That((string)schema["properties"]["dish"]["additionalProperties"]["additionalProperties"]["$ref"],
                Is.EqualTo("#/definitions/SlotData"));
        }

        [Test]
        public void ProductionFilesPassValidation()
        {
            var issues = ContentValidator.ValidateDirectory(Path.Combine(Root(), ContentFiles.ResourcesDirectory));
            Assert.That(issues.Where(i => i.Severity == ContentSeverity.Error)
                .Select(i => $"{i.File} {i.Key} {i.Message}"), Is.Empty);
        }

        [TestCase(ContentFiles.Balance, "core.dishes", "重複")]
        [TestCase(ContentFiles.Balance, "core.dishes[0].baseScore", "baseScore")]
        [TestCase(ContentFiles.Balance, "presentation.nearBurnSmokePct", "nearBurnSmokePct")]
        [TestCase(ContentFiles.Visuals, "stage.shadowOpacity", "影")]
        [TestCase(ContentFiles.Visuals, "dish", "unknown")]
        [TestCase(ContentFiles.Text, "names", "unknown")]
        public void InvalidCatalogReportsFileAndCause(string file, string path, string expected)
        {
            var read = ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "W38"));
            var json = JObject.Parse(Encoding.UTF8.GetString(read(file)));
            var field = json.SelectToken(path);
            if (field is JArray dishes) dishes.Add(dishes[0].DeepClone());
            else if (field is JObject map) map.Add("unknown", map.Properties().First().Value.DeepClone());
            else field.Replace(-1);
            var issues = ContentValidator.ValidateCatalog(name => name == file
                ? Encoding.UTF8.GetBytes(json.ToString()) : read(name));
            var issue = issues.Single();
            Assert.That(issue.File, Is.EqualTo(file));
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Message, Does.Contain(expected));
        }

        [Test]
        public void UndeliveredArtIsNotADataError()
        {
            var dir = Directory.CreateTempSubdirectory("B06_");
            try
            {
                var data = ContentData.Read(ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "W38")));
                data.Visuals.Title["logo"].Image = "title/logo.png";
                File.WriteAllBytes(Path.Combine(dir.FullName, ContentFiles.Balance), ContentJson.ToBytes(data.Balance));
                File.WriteAllBytes(Path.Combine(dir.FullName, ContentFiles.Text), ContentJson.ToBytes(data.Text));
                Assert.That(ContentValidator.ValidateDirectory(dir.FullName).Single(i => i.Code == "missing-file").Severity,
                    Is.EqualTo(ContentSeverity.Error));
                File.WriteAllBytes(Path.Combine(dir.FullName, ContentFiles.Visuals), ContentJson.ToBytes(data.Visuals));
                var issues = ContentValidator.ValidateDirectory(dir.FullName);
                Assert.That(issues.Any(i => i.Severity == ContentSeverity.Error), Is.False);
                Assert.That(issues.Any(i => i.Code == "dummy" && i.Severity == ContentSeverity.Info), Is.True);
                Assert.That(issues.Single(i => i.Key == "title.logo.image").Severity, Is.EqualTo(ContentSeverity.Warning));
            }
            finally
            {
                dir.Delete(true);
            }
        }
    }
}
