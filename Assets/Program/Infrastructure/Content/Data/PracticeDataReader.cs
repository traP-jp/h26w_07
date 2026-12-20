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

        // 試作の進行と一致することを確認する。focus が固定されていない段階は候補と重複だけを検査する。
        static readonly (string condition, string[] pages, string[] controls, string hint, string good,
            string retry, string[] focus)[] Expected =
        {
            (null, new[] { "intro" }, null, null, null, null, null),
            ("potMoved", new[] { "pot" }, new[] { "pot" }, "pot_hint", "pot", null, null),
            ("fireMoved", new[] { "fire" }, new[] { "fire" }, "fire_hint", "fire", null, null),
            ("powerChanged", new[] { "power_wheel" }, new[] { "power" }, "wheel_hint", "fire", null, null),
            (null, new[] { "order" }, null, null, null, null, new[] { "recipe" }),
            ("pickedUp", new[] { "pickup" }, new[] { "pot", "interact" }, "pickup_hint", "pickup", null, new[] { "pot", "pickup" }),
            (null, new[] { "band" }, null, null, null, null, new[] { "thermometer" }),
            ("stepAdvanced", new[] { "temperature", "sear", "burn" }, new[] { "pot", "fire", "power" }, "sear_hint", "pot", null, new[] { "pot", "fire", "thermometer" }),
            ("secondStepHalf", new[] { "steam", "cool" }, new[] { "pot", "fire", "power" }, "steam_hint", "pot", null, null),
            ("burned", new[] { "pause", "bug" }, new[] { "fire", "power" }, "bug_hint", "burnPoint", "bug_retry", new[] { "hazard", "fire", "power" }),
            ("avoided", new[] { "ice", "ice_effect" }, new[] { "pot", "fire" }, "ice_hint", "impactPoint", "ice_retry", new[] { "hazard", "pot", "fire" }),
            ("oilAvoided", new[] { "oil" }, new[] { "fire" }, "oil_hint", "impactPoint", "oil_retry", new[] { "hazard", "fire" }),
            ("completed", new[] { "recap", "resume" }, new[] { "pot", "fire", "power" }, "resume_hint", "pot", null, null),
            ("delivered", new[] { "deliver" }, new[] { "pot", "interact" }, "deliver_hint", "delivery", null, null),
            (null, new[] { "finish" }, null, null, null, null, null),
        };

        static readonly string[] TimingKeys = { "ticksPerCharacter", "holdTicks", "goodTicks", "retryTicks" };

        static void ValidateTiming(JToken token)
        {
            if (!(token is JObject timing)) throw new FormatException("Tutorial/scenario timing");
            foreach (string key in TimingKeys)
            {
                var value = timing[key];
                if (value?.Type != JTokenType.Integer || (double)value < 1 || (double)value > 3600)
                    throw new FormatException("Tutorial/scenario timing." + key);
            }
            if (timing.Count != TimingKeys.Length) throw new FormatException("Tutorial/scenario timing");
        }

        internal static PracticeLesson Parse(string json, string captions, DishData[] dishes)
        {
            var data = Decode(json);
            if ((int?)data["version"] != 1 || !(data["steps"] is JArray raw) || raw.Count != Expected.Length ||
                (string)data["dish"] != "hamburg_steak" || (string)data["pickupRow"] != "middle" ||
                (string)data["deliveryRow"] != "front")
                throw new FormatException("Tutorial/scenario");
            ValidateTiming(data["timing"]);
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
                    (expected.focus != null && !step.Focus.SequenceEqual(expected.focus)) ||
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
                if (step.Action.Hint != expected.hint) throw new FormatException(path + ".action.hint");
                if (step.Action.Good != expected.good) throw new FormatException(path + ".action.good");
                var action = (JObject)raw[i]["action"];
                if (step.Action.Retry != expected.retry || (action["retry"] != null) != (expected.retry != null))
                    throw new FormatException(path + ".action.retry");
                if (action.Count != (expected.retry == null ? 4 : 5))
                    throw new FormatException(path + ".action");
                Check(step.Action.Hint);
                if (expected.retry != null) Check(step.Action.Retry);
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
