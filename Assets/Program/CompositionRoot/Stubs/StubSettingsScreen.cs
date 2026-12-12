using System;
using Hackathon26Win07.Contracts.Common;
using R3;
using UnityEngine.UIElements;

namespace Hackathon26Win07.CompositionRoot
{
    sealed class StubSettingsScreen : ISettingsScreen, IDisposable
    {
        readonly StubPanel panel;
        readonly ISettingsReader settings;
        readonly ISettingsWriter writer;
        readonly IHighScoreResetter scores;
        readonly ReactiveProperty<bool> open = new ReactiveProperty<bool>(false);

        public ReadOnlyReactiveProperty<bool> IsOpen => open;

        public StubSettingsScreen(StubPanel panel, ISettingsReader settings, ISettingsWriter writer, IHighScoreResetter scores)
        {
            this.panel = panel;
            this.settings = settings;
            this.writer = writer;
            this.scores = scores;
        }

        public void Open()
        {
            if (open.Value) return;
            panel.Options.Add(StubPanel.Title("Settings"));
            AddSlider("Music", settings.BgmVolume.CurrentValue, 1, writer.SetBgmVolume);
            AddSlider("Sound effects", settings.SeVolume.CurrentValue, 1, writer.SetSeVolume);
            AddSlider("Wheel sensitivity", settings.WheelSensitivity.CurrentValue, 2, writer.SetWheelSensitivity);

            var reset = new Button { text = "Reset best score" };
            bool confirm = false;
            reset.clicked += () =>
            {
                if (confirm)
                {
                    reset.text = scores.Reset() ? "Score reset" : "Reset failed";
                    reset.SetEnabled(false);
                    return;
                }
                confirm = true;
                reset.text = "Click again to confirm";
            };
            panel.Options.Add(reset);
            panel.Options.Add(StubPanel.ActionButton("close-settings", "Done", Close));
            panel.Main.style.display = DisplayStyle.None;
            panel.Options.style.display = DisplayStyle.Flex;
            open.Value = true;
        }

        void AddSlider(string label, float current, float max, Action<float> set)
        {
            var slider = new Slider(label, 0f, max) { value = current };
            slider.RegisterValueChangedCallback(change => set(change.newValue));
            panel.Options.Add(slider);
        }

        void Close()
        {
            writer.Save();
            panel.Options.Clear();
            panel.Options.style.display = DisplayStyle.None;
            panel.Main.style.display = DisplayStyle.Flex;
            open.Value = false;
        }

        public void Dispose() => open.Dispose();
    }
}
