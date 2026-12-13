using System;
using System.Collections.Generic;
using System.IO;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;

namespace Hackathon26Win07.Infrastructure.Content
{
    public static class SlotCatalog
    {
        // グラフィック発注書 4・5章「サイズの目安」。単位は原画のピクセル。
        public static IReadOnlyDictionary<string, (int Width, int Height)> GetDummySizes(IEnumerable<string> dishIds)
        {
            var sizes = new Dictionary<string, (int Width, int Height)>
            {
                [GameSlotIds.Board] = (2640, 1060),
                [GameSlotIds.LeftBelt] = (1070, 970),
                [GameSlotIds.RightBelt] = (1070, 970),
                [GameSlotIds.Port] = (110, 110),
                [GameSlotIds.PortHighlight] = (130, 130),
                [GameSlotIds.Backdrop] = (3840, 2160),
                [GameSlotIds.Pot] = (650, 260),
                [GameSlotIds.Bug] = (80, 70),
                [GameSlotIds.Ice] = (120, 120),
                [GameSlotIds.Oil] = (120, 120),
                [GameSlotIds.Warning] = (410, 190),
                [GameSlotIds.Smoke] = (200, 200),
                [GameSlotIds.Flare] = (600, 500),
                [GameSlotIds.Chill] = (220, 270),
                [GameSlotIds.PotCalm] = (340, 340),
                [GameSlotIds.PotHappy] = (340, 340),
                [GameSlotIds.PotPanic] = (340, 340),
                [CommonSlotIds.PotStanding] = (720, 1060),
                [CommonSlotIds.FireStanding] = (720, 1060),
                [GameSlotIds.ReactionGreat] = (200, 200),
                [GameSlotIds.ReactionGood] = (200, 200),
                [GameSlotIds.ReactionMeh] = (200, 200),
                [GameSlotIds.ReactionAngry] = (200, 200),
                [GameSlotIds.CustomerBody] = (260, 360),
                [GameSlotIds.Thermometer] = (110, 790),
                [GameSlotIds.Knob] = (470, 470),
                [GameSlotIds.HeatLow] = (70, 70),
                [GameSlotIds.HeatMid] = (70, 70),
                [GameSlotIds.HeatHigh] = (70, 70),
                [GameSlotIds.MenuCard] = (860, 460),
                [GameSlotIds.Balloon] = (470, 220),
                [CommonSlotIds.TitleLogo] = (1920, 530),
                [CommonSlotIds.TitleButton] = (770, 150),
            };
            for (int level = 0; level < 4; level++)
                sizes.Add(GameSlotIds.Fire(level), (220, 270));

            // 鍋の中の料理は鍋と同じ範囲で書き出す。食材だけはベルトに置く別の絵。
            var pot = sizes[GameSlotIds.Pot];
            foreach (var id in dishIds)
            {
                sizes.Add(GameSlotIds.DishIngredients(id), (140, 110));
                sizes.Add(GameSlotIds.DishCooking(id), pot);
                sizes.Add(GameSlotIds.DishDone(id), pot);
                sizes.Add(GameSlotIds.DishBurnt(id), pot);
            }
            return sizes;
        }

        internal static Dictionary<string, (SlotData Data, int Width, int Height)> GetSlots(
            IEnumerable<string> dishIds, VisualsData data)
        {
            var dishes = new HashSet<string>(dishIds, StringComparer.Ordinal);
            var sizes = GetDummySizes(dishes);
            var slots = new Dictionary<string, (SlotData, int, int)>(StringComparer.Ordinal);
            void Add(string category, OrdinalMap<SlotData> group)
            {
                foreach (var pair in group)
                {
                    var id = $"{category}.{pair.Key}";
                    if (!sizes.TryGetValue(id, out var size) || pair.Value == null)
                        throw new InvalidDataException($"visuals.json: スロット {id} が不正です");
                    slots.Add(id, (pair.Value, size.Width, size.Height));
                }
            }

            Add("field", data.Field);
            Add("kitchen", data.Kitchen);
            Add("hazard", data.Hazard);
            Add("effect", data.Effect);
            Add("character", data.Character);
            Add("customer", data.Customer);
            Add("ui", data.Ui);
            Add("title", data.Title);
            foreach (var dish in data.Dish)
            {
                if (!dishes.Contains(dish.Key) || dish.Value == null)
                    throw new InvalidDataException($"visuals.json: dish.{dish.Key} の料理が不正です");
                Add($"dish.{dish.Key}", dish.Value);
            }
            foreach (var id in sizes.Keys)
                if (!slots.ContainsKey(id))
                    throw new InvalidDataException($"visuals.json: スロット {id} がありません");
            return slots;
        }
    }
}
