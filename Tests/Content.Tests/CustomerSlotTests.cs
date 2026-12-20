using System;
using System.IO;
using System.Linq;
using System.Text;
using Hackathon26Win07.Contracts.Game;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // 客の見た目（visuals.json の customers と、客ごとの4枚）と、氷で弱った炎のスロット（W66）。
    [Category("W66")]
    public sealed class CustomerSlotTests
    {
        static readonly string[] Faces = { "calm", "happy", "meh", "angry" };
        static readonly string[] DishIds = { "fried_rice", "ketchup_rice", "pancake", "mapo_tofu", "hamburg_steak" };
        static readonly string[] ProductionCustomers = { "c1", "c2", "c3", "c4" };
        static readonly string[] OtherCustomerKeys =
            { "body", "reaction.angry", "reaction.good", "reaction.great", "reaction.meh" };

        static string Directory(string name) => Path.Combine(TestContext.CurrentContext.TestDirectory, name);

        static JObject ReadVisuals(string source = "Production") =>
            JObject.Parse(Encoding.UTF8.GetString(ContentFiles.ReadFrom(Directory(source))(ContentFiles.Visuals)));

        static Func<string, byte[]> With(JObject visuals, string source = "Production")
        {
            var read = ContentFiles.ReadFrom(Directory(source));
            return file => file == ContentFiles.Visuals ? Encoding.UTF8.GetBytes(visuals.ToString()) : read(file);
        }

        static PresentationCatalog Catalog(JObject visuals, string source = "Production") =>
            new GameContent(ContentData.Read(With(visuals, source)), "normal").Catalog;

        static ContentIssue SingleError(JObject visuals)
        {
            var issue = ContentValidator.ValidateCatalog(With(visuals)).Single();
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.File, Is.EqualTo(ContentFiles.Visuals));
            return issue;
        }

        [Test, Description("W66-01")]
        public void W66_01_一覧の客は4枚とも必須で600x712になる()
        {
            var slots = Catalog(ReadVisuals()).Slots;
            foreach (var id in ProductionCustomers)
            foreach (var face in Faces)
            {
                var slotId = $"customer.{id}.{face}";
                Assert.That((slots[slotId].DummyWidthPx, slots[slotId].DummyHeightPx), Is.EqualTo((600, 712)), slotId);

                var missing = ReadVisuals();
                Assert.That(((JObject)missing["customer"]).Remove($"{id}.{face}"), Is.True, slotId);
                Assert.That(SingleError(missing).Message, Does.Contain(slotId));
            }

            // 種類はあとから増やせる。一覧に足したら4枚とも要る
            var added = ReadVisuals();
            ((JArray)added["customers"]).Add("c5");
            Assert.That(SingleError(added).Message, Does.Contain("customer.c5."));
            foreach (var face in Faces)
                added["customer"][$"c5.{face}"] = added["customer"][$"c1.{face}"].DeepClone();
            Assert.That(ContentValidator.ValidateCatalog(With(added)), Is.Empty);
            var catalog = Catalog(added);
            Assert.That(catalog.Customers, Is.EqualTo(ProductionCustomers.Append("c5")));
            Assert.That(catalog.Slots[GameSlotIds.CustomerAngry("c5")].DummyHeightPx, Is.EqualTo(712));
        }

        [TestCase("c1", TestName = "W66_02_客の一覧の誤りを見つける(重複)")]
        [TestCase("", TestName = "W66_02_客の一覧の誤りを見つける(空文字)")]
        [TestCase(null, TestName = "W66_02_客の一覧の誤りを見つける(null)")]
        [TestCase("C3", TestName = "W66_02_客の一覧の誤りを見つける(大文字)")]
        [TestCase("c3.calm", TestName = "W66_02_客の一覧の誤りを見つける(点)")]
        [TestCase("c3\n", TestName = "W66_02_客の一覧の誤りを見つける(改行)")]
        [TestCase("body", TestName = "W66_02_客の一覧の誤りを見つける(予約語body)")]
        [TestCase("reaction", TestName = "W66_02_客の一覧の誤りを見つける(予約語reaction)")]
        [Description("W66-02")]
        public void InvalidCustomerIdPointsToTheEntry(string id)
        {
            var visuals = ReadVisuals();
            ((JArray)visuals["customers"]).Add(id == null ? JValue.CreateNull() : new JValue(id));
            Assert.That(SingleError(visuals).Key, Is.EqualTo($"customers[{ProductionCustomers.Length}]"));
        }

        [Test, Description("W66-02")]
        public void W66_02_客の一覧の誤りを見つける()
        {
            var nullList = ReadVisuals();
            nullList["customers"] = JValue.CreateNull();
            Assert.That(ContentValidator.ValidateCatalog(With(nullList))
                .Any(i => i.Severity == ContentSeverity.Error && i.File == ContentFiles.Visuals), Is.True, "null");

            var unknown = ReadVisuals();
            unknown["customer"]["c9.calm"] = unknown["customer"]["c1.calm"].DeepClone();
            var issue = SingleError(unknown);
            Assert.That(issue.Key, Is.EqualTo("customer['c9.calm']"));
            Assert.That(issue.Message, Does.Contain("customer.c9.calm"));
        }

        [Test, Description("W66-03")]
        public void W66_03_一覧が無いか空なら客なしで読み込める()
        {
            var sample = ReadVisuals("W38");
            Assert.That(sample.ContainsKey("customers"), Is.False, "前提：見本には一覧が無い");
            Assert.That(ContentValidator.ValidateCatalog(With(sample, "W38")), Is.Empty);
            Assert.That(Catalog(sample, "W38").Customers, Is.Empty);

            var empty = ReadVisuals();
            empty["customers"] = new JArray();
            foreach (var id in ProductionCustomers)
            foreach (var face in Faces)
                ((JObject)empty["customer"]).Remove($"{id}.{face}");
            Assert.That(ContentValidator.ValidateCatalog(With(empty)), Is.Empty);
            Assert.That(Catalog(empty).Customers, Is.Empty);

            var schema = JObject.Parse(ContentSchema.Generate(ContentFiles.Visuals));
            Assert.That((string)schema["properties"]["customers"]["type"], Is.EqualTo("array"));
            Assert.That(schema["required"].Values<string>(), Does.Not.Contain("customers"));
        }

        [Test, Description("W66-04")]
        public void W66_04_本番は4種類の客と4段階の青い炎を持ち_fixとpruneで一覧に合う()
        {
            var catalog = Catalog(ReadVisuals());
            Assert.That(catalog.Customers, Is.EqualTo(ProductionCustomers));
            foreach (var number in new[] { 1, 2, 3, 4 })
            {
                Assert.That(catalog.Slots[GameSlotIds.CustomerCalm("c" + number)].Image, Is.EqualTo($"customer/customer_{number}_calm.png"));
                Assert.That(catalog.Slots[GameSlotIds.CustomerHappy("c" + number)].Image, Is.EqualTo($"customer/customer_{number}_happy.png"));
                Assert.That(catalog.Slots[GameSlotIds.CustomerMeh("c" + number)].Image, Is.EqualTo($"customer/customer_{number}_meh.png"));
                Assert.That(catalog.Slots[GameSlotIds.CustomerAngry("c" + number)].Image, Is.EqualTo($"customer/customer_{number}_angry.png"));
            }
            for (int stage = 0; stage < 4; stage++)
                Assert.That(catalog.Slots[$"kitchen.fire.{stage}.ice"].Image, Is.EqualTo($"kitchen/kitchen_fire_{stage}_ice.png"));

            var missing = ReadVisuals();
            ((JObject)missing["customer"]).Remove("c1.meh");
            var restored = (JObject)Edit(missing, edit => edit.Fix())["customer"]["c1.meh"];
            Assert.That(restored["image"].Type, Is.EqualTo(JTokenType.Null));
            Assert.That((double)restored["scale"], Is.EqualTo(1));

            var dropped = ReadVisuals();
            dropped["customers"] = new JArray("c1");
            var keys = ((JObject)Edit(dropped, edit => edit.Prune())["customer"]).Properties().Select(p => p.Name);
            Assert.That(keys, Is.EquivalentTo(Faces.Select(face => "c1." + face).Concat(OtherCustomerKeys)));
        }

        // 保存した JSON を直接見る。読み込み時の補完で保存漏れを隠さない
        static JObject Edit(JObject visuals, Action<ContentEditing> change)
        {
            var directory = System.IO.Directory.CreateTempSubdirectory("w66-customers-");
            try
            {
                var read = With(visuals);
                var data = ContentData.Read(read);
                foreach (var file in new[] { ContentFiles.Balance, ContentFiles.Text })
                    File.WriteAllBytes(Path.Combine(directory.FullName, file), read(file));
                File.WriteAllBytes(Path.Combine(directory.FullName, ContentFiles.Visuals), ContentJson.ToBytes(data.Visuals));
                var edit = new ContentEditing(directory.FullName);
                change(edit);
                edit.Save();
                return JObject.Parse(File.ReadAllText(Path.Combine(directory.FullName, ContentFiles.Visuals)));
            }
            finally
            {
                directory.Delete(true);
            }
        }

        [Test, Description("W66-05")]
        public void W66_05_氷の炎は省略でき寸法は通常の炎と同じ()
        {
            var visuals = ReadVisuals();
            for (int stage = 0; stage < 4; stage++)
                Assert.That(((JObject)visuals["kitchen"]).Remove($"fire.{stage}.ice"), Is.True);
            Assert.That(ContentValidator.ValidateCatalog(With(visuals)), Is.Empty);

            var slots = Catalog(visuals).Slots;
            var sizes = SlotCatalog.GetDummySizes(DishIds);
            for (int stage = 0; stage < 4; stage++)
            {
                var id = GameSlotIds.FireIce(stage);
                Assert.That(id, Is.EqualTo($"kitchen.fire.{stage}.ice"));
                Assert.That(slots[id].Image, Is.Null, id);
                Assert.That((slots[id].DummyWidthPx, slots[id].DummyHeightPx), Is.EqualTo((220, 270)), id);
                Assert.That(sizes[id], Is.EqualTo(sizes[GameSlotIds.Fire(stage)]), id);
            }
        }
    }
}
