using System.Collections.Generic;

namespace Hackathon26Win07.Infrastructure.Content
{
    // 制作データの JSON が、JSON の規格（RFC 8259）どおりに書けているかを読む前に確かめる（制作データ管理設計書 8.3）。
    // Newtonsoft が既定で受け付けてしまうコメントと末尾のカンマも構文エラーにし、ほかのツールや言語で読めないファイルにしない。
    // コメントと末尾のカンマは読み進めてすべて報告する。それ以外の誤りは、その先を正しく読めないので最初の1件で止める。
    public static class JsonSyntaxGuard
    {
        public static IReadOnlyList<ContentIssue> Check(string file, string text)
        {
            var reader = new Reader(file, text);
            reader.ReadDocument();
            return reader.Issues;
        }

        sealed class Reader
        {
            readonly string _file;
            readonly string _text;
            int _pos;
            int _line = 1;
            int _lineStart;

            public Reader(string file, string text)
            {
                _file = file;
                _text = text;
            }

            public List<ContentIssue> Issues { get; } = new List<ContentIssue>();

            bool AtEnd => _pos >= _text.Length;

            char Current => _text[_pos];

            public void ReadDocument()
            {
                if (!AtEnd && Current == '﻿')
                {
                    _pos++; // BOM は読み飛ばす
                }
                SkipSpace();
                if (AtEnd)
                {
                    Fail("ファイルが空。少なくとも {} を書く");
                    return;
                }
                if (!ReadValue())
                {
                    return;
                }
                SkipSpace();
                if (!AtEnd)
                {
                    Fail($"値のあとに余分な「{Current}」がある。ファイル全体を1つの {{}} か [] にする");
                }
            }

            bool ReadValue()
            {
                if (AtEnd)
                {
                    return FailEnd();
                }
                switch (Current)
                {
                    case '{':
                        return ReadObject();
                    case '[':
                        return ReadArray();
                    case '"':
                        return ReadString();
                    case 't':
                        return ReadLiteral("true");
                    case 'f':
                        return ReadLiteral("false");
                    case 'n':
                        return ReadLiteral("null");
                    default:
                        if (Current == '-' || IsDigit(Current))
                        {
                            return ReadNumber();
                        }
                        return Fail($"値を書く位置に「{Current}」がある。値は文字列・数値・true・false・null・{{}}・[] のどれか");
                }
            }

            bool ReadObject()
            {
                _pos++;
                SkipSpace();
                if (!AtEnd && Current == '}')
                {
                    _pos++;
                    return true;
                }
                while (true)
                {
                    if (AtEnd)
                    {
                        return FailEnd();
                    }
                    if (Current != '"')
                    {
                        return Fail($"キーの位置に「{Current}」がある。キーは \" で囲んだ文字列にする");
                    }
                    if (!ReadString())
                    {
                        return false;
                    }
                    SkipSpace();
                    if (AtEnd)
                    {
                        return FailEnd();
                    }
                    if (Current != ':')
                    {
                        return Fail($"キーのあとに : がない（「{Current}」がある）");
                    }
                    _pos++;
                    SkipSpace();
                    if (!ReadValue())
                    {
                        return false;
                    }
                    SkipSpace();
                    if (AtEnd)
                    {
                        return FailEnd();
                    }
                    if (Current == '}')
                    {
                        _pos++;
                        return true;
                    }
                    if (Current != ',')
                    {
                        return Fail($"値のあとに , も }} もない（「{Current}」がある）");
                    }
                    if (SkipTrailingComma('}'))
                    {
                        return true;
                    }
                }
            }

            bool ReadArray()
            {
                _pos++;
                SkipSpace();
                if (!AtEnd && Current == ']')
                {
                    _pos++;
                    return true;
                }
                while (true)
                {
                    if (!ReadValue())
                    {
                        return false;
                    }
                    SkipSpace();
                    if (AtEnd)
                    {
                        return FailEnd();
                    }
                    if (Current == ']')
                    {
                        _pos++;
                        return true;
                    }
                    if (Current != ',')
                    {
                        return Fail($"値のあとに , も ] もない（「{Current}」がある）");
                    }
                    if (SkipTrailingComma(']'))
                    {
                        return true;
                    }
                }
            }

            // カンマを読み、その直後が閉じかっこなら末尾のカンマとして報告して閉じかっこまで読む。そのときは true を返す
            bool SkipTrailingComma(char closing)
            {
                var commaLine = _line;
                _pos++;
                SkipSpace();
                if (AtEnd || Current != closing)
                {
                    return false;
                }
                Issues.Add(Error(commaLine, $"{closing} の直前にカンマがある"));
                _pos++;
                return true;
            }

            bool ReadString()
            {
                _pos++;
                while (!AtEnd)
                {
                    var c = Current;
                    if (c == '"')
                    {
                        _pos++;
                        return true;
                    }
                    if (c < ' ')
                    {
                        return Fail("文字列の中に改行や制御文字がある。改行は \\n と書く");
                    }
                    if (c == '\\')
                    {
                        _pos++;
                        if (AtEnd)
                        {
                            break;
                        }
                        if (Current == 'u')
                        {
                            for (var i = 1; i <= 4; i++)
                            {
                                if (_pos + i >= _text.Length || !IsHexDigit(_text[_pos + i]))
                                {
                                    return Fail("\\u のあとには16進数を4桁書く");
                                }
                            }
                            _pos += 4;
                        }
                        else if ("\"\\/bfnrt".IndexOf(Current) < 0)
                        {
                            return Fail($"文字列の中で使えないエスケープ「\\{Current}」がある");
                        }
                    }
                    _pos++;
                }
                return Fail("文字列が \" で閉じられていない");
            }

            bool ReadNumber()
            {
                var start = _pos;
                if (Current == '-')
                {
                    _pos++;
                }
                if (AtEnd || !IsDigit(Current))
                {
                    return FailNumber(start);
                }
                if (Current == '0')
                {
                    _pos++;
                }
                else
                {
                    SkipDigits();
                }
                if (!AtEnd && Current == '.')
                {
                    _pos++;
                    if (AtEnd || !IsDigit(Current))
                    {
                        return FailNumber(start);
                    }
                    SkipDigits();
                }
                if (!AtEnd && (Current == 'e' || Current == 'E'))
                {
                    _pos++;
                    if (!AtEnd && (Current == '+' || Current == '-'))
                    {
                        _pos++;
                    }
                    if (AtEnd || !IsDigit(Current))
                    {
                        return FailNumber(start);
                    }
                    SkipDigits();
                }
                if (!AtEnd && (IsDigit(Current) || Current == '.'))
                {
                    return FailNumber(start); // 01 や 1.2.3
                }
                return true;
            }

            bool FailNumber(int start)
            {
                _pos = start;
                return Fail("数値の書き方が正しくない（先頭の 0・小数点のあとの数字・指数を確かめる）");
            }

            bool ReadLiteral(string word)
            {
                if (string.CompareOrdinal(_text, _pos, word, 0, word.Length) != 0)
                {
                    return Fail("値として読めない。文字列なら \" で囲む（true・false・null は小文字）");
                }
                _pos += word.Length;
                return true;
            }

            void SkipDigits()
            {
                while (!AtEnd && IsDigit(Current))
                {
                    _pos++;
                }
            }

            // 空白を読み飛ばす。コメントは報告したうえで空白と同じに読み飛ばし、同じ箇所を2回報告しない
            void SkipSpace()
            {
                while (!AtEnd)
                {
                    var c = Current;
                    if (c == '\n')
                    {
                        _pos++;
                        _line++;
                        _lineStart = _pos;
                    }
                    else if (c == ' ' || c == '\t' || c == '\r')
                    {
                        _pos++;
                    }
                    else if (c == '/' && _pos + 1 < _text.Length && (_text[_pos + 1] == '/' || _text[_pos + 1] == '*'))
                    {
                        Issues.Add(Error(_line, "JSON にコメントは書けない。値の説明は DTO の Description に書く"));
                        SkipComment();
                    }
                    else
                    {
                        return;
                    }
                }
            }

            void SkipComment()
            {
                var isBlock = _text[_pos + 1] == '*';
                _pos += 2;
                while (!AtEnd)
                {
                    if (Current == '\n')
                    {
                        if (!isBlock)
                        {
                            return; // 改行は SkipSpace で数える
                        }
                        _line++;
                        _lineStart = _pos + 1;
                    }
                    else if (isBlock && Current == '*' && _pos + 1 < _text.Length && _text[_pos + 1] == '/')
                    {
                        _pos += 2;
                        return;
                    }
                    _pos++;
                }
            }

            bool FailEnd()
            {
                return Fail("ファイルが途中で終わっている。{ や [ が閉じられているか確かめる");
            }

            bool Fail(string message)
            {
                Issues.Add(Error(_line, $"{message}（{_pos - _lineStart + 1} 文字目）"));
                return false;
            }

            ContentIssue Error(int line, string message)
            {
                return new ContentIssue(ContentSeverity.Error, "syntax", _file, line, null, message);
            }

            static bool IsDigit(char c)
            {
                return c >= '0' && c <= '9';
            }

            static bool IsHexDigit(char c)
            {
                return IsDigit(c) || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            }
        }
    }
}
