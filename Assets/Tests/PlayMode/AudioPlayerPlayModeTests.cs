using System.Collections;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class AudioPlayerPlayModeTests
    {
        // 次の試験が Game を追加読み込みしても、Start の照明と入力系が残らないようにする。
        [UnityTearDown]
        public IEnumerator CloseScenes() => GameSceneSteps.CloseScenes();

        [UnityTest]
        public IEnumerator W29_02_RootKeepsPlaybackAcrossScenesAndAppliesBothVolumesIndependently()
        {
            yield return SceneManager.LoadSceneAsync("Start");
            var root = Object.FindFirstObjectByType<RootLifetimeScope>();
            var start = Object.FindFirstObjectByType<StartLifetimeScope>();
            var player = start.Container.Resolve<IAudioPlayer>();
            Assert.That(root.Container.Resolve<IAudioPlayer>(), Is.SameAs(player));
            var reader = root.Container.Resolve<ISettingsReader>();
            var writer = root.Container.Resolve<ISettingsWriter>();
            float previousBgm = reader.BgmVolume.CurrentValue;
            float previousSe = reader.SeVolume.CurrentValue;
            try
            {
                var sources = root.GetComponentsInChildren<AudioSource>();
                Assert.That(sources, Has.Length.EqualTo(3));
                player.PlayBgm("placeholder_bgm");
                var bgm = sources.Single(source => source.loop && source.clip != null && source.clip.name == "placeholder_bgm");
                var loopSe = sources.Single(source => source.loop && source != bgm);
                var se = sources.Single(source => !source.loop);
                Assert.That(bgm.volume, Is.EqualTo(previousBgm));
                Assert.That(se.volume, Is.EqualTo(previousSe));
                Assert.That(loopSe.volume, Is.EqualTo(previousSe));
                Assert.That(loopSe.playOnAwake, Is.False);
                Assert.That(loopSe.isPlaying, Is.False);
                player.StartLoopSe("placeholder_se");
                Assert.That(loopSe.isPlaying, Is.True);
                player.PlaySe("placeholder_se");
                Assert.That(bgm.isPlaying, Is.True);
                Assert.That(se.isPlaying, Is.True);
                Assert.That(bgm.clip.name, Is.EqualTo("placeholder_bgm"));

                writer.SetSeVolume(0.25f);
                foreach (float volume in new[] { 0f, 1f })
                {
                    writer.SetBgmVolume(volume);
                    Assert.That(bgm.volume, Is.EqualTo(volume));
                    Assert.That(se.volume, Is.EqualTo(0.25f));
                    Assert.That(loopSe.volume, Is.EqualTo(0.25f));
                }
                writer.SetBgmVolume(0.75f);
                foreach (float volume in new[] { 0f, 1f })
                {
                    writer.SetSeVolume(volume);
                    Assert.That(se.volume, Is.EqualTo(volume));
                    Assert.That(loopSe.volume, Is.EqualTo(volume));
                    Assert.That(bgm.volume, Is.EqualTo(0.75f));
                }

                player.StopLoopSe("placeholder_se");
                foreach (string scene in new[] { "Result", "Start" })
                {
                    yield return SceneManager.LoadSceneAsync(scene);
                    var child = scene == "Result"
                        ? Object.FindFirstObjectByType<ResultLifetimeScope>().Container
                        : Object.FindFirstObjectByType<StartLifetimeScope>().Container;
                    Assert.That(child.Resolve<IAudioPlayer>(), Is.SameAs(player));
                    Assert.That(Object.FindObjectsByType<RootLifetimeScope>(FindObjectsSortMode.None),
                        Is.EqualTo(new[] { root }));
                    Assert.That(root.GetComponentsInChildren<AudioSource>(), Is.EquivalentTo(sources));
                    Assert.That(bgm.isPlaying, Is.True);
                    Assert.That(loopSe.isPlaying, Is.False);
                }

                player.StopBgm();
                Assert.That(bgm.isPlaying, Is.False);
                player.PlaySe("placeholder_se");
                Assert.That(se.isPlaying, Is.True);
            }
            finally
            {
                player.StopLoopSe("placeholder_se");
                player.StopBgm();
                writer.SetBgmVolume(previousBgm);
                writer.SetSeVolume(previousSe);
            }
        }

        [UnityTest]
        public IEnumerator CookingLoopStopsIndependentlyAndReusesItsSourceOnReentry()
        {
            yield return SceneManager.LoadSceneAsync("Start");
            var root = Object.FindFirstObjectByType<RootLifetimeScope>();
            var player = root.Container.Resolve<IAudioPlayer>();
            try
            {
                player.PlayBgm("placeholder_bgm");
                player.StartLoopSe(AudioIds.Cooking);
                var sources = root.GetComponentsInChildren<AudioSource>();
                var loopSe = sources.Single(source => source.loop && source.clip != null && source.clip.name == "cooking");
                var bgm = sources.Single(source => source.loop && source != loopSe);
                var se = sources.Single(source => !source.loop);
                player.StartLoopSe(AudioIds.Cooking);
                player.StopLoopSe("placeholder_bgm");
                Assert.That(loopSe.isPlaying, Is.True);
                player.PlaySe("placeholder_se");
                player.StopLoopSe(AudioIds.Cooking);
                player.StopLoopSe(AudioIds.Cooking);
                Assert.That(loopSe.isPlaying, Is.False);
                Assert.That(loopSe.timeSamples, Is.Zero);
                Assert.That(bgm.isPlaying, Is.True);
                Assert.That(se.isPlaying, Is.True);

                player.StartLoopSe(AudioIds.Cooking);
                player.StopBgm();
                Assert.That(loopSe.isPlaying, Is.True);
                player.StopLoopSe(AudioIds.Cooking);
                yield return SceneManager.LoadSceneAsync("Result");
                yield return SceneManager.LoadSceneAsync("Start");
                Assert.That(loopSe.isPlaying, Is.False);
                var start = Object.FindFirstObjectByType<StartLifetimeScope>();
                start.Container.Resolve<IAudioPlayer>().StartLoopSe(AudioIds.Cooking);
                Assert.That(loopSe.isPlaying, Is.True);
                Assert.That(root.GetComponentsInChildren<AudioSource>(), Is.EquivalentTo(sources));
            }
            finally
            {
                player.StopLoopSe(AudioIds.Cooking);
                player.StopBgm();
            }
        }
    }
}
