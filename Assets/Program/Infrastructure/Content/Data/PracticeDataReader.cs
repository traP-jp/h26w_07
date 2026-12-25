using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Game.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hackathon26Win07.Infrastructure.Content
{
    internal static class PracticeDataReader
    {
        static readonly char[] Forbidden = { '<', '>', '\r', '\n' };

        static readonly HashSet<string> RootKeys = new HashSet<string>
        {
            "version", "dish", "pickupRow", "deliveryRow",
            "timing", "thresholds", "dialOverride", "buttons", "steps", "assistance"
        };

        static readonly string[] TimingKeys = { "ticksPerCharacter", "holdTicks", "goodTicks", "retryTicks" };
        static readonly string[] ThresholdKeys = { "distance", "power" };
        static readonly string[] AssistanceKeys = { "ringTicks", "captionTicks", "repeatTicks", "captions" };
        static readonly string[] AssistanceCaptionKeys =
        {
            "potStill", "wrongPort", "held", "lowPower", "tooFar", "highPower", "bug", "ice", "oil"
        };

        static readonly (string key, string target)[] ExpectedDialOverrides =
        {
            ("power_wheel", "power_dial"),
            ("wheel_hint", "dial_hint"),
            ("help_wheel", "help_dial")
        };

        static readonly string[] ExpectedButtonKeys = { "play", "back", "next", "practice", "error" };

        // 進行と一致することを入場前に確認する。focus が固定の段階は完全一致、それ以外は候補と重複を検査する。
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
            (null, new[] { "finish" }, null, null, null, null, null)
        };

        static JObject Decode(string text, string source)
        {
            try
            {
                return JObject.Parse(text, new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
            }
            catch (JsonException e)
            {
                throw new FormatException(source + ": " + e.Message, e);
            }
        }

        static void RejectUnknownKeys(JObject obj, HashSet<string> allowed, string path)
        {
            foreach (var prop in obj.Properties())
                if (!allowed.Contains(prop.Name))
                    throw new FormatException(path + "." + prop.Name);
        }

        static int ReadInt(JObject obj, string key, int min, int max, string path)
        {
            var token = obj[key];
            if (token?.Type != JTokenType.Integer)
                throw new FormatException(path + "." + key);
            long value = (long)token;
            if (value < min || value > max)
                throw new FormatException(path + "." + key);
            return (int)value;
        }

        static double ReadNumber(JObject obj, string key, double minExclusive, double maxInclusive, string path)
        {
            var token = obj[key];
            if (token == null || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float))
                throw new FormatException(path + "." + key);
            double value = (double)token;
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= minExclusive || value > maxInclusive)
                throw new FormatException(path + "." + key);
            return value;
        }

        static string[] ReadStringArray(JToken token, string path)
        {
            if (!(token is JArray array))
                throw new FormatException(path);
            var result = new string[array.Count];
            for (int i = 0; i < array.Count; i++)
            {
                if (array[i].Type != JTokenType.String)
                    throw new FormatException(path);
                result[i] = (string)array[i];
            }
            return result;
        }

        internal static PracticeLesson Parse(string json, string captions, DishData[] dishes)
        {
            var data = Decode(json, "Tutorial/scenario");
            RejectUnknownKeys(data, RootKeys, "Tutorial/scenario");

            if (data["version"]?.Type != JTokenType.Integer || (long)data["version"] != 1 ||
                !(data["steps"] is JArray raw) || raw.Count != Expected.Length ||
                data["dish"]?.Type != JTokenType.String || (string)data["dish"] != "hamburg_steak" ||
                data["pickupRow"]?.Type != JTokenType.String || (string)data["pickupRow"] != "middle" ||
                data["deliveryRow"]?.Type != JTokenType.String || (string)data["deliveryRow"] != "front")
                throw new FormatException("Tutorial/scenario");

            // timing
            if (!(data["timing"] is JObject timingObj))
                throw new FormatException("Tutorial/scenario timing");
            RejectUnknownKeys(timingObj, new HashSet<string>(TimingKeys), "Tutorial/scenario timing");
            int ticksPerCharacter = ReadInt(timingObj, "ticksPerCharacter", 1, 3600, "Tutorial/scenario timing");
            int holdTicks = ReadInt(timingObj, "holdTicks", 1, 3600, "Tutorial/scenario timing");
            int goodTicks = ReadInt(timingObj, "goodTicks", 1, 3600, "Tutorial/scenario timing");
            int retryTicks = ReadInt(timingObj, "retryTicks", 1, 3600, "Tutorial/scenario timing");

            // thresholds
            if (!(data["thresholds"] is JObject thresholdsObj))
                throw new FormatException("Tutorial/scenario thresholds");
            RejectUnknownKeys(thresholdsObj, new HashSet<string>(ThresholdKeys), "Tutorial/scenario thresholds");
            double distanceThreshold = ReadNumber(thresholdsObj, "distance", 0d, 1d, "Tutorial/scenario thresholds");
            float powerThreshold = (float)ReadNumber(thresholdsObj, "power", 0d, 0.5d, "Tutorial/scenario thresholds");

            // dialOverride
            if (!(data["dialOverride"] is JObject dialObj))
                throw new FormatException("Tutorial/scenario dialOverride");
            RejectUnknownKeys(dialObj, new HashSet<string>(ExpectedDialOverrides.Select(x => x.key)), "Tutorial/scenario dialOverride");
            var dialOverride = new Dictionary<string, string>();
            foreach (var (key, target) in ExpectedDialOverrides)
            {
                var token = dialObj[key];
                if (token?.Type != JTokenType.String || (string)token != target)
                    throw new FormatException("Tutorial/scenario dialOverride." + key);
                dialOverride[key] = target;
            }

            // buttons
            if (!(data["buttons"] is JObject buttonsObj))
                throw new FormatException("Tutorial/scenario buttons");
            RejectUnknownKeys(buttonsObj, new HashSet<string>(ExpectedButtonKeys), "Tutorial/scenario buttons");
            foreach (string key in ExpectedButtonKeys)
            {
                var token = buttonsObj[key];
                if (token?.Type != JTokenType.String || (string)token != key)
                    throw new FormatException("Tutorial/scenario buttons." + key);
            }

            // assistance
            if (!(data["assistance"] is JObject assistObj))
                throw new FormatException("Tutorial/scenario assistance");
            RejectUnknownKeys(assistObj, new HashSet<string>(AssistanceKeys), "Tutorial/scenario assistance");
            int ringTicks = ReadInt(assistObj, "ringTicks", 1, 36000, "Tutorial/scenario assistance");
            int captionTicks = ReadInt(assistObj, "captionTicks", ringTicks + 1, 36000, "Tutorial/scenario assistance");
            int repeatTicks = ReadInt(assistObj, "repeatTicks", captionTicks + 1, 36000, "Tutorial/scenario assistance");
            if (!(assistObj["captions"] is JObject assistCaptionsObj))
                throw new FormatException("Tutorial/scenario assistance.captions");
            RejectUnknownKeys(assistCaptionsObj, new HashSet<string>(AssistanceCaptionKeys), "Tutorial/scenario assistance.captions");
            var assistCaptions = new Dictionary<string, string>();
            foreach (string key in AssistanceCaptionKeys)
            {
                var token = assistCaptionsObj[key];
                if (token?.Type != JTokenType.String || string.IsNullOrEmpty((string)token))
                    throw new FormatException("Tutorial/scenario assistance.captions." + key);
                assistCaptions[key] = (string)token;
            }

            // 通常営業では1工程の料理も有効。練習では第2工程を半分で止めるため、入場前に照合する。
            var dish = Array.Find(dishes, d => d.Id == "hamburg_steak");
            if (dish == null) throw new FormatException("balance.json core.dishes hamburg_steak");
            if (dish.Steps?.Length != 2 || dish.Steps[0]?.Heat != HeatLevel.High ||
                dish.Steps[1]?.Heat != HeatLevel.Low)
                throw new FormatException("balance.json core.dishes hamburg_steak.steps");

            var text = Decode(captions, "Tutorial/lines.ja");
            foreach (var property in text.Properties())
                if (property.Value.Type != JTokenType.String)
                    throw new FormatException("Tutorial/lines.ja " + property.Name);
            var lines = text.ToObject<Dictionary<string, string>>();
            var references = new HashSet<string>();

            var steps = new PracticeStep[Expected.Length];
            for (int i = 0; i < Expected.Length; i++)
            {
                var expected = Expected[i];
                string id = $"S{i + 1:00}";
                string path = "Tutorial/scenario " + id;
                if (!(raw[i] is JObject stepObj))
                    throw new FormatException(path);

                var allowedStepKeys = expected.controls != null
                    ? new HashSet<string> { "id", "pages", "focus", "action" }
                    : new HashSet<string> { "id", "pages", "focus" };
                RejectUnknownKeys(stepObj, allowedStepKeys, path);

                if (stepObj["id"]?.Type != JTokenType.String || (string)stepObj["id"] != id)
                    throw new FormatException(path + ".id");

                var focus = ReadStringArray(stepObj["focus"], path + ".focus");
                if (focus.Length is < 1 or > 3 ||
                    (expected.focus != null && !focus.SequenceEqual(expected.focus)) ||
                    focus.Distinct().Count() != focus.Length ||
                    focus.Any(key => !ValidFocus(key, focus.Length, i + 1)))
                    throw new FormatException(path + ".focus");

                var pages = ReadStringArray(stepObj["pages"], path + ".pages");
                if (!pages.SequenceEqual(expected.pages))
                    throw new FormatException(path + ".pages");
                foreach (var key in pages) Check(key);

                PracticeAction parsedAction = null;
                if (expected.controls != null)
                {
                    if (!(stepObj["action"] is JObject actionObj))
                        throw new FormatException(path + ".action");
                    var allowedActionKeys = expected.retry != null
                        ? new HashSet<string> { "condition", "hint", "controls", "good", "retry" }
                        : new HashSet<string> { "condition", "hint", "controls", "good" };
                    RejectUnknownKeys(actionObj, allowedActionKeys, path + ".action");

                    if (actionObj["condition"]?.Type != JTokenType.String || (string)actionObj["condition"] != expected.condition)
                        throw new FormatException(path + ".action.condition");
                    var controls = ReadStringArray(actionObj["controls"], path + ".controls");
                    if (!controls.SequenceEqual(expected.controls))
                        throw new FormatException(path + ".controls");
                    if (actionObj["hint"]?.Type != JTokenType.String || (string)actionObj["hint"] != expected.hint)
                        throw new FormatException(path + ".action.hint");
                    if (actionObj["good"]?.Type != JTokenType.String || (string)actionObj["good"] != expected.good)
                        throw new FormatException(path + ".action.good");
                    string retryKey = null;
                    if (expected.retry != null)
                    {
                        if (actionObj["retry"]?.Type != JTokenType.String || (string)actionObj["retry"] != expected.retry)
                            throw new FormatException(path + ".action.retry");
                        retryKey = expected.retry;
                        Check(retryKey);
                    }
                    Check(expected.hint);
                    parsedAction = new PracticeAction
                    {
                        Condition = expected.condition,
                        Hint = expected.hint,
                        Controls = controls,
                        Good = expected.good,
                        Retry = retryKey
                    };
                }
                else if (stepObj["action"] != null)
                {
                    throw new FormatException(path + ".action");
                }

                steps[i] = new PracticeStep
                {
                    Id = id,
                    Pages = pages,
                    Focus = focus,
                    Action = parsedAction
                };
            }

            foreach (var value in assistCaptions.Values) Check(value);
            foreach (var value in dialOverride.Values) Check(value);
            foreach (var key in ExpectedButtonKeys) Check(key);
            Check("paused_label");
            Check("high_label");
            Check("low_label");

            if (references.Count != lines.Count)
            {
                string unused = lines.Keys.First(k => !references.Contains(k));
                throw new FormatException("Unused line in Tutorial/lines.ja " + unused);
            }

            var config = new PracticeConfig(
                ticksPerCharacter: ticksPerCharacter,
                holdTicks: holdTicks,
                goodTicks: goodTicks,
                retryTicks: retryTicks,
                distanceThreshold: distanceThreshold,
                powerThreshold: powerThreshold,
                ringTicks: ringTicks,
                captionTicks: captionTicks,
                repeatTicks: repeatTicks,
                dialOverride: dialOverride,
                potStillCaption: assistCaptions["potStill"],
                wrongPortCaption: assistCaptions["wrongPort"],
                heldCaption: assistCaptions["held"],
                lowPowerCaption: assistCaptions["lowPower"],
                tooFarCaption: assistCaptions["tooFar"],
                highPowerCaption: assistCaptions["highPower"],
                bugCaption: assistCaptions["bug"],
                iceCaption: assistCaptions["ice"],
                oilCaption: assistCaptions["oil"]);

            return new PracticeLesson(steps, lines, config);

            void Check(string key)
            {
                references.Add(key);
                if (string.IsNullOrEmpty(key) || !lines.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value) ||
                    value.Length > 48 || value.IndexOfAny(Forbidden) >= 0)
                    throw new FormatException("Tutorial/lines.ja " + key);
            }
        }

        static bool ValidFocus(string key, int count, int stepNumber) => key switch
        {
            "none" => count == 1,
            "hazard" => stepNumber is >= 10 and <= 12,
            "pot" or "fire" or "power" or "recipe" or "pickup" or "delivery" or "thermometer" => true,
            _ => false
        };
    }
}
