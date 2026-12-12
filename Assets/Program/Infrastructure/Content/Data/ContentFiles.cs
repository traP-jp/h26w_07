using System;
using System.Collections.Generic;
using System.IO;

namespace Hackathon26Win07.Infrastructure.Content
{
    // 制作データのファイル（制作データ管理設計書 7）
    public static class ContentFiles
    {
        // リポジトリのルートからの、制作データの置き場所
        public const string ResourcesDirectory = "Assets/Content/Resources";

        public const string Balance = "balance.json";
        public const string Visuals = "visuals.json";
        public const string Text = "text.json";

        public static readonly IReadOnlyList<string> All = new[] { Balance, Visuals, Text };

        // directory の中の制作データを、バイト列のまま読む関数を返す。ファイルがなければ null。
        // ContentValidator.Validate に渡す。コマンドとテストで同じ読み方にするため、ここにまとめる
        public static Func<string, byte[]> ReadFrom(string directory)
        {
            return file =>
            {
                var path = Path.Combine(directory, file);
                return File.Exists(path) ? File.ReadAllBytes(path) : null;
            };
        }
    }
}
