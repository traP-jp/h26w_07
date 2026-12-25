using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;

namespace Hackathon26Win07.Infrastructure.Content
{
    public static class SlotCatalog
    {
        // UI の飾り用（W48）と、氷の帯の予告（W54）、納品の皿（W69）、氷で弱った炎（W66）、操作の案内（W87）。visuals.json に無くても既定値で補う。寸法は採用したモックの画像の大きさ。
        static readonly Dictionary<string, (int Width, int Height)> OptionalSizes =
            new Dictionary<string, (int Width, int Height)>(StringComparer.Ordinal)
            {
                [CommonSlotIds.PanelWindow] = (1236, 1053),
                [CommonSlotIds.Tape] = (242, 105),
                [CommonSlotIds.SelectMarker] = (59, 72),
                [CommonSlotIds.TitleButtonSelected] = (823, 211),
                [CommonSlotIds.TitleButtonPressed] = (823, 211),
                [CommonSlotIds.TitleButtonDisabled] = (823, 211),
                [GameSlotIds.PanelScore] = (899, 539),
                [GameSlotIds.PanelCustomer] = (899, 541),
                [GameSlotIds.BalloonWide] = (1094, 325),
                [GameSlotIds.StepRow] = (952, 309),
                [GameSlotIds.GaugeFrame] = (679, 117),
                [GameSlotIds.GaugeFill] = (650, 89),
                [GameSlotIds.GaugeFillDone] = (650, 89),
                [GameSlotIds.KnobGripSide] = (600, 600),
                [GameSlotIds.KnobGrip] = (600, 600),
                [GameSlotIds.Check] = (92, 86),
                [GameSlotIds.Star] = (132, 132),
                [GameSlotIds.LabelTime] = (281, 79),
                [GameSlotIds.LabelScore] = (151, 79),
                [GameSlotIds.StepRowDone] = (936, 101),
                [GameSlotIds.GaugeSmallFrame] = (491, 55),
                [GameSlotIds.GaugeSmallFillDone] = (471, 34),
                [GameSlotIds.KnobLit] = (720, 720),
                [GameSlotIds.ThermometerBracket] = (35, 155),
                [GameSlotIds.ThermometerLiquid] = (432, 1198),
                [GameSlotIds.ThermometerMark] = (432, 1198),
                // 口の強調の▼だけの絵（右の納品口用と左の受け取り口用）。強調と同じ大きさで書き出す。
                [GameSlotIds.PortMarker] = (350, 384),
                [GameSlotIds.PortMarkerLeft] = (350, 384),
                // 左の受け取り口の箱の絵（W80）。右の納品口の箱（field.port）と同じ大きさ。
                [GameSlotIds.PortLeft] = (566, 470),
                // 氷の落ちる範囲（奥行きいっぱいの帯）の予告。
                [GameSlotIds.WarningBand] = (971, 902),
                // 結果画面の立ち絵の表情（W58）。
                [CommonSlotIds.PotStandingHappy] = (720, 1060),
                [CommonSlotIds.PotStandingSad] = (720, 1060),
                [CommonSlotIds.FireStandingHappy] = (720, 1060),
                [CommonSlotIds.FireStandingSad] = (720, 1060),
                // 結果画面の背景の絵（W81）。
                [CommonSlotIds.ResultBackdrop] = (3840, 2160),
                // 火力の案内の絵（W87）。無ければ HUD が実行時に描いた簡単な形を出す。
                [GameSlotIds.HintController] = (96, 96),
                [GameSlotIds.HintMouse] = (96, 96),
                // 納品した料理を載せる、全料理共通の皿（W69）。visuals.json では dish の直下の plate。
                [GameSlotIds.DishPlate] = (700, 260),
                // 氷で弱った炎（W66）。寸法は通常の炎と同じ。
                [GameSlotIds.FireIce(0)] = (220, 270),
                [GameSlotIds.FireIce(1)] = (220, 270),
                [GameSlotIds.FireIce(2)] = (220, 270),
                [GameSlotIds.FireIce(3)] = (220, 270),
            };

        // customer の既存のキー（body・reaction.great など）と紛れるので、客 ID には使えない。
        static readonly string[] ReservedCustomerIds = { "body", "reaction" };

        // 客の見た目の一覧を検査して返す（W66）。客 ID はスロット ID の一部になる。
        internal static string[] CustomerIds(VisualsData data)
        {
            var ids = data.Customers ?? throw ContentIssue.Invalid("customers", "visuals.json: customers は配列で指定します");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < ids.Length; i++)
            {
                var id = ids[i];
                if (id == null || !Regex.IsMatch(id, @"\A[a-z0-9_]+\z"))
                    throw ContentIssue.Invalid($"customers[{i}]", $"visuals.json: 客 ID は英小文字・数字・_ で指定します: {id ?? "null"}");
                if (ReservedCustomerIds.Contains(id))
                    throw ContentIssue.Invalid($"customers[{i}]", $"visuals.json: 客 ID に {id} は使えません（customer.{id} は別のスロットの名前です）");
                if (!seen.Add(id))
                    throw ContentIssue.Invalid($"customers[{i}]", $"visuals.json: 客 ID が重複しています: {id}");
            }
            return ids;
        }

        // グラフィック発注書 4・5章「サイズの目安」。単位は原画のピクセル。
        // customerIds は客の見た目の一覧。省くと客なし。
        public static IReadOnlyDictionary<string, (int Width, int Height)> GetDummySizes(IEnumerable<string> dishIds,
            IEnumerable<string> customerIds = null)
        {
            var sizes = new Dictionary<string, (int Width, int Height)>
            {
                [GameSlotIds.Board] = (2640, 1060),
                [GameSlotIds.LeftBelt] = (1135, 327),
                [GameSlotIds.RightBelt] = (1135, 327),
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
            // 一覧に並べた客は4枚とも必須。
            foreach (var id in customerIds ?? Enumerable.Empty<string>())
            {
                sizes.Add(GameSlotIds.CustomerCalm(id), (600, 712));
                sizes.Add(GameSlotIds.CustomerHappy(id), (600, 712));
                sizes.Add(GameSlotIds.CustomerMeh(id), (600, 712));
                sizes.Add(GameSlotIds.CustomerAngry(id), (600, 712));
            }
            foreach (var optional in OptionalSizes)
                sizes.Add(optional.Key, optional.Value);
            return sizes;
        }

        // 呼ぶたびに新しく作る。SlotData は書き換えられる型なので共有しない。
        static SlotData CreateDefaultSlot() => new SlotData
        {
            Image = null,
            Scale = 1,
            Pivot = new[] { 0.5f, 0.5f },
            Order = 0,
            Elevation = 0,
            Shadow = false
        };

        // 公開スロット ID は変えず、検証結果だけを visuals.json 内のパスにする。
        // dish.<料理ID>.<状態> は実際に3階層。それ以外は最初のドット以降が辞書の1キー。
        // dish.plate（全料理共通の皿）は dish の直下の1キーで、このまま返す。
        internal static string SlotPath(string id)
        {
            int dot = id.IndexOf('.');
            if (id.StartsWith("dish.", StringComparison.Ordinal) || id.IndexOf('.', dot + 1) < 0) return id;
            return ContentIssue.MapPath(id.Substring(0, dot), id.Substring(dot + 1));
        }

        // image は art/ からの相対パス。検証と Resources.Load で同じ拡張子なしのキーを使う。
        internal static string ImageResourceKey(string slotId, string image)
        {
            var segments = image.Split('/');
            string file = segments[segments.Length - 1];
            int dot = file.LastIndexOf('.');
            if (dot <= 0 || string.IsNullOrWhiteSpace(file.Substring(0, dot)) ||
                image.Any(c => char.IsControl(c) || "\\:*?\"<>|".Contains(c)) ||
                segments.Any(part => string.IsNullOrWhiteSpace(part) || part == "." || part == "..") ||
                !(image.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                  image.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                  image.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)))
                throw ContentIssue.Invalid(SlotPath(slotId) + ".image", $"visuals.json: {slotId}.image は art/ からの相対パス（png・jpg・jpeg）で指定します: {image}");

            return "art/" + image.Substring(0, image.LastIndexOf('.')).Normalize();
        }

        internal static IEnumerable<(string Category, OrdinalMap<SlotData> Slots)> Groups(VisualsData data)
        {
            yield return ("field", data.Field);
            yield return ("kitchen", data.Kitchen);
            yield return ("hazard", data.Hazard);
            yield return ("effect", data.Effect);
            yield return ("character", data.Character);
            yield return ("customer", data.Customer);
            yield return ("ui", data.Ui);
            yield return ("title", data.Title);
        }

        internal static Dictionary<string, (SlotData Data, int Width, int Height)> GetSlots(
            IEnumerable<string> dishIds, VisualsData data)
        {
            var dishes = new HashSet<string>(dishIds, StringComparer.Ordinal);
            var sizes = GetDummySizes(dishes, CustomerIds(data));
            var slots = new Dictionary<string, (SlotData, int, int)>(StringComparer.Ordinal);
            var images = new Dictionary<string, (string SlotId, string Image)>(StringComparer.OrdinalIgnoreCase);
            void Add(string category, OrdinalMap<SlotData> group)
            {
                foreach (var pair in group)
                {
                    var id = $"{category}.{pair.Key}";
                    if (!sizes.TryGetValue(id, out var size) || pair.Value == null)
                        throw ContentIssue.Invalid(ContentIssue.MapPath(category, pair.Key), $"visuals.json: スロット {id} が不正です");
                    var image = pair.Value.Image;
                    if (image != null)
                    {
                        string key = ImageResourceKey(id, image);
                        if (images.TryGetValue(key, out var other) && other.Image != image)
                            throw ContentIssue.Invalid(SlotPath(id) + ".image", $"visuals.json: {other.SlotId}.image ({other.Image}) と " +
                                $"{id}.image ({image}) は異なる画像に同じ Resources キー {key} を使っています");
                        images[key] = (id, image);
                    }
                    slots.Add(id, (pair.Value, size.Width, size.Height));
                }
            }

            foreach (var group in Groups(data))
                Add(group.Category, group.Slots);
            // 皿は料理ごとの2段ではなく dish の直下の1つ。省略なら下の既定値の処理で補う。
            if (data.Dish.Plate != null)
                Add("dish", new OrdinalMap<SlotData> { [DishSlots.PlateKey] = data.Dish.Plate });
            foreach (var dish in data.Dish)
            {
                if (!dishes.Contains(dish.Key) || dish.Value == null)
                    throw ContentIssue.Invalid(ContentIssue.MapPath("dish", dish.Key), $"visuals.json: dish.{dish.Key} の料理が不正です");
                Add($"dish.{dish.Key}", dish.Value);
            }
            foreach (var id in sizes.Keys)
            {
                if (slots.ContainsKey(id)) continue;
                if (!OptionalSizes.TryGetValue(id, out var optional))
                    throw ContentIssue.Invalid(SlotPath(id), $"visuals.json: スロット {id} がありません");
                slots.Add(id, (CreateDefaultSlot(), optional.Width, optional.Height));
            }
            return slots;
        }
    }
}
