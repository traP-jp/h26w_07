using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hackathon26Win07.Infrastructure.Content
{
    // タイトルで検証した1回分だけを Game に渡す。通常開始時はファイルを読まない。
    public sealed class PracticeRepository : IPracticeEntry
    {
        PracticeLesson prepared;
        public PracticeRequest Request { get; }

        public PracticeRepository()
        {
            Request = new PracticeRequest(() =>
            {
                prepared = null;
                prepared = Load();
            });
        }

        public PracticeLesson Consume()
        {
            if (!Request.Pending) return null;
            Request.Pending = false;
            var lesson = prepared;
            prepared = null;
            return lesson ?? throw new InvalidOperationException("Missing validated practice data");
        }

        static string Read(string file)
        {
            var asset = Resources.Load<TextAsset>("Tutorial/" + file);
            if (asset == null) throw new FormatException("Tutorial/" + file);
            return asset.text;
        }

        static JObject Decode(string text) => JObject.Parse(text, new JsonLoadSettings
        {
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
        });

        public static PracticeLesson Load() => Parse(Read("scenario"));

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

        public static PracticeLesson Parse(string json)
        {
            var data = Decode(json);
            if ((int?)data["version"] != 1 || !(data["steps"] is JArray raw) || raw.Count != Expected.Length ||
                (string)data["dish"] != "hamburg_steak" || (string)data["pickupRow"] != "middle" ||
                (string)data["deliveryRow"] != "front")
                throw new FormatException("Tutorial/scenario");
            var steps = raw.ToObject<PracticeStep[]>();
            var lines = Decode(Read("lines.ja")).ToObject<Dictionary<string, string>>();
            var references = new HashSet<string>();
            for (int i = 0; i < steps.Length; i++)
            {
                var step = steps[i];
                var expected = Expected[i];
                string id = $"S{i+1:00}";
                string path = "Tutorial/scenario " + id;
                if (step?.Id != id || step.Focus == null || step.Focus.Length == 0 || step.Focus.Length > 3)
                    throw new FormatException(path + ".id/focus");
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
                if (!lines.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value) ||
                    value.Length > 48 || value.IndexOfAny(new [] { '<', '>', '\r', '\n' }) >= 0)
                    throw new FormatException("Tutorial/lines.ja " + key);
            }
        }
    }
}
