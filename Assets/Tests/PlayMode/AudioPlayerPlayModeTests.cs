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
                Assert.That(sources, Has.Length.EqualTo(2));
                var bgm = sources.Single(source => source.loop);
                var se = sources.Single(source => !source.loop);
                Assert.That(bgm.volume, Is.EqualTo(previousBgm));
                Assert.That(se.volume, Is.EqualTo(previousSe));
                player.PlayBgm("placeholder_bgm");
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
                }
                writer.SetBgmVolume(0.75f);
                foreach (float volume in new[] { 0f, 1f })
                {
                    writer.SetSeVolume(volume);
                    Assert.That(se.volume, Is.EqualTo(volume));
                    Assert.That(bgm.volume, Is.EqualTo(0.75f));
                }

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
                }

                player.StopBgm();
                Assert.That(bgm.isPlaying, Is.False);
                player.PlaySe("placeholder_se");
                Assert.That(se.isPlaying, Is.True);
            }
            finally
            {
                player.StopBgm();
                writer.SetBgmVolume(previousBgm);
                writer.SetSeVolume(previousSe);
            }
        }
    }
}
