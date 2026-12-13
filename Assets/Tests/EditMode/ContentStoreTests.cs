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

        string Disk(string file) => File.ReadAllText(Path.Combine(directory, file), Encoding.UTF8);

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "B05_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            foreach (var file in ContentFiles.All)
                File.Copy(Path.Combine(Fixture, file), Path.Combine(directory, file));
            ContentStore.UseDirectoryForTests(directory);
        }

        [TearDown]
        public void TearDown()
        {
            ContentStore.UseDirectoryForTests(null);
            Directory.Delete(directory, true);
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

        [Test]
        public void UndoAndRedoFollowTheEdits()
        {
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
    }
}
