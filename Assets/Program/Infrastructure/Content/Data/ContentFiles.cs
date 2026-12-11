using System.Collections.Generic;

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
    }
}
