using System.Collections.Generic;

namespace Hackathon26Win07.Infrastructure.Content
{
    // Newtonsoft が既定で受け付けてしまう、コメントと末尾のカンマを構文エラーにする（制作データ管理設計書 8.3）。
    // ほかのツールや言語で読めないファイルにしないため、読む前に文字を1つずつ見る。
    public static class JsonSyntaxGuard
    {
        public static IReadOnlyList<ContentIssue> Check(string file, string text)
        {
            var issues = new List<ContentIssue>();
            var line = 1;
            var inString = false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '\n')
                {
                    line++;
                    continue;
                }
                if (inString)
                {
                    if (c == '\\')
                    {
                        i++; // エスケープされた次の文字は読み飛ばす
                    }
                    else if (c == '"')
                    {
                        inString = false;
                    }
                    continue;
                }
                if (c == '"')
                {
                    inString = true;
                }
                else if (c == '/' && i + 1 < text.Length && (text[i + 1] == '/' || text[i + 1] == '*'))
                {
                    issues.Add(Error(file, line, "JSON にコメントは書けない。値の説明は DTO の Description に書く"));
                    i = SkipComment(text, i, ref line);
                }
                else if (c == ',' && IsFollowedByClosingBracket(text, i + 1))
                {
                    issues.Add(Error(file, line, "} や ] の直前にカンマがある"));
                }
            }
            return issues;
        }

        static ContentIssue Error(string file, int line, string message)
        {
            return new ContentIssue(ContentSeverity.Error, "syntax", file, line, null, message);
        }

        // コメントの終わりの位置を返す。同じ箇所を2回報告しないよう、コメントの中は読み飛ばす
        static int SkipComment(string text, int start, ref int line)
        {
            var isBlock = text[start + 1] == '*';
            for (var i = start + 2; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    if (!isBlock)
                    {
                        line++;
                        return i;
                    }
                    line++;
                }
                else if (isBlock && text[i] == '*' && i + 1 < text.Length && text[i + 1] == '/')
                {
                    return i + 1;
                }
            }
            return text.Length;
        }

        static bool IsFollowedByClosingBracket(string text, int start)
        {
            for (var i = start; i < text.Length; i++)
            {
                var c = text[i];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                {
                    continue;
                }
                return c == '}' || c == ']';
            }
            return false;
        }
    }
}
