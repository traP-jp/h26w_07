using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;

namespace Hackathon26Win07.Infrastructure.Content
{
    internal static class TextCatalog
    {
        internal static IEnumerable<(string Key, string Id)> Names(IEnumerable<DishData> dishes)
        {
            foreach (var dish in dishes)
            {
                yield return (dish.Id, dish.Id);
                foreach (var step in dish.Steps)
                    yield return ($"{dish.Id}.{step.Id}", step.Id);
            }
        }

        internal static IEnumerable<string> Ui => CommonUiTextKeys.Required.Concat(GameUiTextKeys.Required);
        // 無くてもよい文言（W87 の操作の案内）。書くなら空白だけにはできない。
        internal static IEnumerable<string> OptionalUi => GameUiTextKeys.Optional;
        internal static IEnumerable<string> Lines => GameLineKeys.Required;

        public static void Validate(IEnumerable<DishData> dishes, TextData text)
        {
            CheckKeys(text.Names, Names(dishes).Select(name => name.Key), "names", string.IsNullOrWhiteSpace);
            CheckKeys(text.Ui, Ui, "ui", string.IsNullOrWhiteSpace, OptionalUi);
            CheckKeys(text.Lines, Lines, "lines",
                lines => lines == null || lines.Length == 0 || lines.Any(string.IsNullOrWhiteSpace));
        }

        static void CheckKeys<T>(OrdinalMap<T> values, IEnumerable<string> required, string group, Func<T, bool> isEmpty,
            IEnumerable<string> optional = null)
        {
            var keys = new HashSet<string>(required, StringComparer.Ordinal);
            foreach (var key in keys)
                if (!values.TryGetValue(key, out var value) || isEmpty(value))
                    throw ContentIssue.Invalid(ContentIssue.MapPath(group, key), $"text.json: {group} の {key} がありません");
            foreach (var key in optional ?? Enumerable.Empty<string>())
            {
                if (values.TryGetValue(key, out var value) && isEmpty(value))
                    throw ContentIssue.Invalid(ContentIssue.MapPath(group, key), $"text.json: {group} の {key} が空です");
                keys.Add(key);
            }
            foreach (var key in values.Keys)
                if (!keys.Contains(key))
                    throw ContentIssue.Invalid(ContentIssue.MapPath(group, key), $"text.json: {group} の {key} は未定義です");
        }
    }
}
