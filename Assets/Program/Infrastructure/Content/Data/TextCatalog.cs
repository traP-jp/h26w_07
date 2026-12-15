using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;

namespace Hackathon26Win07.Infrastructure.Content
{
    internal static class TextCatalog
    {
        public static void Validate(IEnumerable<DishData> dishes, TextData text)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var dish in dishes)
            {
                names.Add(dish.Id);
                foreach (var step in dish.Steps)
                    names.Add($"{dish.Id}.{step.Id}");
            }
            CheckKeys(text.Names, names, "names", string.IsNullOrWhiteSpace);
            CheckKeys(text.Ui, CommonUiTextKeys.Required.Concat(GameUiTextKeys.Required), "ui", string.IsNullOrWhiteSpace);
            CheckKeys(text.Lines, GameLineKeys.Required, "lines",
                lines => lines == null || lines.Length == 0 || lines.Any(string.IsNullOrWhiteSpace));
        }

        static void CheckKeys<T>(OrdinalMap<T> values, IEnumerable<string> required, string group, Func<T, bool> isEmpty)
        {
            var keys = new HashSet<string>(required, StringComparer.Ordinal);
            foreach (var key in keys)
                if (!values.TryGetValue(key, out var value) || isEmpty(value))
                    throw ContentIssue.Invalid(ContentIssue.MapPath(group, key), $"text.json: {group} の {key} がありません");
            foreach (var key in values.Keys)
                if (!keys.Contains(key))
                    throw ContentIssue.Invalid(ContentIssue.MapPath(group, key), $"text.json: {group} の {key} は未定義です");
        }
    }
}
