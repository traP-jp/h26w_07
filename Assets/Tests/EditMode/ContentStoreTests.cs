using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Point = Hackathon26Win07.EditorTools.FieldAuthoringEditor.Point;

namespace Hackathon26Win07.Tests.EditMode
{
    // B05（#22）。調理台の四隅・作画の基準点の編集を、未保存の変更として一覧・保存・取り消しできる（制作データ管理設計書 13.4・13.5）
    [Category("B05")]
    public sealed class ContentStoreTests
    {
        const string Fixture = "Assets/Tests/Editor/Resources/W38";

        string directory;
        IDisposable store;

        string Disk(string file) => File.ReadAllText(Path.Combine(directory, file), Encoding.UTF8);

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "B05_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            foreach (var file in ContentFiles.All)
                File.Copy(Path.Combine(Fixture, file), Path.Combine(directory, file));
            store = ContentStore.UseDirectoryForTests(directory);
        }

        [TearDown]
        public void TearDown()
        {
            store.Dispose();
            Directory.Delete(directory, true);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void IndependentLinesKeepTheSecondEditPending(bool save)
        {
            const string key = "line.pot.done";
            var doc = new ContentDocument(directory);
            var lines = doc.Current.Text.Lines[key];
            var first = lines[0];
            lines[0] = "2026-12-15T00:00:00Z";
            lines[1] = "B";
            doc.MarkEdited();
            Assert.That(doc.PendingChanges, Has.Count.EqualTo(2));
            var change = doc.PendingChanges.Single(c => c.TokenPath.EndsWith("[0]", StringComparison.Ordinal));
            if (save) doc.SaveChange(change);
            else doc.RevertChange(change);
            var disk = new ContentDocument(directory).Current.Text.Lines[key];
            Assert.That(disk[0], Is.EqualTo(save ? "2026-12-15T00:00:00Z" : first));
            Assert.That(disk[1], Is.Not.EqualTo("B"));
            Assert.That(doc.Current.Text.Lines[key][1], Is.EqualTo("B"));
            Assert.That(doc.PendingChanges.Single().TokenPath, Does.EndWith("[1]"));
        }

        [Test]
        public void IndividualSavePreservesTimeLimitAndUneditedFileFormatting()
        {
            var text = Disk(ContentFiles.Text).Replace("  ", "");
            File.WriteAllText(Path.Combine(directory, ContentFiles.Text), text);
            var doc = new ContentDocument(directory);
            const decimal seconds = 8.0249999999999999999m;
            var dish = doc.Current.Balance.Core.Dishes[0];
            dish.TimeLimitSec = seconds;
            doc.MarkEdited();
            doc.SaveAll();
            dish.BaseScore = 115;
            doc.MarkEdited();
            Assert.That(doc.IsDirty(ContentFiles.Text), Is.False);
            doc.SaveChange(doc.PendingChanges.Single());
            doc.Reload();
            Assert.That(doc.Current.Balance.Core.Dishes[0].TimeLimitSec, Is.EqualTo(seconds));
            var rules = RulesBuilder.Build(doc.Current.Balance.Core, "normal");
            Assert.That(rules.Dishes["fried_rice"].TimeLimitTicks, Is.EqualTo(481));
            Assert.That(Disk(ContentFiles.Text), Is.EqualTo(text));
        }

        [Test]
        public void PartialCornerChangeCannotInvalidateProjection()
        {
            var doc = new ContentDocument(directory);
            var before = Disk(ContentFiles.Visuals);
            var corners = doc.Current.Visuals.Stage.Corners;
            corners.FrontRight = new[] { 20f, 0f };
            corners.FrontLeft = new[] { 17f, 0f };
            doc.MarkEdited();
            var left = doc.PendingChanges.Single(c => c.TokenPath == "stage.corners.frontLeft");
            var right = doc.PendingChanges.Single(c => c.TokenPath == "stage.corners.frontRight");
            Assert.Throws<InvalidDataException>(() => doc.SaveChange(left));
            Assert.Throws<InvalidDataException>(() => doc.RevertChange(right));
            Assert.That(Disk(ContentFiles.Visuals), Is.EqualTo(before));
            Assert.That(doc.Current.Visuals.Stage.Corners.FrontRight[0], Is.EqualTo(20));
            Assert.That(doc.PendingChanges, Has.Count.EqualTo(2));
            doc.SaveAll();
            Assert.That(doc.AnyDirty, Is.False);
            Assert.That(doc.ReadSaved().Visuals.Stage.Corners.FrontLeft[0], Is.EqualTo(17));
        }

        [Test]
        public void DomainReloadRetainsDraftAndDetectsExternalEdit()
        {
            var doc = new ContentDocument(directory);
            doc.Current.Visuals.Stage.ArtAnchor[0] = 5;
            doc.MarkEdited();
            ContentStore.KeepEdits(doc, directory);
            var path = Path.Combine(directory, ContentFiles.Visuals);
            File.AppendAllText(path, " ");
            var external = Disk(ContentFiles.Visuals);
            var restored = ContentStore.OpenDocument(directory);
            Assert.That(restored.Current.Visuals.Stage.ArtAnchor[0], Is.EqualTo(5));
            Assert.That(restored.PendingChanges.Single().TokenPath, Is.EqualTo("stage.artAnchor"));
            Assert.That(restored.HasExternalChange(), Is.True);
            Assert.Throws<ContentConflictException>(() => restored.SaveAll());
            Assert.That(Disk(ContentFiles.Visuals), Is.EqualTo(external));
        }

        [Test]
        public void MovingTheArtAnchorBecomesAPendingChangeWithoutWriting()
        {
            var before = Disk(ContentFiles.Visuals);
            Assert.That(FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(6f, 2.504f), out _), Is.True);

            Assert.That(ContentStore.PendingChanges.Select(c => c.ToString()),
                Is.EqualTo(new[] { "visuals.json stage.artAnchor: [6,3] → [6,2.5]" }));
            Assert.That(Disk(ContentFiles.Visuals), Is.EqualTo(before));
        }

        [Test]
        public void SavingOneChangeKeepsTheOtherPending()
        {
            FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(6f, 2.5f), out _);
            FieldAuthoringEditor.TryMove(Point.FrontRight, new Vector2(15.556f, 0f), out _);
            Assert.That(ContentStore.PendingChanges, Has.Count.EqualTo(2));

            var anchor = ContentStore.PendingChanges.Single(c => c.TokenPath == "stage.artAnchor");
            Assert.That(ContentStore.SaveChange(anchor), Is.True);

            var saved = ContentStore.ReadSaved().Visuals.Stage;
            Assert.That(saved.ArtAnchor, Is.EqualTo(new[] { 6f, 2.5f }));
            Assert.That(saved.Corners.FrontRight, Is.EqualTo(new[] { 16f, 0f }));
            Assert.That(ContentStore.PendingChanges.Single().ToString(),
                Is.EqualTo("visuals.json stage.corners.frontRight: [16,0] → [15.56,0]"));
            // 決まった整形で書かれている
            Assert.That(Disk(ContentFiles.Visuals), Is.EqualTo(ContentJson.Format(ContentStore.ReadSaved().Visuals)));
        }

        [Test]
        public void RevertingOneChangeRestoresTheFileValue()
        {
            var before = Disk(ContentFiles.Visuals);
            FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(6f, 2.5f), out _);
            FieldAuthoringEditor.TryMove(Point.BackLeft, new Vector2(2f, 3.6f), out _);

            ContentStore.RevertChange(ContentStore.PendingChanges.Single(c => c.TokenPath == "stage.corners.backLeft"));

            Assert.That(ContentStore.Current.Visuals.Stage.Corners.BackLeft, Is.EqualTo(new[] { 2.4f, 3.6f }));
            Assert.That(ContentStore.PendingChanges.Single().TokenPath, Is.EqualTo("stage.artAnchor"));
            Assert.That(Disk(ContentFiles.Visuals), Is.EqualTo(before));
        }

        [Test]
        public void SaveAllPersistsAndDiscardRestores()
        {
            FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(5f, 3f), out _);
            Assert.That(ContentStore.SaveAll(), Is.True);
            Assert.That(ContentStore.AnyDirty, Is.False);

            FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(4f, 3f), out _);
            ContentStore.Reload();
            Assert.That(ContentStore.AnyDirty, Is.False);
            Assert.That(ContentStore.Current.Visuals.Stage.ArtAnchor, Is.EqualTo(new[] { 5f, 3f }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TemporaryStorePreservesPendingEditsExternalChangeAndHistory(bool undoBeforeTest)
        {
            using var history = ContentStore.UseDirectoryForTests(directory, recordUndo: true);
            FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(5f, 2f), out _);
            Undo.IncrementCurrentGroup();
            FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(4f, 1f), out _);
            Undo.FlushUndoRecordObjects();
            if (undoBeforeTest) Undo.PerformUndo();

            var path = Path.Combine(directory, ContentFiles.Visuals);
            File.AppendAllText(path, "\n");
            LogAssert.Expect(LogType.Warning, new Regex("未保存の変更.*外部で変更"));
            ContentStore.OnFilesChanged();
            var before = Disk(ContentFiles.Visuals);
            var editing = ContentStore.Current;
            using (ContentStore.UseDirectoryForTests(directory))
            {
                Assert.That(ContentStore.HasExternalChange, Is.False);
                Assert.That(ContentStore.AnyDirty, Is.False);
                MovingTheArtAnchorBecomesAPendingChangeWithoutWriting();
            }

            Assert.That(ContentStore.Current, Is.SameAs(editing));
            Assert.That(ContentStore.HasExternalChange, Is.True);
            Assert.That(ContentStore.PendingChanges, Has.Count.EqualTo(1));
            var first = new[] { 5f, 2f };
            var second = new[] { 4f, 1f };
            Assert.That(editing.Visuals.Stage.ArtAnchor, Is.EqualTo(undoBeforeTest ? first : second));
            if (!undoBeforeTest) Undo.PerformUndo();
            Assert.That(ContentStore.Current.Visuals.Stage.ArtAnchor, Is.EqualTo(first));
            Undo.PerformRedo();
            Assert.That(ContentStore.Current.Visuals.Stage.ArtAnchor, Is.EqualTo(second));
            Assert.That(Disk(ContentFiles.Visuals), Is.EqualTo(before));
        }

        [Test]
        public void UndoAndRedoFollowTheEdits()
        {
            using var history = ContentStore.UseDirectoryForTests(directory, recordUndo: true);
            FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(5f, 2f), out _);
            Undo.IncrementCurrentGroup();
            FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(4f, 1f), out _);

            Undo.PerformUndo();
            Assert.That(ContentStore.Current.Visuals.Stage.ArtAnchor, Is.EqualTo(new[] { 5f, 2f }));
            Undo.PerformUndo();
            Assert.That(ContentStore.Current.Visuals.Stage.ArtAnchor, Is.EqualTo(new[] { 6f, 3f }));
            Assert.That(ContentStore.AnyDirty, Is.False);
            Undo.PerformRedo();
            Assert.That(ContentStore.Current.Visuals.Stage.ArtAnchor, Is.EqualTo(new[] { 5f, 2f }));
            Assert.That(ContentStore.PendingChanges, Has.Count.EqualTo(1));
        }

        [Test]
        public void RejectsCornersThatCannotFormAProjection()
        {
            LogAssert.Expect(LogType.Warning, new Regex("手前左.*元の値のまま"));
            // 手前左を奥右より奥に置くと、凸な反時計回りの四角形にならない
            Assert.That(FieldAuthoringEditor.TryMove(Point.FrontLeft, new Vector2(20f, 10f), out var error), Is.False);
            Assert.That(error, Is.Not.Null);
            Assert.That(ContentStore.AnyDirty, Is.False);
            Assert.That(ContentStore.Current.Visuals.Stage.Corners.FrontLeft, Is.EqualTo(new[] { 0f, 0f }));
        }

        [Test]
        public void ArtAnchorIsRoundedToHundredths()
        {
            FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(3.14159f, 2.71828f), out _);
            Assert.That(ContentStore.Current.Visuals.Stage.ArtAnchor, Is.EqualTo(new[] { 3.14f, 2.72f }));
        }

        [Test]
        public void DocumentRefusesToOverwriteAnExternalChange()
        {
            var document = new ContentDocument(directory);
            document.Current.Visuals.Stage.ShadowOpacity = 0.5f;
            document.MarkEdited();
            var external = Disk(ContentFiles.Visuals).Replace("\"shadowFadeElevation\": 3", "\"shadowFadeElevation\": 4");
            File.WriteAllText(Path.Combine(directory, ContentFiles.Visuals), external);

            var conflict = Assert.Throws<ContentConflictException>(() => document.SaveAll());
            Assert.That(conflict.Files, Is.EqualTo(new[] { ContentFiles.Visuals }));
            Assert.That(Disk(ContentFiles.Visuals), Is.EqualTo(external));
            Assert.That(document.AnyDirty, Is.True);
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void CancelKeepsBothFilesAndThePendingEditWhenProjectionInputChanged(bool saveAll, bool editWidth)
        {
            // 幅8と基準点X=10はそれぞれ元の相手とは有効だが、一緒には保存できない。
            var external = new ContentDocument(directory);
            if (editWidth)
            {
                ContentStore.Edit(data => data.Balance.Core.Board.Width = 8);
                external.Current.Visuals.Stage.ArtAnchor = new[] { 10f, 3f };
            }
            else
            {
                Assert.That(FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(10f, 3f), out _), Is.True);
                external.Current.Balance.Core.Board.Width = 8;
            }
            external.MarkEdited();
            external.SaveAll();
            var balance = Disk(ContentFiles.Balance);
            var visuals = Disk(ContentFiles.Visuals);
            var pending = ContentStore.PendingChanges.Single();
            LogAssert.Expect(LogType.Warning, new Regex("外部で変更されました"));
            ContentStore.OnFilesChanged();

            var saved = saveAll ? ContentStore.SaveAll() : ContentStore.SaveChange(pending);

            Assert.That(saved, Is.False);
            Assert.That(Disk(ContentFiles.Balance), Is.EqualTo(balance));
            Assert.That(Disk(ContentFiles.Visuals), Is.EqualTo(visuals));
            Assert.That(ContentStore.HasExternalChange, Is.True);
            Assert.That(ContentStore.PendingChanges.Single().ToString(), Is.EqualTo(pending.ToString()));
            Assert.That(ContentStore.Current.Balance.Core.Board.Width, Is.EqualTo(editWidth ? 8 : 12));
            Assert.That(ContentStore.Current.Visuals.Stage.ArtAnchor[0], Is.EqualTo(editWidth ? 6f : 10f));
        }

        [Test]
        public void ProjectionConflictIsDetectedAtSaveEvenWithoutAnExternalChangeNotification()
        {
            var document = new ContentDocument(directory);
            document.Current.Visuals.Stage.ArtAnchor = new[] { 10f, 3f };
            document.MarkEdited();
            var external = new ContentDocument(directory);
            external.Current.Balance.Core.Board.Width = 8;
            external.MarkEdited();
            external.SaveAll();

            var conflict = Assert.Throws<ContentConflictException>(() => document.SaveAll());
            Assert.That(conflict.Files, Is.EqualTo(new[] { ContentFiles.Balance }));
        }

        [Test]
        public void DocumentSavesWhenOnlyLineEndingsChangedOutside()
        {
            var document = new ContentDocument(directory);
            document.Current.Visuals.Stage.ShadowOpacity = 0.5f;
            document.MarkEdited();
            var path = Path.Combine(directory, ContentFiles.Visuals);
            File.WriteAllText(path, Disk(ContentFiles.Visuals).Replace("\n", "\r\n"));

            document.SaveAll();
            Assert.That(Disk(ContentFiles.Visuals), Does.Contain("\"shadowOpacity\": 0.5,").And.Not.Contain("\r"));
        }

        [Test]
        public void ExternalChangeReloadsWhenNothingIsPending()
        {
            var path = Path.Combine(directory, ContentFiles.Visuals);
            File.WriteAllText(path, Disk(ContentFiles.Visuals).Replace("\"shadowFadeElevation\": 3", "\"shadowFadeElevation\": 4"));
            ContentStore.OnFilesChanged();
            Assert.That(ContentStore.Current.Visuals.Stage.ShadowFadeElevation, Is.EqualTo(4f));
            Assert.That(ContentStore.HasExternalChange, Is.False);
        }

        [Test]
        public void ExternalChangeOnlyWarnsWhileEditsArePending()
        {
            FieldAuthoringEditor.TryMove(Point.ArtAnchor, new Vector2(5f, 3f), out _);
            var path = Path.Combine(directory, ContentFiles.Visuals);
            File.WriteAllText(path, Disk(ContentFiles.Visuals).Replace("\"shadowFadeElevation\": 3", "\"shadowFadeElevation\": 4"));
            LogAssert.Expect(LogType.Warning, new Regex("外部で変更されました"));

            ContentStore.OnFilesChanged();

            Assert.That(ContentStore.HasExternalChange, Is.True);
            Assert.That(ContentStore.Current.Visuals.Stage.ArtAnchor, Is.EqualTo(new[] { 5f, 3f }));
        }

        [TestCase("single")]
        [TestCase("all")]
        [TestCase("empty")]
        public void WriteLockBlocksEverySavePathWithoutModifyingDisk(string mode)
        {
            var document = new ContentDocument(directory);
            if (mode != "empty")
            {
                document.Current.Balance.Core.HeatLevels.Mid.MinTemp = 122;
                document.Current.Text.Names["fried_rice"] = "変更後";
                document.MarkEdited();
            }
            var before = ContentFiles.All.ToDictionary(f => f, f => File.ReadAllBytes(Path.Combine(directory, f)));
            using (ContentDocument.AcquireWriteLockForTests(directory))
            {
                if (mode == "single")
                    Assert.Throws<IOException>(() => document.SaveChange(document.PendingChanges.First()));
                else
                    Assert.Throws<IOException>(() => document.SaveAll());
            }
            foreach (var file in ContentFiles.All)
                Assert.That(File.ReadAllBytes(Path.Combine(directory, file)), Is.EqualTo(before[file]), file);
            Assert.That(document.AnyDirty, Is.EqualTo(mode != "empty"));
            if (mode != "empty")
                Assert.That(document.PendingChanges, Has.Count.EqualTo(2));
        }

        [TestCase("single")]
        [TestCase("all")]
        [TestCase("empty")]
        public void UnrelatedExternalChangeIsDetectedByAllThreeFileCheck(string mode)
        {
            var document = new ContentDocument(directory);
            if (mode != "empty")
            {
                document.Current.Balance.Core.HeatLevels.Mid.MinTemp = 122;
                document.MarkEdited();
            }
            var textPath = Path.Combine(directory, ContentFiles.Text);
            File.WriteAllText(textPath, Disk(ContentFiles.Text).Replace("チャーハン", "外部の文言"));
            var before = ContentFiles.All.ToDictionary(f => f, f => File.ReadAllBytes(Path.Combine(directory, f)));

            ContentConflictException conflict;
            if (mode == "single")
                conflict = Assert.Throws<ContentConflictException>(() => document.SaveChange(document.PendingChanges.Single()));
            else
                conflict = Assert.Throws<ContentConflictException>(() => document.SaveAll());

            Assert.That(conflict.Files, Is.EqualTo(new[] { ContentFiles.Text }));
            foreach (var file in ContentFiles.All)
                Assert.That(File.ReadAllBytes(Path.Combine(directory, file)), Is.EqualTo(before[file]), file);
            Assert.That(document.AnyDirty, Is.EqualTo(mode != "empty"));
        }

        [Test]
        public void MidSaveFailureRollsBackEarlierFilesAndKeepsAllPendingChanges()
        {
            int replaceCount = 0;
            void FailOnSecondReplace(string source, string destination, string backup)
            {
                if (source.EndsWith(".tmp", StringComparison.Ordinal) && ++replaceCount == 2)
                    throw new IOException("2ファイル目の差し替えに失敗");
                File.Replace(source, destination, backup);
            }

            var document = new ContentDocument(directory, FailOnSecondReplace);
            document.Current.Balance.Core.HeatLevels.Mid.MinTemp = 122;
            document.Current.Text.Names["fried_rice"] = "五目炒飯";
            document.MarkEdited();
            var before = ContentFiles.All.ToDictionary(f => f, f => File.ReadAllBytes(Path.Combine(directory, f)));

            Assert.Throws<IOException>(() => document.SaveAll());
            Assert.That(replaceCount, Is.EqualTo(2), "前提: 1ファイル目の差し替え後に2ファイル目で失敗する");
            foreach (var file in ContentFiles.All)
                Assert.That(File.ReadAllBytes(Path.Combine(directory, file)), Is.EqualTo(before[file]), file);
            Assert.That(document.PendingChanges, Has.Count.EqualTo(2));
            Assert.That(document.IsDirty(ContentFiles.Balance), Is.True);
            Assert.That(document.IsDirty(ContentFiles.Text), Is.True);
        }
    }
}
