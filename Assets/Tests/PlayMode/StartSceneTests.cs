using System.Collections;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Infrastructure;
using Hackathon26Win07.Settings;
using Hackathon26Win07.Start;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class StartSceneTests
    {
        sealed class Navigation : ISceneNavigator
        {
            public int Requests { get; private set; }

            public UniTask<SceneTransitionResult> GoToGameAsync(CancellationToken ct)
            {
                Requests++;
                return UniTask.FromResult(SceneTransitionResult.Success);
            }

            public UniTask<SceneTransitionResult> GoToStartAsync(CancellationToken ct) =>
                throw new System.InvalidOperationException();

            public UniTask<SceneTransitionResult> GoToResultAsync(CancellationToken ct) =>
                throw new System.InvalidOperationException();
        }

        static T Control<TView, T>(string name) where TView : Component where T : Component =>
            Object.FindFirstObjectByType<TView>().GetComponentsInChildren<T>().Single(item => item.name == name);

        internal static void Click<TView>(string name) where TView : Component
        {
            var button = Control<TView, Button>(name);
            Assert.That(button.IsInteractable(), Is.True, name);
            button.onClick.Invoke();
        }

        static IEnumerator LoadTitle(Navigation navigation)
        {
            using (LifetimeScope.Enqueue(builder => builder.RegisterInstance<ISceneNavigator>(navigation)))
                yield return SceneManager.LoadSceneAsync("Start");
            yield return null;
        }

        [UnityTest, Description("W32-02")]
        public IEnumerator ResetRefreshesTheTitleAndOnlyTheNewSceneCanStart()
        {
            var navigation = new Navigation();
            var root = Object.FindFirstObjectByType<RootLifetimeScope>().Container;
            var records = root.Resolve<IHighScoreResetter>();
            Assert.That(records.Reset(), Is.True);
            root.Resolve<IHighScoreWriter>().Submit(850);
            yield return LoadTitle(navigation);
            var first = Object.FindFirstObjectByType<StartLifetimeScope>();
            Assert.That(Control<StartView, Text>("Score").text, Is.EqualTo("850"));
            var oldPlay = Control<StartView, Button>("Play").onClick;
            Click<StartView>("Settings");
            Click<SettingsView>("Reset");
            Click<SettingsView>("Confirm");
            Click<SettingsView>("Close");
            Assert.That(Control<StartView, Text>("Score").text, Is.EqualTo("0"));
            Assert.That(root.Resolve<IHighScoreReader>().Get(), Is.Zero);

            yield return LoadTitle(navigation);
            Assert.That(first == null, Is.True);
            oldPlay.Invoke();
            Assert.That(navigation.Requests, Is.Zero);
            Click<StartView>("Play");
            Assert.That(navigation.Requests, Is.EqualTo(1));
        }

        [UnityTest, Description("W32-03")]
        public IEnumerator ChangingSeSavesOnceAndReopensWithoutStartingTheGame()
        {
            var navigation = new Navigation();
            yield return LoadTitle(navigation);
            var root = Object.FindFirstObjectByType<RootLifetimeScope>().Container;
            var store = (IsolateRootStorage.InMemoryStorage)root.Resolve<ISettingsStore>();
            var saves = store.SettingsSaves;
            var initial = root.Resolve<ISettingsReader>().SeVolume.CurrentValue;
            var changed = initial > 0.5f ? 0.25f : 0.75f;
            Click<StartView>("Settings");
            Control<SettingsView, Slider>("Se").value = changed;
            Click<SettingsView>("Close");
            Assert.That(store.SettingsSaves, Is.EqualTo(saves + 1));
            Assert.That(root.Resolve<ISettingsReader>().SeVolume.CurrentValue, Is.EqualTo(changed));
            Click<StartView>("Settings");
            Assert.That(Control<SettingsView, Slider>("Se").value, Is.EqualTo(changed));
            Assert.That(navigation.Requests, Is.Zero);
            Control<SettingsView, Slider>("Se").value = initial;
            Click<SettingsView>("Close");
        }
    }
}
