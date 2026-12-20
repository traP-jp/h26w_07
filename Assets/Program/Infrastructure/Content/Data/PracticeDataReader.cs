using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Game.Core;
using Newtonsoft.Json.Linq;

namespace Hackathon26Win07.Infrastructure.Content
{
    internal static class PracticeDataReader
    {
        static readonly char[] Forbidden = { '<', '>', '\r', '\n' };

        static JObject Decode(string text) => JObject.Parse(text, new JsonLoadSettings
        {
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
        });

        // 入力の許可と予告の開始ページは進行に直結するので、参照先の存在だけで済ませない。
        static readonly (string condition, string[] pages, string[] controls)[] Expected =
        {
            (null, new[] { "intro" }, null),
            ("potMoved", new[] { "pot" }, new[] { "pot" }),
            ("fireMoved", new[] { "fire" }, new[] { "fire" }),
            ("powerChanged", new[] { "power_wheel" }, new[] { "power" }),
            (null, new[] { "order" }, null),
            ("pickedUp", new[] { "pickup" }, new[] { "pot", "interact" }),
            (null, new[] { "band" }, null),
            ("stepAdvanced", new[] { "temperature", "sear", "burn" }, new[] { "pot", "fire", "power" }),
            ("secondStepHalf", new[] { "steam", "cool" }, new[] { "pot", "fire", "power" }),
            ("burned", new[] { "pause", "bug" }, new[] { "fire", "power" }),
            ("avoided", new[] { "ice", "ice_effect" }, new[] { "pot", "fire" }),
            ("oilAvoided", new[] { "oil" }, new[] { "fire" }),
            ("completed", new[] { "recap", "resume" }, new[] { "pot", "fire", "power" }),
            ("delivered", new[] { "deliver" }, new[] { "pot", "interact" }),
            (null, new[] { "finish" }, null)
        };

        internal static PracticeLesson Parse(string json, string captions, DishData[] dishes)
        {
            var data = Decode(json);
            if ((int?)data["version"] != 1 || !(data["steps"] is JArray raw) || raw.Count != Expected.Length ||
                (string)data["dish"] != "hamburg_steak" || (string)data["pickupRow"] != "middle" ||
                (string)data["deliveryRow"] != "front")
                throw new FormatException("Tutorial/scenario");
            // 通常営業では1工程の料理も有効。練習では第2工程を半分で止めるため、入場前に照合する。
            var dish = Array.Find(dishes, d => d.Id == "hamburg_steak");
            if (dish == null) throw new FormatException("balance.json core.dishes hamburg_steak");
            if (dish.Steps?.Length != 2 || dish.Steps[0]?.Heat != HeatLevel.High ||
                dish.Steps[1]?.Heat != HeatLevel.Low)
                throw new FormatException("balance.json core.dishes hamburg_steak.steps");

            var steps = raw.ToObject<PracticeStep[]>();
            var text = Decode(captions);
            foreach (var property in text.Properties())
                if (property.Value.Type != JTokenType.String)
                    throw new FormatException("Tutorial/lines.ja " + property.Name);
            var lines = text.ToObject<Dictionary<string, string>>();
            var references = new HashSet<string>();
            for (int i = 0; i < steps.Length; i++)
            {
                var step = steps[i];
                var expected = Expected[i];
                string id = $"S{i+1:00}";
                string path = "Tutorial/scenario " + id;
                if (step?.Id != id) throw new FormatException(path + ".id");
                if (step.Focus == null || step.Focus.Length is < 1 or > 3 ||
                    step.Focus.Distinct().Count() != step.Focus.Length ||
                    step.Focus.Any(key => !ValidFocus(key, step.Focus.Length)))
                    throw new FormatException(path + ".focus");
                if (step.Pages == null || !step.Pages.SequenceEqual(expected.pages))
                    throw new FormatException(path + ".pages");
                if (step.Action?.Condition != expected.condition ||
                    (raw[i]["action"] != null) != (expected.controls != null))
                    throw new FormatException(path + ".action");
                foreach (var key in step.Pages) Check(key);
                if (step.Action == null) continue;
                if (step.Action.Controls == null || !step.Action.Controls.SequenceEqual(expected.controls))
                    throw new FormatException(path + ".controls");
                Check(step.Action.Hint);
                if (i >= 9 && i <= 11) Check(step.Action.Retry);
            }
            foreach (string key in new [] { "help_pot", "help_port", "help_press", "help_low", "help_far",
                "help_wheel", "help_dial", "help_bug", "help_ice", "help_oil", "power_dial", "dial_hint",
                "play", "back", "next", "finish" }) Check(key);
            Check("paused_label");
            Check("high_label");
            Check("low_label");
            Check("practice");
            Check("error");
            if (references.Count != lines.Count) throw new FormatException("Unused line in Tutorial/lines.ja");
            return new PracticeLesson(steps, lines);

            void Check(string key)
            {
                references.Add(key);
                if (string.IsNullOrEmpty(key) || !lines.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value) ||
                    value.Length > 48 || value.IndexOfAny(Forbidden) >= 0)
                    throw new FormatException("Tutorial/lines.ja " + key);
            }
        }

        static bool ValidFocus(string key, int count) => key switch
        {
            "none" => count == 1,
            "pot" or "fire" or "power" or "recipe" or "pickup" or "delivery" or "thermometer" or "hazard" => true,
            _ => false
        };
    }
}
