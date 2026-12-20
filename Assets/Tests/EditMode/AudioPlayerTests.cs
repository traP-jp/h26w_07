using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Infrastructure;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class AudioPlayerTests
    {
        [TestCase(AudioIds.UiConfirm, "ui_confirm")]
        [TestCase(AudioIds.OrderArrived, "order_arrived")]
        [TestCase(AudioIds.DishPickedUp, "dish_picked_up")]
        [TestCase(AudioIds.StepAdvanced, "step_advanced")]
        [TestCase(AudioIds.DishCompleted, "dish_completed")]
        [TestCase(AudioIds.DeliverySucceeded, "delivery_succeeded")]
        [TestCase(AudioIds.DishFailed, "dish_failed")]
        [TestCase(AudioIds.BurnWarning, "burn_warning")]
        [TestCase(AudioIds.FallingWarned, "falling_warned")]
        [TestCase(AudioIds.IceHit, "ice_hit")]
        [TestCase(AudioIds.OilHitFire, "oil_hit_fire")]
        [TestCase(AudioIds.BugBurned, "bug_burned")]
        [TestCase(AudioIds.BugMixedIn, "bug_mixed_in")]
        [TestCase(AudioIds.BusinessEnded, "business_ended")]
        public void W46_PlaysTheAssignedKitchenCue(string id, string clipName)
        {
            var clip = Resources.Load<AudioClip>("Audio/" + id);
            Assert.That(clip, Is.Not.Null);
            Assert.That(clip.channels, Is.EqualTo(2));
            Assert.That(clip.length, Is.Positive);
            var output = new RecordingOutput();
            new AudioPlayer(output).PlaySe(id);
            Assert.That(output.History, Is.EqualTo(new[] { "SE " + clipName }));
        }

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

        [Test]
        public void LoopRequestsAreIdempotentAndCanRestartAfterStopping()
        {
            var clip = Resources.Load<AudioClip>("Audio/" + AudioIds.Cooking);
            Assert.That(clip, Is.Not.Null);
            Assert.That(clip.channels, Is.EqualTo(2));
            Assert.That(clip.length, Is.Positive);
            var output = new RecordingOutput();
            var player = new AudioPlayer(output);
            player.StopLoopSe(AudioIds.Cooking);
            player.StartLoopSe(AudioIds.Cooking);
            player.StartLoopSe(AudioIds.Cooking);
            player.PlaySe("placeholder_se");
            player.StopLoopSe(AudioIds.Cooking);
            player.StopLoopSe(AudioIds.Cooking);
            player.StartLoopSe(AudioIds.Cooking);
            Assert.That(output.History, Is.EqualTo(new[]
            {
                "Loop cooking", "SE placeholder_se", "StopLoop", "Loop cooking"
            }));
        }

        [Test]
        public void FailedLookupAndStaleStopLeaveTheActiveLoopAlone()
        {
            var output = new RecordingOutput();
            var player = new AudioPlayer(output);
            player.StartLoopSe("placeholder_se");
            LogAssert.Expect(LogType.Warning, "音声素材が見つかりません（ID missing_clip）。");
            player.StartLoopSe("missing_clip");
            player.StartLoopSe("placeholder_se");
            player.StartLoopSe("placeholder_bgm");
            player.StopLoopSe("placeholder_se");
            Assert.That(output.History, Has.Count.EqualTo(2));
            player.StopLoopSe("placeholder_bgm");
            Assert.That(output.History, Is.EqualTo(new[]
            {
                "Loop placeholder_se", "Loop placeholder_bgm", "StopLoop"
            }));
        }

        sealed class RecordingOutput : IAudioOutput
        {
            public readonly List<string> History = new List<string>();
            public void PlayBgm(AudioClip clip) => History.Add("BGM " + clip.name);
            public void StopBgm() => History.Add("Stop");
            public void PlaySe(AudioClip clip) => History.Add("SE " + clip.name);
            public void StartLoopSe(AudioClip clip) => History.Add("Loop " + clip.name);
            public void StopLoopSe() => History.Add("StopLoop");
        }
    }
}
