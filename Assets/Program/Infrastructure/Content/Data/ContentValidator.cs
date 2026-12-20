using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Infrastructure.Content
{
    // 制作データの検証（制作データ管理設計書 15）。コマンド（Tools/ContentTool）と Editor の両方から呼ぶ。
    // ValidateDirectory は本番データを検査し、保存前の部分検査には読み取り関数を渡せる。
    public static class ContentValidator
    {
        // 不正なバイト列を置換文字に変えずに、例外にする
        static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        // メモリ上の DTO と参照関係を検査する。製品データの検証には ValidateDirectory を使う。
        public static IReadOnlyList<ContentIssue> ValidateCatalog(Func<string, byte[]> readFile)
        {
            var bytes = ContentFiles.All.ToDictionary(file => file, readFile, StringComparer.Ordinal);
            var issues = Validate(file => bytes[file]);
            if (issues.Any(issue => issue.File == ContentFiles.Balance)) return issues;

            string file = ContentFiles.Balance;
            try
            {
                var balance = ContentData.Parse<BalanceData>(file, bytes[file]);
                var rules = RulesBuilder.Build(balance.Core, "normal");
                RulesBuilder.ValidateThermometer(balance.Presentation.Thermometer, rules);
                CheckPresentation(balance.Presentation, balance.Core.Opening.Sec);
                if (issues.Count != 0) return issues;

                var dishes = balance.Core.Dishes;
                file = ContentFiles.Visuals;
                var visuals = ContentData.Parse<VisualsData>(file, bytes[file]);
                CheckStage(rules, visuals.Stage);
                foreach (var pair in SlotCatalog.GetSlots(dishes.Select(dish => dish.Id), visuals))
                    CheckSlot(pair.Key, pair.Value.Data);
                file = ContentFiles.Text;
                TextCatalog.Validate(dishes, ContentData.Parse<TextData>(file, bytes[file]));
                return issues;
            }
            catch (InvalidDataException ex)
            {
                var key = ex.Data[nameof(ContentIssue.Key)] as string;
                var error = new ContentIssue(ContentSeverity.Error, "catalog", file, 0, key, ex.Message);
                return issues.Concat(new[] { error }).ToArray();
            }
        }

        // 制作データのファイル構成・整形・素材はディスク上の実データで確認する。
        public static IReadOnlyList<ContentIssue> ValidateDirectory(string directory)
        {
            var bytes = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            return ValidateDirectory(directory, bytes);
        }

        // 保存前も実ファイルを検査するときと同じ整形・Schema・素材の規則を適用する。
        internal static IReadOnlyList<ContentIssue> ValidateDirectory(string directory, IReadOnlyDictionary<string, byte[]> bytes)
        {
            var issues = ValidateCatalog(file => bytes[file]).ToList();
            for (int i = 0; i < issues.Count; i++)
            {
                var issue = issues[i];
                if (issue.Code == "missing-file")
                    issues[i] = new ContentIssue(ContentSeverity.Error, issue.Code, issue.File, 0, null, issue.Message);
            }
            if (issues.Any(i => i.Severity == ContentSeverity.Error)) return issues;

            void CheckFile(string file, string schema, object dto)
            {
                if (schema != "../Schema/" + ContentSchema.FileName(file))
                    issues.Add(new ContentIssue(ContentSeverity.Error, "schema-path", file, 0, "$schema",
                        "対応する Schema への相対パスを指定してください"));
                if (!bytes[file].SequenceEqual(ContentJson.ToBytes(dto)))
                    issues.Add(new ContentIssue(ContentSeverity.Error, "format", file, 0, null,
                        "決まった整形と一致しません。ContentTool の format で確認してください"));
            }

            var balance = ContentData.Parse<BalanceData>(ContentFiles.Balance, bytes[ContentFiles.Balance]);
            CheckFile(ContentFiles.Balance, balance.Schema, balance);
            RulesBuilder.Build(balance.Core, "normal", message =>
                issues.Add(new ContentIssue(ContentSeverity.Warning, "tick-rounding", ContentFiles.Balance, 0, null, message)));

            var visuals = ContentData.Parse<VisualsData>(ContentFiles.Visuals, bytes[ContentFiles.Visuals]);
            var text = ContentData.Parse<TextData>(ContentFiles.Text, bytes[ContentFiles.Text]);
            CheckFile(ContentFiles.Visuals, visuals.Schema, visuals);
            CheckFile(ContentFiles.Text, text.Schema, text);
            var art = Path.Combine(directory, "art");
            var files = new HashSet<string>(StringComparer.Ordinal);
            if (Directory.Exists(art))
            {
                foreach (var path in Directory.EnumerateFiles(art, "*", SearchOption.AllDirectories))
                    if (Regex.IsMatch(path, @"\.(png|jpe?g)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                        files.Add(path.Substring(art.Length + 1).Replace('\\', '/').Normalize());
            }
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var slot in SlotCatalog.GetSlots(balance.Core.Dishes.Select(d => d.Id), visuals))
            {
                var image = slot.Value.Data.Image?.Normalize();
                if (image == null)
                    issues.Add(new ContentIssue(ContentSeverity.Info, "dummy", ContentFiles.Visuals, 0, SlotCatalog.SlotPath(slot.Key), "画像が未割当です"));
                else if (used.Add(image) && !files.Contains(image))
                    issues.Add(new ContentIssue(ContentSeverity.Warning, "missing-image", ContentFiles.Visuals, 0,
                        SlotCatalog.SlotPath(slot.Key) + ".image", $"art/{image} がありません。大文字・小文字も確認してください"));
            }
            foreach (var image in files.Except(used).OrderBy(name => name, StringComparer.Ordinal))
                issues.Add(new ContentIssue(ContentSeverity.Warning, "unused-image", ContentFiles.Visuals, 0,
                    image, $"art/{image} を使用するスロットがありません"));
            return issues;
        }

        // openingSec は core.opening.sec。「Ready?」は開店前の中に収める。
        internal static void CheckPresentation(PresentationData data, decimal openingSec)
        {
            var tiers = data.ReactionTiers;
            var chill = data.Chill;
            var falling = data.Falling;
            void Check(bool valid, string key)
            {
                if (!valid) throw ContentIssue.Invalid("presentation." + key,
                    $"balance.json: presentation.{key} が不正です");
            }

            Check(tiers.GoodPct >= 0 && tiers.GoodPct < 100, "reactionTiers.goodPct");
            Check(tiers.GreatPct > tiers.GoodPct && tiers.GreatPct <= 100, "reactionTiers.greatPct");
            Check(data.NearBurnSmokePct >= 0 && data.NearBurnSmokePct <= 100, "nearBurnSmokePct");
            Check(chill.FlameScalePct > 0 && chill.FlameScalePct <= 100, "chill.flameScalePct");
            Check(Regex.IsMatch(chill.FlameTint, @"\A#[0-9A-Fa-f]{6}\z"), "chill.flameTint");
            Check(falling.WarningOpacityPct > 0 && falling.WarningOpacityPct <= 100, "falling.warningOpacityPct");
            Check(falling.DropSec > 0 && falling.DropSec <= 10, "falling.dropSec");
            Check(falling.DropElevation > 0 && falling.DropElevation <= 100, "falling.dropElevation");
            Check(data.Bug.WarningOpacityPct > 0 && data.Bug.WarningOpacityPct <= 100, "bug.warningOpacityPct");
            Check(data.StartSignal.ReadySec >= 0 && data.StartSignal.ReadySec <= openingSec, "startSignal.readySec");
            Check(data.StartSignal.GoSec > 0 && data.StartSignal.GoSec <= 5, "startSignal.goSec");
            Check(data.EndSignal.FinishSec >= 0m && data.EndSignal.FinishSec <= 5m, "endSignal.finishSec");
            var result = data.Result;
            Check(result.HappyScore >= 0 && result.HappyScore <= 100000, "result.happyScore");
            Check(result.SadScore >= 0 && result.SadScore <= 100000 && result.SadScore <= result.HappyScore, "result.sadScore");
        }

        internal static (Vector2F Anchor, Vector2F[] Points) CheckStage(GameRules rules, StageData stage)
        {
            var anchor = Pair(stage.ArtAnchor, "stage.artAnchor");
            if (!(anchor.X >= 0 && anchor.X <= rules.BoardWidth && anchor.Y >= 0 && anchor.Y <= rules.BoardDepth))
                throw ContentIssue.Invalid("stage.artAnchor", "visuals.json: stage.artAnchor が調理台の外です");
            if (!(stage.DistortionPct >= 0 && stage.DistortionPct <= 100))
                throw ContentIssue.Invalid("stage.distortionPct", "visuals.json: stage.distortionPct（歪みの強さ）は 0〜100 にします");
            if (!(stage.ShadowOpacity >= 0 && stage.ShadowOpacity <= 1))
                throw ContentIssue.Invalid("stage.shadowOpacity", "visuals.json: stage.shadowOpacity（影の濃さ）が不正です");
            if (!(stage.ShadowFadeElevation > 0 && stage.ShadowFadeElevation <= 100))
                throw ContentIssue.Invalid("stage.shadowFadeElevation", "visuals.json: stage.shadowFadeElevation（影の高さ）が不正です");

            var c = stage.Corners;
            var points = new[] { Pair(c.FrontLeft, "stage.corners.frontLeft"), Pair(c.FrontRight, "stage.corners.frontRight"),
                Pair(c.BackRight, "stage.corners.backRight"), Pair(c.BackLeft, "stage.corners.backLeft") };
            for (int i = 0; i < points.Length; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % 4];
                var next = points[(i + 2) % 4];
                if (!((b.X - a.X) * (next.Y - b.Y) > (b.Y - a.Y) * (next.X - b.X)))
                    throw ContentIssue.Invalid("stage.corners", "visuals.json: stage.corners は手前左から反時計回りの凸四角形にします");
            }
            return (anchor, points);
        }

        internal static Vector2F CheckSlot(string id, SlotData slot)
        {
            string path = SlotCatalog.SlotPath(id);
            var pivot = Pair(slot.Pivot, $"{path}.pivot");
            void Check(bool valid, string field)
            {
                if (!valid) throw ContentIssue.Invalid($"{path}.{field}", $"visuals.json: {id}.{field} が範囲外です");
            }

            Check(slot.Scale > 0 && slot.Scale <= 20, "scale");
            Check(slot.Order >= -1000 && slot.Order <= 1000, "order");
            Check(slot.Elevation >= -10 && slot.Elevation <= 10, "elevation");
            Check(pivot.X >= 0 && pivot.X <= 1, "pivot[0]");
            Check(pivot.Y >= 0 && pivot.Y <= 1, "pivot[1]");
            return pivot;
        }

        static Vector2F Pair(float[] values, string key)
        {
            if (values.Length != 2 || float.IsInfinity(values[0]) || float.IsInfinity(values[1]))
                throw ContentIssue.Invalid(key, $"visuals.json: {key} は2要素の座標で指定します");
            return new Vector2F(values[0], values[1]);
        }

        // readFile はファイル名（balance.json など）を受け取り、中身をバイト列のまま返す。ファイルがなければ null を返す。
        // ファイルから読むときは ContentFiles.ReadFrom を使う。文字列で読むと、UTF-8 の誤りが置換文字に変わって見逃す
        public static IReadOnlyList<ContentIssue> Validate(Func<string, byte[]> readFile)
        {
            var issues = new List<ContentIssue>();
            foreach (var file in ContentFiles.All)
            {
                var bytes = readFile(file);
                if (bytes == null)
                {
                    // 個別の検証では未配置を許す。本番用のファイル構成は ValidateDirectory で確認する。
                    issues.Add(new ContentIssue(ContentSeverity.Warning, "missing-file", file, 0, null,
                        $"{file} がまだない"));
                    continue;
                }
                string text;
                try
                {
                    // BOM は文字として残し、JsonSyntaxGuard が読み飛ばす
                    text = StrictUtf8.GetString(bytes);
                }
                catch (DecoderFallbackException e)
                {
                    issues.Add(EncodingError(file, bytes, e.Index));
                    continue;
                }
                issues.AddRange(JsonSyntaxGuard.Check(file, text));
            }
            return issues;
        }

        // index は読めなかったバイトの位置（0 から）。分からないときは負
        static ContentIssue EncodingError(string file, byte[] bytes, int index)
        {
            if (index < 0 || index >= bytes.Length)
            {
                return new ContentIssue(ContentSeverity.Error, "encoding", file, 0, null,
                    "UTF-8 として読めないバイトがある");
            }
            var line = 1;
            var lineStart = 0;
            for (var i = 0; i < index; i++)
            {
                if (bytes[i] == (byte)'\n')
                {
                    line++;
                    lineStart = i + 1;
                }
            }
            return new ContentIssue(ContentSeverity.Error, "encoding", file, line, null,
                $"UTF-8 として読めないバイト 0x{bytes[index]:X2} がある（行の {index - lineStart + 1} バイト目）。UTF-8 で保存し直す");
        }
    }
}
