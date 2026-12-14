using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Hackathon26Win07.Infrastructure.Content
{
    // 制作データの検証（制作データ管理設計書 15）。コマンド（Tools/ContentTool）と Editor の両方から呼ぶ。
    // Unity に依存しないので、ファイルの読み方は呼び出し側が渡す。
    public static class ContentValidator
    {
        // 不正なバイト列を置換文字に変えずに、例外にする
        static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        // W41。構文検査が通り、3ファイルが揃ったときだけ実行時と同じ定義で照合する。
        public static IReadOnlyList<ContentIssue> ValidateCatalog(Func<string, byte[]> readFile)
        {
            var bytes = ContentFiles.All.ToDictionary(file => file, readFile, StringComparer.Ordinal);
            var issues = Validate(file => bytes[file]);
            if (issues.Count != 0) return issues;

            string file = ContentFiles.Balance;
            try
            {
                var balance = ContentData.Parse<BalanceData>(file, bytes[file]);
                RulesBuilder.ValidateThermometer(balance.Presentation.Thermometer, RulesBuilder.Build(balance.Core, "normal"));
                var dishes = balance.Core.Dishes;
                file = ContentFiles.Visuals;
                SlotCatalog.GetSlots(dishes.Select(dish => dish.Id), ContentData.Parse<VisualsData>(file, bytes[file]));
                file = ContentFiles.Text;
                TextCatalog.Validate(dishes, ContentData.Parse<TextData>(file, bytes[file]));
                return issues;
            }
            catch (InvalidDataException ex)
            {
                return new[] { new ContentIssue(ContentSeverity.Error, "catalog", file, 0, null, ex.Message) };
            }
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
                    // 仮: 3つのファイルがまだないので警告にとどめる。B06（#23）でファイルを置いたらエラーにする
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
                // 型・範囲・ID・ファイル間の対応の検査（15.1）は、DTO を作るときに B06 で足す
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
