using System.Collections.Generic;

namespace Hackathon26Win07.Infrastructure.Content
{
    public static class SlotCatalog
    {
        // グラフィック発注書 4・5章「サイズの目安」。単位は原画のピクセル。
        public static IReadOnlyDictionary<string, (int Width, int Height)> GetDummySizes(IEnumerable<string> dishIds)
        {
            var sizes = new Dictionary<string, (int Width, int Height)>
            {
                ["field.board"] = (2640, 1060),
                ["field.belt.left"] = (1070, 970),
                ["field.belt.right"] = (1070, 970),
                ["field.port"] = (110, 110),
                ["field.port_highlight"] = (130, 130),
                ["field.backdrop"] = (3840, 2160),
                ["kitchen.pot"] = (650, 260),
                ["hazard.bug"] = (80, 70),
                ["hazard.ice"] = (120, 120),
                ["hazard.oil"] = (120, 120),
                ["hazard.warning"] = (410, 190),
                ["effect.smoke"] = (200, 200),
                ["effect.flare"] = (600, 500),
                ["effect.chill"] = (220, 270),
                ["character.pot.calm"] = (340, 340),
                ["character.pot.happy"] = (340, 340),
                ["character.pot.panic"] = (340, 340),
                ["character.pot.standing"] = (720, 1060),
                ["character.fire.standing"] = (720, 1060),
                ["customer.reaction.great"] = (200, 200),
                ["customer.reaction.good"] = (200, 200),
                ["customer.reaction.meh"] = (200, 200),
                ["customer.reaction.angry"] = (200, 200),
                ["customer.body"] = (260, 360),
                ["ui.thermometer"] = (110, 790),
                ["ui.knob"] = (470, 470),
                ["ui.heat_icon.low"] = (70, 70),
                ["ui.heat_icon.mid"] = (70, 70),
                ["ui.heat_icon.high"] = (70, 70),
                ["ui.menu_card"] = (860, 460),
                ["ui.balloon"] = (470, 220),
                ["title.logo"] = (1920, 530),
                ["title.button"] = (770, 150),
            };
            for (int level = 0; level < 4; level++)
                sizes.Add($"kitchen.fire.{level}", (220, 270));

            // 鍋の中の料理は鍋と同じ範囲で書き出す。食材だけはベルトに置く別の絵。
            var pot = sizes["kitchen.pot"];
            foreach (var id in dishIds)
            {
                sizes.Add($"dish.{id}.ingredients", (140, 110));
                sizes.Add($"dish.{id}.cooking", pot);
                sizes.Add($"dish.{id}.done", pot);
                sizes.Add($"dish.{id}.burnt", pot);
            }
            return sizes;
        }
    }
}
