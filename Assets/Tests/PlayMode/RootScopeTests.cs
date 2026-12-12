using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Infrastructure;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    // B10の往復でも設定保存と最高得点更新が走る。アプリ用のPlayerPrefsは読み書きしない。
    [SetUpFixture]
    public sealed class IsolateRootStorage
    {
        [OneTimeSetUp]
        public void RebuildTestRootWithIsolatedStores()
        {
            // VContainerSettingsはテスト開始前にRootだけを生成済み。Sceneを開く前に保存先を差し替える。
            var scopes = Object.FindObjectsByType<LifetimeScope>(FindObjectsSortMode.None);
            Assert.That(scopes, Has.Length.EqualTo(1));
            var root = scopes[0];
            Assert.That(root, Is.TypeOf<RootLifetimeScope>());
            Assert.That(root.GetComponentsInChildren<AudioSource>(), Is.Empty);
            root.DisposeCore();
            var storage = new InMemoryStorage();
            using (LifetimeScope.Enqueue(builder =>
            {
                Assert.That(builder.Exists(typeof(ISettingsStore), true), Is.True);
                Assert.That(builder.Exists(typeof(IHighScoreStore), true), Is.True);
                builder.RegisterInstance(storage).As<ISettingsStore, IHighScoreStore>();
            }))
                root.Build();
            Assert.That(root.Container.Resolve<ISettingsStore>(), Is.SameAs(storage));
            Assert.That(root.Container.Resolve<IHighScoreStore>(), Is.SameAs(storage));
        }

        sealed class InMemoryStorage : ISettingsStore, IHighScoreStore
        {
            StoredSettings settings = new StoredSettings();
            int score;

            StoredSettings ISettingsStore.Load() => settings;
            int IHighScoreStore.Load() => score;
            public bool TrySave(StoredSettings value) { settings = value; return true; }
            public bool TrySave(int value) { score = value; return true; }
        }
    }

    public sealed class RootScopeTests
    {
        [UnityTest]
        public IEnumerator W31_03_SettingsStayAvailableAndNotifyOnceAfterEachSceneChange()
        {
            yield return SceneManager.LoadSceneAsync("Start");
            var root = Object.FindFirstObjectByType<RootLifetimeScope>();
            var first = Object.FindFirstObjectByType<StartLifetimeScope>();
            var audio = first.Container.Resolve<IAudioPlayer>();
            var sources = root.GetComponentsInChildren<AudioSource>();
            Assert.That(sources, Has.Length.EqualTo(2));
            var settings = first.Container.Resolve<ISettingsReader>();
            var writer = root.Container.Resolve<ISettingsWriter>();
            float previous = settings.BgmVolume.CurrentValue;
            var changes = new List<float>();
            using var subscription = settings.BgmVolume.Subscribe(changes.Add);
            try
            {
                yield return SceneManager.LoadSceneAsync("Result");
                Assert.That(first == null, Is.True);
                var result = Object.FindFirstObjectByType<ResultLifetimeScope>();
                Assert.That(result.Container.Resolve<ISettingsWriter>(), Is.SameAs(writer));
                float changed = previous == 0f ? 1f : 0f;
                result.Container.Resolve<ISettingsWriter>().SetBgmVolume(changed);
                Assert.That(changes, Is.EqualTo(new[] { previous, changed }));

                yield return SceneManager.LoadSceneAsync("Start");
                Assert.That(result == null, Is.True);
                Assert.That(Object.FindObjectsByType<RootLifetimeScope>(FindObjectsSortMode.None),
                    Is.EqualTo(new[] { root }));
                var current = Object.FindFirstObjectByType<StartLifetimeScope>().Container;
                Assert.That(current.Resolve<IAudioPlayer>(), Is.SameAs(audio));
                Assert.That(root.GetComponentsInChildren<AudioSource>(), Is.EquivalentTo(sources));
                Assert.That(Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                    .Count(camera => camera.name == "LetterboxBackground"), Is.EqualTo(1));
                Assert.That(current.Resolve<ISettingsReader>(), Is.SameAs(settings));
                current.Resolve<ISettingsWriter>().SetBgmVolume(previous);
                Assert.That(changes, Is.EqualTo(new[] { previous, changed, previous }));
            }
            finally
            {
                writer.SetBgmVolume(previous);
            }
        }
    }
}
