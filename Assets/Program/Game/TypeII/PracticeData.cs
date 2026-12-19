using System;
using System.Collections.Generic;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Contracts.Game;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeII
{
    public sealed class PracticeData : IGameResultSink
    {
        public void Submit(GameOutcome outcome) => throw new InvalidOperationException("Practice cannot score.");

        static JObject Read(string file)
        {
            var asset = Resources.Load<TextAsset>("Tutorial/" + file);
            if (asset == null) throw new FormatException(file);
            return JObject.Parse(asset.text, new JsonLoadSettings
            {
                DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
            });
        }

        public static PracticeLesson Load()
        {
            var data = Read("scenario");
            var steps = data["steps"].ToObject<PracticeStep[]>();
            var lines = Read("lines.ja").ToObject<Dictionary<string,string>>();
            var conditions = new string[] { null, "potMoved", "fireMoved", "powerChanged", null, "pickedUp",
                null, "stepAdvanced", "secondStepHalf", "burned", "avoided", "oilAvoided",
                "completed", "delivered", null };
            if ((int)data["version"] != 1 || steps.Length != 15 || (string)data["dish"] != "hamburg_steak" ||
                (string)data["pickupRow"] != "middle" || (string)data["deliveryRow"] != "front")
                throw new FormatException("Tutorial/scenario");
            var references = new HashSet<string>();
            for (int i = 0; i < steps.Length; i++)
            {
                var step = steps[i];
                if (step.Id != $"S{i+1:00}" || step.Action?.Condition != conditions[i] ||
                    step.Pages.Length == 0 || step.Focus.Length == 0 || step.Focus.Length > 3)
                    throw new FormatException("Tutorial/scenario " + step.Id);
                foreach (var key in step.Pages) Check(key);
                if (step.Action == null) continue;
                if (step.Action.Controls == null || step.Action.Controls.Length == 0)
                    throw new FormatException(step.Id + ".controls");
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
