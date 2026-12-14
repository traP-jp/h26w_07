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
    // Unity に依存しないので、ファイルの読み方は呼び出し側が渡す。
    public static class ContentValidator
    {
        // 不正なバイト列を置換文字に変えずに、例外にする
        static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        // 温度計は balance.json 単独で検査し、素材と文言は3ファイルが揃ってから照合する。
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
                CheckPresentation(balance.Presentation);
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
                var error = new ContentIssue(ContentSeverity.Error, "catalog", file, 0, null, ex.Message);
                return issues.Concat(new[] { error }).ToArray();
            }
        }

        // 制作データのファイル構成・整形・素材はディスク上の実データで確認する。
        internal static IReadOnlyList<ContentIssue> ValidateDirectory(string directory)
        {
            var bytes = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(directory));
            var issues = ValidateCatalog(file => bytes[file]).ToList();
            // W37 の導入までは表示用の2ファイルが両方とも未配置の場合だけ許す。
            bool waiting = bytes[ContentFiles.Visuals] == null && bytes[ContentFiles.Text] == null;
            for (int i = 0; i < issues.Count; i++)
            {
                var issue = issues[i];
                if (issue.Code == "missing-file" && (!waiting || issue.File == ContentFiles.Balance))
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
            if (waiting) return issues;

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
                        files.Add(path.Substring(art.Length + 1).Replace('\\', '/'));
            }
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var slot in SlotCatalog.GetSlots(balance.Core.Dishes.Select(d => d.Id), visuals))
            {
                var image = slot.Value.Data.Image;
                if (image == null)
                    issues.Add(new ContentIssue(ContentSeverity.Info, "dummy", ContentFiles.Visuals, 0, slot.Key, "画像が未割当です"));
                else if (used.Add(image) && !files.Contains(image))
                    issues.Add(new ContentIssue(ContentSeverity.Warning, "missing-image", ContentFiles.Visuals, 0,
                        slot.Key + ".image", $"art/{image} がありません。大文字・小文字も確認してください"));
            }
            foreach (var image in files.Except(used).OrderBy(name => name, StringComparer.Ordinal))
                issues.Add(new ContentIssue(ContentSeverity.Warning, "unused-image", ContentFiles.Visuals, 0,
                    image, $"art/{image} を使用するスロットがありません"));
            return issues;
        }

        internal static void CheckPresentation(PresentationData data)
        {
            var tiers = data.ReactionTiers;
            var chill = data.Chill;
            var falling = data.Falling;
            if (!(tiers.GreatPct <= 100 && tiers.GreatPct > tiers.GoodPct && tiers.GoodPct >= 0))
                throw new InvalidDataException("balance.json: presentation.reactionTiers の範囲が不正です");
            if (!(data.NearBurnSmokePct >= 0 && data.NearBurnSmokePct <= 100))
                throw new InvalidDataException("balance.json: presentation.nearBurnSmokePct の範囲が不正です");
            if (!(chill.FlameScalePct > 0 && chill.FlameScalePct <= 100) ||
                !Regex.IsMatch(chill.FlameTint, @"\A#[0-9A-Fa-f]{6}\z"))
                throw new InvalidDataException("balance.json: presentation.chill が不正です");
            if (!(falling.WarningOpacityPct > 0 && falling.WarningOpacityPct <= 100 &&
                falling.DropSec > 0 && falling.DropSec <= 10 && falling.DropElevation > 0 && falling.DropElevation <= 100))
                throw new InvalidDataException("balance.json: presentation.falling の範囲が不正です");
        }

        internal static (Vector2F Anchor, Vector2F[] Points) CheckStage(GameRules rules, StageData stage)
        {
            var anchor = Pair(stage.ArtAnchor, "stage.artAnchor");
            if (!(anchor.X >= 0 && anchor.X <= rules.BoardWidth && anchor.Y >= 0 && anchor.Y <= rules.BoardDepth))
                throw new InvalidDataException("visuals.json: stage.artAnchor が調理台の外です");
            if (!(stage.ShadowOpacity >= 0 && stage.ShadowOpacity <= 1 &&
                stage.ShadowFadeElevation > 0 && stage.ShadowFadeElevation <= 100))
                throw new InvalidDataException("visuals.json: stage の影の設定が不正です");

            var c = stage.Corners;
            var points = new[] { Pair(c.FrontLeft, "frontLeft"), Pair(c.FrontRight, "frontRight"),
                Pair(c.BackRight, "backRight"), Pair(c.BackLeft, "backLeft") };
            for (int i = 0; i < points.Length; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % 4];
                var next = points[(i + 2) % 4];
                if (!((b.X - a.X) * (next.Y - b.Y) > (b.Y - a.Y) * (next.X - b.X)))
                    throw new InvalidDataException("visuals.json: stage.corners は手前左から反時計回りの凸四角形にします");
            }
            return (anchor, points);
        }

        internal static Vector2F CheckSlot(string id, SlotData slot)
        {
            var pivot = Pair(slot.Pivot, $"{id}.pivot");
            if (!(slot.Scale > 0 && slot.Scale <= 20 && slot.Order >= -1000 && slot.Order <= 1000 &&
                slot.Elevation >= -10 && slot.Elevation <= 10 && pivot.X >= 0 && pivot.X <= 1 &&
                pivot.Y >= 0 && pivot.Y <= 1))
                throw new InvalidDataException($"visuals.json: {id} の表示設定が範囲外です");
            return pivot;
        }

        static Vector2F Pair(float[] values, string key)
        {
            if (values.Length != 2 || float.IsInfinity(values[0]) || float.IsInfinity(values[1]))
                throw new InvalidDataException($"visuals.json: {key} は2要素の座標で指定します");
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
