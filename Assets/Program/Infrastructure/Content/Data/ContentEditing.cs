using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Hackathon26Win07.Contracts.Game;
using Newtonsoft.Json;

namespace Hackathon26Win07.Infrastructure.Content
{
    // 制作データ管理設計書 8.6。3ファイルの複製を編集し、明示的な Save のときだけ書き込む。
    public sealed class ContentEditing
    {
        readonly string directory;
        readonly Dictionary<string, byte[]> original;
        readonly Dictionary<string, byte[]> baseline;
        Dictionary<string, byte[]> current;

        public ContentEditing(string directory)
        {
            this.directory = Path.GetFullPath(directory);
            original = ContentFiles.All.ToDictionary(file => file, ContentFiles.ReadFrom(this.directory), StringComparer.Ordinal);
            baseline = Serialize(ContentData.Read(file => original[file]));
            current = baseline;
        }

        static SlotData NewSlot(string id) => new SlotData
        {
            Image = null,
            Scale = 1,
            Pivot = new[] { 0.5f, 0.5f },
            Shadow = id == GameSlotIds.Pot || id == GameSlotIds.Bug
        };

        public void Fix() => Edit(data => Sync(data, false), repair: true);

        public void Prune() => Edit(data => Sync(data, true), repair: true);

        // 不足と余剰は独立に扱う。両方ある場合も、明示された側しか変更しない。
        static void Sync(ContentData data, bool prune)
        {
            var core = data.Balance.Core;
            // 料理・工程 ID の重複や重みの不整合はスロット・文言の補完では直さない。
            RulesBuilder.Build(core, "normal");
            var ids = core.Dishes.Select(d => d.Id).ToArray();
            var sizes = SlotCatalog.GetDummySizes(ids, SlotCatalog.CustomerIds(data.Visuals));
            var visuals = data.Visuals;
            SyncMap(visuals.Dish, ids, _ => new OrdinalMap<SlotData>());
            // 全料理共通の皿は不足のときだけ補い、prune では消さない。
            if (!prune && visuals.Dish.Plate == null) visuals.Dish.Plate = NewSlot(GameSlotIds.DishPlate);
            foreach (var group in SlotCatalog.Groups(visuals))
                SyncSlots(group.Category, group.Slots);
            foreach (var dish in visuals.Dish)
                SyncSlots("dish." + dish.Key, dish.Value);

            var names = TextCatalog.Names(core.Dishes).ToDictionary(n => n.Key, n => n.Id, StringComparer.Ordinal);
            SyncMap(data.Text.Names, names.Keys, key => names[key]);
            // 無くてもよい文言は、prune では消さず、勝手に足さない。
            SyncMap(data.Text.Ui, prune ? TextCatalog.Ui.Concat(TextCatalog.OptionalUi) : TextCatalog.Ui, key => key);
            SyncMap(data.Text.Lines, TextCatalog.Lines, key => new[] { key });

            void SyncSlots(string category, OrdinalMap<SlotData> slots)
            {
                // belt.left のようなカテゴリ内のキーはドットで分割しない。
                var prefix = category + ".";
                var keys = sizes.Keys.Where(id => id.StartsWith(prefix, StringComparison.Ordinal))
                    .Select(id => id.Substring(prefix.Length));
                SyncMap(slots, keys, key => NewSlot(prefix + key));
            }

            void SyncMap<T>(OrdinalMap<T> map, IEnumerable<string> required, Func<string, T> create)
            {
                if (prune)
                {
                    foreach (var key in map.Keys.Except(required, StringComparer.Ordinal).ToArray())
                        map.Remove(key);
                    return;
                }
                foreach (var key in required)
                    if (!map.ContainsKey(key))
                        map.Add(key, create(key));
            }
        }

        // 通常の操作では前後の整合性を検査し、失敗時は直前の有効な未保存状態を保つ。
        // fix と prune だけは不足・余剰が同時にあれば片方の不整合が残るため、Save で全体を検査する。
        void Edit(Action<ContentData> change, bool repair = false)
        {
            if (!repair) Check(ContentValidator.ValidateCatalog(file => current[file]));
            var copy = ContentData.Read(file => current[file]);
            change(copy);
            var candidate = Serialize(copy);
            if (!repair) Check(ContentValidator.ValidateCatalog(file => candidate[file]));
            current = candidate;
        }

        static void Check(IEnumerable<ContentIssue> issues)
        {
            var error = issues.FirstOrDefault(i => i.Severity == ContentSeverity.Error);
            if (error != null)
                throw ContentIssue.Invalid(error.Key, $"{error.File}: {error.Message}");
        }

        static DishData Dish(ContentData data, string id) => data.Balance.Core.Dishes.FirstOrDefault(d => d.Id == id)
            ?? throw new InvalidDataException($"料理 {id} がありません");

        static StepData Step(DishData dish, string id) => dish.Steps.FirstOrDefault(s => s.Id == id)
            ?? throw new InvalidDataException($"工程 {dish.Id}.{id} がありません");

        static void CheckId(string id, IEnumerable<string> ids)
        {
            if (string.IsNullOrWhiteSpace(id) || ids.Contains(id, StringComparer.Ordinal))
                throw new InvalidDataException($"ID が空か重複しています: {id}");
        }

        // plate は dish.plate（全料理共通の皿）の名前なので、料理 ID には使えない。
        static void CheckNotPlate(string id)
        {
            if (id == DishSlots.PlateKey)
                throw new InvalidDataException($"料理 ID に {id} は使えません（dish.plate は全料理共通の皿のスロットです）");
        }

        public void AddDish(DishData dish, DishWeightData weight) => Edit(data =>
        {
            var core = data.Balance.Core;
            if (dish?.Steps?.Length != 1 || dish.Steps[0] == null)
                throw new InvalidDataException("追加する料理には工程を1つ指定してください");
            if (core.Difficulty == null || weight == null)
                throw new InvalidDataException("複数の料理には難易度設定と抽選の重みが必要です");
            CheckId(dish.Id, core.Dishes.Select(d => d.Id));
            CheckNotPlate(dish.Id);
            core.Dishes = core.Dishes.Append(dish).ToArray();
            core.Difficulty.Dishes.Add(dish.Id, weight);
            // 全体補完は明示的な Fix だけで行い、未指定の装飾スロットには触れない。
            var slots = new OrdinalMap<SlotData>();
            var prefix = "dish." + dish.Id + ".";
            foreach (var id in SlotCatalog.GetDummySizes(new[] { dish.Id }).Keys)
                if (id.StartsWith(prefix, StringComparison.Ordinal))
                    slots.Add(id.Substring(prefix.Length), NewSlot(id));
            data.Visuals.Dish.Add(dish.Id, slots);
            foreach (var name in TextCatalog.Names(new[] { dish }))
                data.Text.Names.Add(name.Key, name.Id);
        });

        public void RemoveDish(string id) => Edit(data =>
        {
            var core = data.Balance.Core;
            var dish = Dish(data, id);
            if (core.Dishes.Length == 1) throw new InvalidDataException("最後の料理は削除できません");
            core.Dishes = core.Dishes.Where(d => d != dish).ToArray();
            core.Difficulty.Dishes.Remove(id);
            Sync(data, true);
        });

        public void RenameDish(string id, string newId) => Edit(data =>
        {
            var core = data.Balance.Core;
            var dish = Dish(data, id);
            CheckId(newId, core.Dishes.Select(d => d.Id));
            CheckNotPlate(newId);
            if (core.Difficulty != null) Rename(core.Difficulty.Dishes, id, newId);
            Rename(data.Visuals.Dish, id, newId);
            Rename(data.Text.Names, id, newId);
            foreach (var step in dish.Steps)
                Rename(data.Text.Names, $"{id}.{step.Id}", $"{newId}.{step.Id}");
            dish.Id = newId;
        });

        public void AddStep(string dishId, StepData step) => Edit(data =>
        {
            var dish = Dish(data, dishId);
            if (dish.Steps.Length >= 2) throw new InvalidDataException("工程は2つまでです");
            CheckId(step?.Id, dish.Steps.Select(s => s.Id));
            dish.Steps = dish.Steps.Append(step).ToArray();
            data.Text.Names.Add($"{dishId}.{step.Id}", step.Id);
        });

        public void RemoveStep(string dishId, string id) => Edit(data =>
        {
            var dish = Dish(data, dishId);
            var step = Step(dish, id);
            if (dish.Steps.Length == 1) throw new InvalidDataException("最後の工程は削除できません");
            dish.Steps = dish.Steps.Where(s => s != step).ToArray();
            data.Text.Names.Remove($"{dishId}.{id}");
        });

        public void RenameStep(string dishId, string id, string newId) => Edit(data =>
        {
            var dish = Dish(data, dishId);
            var step = Step(dish, id);
            CheckId(newId, dish.Steps.Select(s => s.Id));
            Rename(data.Text.Names, $"{dishId}.{id}", $"{dishId}.{newId}");
            step.Id = newId;
        });

        static void Rename<T>(OrdinalMap<T> map, string key, string newKey)
        {
            map.Add(newKey, map[key]);
            map.Remove(key);
        }

        static Dictionary<string, byte[]> Serialize(ContentData data) => new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [ContentFiles.Balance] = ContentJson.ToBytes(data.Balance),
            [ContentFiles.Visuals] = ContentJson.ToBytes(data.Visuals),
            [ContentFiles.Text] = ContentJson.ToBytes(data.Text)
        };

        // CLI の案内用。両方の操作に差分があり、合わせて検証に通る場合に限る。
        internal bool CanCompleteRepair(bool prune)
        {
            if (ContentFiles.All.All(file => baseline[file].SequenceEqual(current[file]))) return false;
            var copy = ContentData.Read(file => current[file]);
            Sync(copy, prune);
            var combined = Serialize(copy);
            if (ContentFiles.All.All(file => current[file].SequenceEqual(combined[file]))) return false;
            Prepare(combined);
            return true;
        }

        (Dictionary<string, byte[]> Candidate, string[] Changed) Prepare(Dictionary<string, byte[]> input)
        {
            var candidate = new Dictionary<string, byte[]>(input, StringComparer.Ordinal);
            // 操作に関係のないファイルを暗黙に整形しない。整形が必要なら format を明示する。
            foreach (var file in ContentFiles.All)
                if (candidate[file].SequenceEqual(baseline[file]))
                    candidate[file] = original[file];
            Check(ContentValidator.ValidateDirectory(directory, candidate));
            var changed = ContentFiles.All.Where(file => !original[file].SequenceEqual(candidate[file])).ToArray();
            foreach (var file in changed)
                CheckNumbers(file, original[file], baseline[file]);
            return (candidate, changed);
        }

        public IReadOnlyList<string> Save()
        {
            var (candidate, changed) = Prepare(current);
            // 変更なしでも、他の保存の途中経過を成功としないよう排他下で全件を再照合する。
            ContentFileUpdate.Write(directory, original, candidate, changed, File.Replace);
            foreach (var file in changed)
                original[file] = baseline[file] = candidate[file];
            return changed;
        }

        // DTO を通した時点で丸められた既存値を、別の項目の補完と一緒に書き出さない。
        // 編集前の同じ内容どうしで比較し、改名や配列要素の削除で移動するキーも検査する。
        static void CheckNumbers(string file, byte[] input, byte[] formatted)
        {
            if (input.SequenceEqual(formatted)) return;
            var expected = Numbers(formatted).ToDictionary(n => n.Key, n => n.Value, StringComparer.Ordinal);
            foreach (var number in Numbers(input))
                if (!expected.TryGetValue(number.Key, out var value) || number.Value != value)
                    throw ContentIssue.Invalid(number.Key, $"{file}: {number.Key} の数値を正確に保存できません");
        }

        // 構文検証済みの JSON から、decimal や float への変換前の数値表記を取り出す。
        static IEnumerable<(string Key, (string Digits, long Power) Value)> Numbers(byte[] bytes)
        {
            using var input = new StreamReader(new MemoryStream(bytes), Encoding.UTF8);
            var text = input.ReadToEnd().Replace("\r\n", "\n").Replace('\r', '\n');
            var lines = text.Split('\n');
            using var source = new StringReader(text);
            using var reader = new JsonTextReader(source) { FloatParseHandling = FloatParseHandling.Decimal };
            while (reader.Read())
            {
                if (reader.TokenType != JsonToken.Integer && reader.TokenType != JsonToken.Float) continue;
                var line = lines[reader.LineNumber - 1];
                int end = reader.LinePosition;
                int start = end;
                while (start > 0 && "0123456789.eE+-".Contains(line[start - 1])) start--;
                yield return (reader.Path, Normalize(line.Substring(start, end - start), reader.Path));
            }

            // 0.35、0.350、35e-2 はすべて 35 × 10^-2。浮動小数点には変換しない。
            static (string, long) Normalize(string literal, string key)
            {
                var parts = literal.Split('e', 'E');
                var mantissa = parts[0];
                int point = mantissa.IndexOf('.');
                var digits = mantissa.TrimStart('-').Replace(".", "").TrimStart('0');
                if (digits.Length == 0) return ("0", 0);
                var significant = digits.TrimEnd('0');
                int exponent = 0;
                if (parts.Length == 2 && !int.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent))
                    throw ContentIssue.Invalid(key, $"{key} の指数が大きすぎます");
                long power = exponent;
                if (point >= 0) power -= mantissa.Length - point - 1;
                return (mantissa[0] == '-' ? "-" + significant : significant, power + digits.Length - significant.Length);
            }
        }
    }
}
