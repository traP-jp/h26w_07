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
        [TestCase(ContentFiles.Balance, "presentation.falling.dropSec", "dropSec")]
        [TestCase(ContentFiles.Balance, "presentation.falling.dropElevation", "dropElevation")]
        [TestCase(ContentFiles.Balance, "presentation.falling.warningOpacityPct", "warningOpacityPct")]
        [TestCase(ContentFiles.Balance, "presentation.chill.flameScalePct", "flameScalePct")]
        [TestCase(ContentFiles.Visuals, "stage.shadowFadeElevation", "shadowFadeElevation")]
        [TestCase(ContentFiles.Visuals, "title.logo.scale", "scale")]
        [TestCase(ContentFiles.Visuals, "title.logo.order", "order")]
        [TestCase(ContentFiles.Visuals, "title.logo.elevation", "elevation")]
        [TestCase(ContentFiles.Visuals, "title.logo.pivot[0]", "pivot[0]")]
        [TestCase(ContentFiles.Visuals, "title.logo.pivot[1]", "pivot[1]")]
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
            else field.Replace(-1001);
            var issues = ContentValidator.ValidateCatalog(name => name == file
                ? Encoding.UTF8.GetBytes(json.ToString()) : read(name));
            var issue = issues.Single();
            Assert.That(issue.File, Is.EqualTo(file));
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Message, Does.Contain(expected));
            Assert.That(issue.Key, Is.EqualTo(path switch
            {
                "core.dishes" => "core.dishes[1].id",
                "dish" or "names" => path + ".unknown",
                _ => path
            }));
        }

        [Test]
        public void MissingAndMistypedFieldsRetainTheirPaths()
        {
            var read = ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "W38"));
            var json = JObject.Parse(Encoding.UTF8.GetString(read(ContentFiles.Visuals)));
            var logo = (JObject)json.SelectToken("title.logo");
            logo.Remove("scale");
            foreach (bool missing in new[] { true, false })
            {
                if (!missing) logo["scale"] = "large";
                var result = ContentValidator.ValidateCatalog(file => file == ContentFiles.Visuals
                    ? Encoding.UTF8.GetBytes(json.ToString()) : read(file));
                Assert.That(result.Single().Key, Is.EqualTo("title.logo.scale"));
            }
        }

        static void WithDirectory(Action<string, ContentData> test)
        {
            var dir = Directory.CreateTempSubdirectory("B06_");
            try
            {
                var data = ContentData.Read(ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "W38")));
                test(dir.FullName, data);
            }
            finally
            {
                dir.Delete(true);
            }
        }

        [Test]
        public void OnlyAnUnpublishedPairOfDisplayFilesCanBeMissing()
        {
            WithDirectory((dir, data) =>
            {
                var balance = Path.Combine(dir, ContentFiles.Balance);
                var visuals = Path.Combine(dir, ContentFiles.Visuals);
                var text = Path.Combine(dir, ContentFiles.Text);
                var empty = ContentValidator.ValidateDirectory(dir);
                Assert.That(empty.Single(i => i.File == ContentFiles.Balance && i.Code == "missing-file").Severity,
                    Is.EqualTo(ContentSeverity.Error));

                File.WriteAllBytes(balance, ContentJson.ToBytes(data.Balance));
                var waiting = ContentValidator.ValidateDirectory(dir);
                Assert.That(waiting.Where(i => i.Severity == ContentSeverity.Error), Is.Empty);
                Assert.That(waiting.Where(i => i.Code == "missing-file" && i.Severity == ContentSeverity.Warning)
                    .Select(i => i.File), Is.EquivalentTo(new[] { ContentFiles.Visuals, ContentFiles.Text }));

                File.WriteAllBytes(visuals, ContentJson.ToBytes(data.Visuals));
                AssertMissing(ContentFiles.Text);
                File.Delete(visuals);
                File.WriteAllBytes(text, ContentJson.ToBytes(data.Text));
                AssertMissing(ContentFiles.Visuals);

                void AssertMissing(string file)
                {
                    var missing = ContentValidator.ValidateDirectory(dir).Single(i => i.Code == "missing-file");
                    Assert.That(missing.File, Is.EqualTo(file));
                    Assert.That(missing.Severity, Is.EqualTo(ContentSeverity.Error));
                }
            });
        }

        [TestCase("schema-path")]
        [TestCase("format")]
        public void DirectoryChecksSchemaAndExactBytes(string code)
        {
            WithDirectory((dir, data) =>
            {
                if (code == "schema-path") data.Balance.Schema = "../Schema/visuals.schema.json";
                var bytes = ContentJson.ToBytes(data.Balance);
                if (code == "format") bytes = bytes.Append((byte)' ').ToArray();
                File.WriteAllBytes(Path.Combine(dir, ContentFiles.Balance), bytes);
                var issue = ContentValidator.ValidateDirectory(dir).Single(i => i.Severity == ContentSeverity.Error);
                Assert.That(issue.Code, Is.EqualTo(code));
                Assert.That(issue.File, Is.EqualTo(ContentFiles.Balance));
                if (code == "schema-path") Assert.That(issue.Key, Is.EqualTo("$schema"));
            });
        }

        [TestCase("logo.png", "logo.png")]
        [TestCase("なべ.png", "なへ\u3099.png")]
        [TestCase("なへ\u3099.png", "なべ.png")]
        public void ImagesMatchByNormalizedRelativePath(string assigned, string actual)
        {
            WithDirectory((dir, data) =>
            {
                data.Visuals.Title["logo"].Image = "title/" + assigned;
                File.WriteAllBytes(Path.Combine(dir, ContentFiles.Balance), ContentJson.ToBytes(data.Balance));
                File.WriteAllBytes(Path.Combine(dir, ContentFiles.Text), ContentJson.ToBytes(data.Text));
                File.WriteAllBytes(Path.Combine(dir, ContentFiles.Visuals), ContentJson.ToBytes(data.Visuals));
                var issues = ContentValidator.ValidateDirectory(dir);
                Assert.That(issues.Any(i => i.Severity == ContentSeverity.Error), Is.False);
                Assert.That(issues.Any(i => i.Code == "dummy" && i.Severity == ContentSeverity.Info), Is.True);
                Assert.That(issues.Single(i => i.Key == "title.logo.image").Severity, Is.EqualTo(ContentSeverity.Warning));

                var folder = Directory.CreateDirectory(Path.Combine(dir, "art", "title"));
                File.WriteAllBytes(Path.Combine(folder.FullName, actual), Array.Empty<byte>());
                File.WriteAllBytes(Path.Combine(folder.FullName, "extra.png"), Array.Empty<byte>());
                var found = ContentValidator.ValidateDirectory(dir);
                Assert.That(found.Any(i => i.Key == "title.logo.image" && i.Code == "missing-image"), Is.False);
                var unused = found.Single(i => i.Code == "unused-image");
                Assert.That(unused.Key, Is.EqualTo("title/extra.png"));
                Assert.That(unused.Severity, Is.EqualTo(ContentSeverity.Warning));
                Assert.That(found.Any(i => i.Severity == ContentSeverity.Error), Is.False);
            });
        }
    }
}
