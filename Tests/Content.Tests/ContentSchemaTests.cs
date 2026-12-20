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
            // W69: 全料理共通の皿（dish.plate）は dish の直下の1つ。料理の2段は残す。
            Assert.That((string)schema["properties"]["dish"]["properties"]["plate"]["$ref"],
                Is.EqualTo("#/definitions/SlotData"));
            Assert.That(schema["properties"]["dish"]["required"], Is.Null);
        }

        [Test]
        public void ProductionFilesPassValidation()
        {
            var issues = ContentValidator.ValidateDirectory(Path.Combine(Root(), ContentFiles.ResourcesDirectory));
            Assert.That(issues.Where(i => i.Severity == ContentSeverity.Error)
                .Select(i => $"{i.File} {i.Key} {i.Message}"), Is.Empty);
        }

        static JObject Fixture(string file) => JObject.Parse(File.ReadAllText(
            Path.Combine(TestContext.CurrentContext.TestDirectory, "W38", file)));

        static void CheckCatalog(string file, JObject json, string key, string reason = null)
        {
            var read = ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "W38"));
            var issues = ContentValidator.ValidateCatalog(name => name == file
                ? Encoding.UTF8.GetBytes(json.ToString()) : read(name));
            if (key == null)
            {
                Assert.That(issues.Select(i => i.Message), Is.Empty);
                return;
            }

            var issue = issues.Single();
            Assert.That(issue.File, Is.EqualTo(file));
            Assert.That(issue.Code, Is.EqualTo("catalog"));
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.Key, Is.EqualTo(key));
            if (reason != null) Assert.That(issue.Message, Does.Contain(reason));
        }

        [Test]
        public void DuplicateDishPointsToTheSecondId()
        {
            var json = Fixture(ContentFiles.Balance);
            var dishes = (JArray)json.SelectToken("core.dishes");
            dishes.Add(dishes[0].DeepClone());
            CheckCatalog(ContentFiles.Balance, json, "core.dishes[1].id", "重複");
        }

        [TestCase(ContentFiles.Visuals, "dish", "unknown")]
        [TestCase(ContentFiles.Text, "names", "unknown")]
        [TestCase(ContentFiles.Text, "ui", "unknown [choice].a'b")]
        [TestCase(ContentFiles.Visuals, "field", "not.a.slot")]
        public void UnknownKeysCanBeSelected(string file, string group, string key)
        {
            var json = Fixture(file);
            var map = (JObject)json[group];
            map.Add(key, map.Properties().First().Value.DeepClone());
            CheckCatalog(file, json, map[key].Path, key);
            Assert.That(json.SelectToken(map[key].Path), Is.SameAs(map[key]));
        }

        [TestCase(ContentFiles.Balance, "core.dishes[0].baseScore", 0, 100000, 1)]
        [TestCase(ContentFiles.Balance, "presentation.nearBurnSmokePct", 0, 100, 0.0001)]
        [TestCase(ContentFiles.Visuals, "stage.shadowOpacity", 0, 1, 0.0001)]
        [TestCase(ContentFiles.Visuals, "stage.distortionPct", 0, 100, 0.0001)]
        [TestCase(ContentFiles.Visuals, "title.logo.order", -1000, 1000, 1)]
        [TestCase(ContentFiles.Visuals, "title.logo.elevation", -10, 10, 0.0001)]
        [TestCase(ContentFiles.Visuals, "title.logo.pivot[0]", 0, 1, 0.0001)]
        [TestCase(ContentFiles.Visuals, "title.logo.pivot[1]", 0, 1, 0.0001)]
        [TestCase(ContentFiles.Balance, "presentation.falling.dropSec", 0, 10, 0.0001, false)]
        [TestCase(ContentFiles.Balance, "presentation.falling.dropElevation", 0, 100, 0.0001, false)]
        [TestCase(ContentFiles.Balance, "presentation.falling.warningOpacityPct", 0, 100, 0.0001, false)]
        [TestCase(ContentFiles.Balance, "presentation.chill.flameScalePct", 0, 100, 0.0001, false)]
        [TestCase(ContentFiles.Balance, "core.bug.warningSec", 0, 10, 0.1)]
        [TestCase(ContentFiles.Balance, "core.bug.portClearance", 0, 100, 0.0001)]
        [TestCase(ContentFiles.Balance, "presentation.bug.warningOpacityPct", 0, 100, 0.0001, false)]
        [TestCase(ContentFiles.Visuals, "stage.shadowFadeElevation", 0, 100, 0.0001, false)]
        [TestCase(ContentFiles.Visuals, "title.logo.scale", 0, 20, 0.0001, false)]
        [TestCase(ContentFiles.Visuals, "field['belt.left'].scale", 0, 20, 0.0001, false)]
        public void RangeChecksBothEdges(string file, string path, double min, double max, double delta,
            bool inclusive = true)
        {
            var json = Fixture(file);
            void At(double value, bool valid)
            {
                json.SelectToken(path).Replace(delta == 1 ? new JValue((int)value) : new JValue(value));
                CheckCatalog(file, json, valid ? null : path);
            }
            At(min - delta, false);
            At(min, inclusive);
            if (!inclusive) At(min + delta, true);
            At(max, true);
            At(max + delta, false);
        }

        [TestCase(ContentFiles.Balance, "presentation.reactionTiers.goodPct", "100", "presentation.reactionTiers.goodPct")]
        [TestCase(ContentFiles.Balance, "presentation.reactionTiers.goodPct", "-0.0001", "presentation.reactionTiers.goodPct")]
        [TestCase(ContentFiles.Balance, "presentation.reactionTiers.goodPct", "0", null)]
        [TestCase(ContentFiles.Balance, "presentation.reactionTiers.greatPct", "70", "presentation.reactionTiers.greatPct")]
        [TestCase(ContentFiles.Balance, "presentation.reactionTiers.greatPct", "100", null)]
        [TestCase(ContentFiles.Balance, "presentation.reactionTiers.greatPct", "100.0001", "presentation.reactionTiers.greatPct")]
        [TestCase(ContentFiles.Balance, "presentation.chill.flameTint", "'#12345'", "presentation.chill.flameTint")]
        [TestCase(ContentFiles.Balance, "presentation.endSignal.finishSec", "-0.0001", "presentation.endSignal.finishSec")]
        [TestCase(ContentFiles.Balance, "presentation.endSignal.finishSec", "0", null)]
        [TestCase(ContentFiles.Balance, "presentation.endSignal.finishSec", "5", null)]
        [TestCase(ContentFiles.Balance, "presentation.endSignal.finishSec", "5.0001", "presentation.endSignal.finishSec")]
        // W58: 結果画面の立ち絵の境目（W38 は happyScore 1200・sadScore 400）。
        [TestCase(ContentFiles.Balance, "presentation.result.happyScore", "-1", "presentation.result.happyScore")]
        [TestCase(ContentFiles.Balance, "presentation.result.happyScore", "100001", "presentation.result.happyScore")]
        [TestCase(ContentFiles.Balance, "presentation.result.happyScore", "100000", null)]
        [TestCase(ContentFiles.Balance, "presentation.result.happyScore", "400", null)]
        [TestCase(ContentFiles.Balance, "presentation.result.happyScore", "399", "presentation.result.sadScore")]
        [TestCase(ContentFiles.Balance, "presentation.result.sadScore", "-1", "presentation.result.sadScore")]
        [TestCase(ContentFiles.Balance, "presentation.result.sadScore", "0", null)]
        [TestCase(ContentFiles.Balance, "presentation.result.sadScore", "1200", null)]
        [TestCase(ContentFiles.Balance, "presentation.result.sadScore", "1201", "presentation.result.sadScore")]
        [TestCase(ContentFiles.Balance, "presentation.result.sadScore", "100001", "presentation.result.sadScore")]
        [TestCase(ContentFiles.Visuals, "stage.artAnchor", "[-0.0001,0]", "stage.artAnchor")]
        [TestCase(ContentFiles.Visuals, "stage.corners.frontRight", "[0,0]", "stage.corners")]
        [TestCase(ContentFiles.Visuals, "field['belt.left'].image", "'../logo.png'", "field['belt.left'].image")]
        public void InvalidPresentationPointsToTheOffendingField(string file, string path, string value, string key)
        {
            var json = Fixture(file);
            json.SelectToken(path).Replace(JToken.Parse(value));
            CheckCatalog(file, json, key);
        }

        [TestCase(ContentFiles.Visuals, "stage")]
        [TestCase(ContentFiles.Visuals, "title.logo.scale")]
        [TestCase(ContentFiles.Visuals, "field['belt.left'].scale")]
        [TestCase(ContentFiles.Visuals, "field['belt.left']")]
        [TestCase(ContentFiles.Visuals, "dish.fried_rice.cooking.scale")]
        [TestCase(ContentFiles.Visuals, "dish.plate.scale")]
        [TestCase(ContentFiles.Balance, "core.dishes[0].baseScore")]
        [TestCase(ContentFiles.Balance, "presentation.result.happyScore")]
        [TestCase(ContentFiles.Balance, "presentation.result.sadScore")]
        [TestCase(ContentFiles.Text, "ui['ui.start']")]
        [TestCase(ContentFiles.Text, "names['fried_rice.fry']")]
        [TestCase(ContentFiles.Text, "lines['line.pot.done']")]
        public void MissingAndMistypedFieldsRetainTheirPaths(string file, string path)
        {
            var json = Fixture(file);
            var property = (JProperty)json.SelectToken(path).Parent;
            property.Value = property.Value.Type == JTokenType.String ? new JValue(123) : new JValue("wrong");
            CheckCatalog(file, json, path);
            Assert.That(json.SelectToken(path), Is.SameAs(property.Value));
            property.Remove();
            CheckCatalog(file, json, path);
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
        public void DirectoryRequiresAllThreeFiles(
            [Values] bool balance, [Values] bool visuals, [Values] bool text)
        {
            WithDirectory((dir, data) =>
            {
                if (balance) File.WriteAllBytes(Path.Combine(dir, ContentFiles.Balance), ContentJson.ToBytes(data.Balance));
                if (visuals) File.WriteAllBytes(Path.Combine(dir, ContentFiles.Visuals), ContentJson.ToBytes(data.Visuals));
                if (text) File.WriteAllBytes(Path.Combine(dir, ContentFiles.Text), ContentJson.ToBytes(data.Text));

                var absent = ContentFiles.All.Where(file => !File.Exists(Path.Combine(dir, file))).ToArray();
                var issues = ContentValidator.ValidateDirectory(dir);
                var errors = issues.Where(i => i.Severity == ContentSeverity.Error).ToArray();
                Assert.That(errors.Select(i => i.File), Is.EquivalentTo(absent));
                Assert.That(errors.Select(i => i.Code), Is.All.EqualTo("missing-file"));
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
                File.WriteAllBytes(Path.Combine(dir, ContentFiles.Visuals), ContentJson.ToBytes(data.Visuals));
                File.WriteAllBytes(Path.Combine(dir, ContentFiles.Text), ContentJson.ToBytes(data.Text));
                var issue = ContentValidator.ValidateDirectory(dir).Single(i => i.Severity == ContentSeverity.Error);
                Assert.That(issue.Code, Is.EqualTo(code));
                Assert.That(issue.File, Is.EqualTo(ContentFiles.Balance));
                if (code == "schema-path") Assert.That(issue.Key, Is.EqualTo("$schema"));
            });
        }

        [TestCase("logo.png", "logo.png")]
        [TestCase("logo.png", "Logo.png", false)]
        [TestCase("なべ.png", "なへ\u3099.png")]
        [TestCase("なへ\u3099.png", "なべ.png")]
        public void ImagesMatchByNormalizedRelativePath(string assigned, string actual, bool matches = true)
        {
            WithDirectory((dir, data) =>
            {
                data.Visuals.Title["logo"].Image = "title/" + assigned;
                data.Visuals.Field["belt.left"].Image = "belt.png";
                File.WriteAllBytes(Path.Combine(dir, ContentFiles.Balance), ContentJson.ToBytes(data.Balance));
                File.WriteAllBytes(Path.Combine(dir, ContentFiles.Text), ContentJson.ToBytes(data.Text));
                File.WriteAllBytes(Path.Combine(dir, ContentFiles.Visuals), ContentJson.ToBytes(data.Visuals));
                var issues = ContentValidator.ValidateDirectory(dir);
                Assert.That(issues.Any(i => i.Severity == ContentSeverity.Error), Is.False);
                Assert.That(issues.Any(i => i.Code == "dummy" && i.Severity == ContentSeverity.Info), Is.True);
                Assert.That(issues.Single(i => i.Key == "title.logo.image").Severity, Is.EqualTo(ContentSeverity.Warning));
                Assert.That(issues.Single(i => i.Key == "field['belt.left'].image").Code, Is.EqualTo("missing-image"));
                Assert.That(issues.Single(i => i.Key == "field['belt.right']").Code, Is.EqualTo("dummy"));

                var folder = Directory.CreateDirectory(Path.Combine(dir, "art", "title"));
                File.WriteAllBytes(Path.Combine(folder.FullName, actual), Array.Empty<byte>());
                File.WriteAllBytes(Path.Combine(folder.FullName, "extra.png"), Array.Empty<byte>());
                var found = ContentValidator.ValidateDirectory(dir);
                var missing = found.Where(i => i.Key == "title.logo.image" && i.Code == "missing-image").ToArray();
                Assert.That(missing.Length, Is.EqualTo(matches ? 0 : 1));
                if (!matches) Assert.That(missing.Single().Severity, Is.EqualTo(ContentSeverity.Warning));
                var unused = found.Where(i => i.Code == "unused-image").ToArray();
                var expected = new System.Collections.Generic.List<string> { "title/extra.png" };
                if (!matches) expected.Add("title/" + actual);
                Assert.That(unused.Select(i => i.Key), Is.EquivalentTo(expected));
                Assert.That(unused.All(i => i.Severity == ContentSeverity.Warning), Is.True);
                Assert.That(found.Any(i => i.Severity == ContentSeverity.Error), Is.False);
            });
        }
    }
}
