extern alias ContentCli;

using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Cli = ContentCli::Hackathon26Win07.Infrastructure.Content.Tool.Program;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    [Category("B16")]
    public sealed class ContentEditingTests
    {
        string directory;

        [SetUp]
        public void CopyProduction()
        {
            directory = Path.Combine(Path.GetTempPath(), "b16-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            foreach (var file in ContentFiles.All)
                File.Copy(Path.Combine(TestContext.CurrentContext.TestDirectory, "Production", file), PathOf(file));
        }

        [TearDown]
        public void CleanUp() => Directory.Delete(directory, true);

        string PathOf(string file) => Path.Combine(directory, file);
        ContentData Read() => ContentData.Read(ContentFiles.ReadFrom(directory));
        byte[][] Snapshot() => ContentFiles.All.Select(ContentFiles.ReadFrom(directory)).ToArray();

        void WriteFixture(ContentData data)
        {
            File.WriteAllBytes(PathOf(ContentFiles.Visuals), ContentJson.ToBytes(data.Visuals));
            File.WriteAllBytes(PathOf(ContentFiles.Text), ContentJson.ToBytes(data.Text));
        }

        ContentData ReadValid()
        {
            var errors = ContentValidator.ValidateDirectory(directory)
                .Where(i => i.Severity == ContentSeverity.Error).Select(i => i.Message);
            Assert.That(errors, Is.Empty);
            return Read();
        }

        // 本番の料理や工程が入れ替わっても、編集前の順序・名前・重みを固定して検査する。
        // 検査対象の AddDish や Fix を使わず、複製した3ファイルの料理関連だけを差し替える。
        ContentData UseTestDishes()
        {
            var data = Read();
            var core = data.Balance.Core;
            core.Dishes = new[]
            {
                new DishData { Id = "toast", BaseScore = 100, TimeLimitSec = 15, Steps = new[] { NewStep("bake") } },
                new DishData { Id = "stew", BaseScore = 140, TimeLimitSec = 20,
                    Steps = new[] { NewStep("sear"), NewStep("simmer") } },
                new DishData { Id = "salad", BaseScore = 120, TimeLimitSec = 15, Steps = new[] { NewStep("mix") } }
            };
            core.Difficulty.Dishes = new OrdinalMap<DishWeightData>
            {
                ["toast"] = new DishWeightData { Early = 10, Late = 30 },
                ["stew"] = new DishWeightData { Early = 20, Late = 15 },
                ["salad"] = new DishWeightData { Early = 30, Late = 10 }
            };
            data.Text.Names = new OrdinalMap<string>
            {
                ["toast"] = "トースト", ["toast.bake"] = "焼く",
                ["stew"] = "シチュー", ["stew.sear"] = "焼き目", ["stew.simmer"] = "煮込む",
                ["salad"] = "サラダ", ["salad.mix"] = "混ぜる"
            };
            data.Visuals.Dish.Clear();
            var center = new[] { 0.5f, 0.5f };
            foreach (var dish in core.Dishes)
            {
                var slots = new OrdinalMap<SlotData>();
                foreach (var key in new[] { "ingredients", "cooking", "done", "burnt" })
                    slots.Add(key, new SlotData { Scale = 1, Pivot = center });
                data.Visuals.Dish.Add(dish.Id, slots);
            }
            File.WriteAllBytes(PathOf(ContentFiles.Balance), ContentJson.ToBytes(data.Balance));
            WriteFixture(data);
            return ReadValid();
        }

        [Test]
        public void FixFillsOnlyMissingSlotsAndTextAndCanBeRepeated()
        {
            var data = UseTestDishes();
            data.Visuals.Dish["toast"]["done"].Image = "dish/toast.png";
            data.Visuals.Dish["toast"].Remove("burnt");
            data.Visuals.Dish.Remove("stew");
            data.Visuals.Field.Remove("belt.left");
            data.Visuals.Kitchen.Remove("pot");
            data.Visuals.Hazard.Remove("bug");
            data.Visuals.Title.Clear();
            data.Text.Names.Remove("stew");
            data.Text.Names.Remove("stew.simmer");
            data.Text.Ui.Remove("ui.start");
            data.Text.Lines.Remove("line.pot.done");
            WriteFixture(data);
            var before = Snapshot();
            var edit = new ContentEditing(directory);
            edit.Fix();
            Assert.That(Snapshot(), Is.EqualTo(before));
            Assert.That(edit.Save(), Is.EqualTo(new[] { ContentFiles.Visuals, ContentFiles.Text }));
            var result = ReadValid();
            Assert.That(result.Visuals.Dish["toast"]["done"].Image, Is.EqualTo("dish/toast.png"));
            Assert.That(result.Visuals.Dish["toast"]["burnt"].Image, Is.Null);
            Assert.That(result.Visuals.Field["belt.left"].Image, Is.Null);
            Assert.That(result.Visuals.Kitchen["pot"].Shadow, Is.True);
            Assert.That(result.Visuals.Hazard["bug"].Shadow, Is.True);
            Assert.That(result.Visuals.Dish["stew"].Values.Select(slot => slot.Image), Is.All.Null);
            Assert.That(result.Text.Names["stew"], Is.EqualTo("stew"));
            Assert.That(result.Text.Names["stew.simmer"], Is.EqualTo("simmer"));
            Assert.That(result.Text.Names["stew.sear"], Is.EqualTo("焼き目"));
            Assert.That(result.Text.Ui["ui.start"], Is.EqualTo("ui.start"));
            Assert.That(result.Text.Lines["line.pot.done"].Single(), Is.EqualTo("line.pot.done"));
            edit.Fix();
            Assert.That(edit.Save(), Is.Empty);
        }

        [Test]
        public void FixRestoresDefaultsForEverySlot()
        {
            var data = Read();
            foreach (var group in SlotCatalog.Groups(data.Visuals))
                group.Slots.Clear();
            data.Visuals.Dish.Clear();
            data.Visuals.Dish.Plate = null;
            WriteFixture(data);

            var edit = new ContentEditing(directory);
            edit.Fix();
            edit.Save();
            var ids = data.Balance.Core.Dishes.Select(d => d.Id).ToArray();
            var slots = SlotCatalog.GetSlots(ids, ReadValid().Visuals);
            Assert.That(slots.Keys, Is.EquivalentTo(SlotCatalog.GetDummySizes(ids, data.Visuals.Customers).Keys));
            foreach (var (id, entry) in slots)
            {
                var slot = entry.Data;
                Assert.That(slot.Shadow, Is.EqualTo(id == "kitchen.pot" || id == "hazard.bug"), id);
                Assert.That(slot.Scale, Is.EqualTo(1), id);
                Assert.That(slot.Pivot, Has.Length.EqualTo(2).And.All.EqualTo(0.5f), id);
                Assert.That(slot.Image, Is.Null, id);
                Assert.That(slot.Elevation, Is.Zero, id);
                Assert.That(slot.Order, Is.Zero, id);
            }
        }

        // W69: 全料理共通の皿（dish.plate）は dish の直下に1つある。料理の編集で消えず、壊れない。
        [Test]
        [Category("W69")]
        public void W69_03_PlateSurvivesDishEditsAndKeepsCanonicalOrder()
        {
            var data = UseTestDishes();
            data.Visuals.Dish.Plate = new SlotData
            {
                Image = "dish/plate.png", Scale = 0.5f, Pivot = new[] { 0.25f, 0.75f },
                Order = 2, Elevation = 0.3f, Shadow = true
            };
            WriteFixture(data);
            var before = Snapshot();
            var soup = new DishData { Id = "soup", BaseScore = 120, TimeLimitSec = 12, Steps = new[] { NewStep("boil") } };

            // 改名・追加・削除を戻すと、3ファイルが元と同じバイト列になる。
            var edit = new ContentEditing(directory);
            edit.RenameDish("toast", "apple");
            edit.AddDish(soup, new DishWeightData { Early = 7, Late = 9 });
            edit.RemoveDish("soup");
            edit.RenameDish("apple", "toast");
            edit.Save();
            ReadValid();
            Assert.That(Snapshot(), Is.EqualTo(before));

            edit.RenameDish("toast", "apple");
            edit.AddDish(soup, new DishWeightData { Early = 7, Late = 9 });
            edit.RemoveDish("stew");
            edit.Prune();
            edit.Save();
            var plate = ReadValid().Visuals.Dish.Plate;
            Assert.That(plate, Is.Not.Null);
            Assert.That(plate.Image, Is.EqualTo("dish/plate.png"));
            Assert.That(plate.Scale, Is.EqualTo(0.5f));
            Assert.That(plate.Pivot, Is.EqualTo(new[] { 0.25f, 0.75f }));
            Assert.That(plate.Order, Is.EqualTo(2));
            Assert.That(plate.Elevation, Is.EqualTo(0.3f));
            Assert.That(plate.Shadow, Is.True);

            // dish のキーは文字コード順。皿は料理 ID の並びの中に入る。
            var keys = ((JObject)JObject.Parse(File.ReadAllText(PathOf(ContentFiles.Visuals)))["dish"])
                .Properties().Select(property => property.Name).ToArray();
            Assert.That(keys, Is.EqualTo(new[] { "apple", "plate", "salad", "soup" }));
        }

        // W69: plate は皿のスロットの名前なので、料理 ID には使えない。編集でも手書きの balance.json でも止める。
        [Test]
        [Category("W69")]
        public void W69_04_PlateIsReservedAndCannotBeADishId()
        {
            var before = Snapshot();
            var edit = new ContentEditing(directory);
            Assert.Throws<InvalidDataException>(() => edit.AddDish(new DishData
            {
                Id = "plate", BaseScore = 120, TimeLimitSec = 12, Steps = new[] { NewStep("boil") }
            }, new DishWeightData { Early = 7, Late = 9 }));
            Assert.Throws<InvalidDataException>(() => edit.RenameDish("fried_rice", "plate"));
            Assert.That(edit.Save(), Is.Empty);
            Assert.That(Snapshot(), Is.EqualTo(before));

            var balance = JObject.Parse(File.ReadAllText(PathOf(ContentFiles.Balance)));
            balance.SelectToken("core.dishes[0].id").Replace("plate");
            var read = ContentFiles.ReadFrom(directory);
            var issue = ContentValidator.ValidateCatalog(file => file == ContentFiles.Balance
                ? System.Text.Encoding.UTF8.GetBytes(balance.ToString()) : read(file)).Single();
            Assert.That(issue.Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issue.File, Is.EqualTo(ContentFiles.Balance));
            Assert.That(issue.Key, Is.EqualTo("core.dishes[0].id"));
            Assert.That(issue.Message, Does.Contain("plate"));
        }

        [Test]
        public void PruneDropsOnlyUnusedEntriesAndKeepsArtwork()
        {
            var data = UseTestDishes();
            data.Visuals.Field["board"].Image = "board.png";
            WriteFixture(data);
            var before = Snapshot();
            var art = Directory.CreateDirectory(PathOf("art"));
            var path = Path.Combine(art.FullName, "old.png");
            File.WriteAllText(path, "image");
            data.Visuals.Ui["old"] = new SlotData { Image = "old.png", Scale = 1, Pivot = new[] { 0f, 0f } };
            data.Visuals.Dish["toast"]["old"] = data.Visuals.Ui["old"];
            data.Visuals.Dish["retired"] = data.Visuals.Dish["stew"];
            data.Text.Names["retired"] = "旧名";
            data.Text.Names["toast.retired"] = "旧名";
            data.Text.Ui["ui.old"] = "旧UI";
            data.Text.Lines["line.old"] = new[] { "旧台詞" };
            WriteFixture(data);
            var edit = new ContentEditing(directory);
            edit.Prune();
            edit.Save();
            ReadValid();
            Assert.That(Snapshot(), Is.EqualTo(before));
            Assert.That(File.ReadAllText(path), Is.EqualTo("image"));
            edit.Prune();
            Assert.That(edit.Save(), Is.Empty);
        }

        // 無くてもよい文言（W87）は、prune で消さず、fix で勝手に足さない。
        [Test, Category("W87")]
        public void OptionalHintTextsSurvivePruneAndAreNotAddedByFix()
        {
            var data = Read();
            var hints = data.Text.Ui.Keys.Where(key => key.StartsWith("ui.hint.", StringComparison.Ordinal)).ToArray();
            Assert.That(hints, Has.Length.EqualTo(6));
            data.Text.Ui["ui.hint.old"] = "旧案内";
            WriteFixture(data);
            var edit = new ContentEditing(directory);
            edit.Prune();
            edit.Save();
            data = ReadValid();
            Assert.That(data.Text.Ui.Keys.Where(key => key.StartsWith("ui.hint.", StringComparison.Ordinal)),
                Is.EquivalentTo(hints));

            foreach (var key in hints) data.Text.Ui.Remove(key);
            data.Text.Ui.Remove("ui.start");
            WriteFixture(data);
            edit = new ContentEditing(directory);
            edit.Fix();
            edit.Save();
            data = ReadValid();
            Assert.That(data.Text.Ui.ContainsKey("ui.start"), Is.True);
            Assert.That(data.Text.Ui.Keys.Intersect(hints), Is.Empty);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MixedDefectsRequireBothExplicitOperations(bool fixFirst)
        {
            var data = Read();
            data.Text.Ui["ui.old"] = "旧UI";
            data.Text.Names.Remove("fried_rice");
            WriteFixture(data);
            var before = Snapshot();
            var edit = new ContentEditing(directory);
            if (fixFirst) edit.Fix();
            else edit.Prune();
            Assert.Throws<InvalidDataException>(() => edit.Save());
            Assert.That(Snapshot(), Is.EqualTo(before));
            if (fixFirst) edit.Prune();
            else edit.Fix();
            Assert.That(edit.Save(), Is.EqualTo(new[] { ContentFiles.Text }));
            ReadValid();
        }

        static StepData NewStep(string id) => new StepData { Id = id, Heat = HeatLevel.Mid, RequiredSec = 1.5m };

        [Test]
        public void AddingAndDeletingDishAndStepsRestoresAllThreeFilesExactly()
        {
            var before = Snapshot();
            var edit = new ContentEditing(directory);
            edit.AddDish(new DishData
            {
                Id = "soup", BaseScore = 120, TimeLimitSec = 12, Steps = new[] { NewStep("boil") }
            }, new DishWeightData { Early = 7, Late = 9 });
            Assert.That(Snapshot(), Is.EqualTo(before));
            Assert.That(edit.Save(), Is.EqualTo(ContentFiles.All));
            var added = ReadValid();
            Assert.That(added.Balance.Core.Dishes.Last().Id, Is.EqualTo("soup"));
            Assert.That(added.Balance.Core.Difficulty.Dishes["soup"].Late, Is.EqualTo(9));
            Assert.That(added.Visuals.Dish["soup"].Values.Select(slot => slot.Image), Is.All.Null);
            Assert.That(added.Text.Names["soup"], Is.EqualTo("soup"));
            Assert.That(added.Text.Names["soup.boil"], Is.EqualTo("boil"));

            edit.AddStep("soup", NewStep("stir"));
            Assert.That(edit.Save(), Is.EqualTo(new[] { ContentFiles.Balance, ContentFiles.Text }));
            Assert.That(ReadValid().Text.Names["soup.stir"], Is.EqualTo("stir"));
            edit.RemoveStep("soup", "boil");
            edit.Save();
            Assert.That(ReadValid().Balance.Core.Dishes.Last().Steps.Single().Id, Is.EqualTo("stir"));
            edit.RemoveDish("soup");
            edit.Save();
            ReadValid();
            Assert.That(Snapshot(), Is.EqualTo(before));
        }

        [Test]
        public void RenamePreservesImagesNamesWeightsAndOrder()
        {
            var data = UseTestDishes();
            data.Visuals.Dish["stew"]["cooking"].Image = "dish/stew.png";
            WriteFixture(data);
            var before = Snapshot();
            var edit = new ContentEditing(directory);
            edit.RenameDish("stew", "soup");
            edit.RenameStep("soup", "simmer", "boil");
            edit.Save();
            var result = ReadValid();
            var expectedDishes = new[] { "toast", "soup", "salad" };
            var expectedSteps = new[] { "sear", "boil" };
            Assert.That(result.Balance.Core.Dishes.Select(d => d.Id), Is.EqualTo(expectedDishes));
            Assert.That(result.Balance.Core.Dishes[1].Steps.Select(s => s.Id), Is.EqualTo(expectedSteps));
            Assert.That(result.Visuals.Dish["soup"]["cooking"].Image, Is.EqualTo("dish/stew.png"));
            Assert.That(result.Text.Names["soup"], Is.EqualTo("シチュー"));
            Assert.That(result.Text.Names["soup.boil"], Is.EqualTo("煮込む"));
            Assert.That(result.Balance.Core.Difficulty.Dishes["soup"].Early, Is.EqualTo(20));
            Assert.That(result.Balance.Core.Difficulty.Dishes["soup"].Late, Is.EqualTo(15));
            edit.RenameStep("soup", "boil", "simmer");
            edit.RenameDish("soup", "stew");
            edit.Save();
            Assert.That(Snapshot(), Is.EqualTo(before));
        }

        [Test]
        public void RejectsDuplicatesAndInvalidCountsWithoutLosingData()
        {
            UseTestDishes();
            var before = Snapshot();
            var edit = new ContentEditing(directory);
            Assert.Throws<InvalidDataException>(() => edit.RenameDish("toast", "stew"));
            Assert.Throws<InvalidDataException>(() => edit.RenameStep("stew", "sear", "simmer"));
            Assert.Throws<InvalidDataException>(() => edit.AddStep("stew", NewStep("third")));
            Assert.Throws<InvalidDataException>(() => edit.RemoveStep("toast", "bake"));
            Assert.Throws<InvalidDataException>(() => edit.RemoveDish("absent"));
            Assert.That(edit.Save(), Is.Empty);
            Assert.That(Snapshot(), Is.EqualTo(before));
        }

        [Test]
        public void InvalidRenameKeepsPreviousEditsAndAllowsCorrection()
        {
            var before = Snapshot();
            var edit = new ContentEditing(directory);
            edit.RenameDish("fried_rice", "rice");
            Assert.Throws<InvalidDataException>(() => edit.RenameDish("rice", "Invalid_ID"));
            Assert.That(Snapshot(), Is.EqualTo(before));
            edit.RenameDish("rice", "rice_bowl");
            edit.Save();
            Assert.That(ReadValid().Text.Names["rice_bowl"], Is.EqualTo("チャーハン"));
        }

        [Test]
        public void FailedAdditionsKeepEarlierChangesAndDoNotRetainCallerObjects()
        {
            var edit = new ContentEditing(directory);
            edit.RenameDish("fried_rice", "rice");
            var dish = new DishData
            {
                Id = "soup", BaseScore = 100, TimeLimitSec = 5, Steps = new[] { NewStep("boil") }
            };
            var weight = new DishWeightData { Early = -1, Late = 1 };
            Assert.Throws<InvalidDataException>(() => edit.AddDish(dish, weight));
            weight.Early = 1;
            edit.AddDish(dish, weight);
            dish.Id = "unexpected";
            weight.Late = -1;
            var step = NewStep("finish");
            step.RequiredSec = 0;
            Assert.Throws<InvalidDataException>(() => edit.AddStep("soup", step));
            step.RequiredSec = 2;
            edit.AddStep("soup", step);
            step.RequiredSec = 0;
            edit.Save();
            var result = ReadValid();
            Assert.That(result.Text.Names["rice"], Is.EqualTo("チャーハン"));
            Assert.That(result.Balance.Core.Dishes.Last().Steps.Last().RequiredSec, Is.EqualTo(2));
            Assert.That(result.Balance.Core.Difficulty.Dishes["soup"].Late, Is.EqualTo(1));
        }

        [Test]
        public void RemovingOnlyPositiveWeightDoesNotPoisonPendingEdits()
        {
            var data = UseTestDishes();
            foreach (var pair in data.Balance.Core.Difficulty.Dishes)
                pair.Value.Early = pair.Key == "toast" ? 1 : 0;
            File.WriteAllBytes(PathOf(ContentFiles.Balance), ContentJson.ToBytes(data.Balance));
            var edit = new ContentEditing(directory);
            edit.RenameDish("toast", "bread");
            Assert.Throws<InvalidDataException>(() => edit.RemoveDish("bread"));
            edit.RemoveDish("stew");
            edit.Save();
            var result = ReadValid();
            Assert.That(result.Text.Names["bread"], Is.EqualTo("トースト"));
            Assert.That(result.Text.Names.ContainsKey("stew"), Is.False);
        }

        [Test]
        public void ExternalChangeToUntouchedFileStopsAllWrites()
        {
            var edit = new ContentEditing(directory);
            edit.AddStep("fried_rice", NewStep("finish"));
            File.AppendAllText(PathOf(ContentFiles.Visuals), "\n");
            var before = Snapshot();
            Assert.Throws<IOException>(() => edit.Save());
            Assert.That(Snapshot(), Is.EqualTo(before));
            Assert.That(Directory.GetFiles(directory), Has.Length.EqualTo(3));
        }

        [Test]
        public void FixDoesNotFormatAnUnrelatedFile()
        {
            var data = Read();
            data.Text.Names.Remove("fried_rice");
            WriteFixture(data);
            File.AppendAllText(PathOf(ContentFiles.Balance), "\n");
            var before = Snapshot();
            var edit = new ContentEditing(directory);
            edit.Fix();
            Assert.Throws<InvalidDataException>(() => edit.Save());
            Assert.That(Snapshot(), Is.EqualTo(before));
        }

        [Test]
        [Platform("Win")]
        public void LockedLastFileRollsBackDishRenameAndAllowsRetry()
        {
            var before = Snapshot();
            var edit = new ContentEditing(directory);
            edit.RenameDish("fried_rice", "rice");
            using (File.Open(PathOf(ContentFiles.Text), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.Throws<IOException>(() => edit.Save());
            }
            Assert.That(Snapshot(), Is.EqualTo(before));
            Assert.That(Directory.GetFiles(directory), Has.Length.EqualTo(3));
            Assert.That(edit.Save(), Is.EqualTo(ContentFiles.All));
            Assert.That(ReadValid().Text.Names["rice"], Is.EqualTo("チャーハン"));
        }

        [TestCase(ContentFiles.Balance)]
        [TestCase(ContentFiles.Visuals)]
        [TestCase(ContentFiles.Text)]
        public void ExternalWriteBetweenCheckAndReplaceIsRestored(string conflict)
        {
            var original = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            var candidate = ContentFiles.All.ToDictionary(file => file, file => new byte[] { 1, 2, 3 });
            var external = new byte[] { 9, 8, 7 };
            void Replace(string source, string path, string backup)
            {
                if (path == PathOf(conflict) && source.EndsWith(".tmp", StringComparison.Ordinal))
                    File.WriteAllBytes(path, external);
                File.Replace(source, path, backup);
            }
            var error = Assert.Throws<IOException>(() =>
                ContentFileUpdate.Write(directory, original, candidate, ContentFiles.All, Replace));
            Assert.That(error.Message, Does.Contain(conflict));
            foreach (var file in ContentFiles.All)
                Assert.That(File.ReadAllBytes(PathOf(file)), Is.EqualTo(file == conflict ? external : original[file]));
            Assert.That(Directory.GetFiles(directory), Has.Length.EqualTo(3));
        }

        [Test]
        public void ConcurrentWriteDuringRollbackRemainsRecoverable()
        {
            var before = Snapshot();
            var original = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            var candidate = ContentFiles.All.ToDictionary(file => file, file => new byte[] { 1, 2, 3 });
            void Replace(string source, string path, string backup)
            {
                if (path == PathOf(ContentFiles.Text)) throw new IOException("最後の置換失敗");
                if (path == PathOf(ContentFiles.Visuals) && source.EndsWith(".bak", StringComparison.Ordinal))
                    File.WriteAllText(path, "late edit");
                File.Replace(source, path, backup);
            }
            var error = Assert.Throws<IOException>(() =>
                ContentFileUpdate.Write(directory, original, candidate, ContentFiles.All, Replace));
            var saved = Directory.GetFiles(directory).Single(file => !file.EndsWith(".json", StringComparison.Ordinal));
            Assert.That(error.Message, Does.Contain(saved));
            Assert.That(File.ReadAllText(saved), Is.EqualTo("late edit"));
            Assert.That(Snapshot(), Is.EqualTo(before));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void FailureAfterBackupRestoresMissingDestination(int failAt)
        {
            var before = Snapshot();
            var original = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            var candidate = ContentFiles.All.ToDictionary(file => file, file => new byte[] { 1, 2, 3 });
            int calls = 0;
            void Replace(string source, string path, string backup)
            {
                if (source.EndsWith(".tmp", StringComparison.Ordinal) && ++calls == failAt)
                {
                    File.Move(path, backup);
                    throw new IOException("退避後に失敗");
                }
                File.Replace(source, path, backup);
            }
            Assert.Throws<IOException>(() =>
                ContentFileUpdate.Write(directory, original, candidate, ContentFiles.All, Replace));
            Assert.That(calls, Is.EqualTo(failAt));
            Assert.That(Snapshot(), Is.EqualTo(before));
            Assert.That(Directory.GetFiles(directory), Has.Length.EqualTo(3));
        }

        [Test]
        public void FailureAfterBackupPreservesRecreatedFileAndReportsBackup()
        {
            var original = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            var candidate = ContentFiles.All.ToDictionary(file => file, file => new byte[] { 1, 2, 3 });
            void Replace(string source, string path, string backup)
            {
                if (path == PathOf(ContentFiles.Visuals))
                {
                    File.Move(path, backup);
                    File.WriteAllText(path, "external");
                    throw new IOException("退避後に失敗");
                }
                File.Replace(source, path, backup);
            }
            var error = Assert.Throws<IOException>(() =>
                ContentFileUpdate.Write(directory, original, candidate, ContentFiles.All, Replace));
            var saved = Directory.GetFiles(directory, "*.bak").Single();
            Assert.That(error.Message, Does.Contain(saved));
            Assert.That(File.ReadAllBytes(saved), Is.EqualTo(original[ContentFiles.Visuals]));
            Assert.That(File.ReadAllText(PathOf(ContentFiles.Visuals)), Is.EqualTo("external"));
            Assert.That(File.ReadAllBytes(PathOf(ContentFiles.Balance)), Is.EqualTo(original[ContentFiles.Balance]));
        }

        [Test]
        public void ConcurrentRepairCannotCommitHalfOfARename()
        {
            var original = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            var data = Read();
            data.Balance.Core.Dishes[0].Id = "rice";
            var weights = data.Balance.Core.Difficulty.Dishes;
            weights.Add("rice", weights["fried_rice"]);
            weights.Remove("fried_rice");
            var candidate = original.ToDictionary(pair => pair.Key, pair => pair.Value);
            candidate[ContentFiles.Balance] = ContentJson.ToBytes(data.Balance);
            var before = Snapshot();
            bool attempted = false;
            void Replace(string source, string path, string backup)
            {
                if (path == PathOf(ContentFiles.Visuals)) throw new IOException("2件目で失敗");
                File.Replace(source, path, backup);
                if (path != PathOf(ContentFiles.Balance) || !source.EndsWith(".tmp", StringComparison.Ordinal)) return;
                var competing = new ContentEditing(directory);
                competing.Fix();
                competing.Prune();
                attempted = true;
                Assert.Throws<IOException>(() => competing.Save());
            }
            Assert.Throws<IOException>(() =>
                ContentFileUpdate.Write(directory, original, candidate, ContentFiles.All, Replace));
            Assert.That(attempted, Is.True);
            Assert.That(Snapshot(), Is.EqualTo(before));
            var retry = new ContentEditing(directory);
            retry.RenameDish("fried_rice", "rice");
            retry.Save();
            Assert.That(ReadValid().Text.Names["rice"], Is.EqualTo("チャーハン"));
            Assert.That(Directory.GetFiles(directory), Has.Length.EqualTo(3));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void FailureAfterInstallChecksAndRestoresInstalledCandidate(int failAt)
        {
            var before = Snapshot();
            var original = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            var candidate = ContentFiles.All.ToDictionary(file => file, file => new byte[] { 1, 2, 3 });
            int calls = 0;
            void Replace(string source, string path, string backup)
            {
                File.Replace(source, path, backup);
                if (source.EndsWith(".tmp", StringComparison.Ordinal) && ++calls == failAt)
                    throw new IOException("置換後に失敗");
            }
            Assert.Throws<IOException>(() =>
                ContentFileUpdate.Write(directory, original, candidate, ContentFiles.All, Replace));
            Assert.That(calls, Is.EqualTo(failAt));
            Assert.That(Snapshot(), Is.EqualTo(before));
            Assert.That(Directory.GetFiles(directory), Has.Length.EqualTo(3));
        }

        string RunCli(string command, int exitCode)
        {
            var previous = Console.Error;
            using var error = new StringWriter();
            try
            {
                Console.SetError(error);
                Assert.That(Cli.Main(new[] { command, directory }), Is.EqualTo(exitCode));
                return error.ToString();
            }
            finally
            {
                Console.SetError(previous);
            }
        }

        [TestCase("fix")]
        [TestCase("prune")]
        [TestCase("fix-and-prune")]
        [TestCase("format")]
        [NonParallelizable]
        public void ExistingLockReportsRecoveryWithoutRemovingIt(string command)
        {
            var target = Directory.CreateDirectory(PathOf(ContentFiles.ResourcesDirectory)).FullName;
            foreach (var file in ContentFiles.All)
                File.Copy(PathOf(file), Path.Combine(target, file));
            var path = Path.Combine(target, ".content-write.lock");
            File.WriteAllText(path, "owner");
            var message = RunCli(command, 1);
            Assert.That(message, Does.Contain(".content-write.lock").And.Contain("実行中").And.Contain("削除"));
            Assert.That(File.ReadAllText(path), Is.EqualTo("owner"));
            Assert.That(ContentFiles.All.Select(ContentFiles.ReadFrom(target)).ToArray(), Is.EqualTo(Snapshot()));
            File.Delete(path);
            RunCli(command, 0);
        }

        [TestCase("fix", false, true, false)]
        [TestCase("prune", true, false, false)]
        [TestCase("fix", true, true, true)]
        [TestCase("prune", true, true, true)]
        [NonParallelizable]
        public void MixedRepairHintRequiresBothChanges(string command, bool missing, bool extra, bool malformed)
        {
            var data = Read();
            if (missing) data.Text.Names.Remove("fried_rice");
            if (extra) data.Text.Ui["ui.old"] = "旧UI";
            WriteFixture(data);
            if (malformed) File.WriteAllText(PathOf(ContentFiles.Visuals), "[]");
            var target = Directory.CreateDirectory(PathOf(ContentFiles.ResourcesDirectory)).FullName;
            foreach (var file in ContentFiles.All)
                File.Copy(PathOf(file), Path.Combine(target, file));
            Assert.That(RunCli(command, 1), Does.Not.Contain("fix-and-prune"));
            Assert.That(ContentFiles.All.Select(ContentFiles.ReadFrom(target)).ToArray(), Is.EqualTo(Snapshot()));
        }

        [TestCase("fix")]
        [TestCase("prune")]
        [TestCase("fix-and-prune")]
        public void NoChangeStillRequiresExclusiveAccess(string command)
        {
            var target = Directory.CreateDirectory(PathOf(ContentFiles.ResourcesDirectory)).FullName;
            foreach (var file in ContentFiles.All)
                File.Copy(PathOf(file), Path.Combine(target, file));
            using (ContentFileUpdate.AcquireWriter(target))
                Assert.That(Cli.Main(new[] { command, directory }), Is.EqualTo(1));
            Assert.That(Cli.Main(new[] { command, directory }), Is.Zero);
            Assert.That(ContentFiles.All.Select(ContentFiles.ReadFrom(target)).ToArray(), Is.EqualTo(Snapshot()));
        }

        [Test]
        public void RepairDuringLastReplacementCannotReportSuccessBeforeRollback()
        {
            var data = Read();
            var candidate = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            data.Text.Names.Remove("fried_rice");
            WriteFixture(data);
            var original = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            bool refused = false;
            void Replace(string source, string path, string backup)
            {
                File.Replace(source, path, backup);
                if (source.EndsWith(".bak", StringComparison.Ordinal)) return;
                var second = new ContentEditing(directory);
                second.Fix();
                try { second.Save(); }
                catch (IOException) { refused = true; }
                throw new IOException("最後の置換直後に失敗");
            }
            Assert.Throws<IOException>(() => ContentFileUpdate.Write(directory, original, candidate,
                new[] { ContentFiles.Text }, Replace));
            Assert.That(refused, Is.True);
            Assert.That(File.ReadAllBytes(PathOf(ContentFiles.Text)), Is.EqualTo(original[ContentFiles.Text]));
        }

        [Test]
        public void NoChangeRechecksAllFilesAfterReading()
        {
            var edit = new ContentEditing(directory);
            File.AppendAllText(PathOf(ContentFiles.Text), " ");
            var before = Snapshot();
            Assert.Throws<IOException>(() => edit.Save());
            Assert.That(Snapshot(), Is.EqualTo(before));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RestoreFailureReportsOnlySurvivingBackups(bool installed)
        {
            var original = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            var candidate = ContentFiles.All.ToDictionary(file => file, _ => new byte[] { 50 });
            string saved = null;
            void Replace(string source, string path, string backup)
            {
                if (path == PathOf(ContentFiles.Text)) throw new IOException("最後の置換失敗");
                if (path == PathOf(ContentFiles.Visuals) && source.EndsWith(".bak", StringComparison.Ordinal))
                {
                    saved = source;
                    File.WriteAllText(path, "late edit");
                    if (installed) File.Replace(source, path, backup);
                    else File.Move(path, backup);
                    throw new IOException("復元の退避後に失敗");
                }
                File.Replace(source, path, backup);
            }
            var error = Assert.Throws<IOException>(() =>
                ContentFileUpdate.Write(directory, original, candidate, ContentFiles.All, Replace));
            var displaced = saved + ".during-restore";
            Assert.That(File.ReadAllText(displaced), Is.EqualTo("late edit"));
            Assert.That(error.Message, Does.Contain(displaced));
            var detail = error.Message.Replace(displaced, "");
            if (installed) Assert.That(detail, Does.Not.Contain(saved));
            else Assert.That(detail, Does.Contain(saved));
            Assert.That(File.ReadAllBytes(installed ? PathOf(ContentFiles.Visuals) : saved),
                Is.EqualTo(original[ContentFiles.Visuals]));
            Assert.That(File.ReadAllBytes(PathOf(ContentFiles.Balance)), Is.EqualTo(original[ContentFiles.Balance]));
        }

        [TestCase("1e-29")]
        [TestCase("0.35000000000000000000000000001")]
        [TestCase("0.350000001")]
        public void FixRejectsLossOfExistingNumberInSameFile(string literal)
        {
            var data = Read();
            data.Visuals.Field.Remove("backdrop");
            data.Text.Names.Remove("fried_rice");
            WriteFixture(data);
            var path = PathOf(ContentFiles.Visuals);
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"shadowOpacity\": 0.35", "\"shadowOpacity\": " + literal));
            var before = Snapshot();
            var edit = new ContentEditing(directory);
            edit.Fix();
            var error = Assert.Throws<InvalidDataException>(() => edit.Save());
            Assert.That(error.Data["Key"], Is.EqualTo("stage.shadowOpacity"));
            Assert.That(error.Message, Does.Contain("stage.shadowOpacity"));
            Assert.That(Snapshot(), Is.EqualTo(before));
        }

        [Test]
        public void FixAcceptsEquivalentExponentAndTrailingZeros()
        {
            var data = Read();
            data.Visuals.Field.Remove("backdrop");
            WriteFixture(data);
            var path = PathOf(ContentFiles.Visuals);
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"shadowOpacity\": 0.35", "\"shadowOpacity\": 3500.0E-4")
                .Replace("\n", "\r\n"));
            var edit = new ContentEditing(directory);
            edit.Fix();
            Assert.That(edit.Save(), Is.EqualTo(new[] { ContentFiles.Visuals }));
            Assert.That(ReadValid().Visuals.Stage.ShadowOpacity, Is.EqualTo(0.35f));
        }

        [Test]
        public void AddDishLeavesUnrelatedSlotGroupsAlone()
        {
            var data = Read();
            var ui = data.Visuals.Ui.Keys.ToArray();
            var title = data.Visuals.Title.Keys.ToArray();
            var edit = new ContentEditing(directory);
            edit.AddDish(new DishData
            {
                Id = "soup", BaseScore = 120, TimeLimitSec = 12, Steps = new[] { NewStep("boil") }
            }, new DishWeightData { Early = 7, Late = 9 });
            edit.Save();
            var result = ReadValid();
            Assert.That(result.Visuals.Ui.Keys, Is.EqualTo(ui));
            Assert.That(result.Visuals.Title.Keys, Is.EqualTo(title));
            Assert.That(result.Visuals.Dish["soup"].Keys, Is.EquivalentTo(data.Visuals.Dish["fried_rice"].Keys));
        }

        [Test]
        public void CliFormatRejectsConcurrentWriterAndReleasesAfterwards()
        {
            var target = Directory.CreateDirectory(PathOf(ContentFiles.ResourcesDirectory)).FullName;
            foreach (var file in ContentFiles.All)
                File.Copy(PathOf(file), Path.Combine(target, file));
            using (ContentFileUpdate.AcquireWriter(target))
                Assert.That(Cli.Main(new[] { "format", directory }), Is.EqualTo(1));
            Assert.That(Cli.Main(new[] { "format", directory }), Is.Zero);
        }

        [Test]
        public void LastDishCannotBeRemoved()
        {
            var edit = new ContentEditing(directory);
            foreach (var dish in Read().Balance.Core.Dishes.Skip(1)) edit.RemoveDish(dish.Id);
            Assert.Throws<InvalidDataException>(() => edit.RemoveDish("fried_rice"));
            edit.Save();
            Assert.That(ReadValid().Balance.Core.Dishes.Single().Id, Is.EqualTo("fried_rice"));
        }

        [TestCase("soup", 0)]
        [TestCase("soup", 2)]
        [TestCase("fried_rice", 1)]
        public void AddDishRequiresUniqueIdAndOneStep(string id, int steps)
        {
            var edit = new ContentEditing(directory);
            var dish = new DishData
            {
                Id = id, BaseScore = 120, TimeLimitSec = 12,
                Steps = new[] { NewStep("boil"), NewStep("stir") }.Take(steps).ToArray()
            };
            Assert.Throws<InvalidDataException>(() =>
                edit.AddDish(dish, new DishWeightData { Early = 1, Late = 1 }));
            Assert.That(edit.Save(), Is.Empty);
        }

        [Test]
        public void StepIdsAreUniqueOnlyWithinTheirDish()
        {
            UseTestDishes();
            var edit = new ContentEditing(directory);
            Assert.Throws<InvalidDataException>(() => edit.AddStep("toast", NewStep("bake")));
            edit.AddStep("toast", NewStep("sear"));
            edit.Save();
            var names = ReadValid().Text.Names;
            Assert.That(names["toast.sear"], Is.EqualTo("sear"));
            Assert.That(names["stew.sear"], Is.EqualTo("焼き目"));
        }

        [TestCase("fix", true, false, 0)]
        [TestCase("prune", false, true, 0)]
        [TestCase("fix", true, true, 1)]
        [TestCase("prune", true, true, 1)]
        [TestCase("fix-and-prune", true, true, 0)]
        [TestCase("unknown", true, true, 2)]
        [NonParallelizable]
        public void CliEditsOnlyWhenRequested(string command, bool missing, bool extra, int exitCode)
        {
            var data = Read();
            if (missing) data.Text.Names.Remove("fried_rice");
            if (extra) data.Text.Ui["ui.old"] = "旧UI";
            WriteFixture(data);
            var target = Directory.CreateDirectory(PathOf(ContentFiles.ResourcesDirectory)).FullName;
            foreach (var file in ContentFiles.All)
                File.Copy(PathOf(file), Path.Combine(target, file));
            var message = RunCli(command, exitCode);
            if (exitCode == 1)
                Assert.That(message, Does.Contain("fix-and-prune").And.Contain("ID").And.Contain("削除"));
            var bytes = ContentFiles.ReadFrom(target);
            if (exitCode != 0)
            {
                Assert.That(ContentFiles.All.Select(bytes).ToArray(), Is.EqualTo(Snapshot()));
                return;
            }
            var result = ContentData.Read(bytes);
            Assert.That(result.Text.Names.ContainsKey("fried_rice"), Is.True);
            Assert.That(result.Text.Ui.ContainsKey("ui.old"), Is.False);
            Assert.That(File.ReadAllBytes(PathOf(ContentFiles.Balance)), Is.EqualTo(bytes(ContentFiles.Balance)));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void FailedReplacementRestoresAllOriginalBytes(int failAt)
        {
            var before = Snapshot();
            var original = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            var candidate = ContentFiles.All.ToDictionary(file => file, file => new byte[] { 1, 2, 3 });
            int calls = 0;
            void Replace(string source, string path, string backup)
            {
                if (source.EndsWith(".tmp", StringComparison.Ordinal) && ++calls == failAt)
                    throw new IOException("差し替え失敗");
                File.Replace(source, path, backup);
            }
            Assert.Throws<IOException>(() =>
                ContentFileUpdate.Write(directory, original, candidate, ContentFiles.All, Replace));
            Assert.That(calls, Is.EqualTo(failAt));
            Assert.That(Snapshot(), Is.EqualTo(before));
            Assert.That(Directory.GetFiles(directory), Has.Length.EqualTo(3));
        }
    }
}
