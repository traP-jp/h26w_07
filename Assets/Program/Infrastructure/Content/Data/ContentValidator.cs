using System;
using System.Collections.Generic;

namespace Hackathon26Win07.Infrastructure.Content
{
    // 制作データの検証（制作データ管理設計書 15）。コマンド（Tools/ContentTool）と Editor の両方から呼ぶ。
    // Unity に依存しないので、ファイルの読み方は呼び出し側が渡す。
    public static class ContentValidator
    {
        // readFile はファイル名（balance.json など）を受け取り、中身を返す。ファイルがなければ null を返す
        public static IReadOnlyList<ContentIssue> Validate(Func<string, string> readFile)
        {
            var issues = new List<ContentIssue>();
            foreach (var file in ContentFiles.All)
            {
                var text = readFile(file);
                if (text == null)
                {
                    // 仮: 3つのファイルがまだないので警告にとどめる。B06（#23）でファイルを置いたらエラーにする
                    issues.Add(new ContentIssue(ContentSeverity.Warning, "missing-file", file, 0, null,
                        $"{file} がまだない"));
                    continue;
                }
                issues.AddRange(JsonSyntaxGuard.Check(file, text));
                // 型・範囲・ID・ファイル間の対応の検査（15.1）は、DTO を作るときに B06 で足す
            }
            return issues;
        }
    }
}
