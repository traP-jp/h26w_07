using System;
using System.IO;
using System.Text.RegularExpressions;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon26Win07.Tests.EditMode
{
    // 判定輪郭とハンドルの逆投影は、絵・口と同じ編集中の内容から作った投影を使う（制作データ管理設計書 13.2・13.6）。
    // 範囲と、不正なときに直前の有効値を保つ動きを確かめる。シーンも View も作らない
    public sealed class HitShapeStageTests
    {
        const string Fixture = "Assets/Tests/Editor/Resources/W38";
        const string KeptWarning = @"^\[Preview\] 制作データを読めないので、最後に読めた内容で表示しています";

        string dir;
        IDisposable store;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "W40_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            foreach (var file in ContentFiles.All)
                File.Copy(Path.Combine(Fixture, file), Path.Combine(dir, file));
            store = ContentStore.UseDirectoryForTests(dir);
            EditorPreview.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                EditorPreview.ResetForTests();
            }
            finally
            {
                store?.Dispose();
                Directory.Delete(dir, true);
            }
        }

        string VisualsPath => Path.Combine(dir, ContentFiles.Visuals);

        [TestCase(0.5f, 6f)]
        [TestCase(200f, 6f)]
        [TestCase(12f, 0.5f)]
        [TestCase(12f, 200f)]
        [Description("W40-01")]
        public void OutOfRangeBoardKeepsTheLastValidProjection(float width, float depth)
        {
            // 0.5 の寸法でも基準点が内側に入り、基準点の検査とは独立して寸法だけを検査できる
            ContentStore.Edit(d => d.Visuals.Stage.ArtAnchor = new[] { 0.25f, 0.25f });
            var good = HitShapeStage.Current;
            Assert.That(good.Board, Is.EqualTo(new Vector2(12f, 6f)));
            Assert.That(good, Is.SameAs(EditorContent.Projection));

            LogAssert.Expect(LogType.Warning,
                new Regex(@"^\[Preview\] 制作データを読めないので、最後に読めた内容で表示しています: .*core\.board\.(width|depth)"));
            ContentStore.Edit(d =>
            {
                d.Balance.Core.Board.Width = width;
                d.Balance.Core.Board.Depth = depth;
            });
            Assert.That(HitShapeStage.Current, Is.SameAs(good));
            Assert.That(EditorContent.Projection, Is.SameAs(good));
        }

        [TestCase(1, 100)]
        [TestCase(100, 1)]
        [Description("W40-01")]
        public void BoardAcceptsBothLimits(int width, int depth)
        {
            ContentStore.Edit(d =>
            {
                d.Visuals.Stage.ArtAnchor = new[] { 0.25f, 0.25f };
                d.Balance.Core.Board.Width = width;
                d.Balance.Core.Board.Depth = depth;
            });
            Assert.That(HitShapeStage.Current.Board, Is.EqualTo(new Vector2(width, depth)));
        }

        [Test, Description("W40-01")]
        public void ValidCornerReplacesThePreviousProjection()
        {
            var previous = HitShapeStage.Current;
            Assert.That(previous.BackRight, Is.EqualTo(new Vector2(13.6f, 3.6f)));
            var before = File.ReadAllText(VisualsPath);

            Assert.That(FieldAuthoringEditor.TryMove(FieldAuthoringEditor.Point.BackRight, new Vector2(14f, 3.2f), out _),
                Is.True);

            var current = HitShapeStage.Current;
            Assert.That(current.BackRight, Is.EqualTo(new Vector2(14f, 3.2f)));
            Assert.That(current, Is.Not.SameAs(previous));
            Assert.That((current.FromWorld(new Vector2(14f, 3.2f)) - new Vector2(12f, 6f)).magnitude, Is.LessThan(1e-5f));
            Assert.That(ContentStore.AnyDirty, Is.True, "保存はしない");
            Assert.That(File.ReadAllText(VisualsPath), Is.EqualTo(before));
        }

        [TestCase("flat")]
        [TestCase("frontLeft3")]
        [TestCase("frontRight3")]
        [TestCase("backRight3")]
        [TestCase("backLeft3")]
        [TestCase("anchor3")]
        [TestCase("anchor1")]
        [Description("W40-01")]
        public void InvalidCoordinatesKeepTheLastValidProjection(string problem)
        {
            var good = HitShapeStage.Current;
            LogAssert.Expect(LogType.Warning, new Regex(KeptWarning));
            ContentStore.Edit(d =>
            {
                var corners = d.Visuals.Stage.Corners;
                switch (problem)
                {
                    // 手前右と同じ点にして、凸にならない四隅にする
                    case "flat": corners.BackRight = new[] { 16f, 0f }; break;
                    case "frontLeft3": corners.FrontLeft = new[] { 0f, 0f, 99f }; break;
                    case "frontRight3": corners.FrontRight = new[] { 16f, 0f, 99f }; break;
                    case "backRight3": corners.BackRight = new[] { 13.6f, 3.6f, 99f }; break;
                    case "backLeft3": corners.BackLeft = new[] { 2.4f, 3.6f, 99f }; break;
                    case "anchor3": d.Visuals.Stage.ArtAnchor = new[] { 6f, 3f, 99f }; break;
                    case "anchor1": d.Visuals.Stage.ArtAnchor = new[] { 6f }; break;
                    default: Assert.Fail(problem); break;
                }
            });

            var current = HitShapeStage.Current;
            Assert.That(current, Is.SameAs(good));
            Assert.That((current.FromWorld(new Vector2(13.6f, 3.6f)) - new Vector2(12f, 6f)).magnitude, Is.LessThan(1e-5f));
        }

        [TestCase("truncated")]
        [TestCase("nullAnchor")]
        [Description("W40-01")]
        public void UnreadableContentKeepsTheLastValidProjection(string broken)
        {
            var good = HitShapeStage.Current;
            var text = File.ReadAllText(VisualsPath);
            File.WriteAllText(VisualsPath, broken == "truncated"
                ? "{"
                : Regex.Replace(text, "\"artAnchor\": \\[[^\\]]*\\]", "\"artAnchor\": null"));

            LogAssert.Expect(LogType.Warning, new Regex(KeptWarning));
            ContentStore.Reload();
            Assert.That(ContentStore.Current, Is.Null);

            StageProjection current = null;
            Assert.DoesNotThrow(() => current = HitShapeStage.Current);
            Assert.That(current, Is.SameAs(good));
        }

        // テスト用フォルダの切り替えと戻しでは Changed が来ない。ContentStore.Current の参照が変わったことで読み直す
        [Test, Description("W40-01")]
        public void SwitchingTheContentFolderReadsTheNewProjectionWithoutChanged()
        {
            Assert.That(HitShapeStage.Current.BackRight, Is.EqualTo(new Vector2(13.6f, 3.6f)));

            var other = Path.Combine(Path.GetTempPath(), "W40_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(other);
            try
            {
                foreach (var file in ContentFiles.All)
                    File.Copy(Path.Combine(Fixture, file), Path.Combine(other, file));
                var otherVisuals = Path.Combine(other, ContentFiles.Visuals);
                var moved = Regex.Replace(File.ReadAllText(otherVisuals),
                    "\"backRight\": \\[[^\\]]*\\]", "\"backRight\": [14, 3.2]");
                Assert.That(moved, Does.Contain("\"backRight\": [14, 3.2]"));
                File.WriteAllText(otherVisuals, moved);

                using (ContentStore.UseDirectoryForTests(other))
                    Assert.That(HitShapeStage.Current.BackRight, Is.EqualTo(new Vector2(14f, 3.2f)));

                Assert.That(HitShapeStage.Current.BackRight, Is.EqualTo(new Vector2(13.6f, 3.6f)));
            }
            finally
            {
                Directory.Delete(other, true);
            }
        }

        [Test, Description("W40-01")]
        public void UnreadableBeforeAnyValidReadUsesTheD09Fallback()
        {
            File.WriteAllText(VisualsPath, "{");
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Preview\] 制作データを読めないので、画像を表示できません"));
            ContentStore.Reload();

            Assert.That(EditorContent.Projection, Is.Null);
            StageProjection current = null;
            Assert.DoesNotThrow(() => current = HitShapeStage.Current);
            Assert.That(current.Board, Is.EqualTo(new Vector2(12f, 6f)));
            Assert.That(current.FrontLeft, Is.EqualTo(new Vector2(-6f, -3f)));
            Assert.That(current.BackRight, Is.EqualTo(new Vector2(4f, 2f)));
            Assert.That(current.ArtAnchor, Is.EqualTo(new Vector2(6f, 3f)));
        }
    }
}
