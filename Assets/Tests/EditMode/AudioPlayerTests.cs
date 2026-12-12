using System.Collections.Generic;
using Hackathon26Win07.Infrastructure;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class AudioPlayerTests
    {
        [Test]
        public void W29_01_ResolvesIdsAndStopsOnlyTheBgmChannel()
        {
            var output = new RecordingOutput();
            var player = new AudioPlayer(output);
            player.PlayBgm("placeholder_bgm");
            player.PlaySe("placeholder_se");
            player.StopBgm();
            player.PlaySe("placeholder_se");
            Assert.That(output.History, Is.EqualTo(new[]
            {
                "BGM placeholder_bgm", "SE placeholder_se", "Stop", "SE placeholder_se"
            }));
        }

        [Test]
        public void W29_01_MissingClipLeavesExistingPlaybackAlone()
        {
            var output = new RecordingOutput();
            var player = new AudioPlayer(output);
            player.PlayBgm("placeholder_bgm");
            LogAssert.Expect(LogType.Warning, "音声素材が見つかりません（ID missing_clip）。");
            player.PlayBgm("missing_clip");
            Assert.That(output.History, Is.EqualTo(new[] { "BGM placeholder_bgm" }));
        }

        sealed class RecordingOutput : IAudioOutput
        {
            public readonly List<string> History = new List<string>();
            public void PlayBgm(AudioClip clip) => History.Add("BGM " + clip.name);
            public void StopBgm() => History.Add("Stop");
            public void PlaySe(AudioClip clip) => History.Add("SE " + clip.name);
        }
    }
}
