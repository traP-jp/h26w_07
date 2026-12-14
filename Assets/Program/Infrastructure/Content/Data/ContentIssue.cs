using Newtonsoft.Json.Linq;

namespace Hackathon26Win07.Infrastructure.Content
{
    // 制作データの検証の結果の重さ（制作データ管理設計書 15.1）
    public enum ContentSeverity
    {
        Error,
        Warning,
        Info,
    }

    // 検証で見つかった1件。種類を表すコードと、該当する箇所へ移るためのキーを持つ（15.1）
    public sealed class ContentIssue
    {
        // 辞書の名前を階層と取り違えないよう、型検査の JToken.Path と同じ引用・エスケープを使う。
        internal static string MapPath(string group, string name)
        {
            if (name.Length == 0) return group + "['']";
            var member = new JObject { [name] = null }.First.Path;
            return member[0] == '[' ? group + member : group + "." + member;
        }

        // 読み込み側の InvalidDataException を保ち、メッセージを解析せずに項目を渡す。
        internal static System.IO.InvalidDataException Invalid(string key, string message, System.Exception cause = null)
            => new System.IO.InvalidDataException(message, cause) { Data = { [nameof(Key)] = key } };

        public ContentIssue(ContentSeverity severity, string code, string file, int line, string key, string message)
        {
            Severity = severity;
            Code = code;
            File = file;
            Line = line;
            Key = key;
            Message = message;
        }

        public ContentSeverity Severity { get; }

        // missing-file・syntax など
        public string Code { get; }

        // balance.json などのファイル名
        public string File { get; }

        // 1 から数える行。分からないときは 0
        public int Line { get; }

        // 該当する項目のキー（dishes[0].id など）。ファイル全体のときは null
        public string Key { get; }

        public string Message { get; }
    }
}
