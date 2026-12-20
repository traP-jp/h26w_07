using System;
using System.Collections.Generic;
using Hackathon26Win07.Infrastructure.Content;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hackathon26Win07.EditorTools
{
    // ContentWindow の各タブに置く。変更を Undo に記録して適用するのは呼び出し側。
    // 再読込・Undo で DTO が入れ替わったら、現在の DTO で作り直す。
    public sealed class ContentFields
    {
        readonly Action<string, Action> edit;

        public ContentFields(Action<string, Action> edit)
        {
            this.edit = edit;
        }

        public VisualElement Cooking(BalanceData data)
        {
            var root = new VisualElement();
            var levels = data.Core.HeatLevels;
            Range("low", "弱火", levels.Low);
            Range("mid", "中火", levels.Mid);
            Range("high", "強火", levels.High);

            for (int i = 0; i < data.Core.Dishes.Length; i++)
            {
                var dish = data.Core.Dishes[i];
                var group = new Foldout { text = dish.Id };
                root.Add(group);
                string key = $"core.dishes[{i}]";
                Add(group, ContentFiles.Balance, key + ".baseScore",
                    new IntegerField("基本点"), dish.BaseScore, v => dish.BaseScore = v);
                Seconds(group, key + ".timeLimitSec", "制限時間（秒）", dish.TimeLimitSec, v => dish.TimeLimitSec = v);
                for (int j = 0; j < dish.Steps.Length; j++)
                {
                    var step = dish.Steps[j];
                    string path = $"{key}.steps[{j}]";
                    group.Add(new Label(step.Id));
                    Add<Enum>(group, ContentFiles.Balance, path + ".heat",
                        new EnumField("火加減", step.Heat), step.Heat, v => step.Heat = (HeatLevel)v);
                    Seconds(group, path + ".requiredSec", "必要時間（秒）", step.RequiredSec, v => step.RequiredSec = v);
                }
            }
            return root;

            void Range(string key, string label, HeatRangeData range)
            {
                string path = $"core.heatLevels.{key}";
                Add(root, ContentFiles.Balance, path + ".minTemp",
                    new FloatField(label + "の下限（℃）"), range.MinTemp, v => range.MinTemp = v);
                Add(root, ContentFiles.Balance, path + ".maxTemp",
                    new FloatField(label + "の上限（℃）"), range.MaxTemp, v => range.MaxTemp = v);
            }
        }

        void Seconds(VisualElement parent, string key, string label, decimal value, Action<decimal> set)
        {
            // 秒は decimal のまま編集し、float を経由して Tick 境界をずらさない。
            var field = new TextField(label) { name = key, tooltip = key, isDelayed = true };
            var error = new HelpBox("", HelpBoxMessageType.Error) { name = key + ".error" };
            error.style.display = DisplayStyle.None;
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            field.SetValueWithoutNotify(value.ToString(culture));
            field.RegisterValueChangedCallback(e =>
            {
                // TryParse が成功しても、有効桁が落ちると Tick の丸め結果が変わる。
                bool parsed = decimal.TryParse(e.newValue, System.Globalization.NumberStyles.AllowDecimalPoint,
                    culture, out var seconds);
                if (parsed && Normalize(e.newValue) == Normalize(seconds.ToString(culture)))
                {
                    error.style.display = DisplayStyle.None;
                    edit(ContentFiles.Balance, () => set(seconds));
                }
                else
                {
                    error.text = parsed
                        ? "秒数を正確に保存できないため、元の値に戻しました。小数の桁数を減らしてください。"
                        : "秒数を半角数字で入力してください（例 1.25）。元の値に戻しました。";
                    error.style.display = DisplayStyle.Flex;
                    field.SetValueWithoutNotify(e.previousValue);
                }
            });
            parent.Add(field);
            parent.Add(error);

            static string Normalize(string text)
            {
                // 整数部の先頭と小数部の末尾のゼロだけを無視する。
                text = text.TrimStart('0');
                return text.Contains(".") ? text.TrimEnd('0').TrimEnd('.') : text;
            }
        }

        public VisualElement Images(VisualsData data)
        {
            var root = new VisualElement();
            Slots("field", data.Field);
            foreach (var dish in data.Dish) Slots("dish." + dish.Key, dish.Value);
            Slots("kitchen", data.Kitchen);
            Slots("hazard", data.Hazard);
            Slots("effect", data.Effect);
            Slots("character", data.Character);
            Slots("customer", data.Customer);
            Slots("ui", data.Ui);
            Slots("title", data.Title);
            return root;

            void Slots(string category, OrdinalMap<SlotData> slots)
            {
                foreach (var item in slots)
                {
                    var slot = item.Value;
                    string id = MapPath(category, item.Key);
                    var group = new Foldout { name = id, text = category + "." + item.Key, value = false };
                    root.Add(group);
                    Add(group, ContentFiles.Visuals, id + ".image",
                        new TextField("画像（art/ 以下）"), slot.Image ?? "", v => slot.Image = v == "" ? null : v);
                    Add(group, ContentFiles.Visuals, id + ".scale",
                        new FloatField("倍率"), slot.Scale, v => slot.Scale = v);
                    if (slot.Pivot?.Length == 2)
                        Add(group, ContentFiles.Visuals, id + ".pivot",
                            new Vector2Field("接地点"), new Vector2(slot.Pivot[0], slot.Pivot[1]),
                            v => slot.Pivot = new[] { v.x, v.y });
                    Add(group, ContentFiles.Visuals, id + ".order",
                        new IntegerField("重なり順"), slot.Order, v => slot.Order = v);
                    Add(group, ContentFiles.Visuals, id + ".elevation",
                        new FloatField("高さ"), slot.Elevation, v => slot.Elevation = v);
                    Add(group, ContentFiles.Visuals, id + ".shadow",
                        new Toggle("影を落とす"), slot.Shadow, v => slot.Shadow = v);
                }
            }
        }

        public VisualElement Words(TextData data)
        {
            var root = new VisualElement();
            WordsIn("names", "料理・工程名", data.Names);
            WordsIn("ui", "画面の文言", data.Ui);
            var group = new Foldout { text = "台詞" };
            root.Add(group);
            foreach (var line in data.Lines)
            {
                // 空の台詞の検証結果は配列全体を指す。要素ごとの編集欄も同じパスの下に置く。
                var entries = new VisualElement { name = MapPath("lines", line.Key) };
                group.Add(entries);
                for (int i = 0; i < line.Value.Length; i++)
                {
                    int index = i;
                    Add(entries, ContentFiles.Text, $"{entries.name}[{index}]",
                        new TextField($"{line.Key}[{index}]") { multiline = true }, line.Value[index], v => line.Value[index] = v);
                }
            }
            return root;

            void WordsIn(string prefix, string label, OrdinalMap<string> words)
            {
                var section = new Foldout { text = label };
                root.Add(section);
                foreach (var item in words)
                    Add(section, ContentFiles.Text, MapPath(prefix, item.Key),
                        new TextField(item.Key) { multiline = true }, item.Value, v => words[item.Key] = v);
            }
        }

        // 検証側と同じ JToken.Path を使い、辞書キー内のドットを階層の区切りと区別する。
        static string MapPath(string prefix, string key)
        {
            if (key.Length == 0) return prefix + "['']";
            var member = new JObject { [key] = null }.First.Path;
            return member[0] == '[' ? prefix + member : prefix + "." + member;
        }

        // 変更一覧は JSON の小数を decimal として読み直す。丸めで値が変わる入力も Undo 記録前に除く。
        static bool CanReadNumber(float value)
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            return decimal.TryParse(value.ToString("R", culture), System.Globalization.NumberStyles.Float,
                culture, out var number) && (float)number == value;
        }

        void Add<T>(VisualElement parent, string file, string key, BaseField<T> field, T current, Action<T> set)
        {
            field.name = key;
            field.tooltip = key;
            HelpBox error = null;
            field.SetValueWithoutNotify(current);
            field.RegisterValueChangedCallback(e =>
            {
                var value = e.newValue;
                if ((value is float number && !CanReadNumber(number)) ||
                    (value is Vector2 point && (!CanReadNumber(point.x) || !CanReadNumber(point.y))))
                {
                    field.SetValueWithoutNotify(e.previousValue);
                    if (error == null)
                    {
                        error = new HelpBox("入力した数値を正確に保存できないため、元の値に戻しました。",
                            HelpBoxMessageType.Error) { name = key + ".error" };
                        parent.Insert(parent.IndexOf(field) + 1, error);
                    }
                    return;
                }
                error?.RemoveFromHierarchy();
                error = null;
                edit(file, () => set(value));
            });
            parent.Add(field);
        }

        public static VisualElement Validation(IEnumerable<ContentIssue> issues)
        {
            var root = new VisualElement();
            bool hasErrorOrWarning = false;
            foreach (var issue in issues)
            {
                var type = issue.Severity switch
                {
                    ContentSeverity.Error => HelpBoxMessageType.Error,
                    ContentSeverity.Warning => HelpBoxMessageType.Warning,
                    _ => HelpBoxMessageType.Info
                };
                if (type != HelpBoxMessageType.Info) hasErrorOrWarning = true;
                string line = issue.Line > 0 ? $":{issue.Line}" : "";
                string target = $"{issue.File}{line} {issue.Key}".TrimEnd();
                root.Add(new HelpBox($"{target}\n[{issue.Code}] {issue.Message}", type));
            }
            if (!hasErrorOrWarning) root.Insert(0, new Label("エラー・警告なし"));
            return root;
        }
    }
}
