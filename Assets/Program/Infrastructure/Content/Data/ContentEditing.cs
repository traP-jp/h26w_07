using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hackathon26Win07.Contracts.Game;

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
            var sizes = SlotCatalog.GetDummySizes(ids);
            var visuals = data.Visuals;
            SyncMap(visuals.Dish, ids, _ => new OrdinalMap<SlotData>());
            foreach (var group in SlotCatalog.Groups(visuals))
                SyncSlots(group.Category, group.Slots);
            foreach (var dish in visuals.Dish)
                SyncSlots("dish." + dish.Key, dish.Value);

            var names = TextCatalog.Names(core.Dishes).ToDictionary(n => n.Key, n => n.Id, StringComparer.Ordinal);
            SyncMap(data.Text.Names, names.Keys, key => names[key]);
            SyncMap(data.Text.Ui, TextCatalog.Ui, key => key);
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

        public void AddDish(DishData dish, DishWeightData weight) => Edit(data =>
        {
            var core = data.Balance.Core;
            if (dish?.Steps?.Length != 1 || dish.Steps[0] == null)
                throw new InvalidDataException("追加する料理には工程を1つ指定してください");
            if (core.Difficulty == null || weight == null)
                throw new InvalidDataException("複数の料理には難易度設定と抽選の重みが必要です");
            CheckId(dish.Id, core.Dishes.Select(d => d.Id));
            core.Dishes = core.Dishes.Append(dish).ToArray();
            core.Difficulty.Dishes.Add(dish.Id, weight);
            Sync(data, false);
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

        public IReadOnlyList<string> Save()
        {
            var candidate = new Dictionary<string, byte[]>(current, StringComparer.Ordinal);
            // 操作に関係のないファイルを暗黙に整形しない。整形が必要なら format を明示する。
            foreach (var file in ContentFiles.All)
                if (candidate[file].SequenceEqual(baseline[file]))
                    candidate[file] = original[file];
            Check(ContentValidator.ValidateDirectory(directory, candidate));
            var changed = ContentFiles.All.Where(file => !original[file].SequenceEqual(candidate[file])).ToArray();
            if (changed.Length == 0) return changed;

            ContentFileUpdate.Write(directory, original, candidate, changed, File.Replace);
            foreach (var file in changed)
                original[file] = baseline[file] = candidate[file];
            return changed;
        }
    }
}
