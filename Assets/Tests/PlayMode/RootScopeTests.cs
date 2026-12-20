using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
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

        internal sealed class InMemoryStorage : ISettingsStore, IHighScoreStore
        {
            StoredSettings settings = new StoredSettings();
            int score;

            StoredSettings ISettingsStore.Load() => settings;
            int IHighScoreStore.Load() => score;
            public int SettingsSaves { get; private set; }

            public bool TrySave(StoredSettings value)
            {
                settings = value;
                SettingsSaves++;
                return true;
            }
            public int ScoreSaves { get; private set; }
            public bool TrySave(int value) { score = value; ScoreSaves++; return true; }
        }
    }

    public sealed class RootScopeTests
    {
        [UnityTest]
        public IEnumerator W31_04_TitleAssetsSurviveChildScopesAndAreReleasedWithTheRoot()
        {
            // 破棄まで検査するため、テストランナーが所有する Root と寿命を分ける。
            // 共通サービスが作る仮画像の寿命を見るので、画像が未割当のままのスロットを使う（タイトルのロゴは W49 で割当済み）。
            var owner = Object.FindFirstObjectByType<RootLifetimeScope>();
            var ownerImages = owner.Container.Resolve<ISpriteResolver>();
            var ownerLogo = ownerImages.GetSprite(CommonSlotIds.Tape);
            ISpriteResolver images;
            Sprite logo;
            Texture2D texture;
            using (var root = owner.CreateChild<RootLifetimeScope>(builder =>
                builder.RegisterInstance(new IsolateRootStorage.InMemoryStorage()).As<ISettingsStore, IHighScoreStore>()))
            {
                var catalog = root.Container.Resolve<PresentationCatalog>();
                // 前提: Tape は画像が未割当。割り当て済みの画像は Resources の持ち物で Root が破棄しないので、寿命を見られない。
                Assert.That(string.IsNullOrEmpty(catalog.Slots[CommonSlotIds.Tape].Image), Is.True,
                    "W31-04 は未割当のスロットで生成物の寿命を見る。ui.tape に絵を割り当てたら、別の未割当の共通スロットに替える");
                IUiTextReader texts;
                using (LifetimeScope.EnqueueParent(root))
                {
                    yield return SceneManager.LoadSceneAsync("Start");
                    var start = Object.FindFirstObjectByType<StartLifetimeScope>();
                    images = start.Container.Resolve<ISpriteResolver>();
                    Assert.That(images, Is.Not.SameAs(ownerImages));
                    texts = start.Container.Resolve<IUiTextReader>();
                    logo = images.GetSprite(CommonSlotIds.Tape);
                    texture = logo.texture;
                    Assert.That(logo.rect.width, Is.EqualTo(catalog.Slots[CommonSlotIds.Tape].DummyWidthPx));
                    foreach (var key in CommonUiTextKeys.Required)
                        Assert.That(texts.GetText(key), Is.EqualTo(catalog.UiTexts[key]), key);
                }
                using (LifetimeScope.EnqueueParent(root))
                    yield return SceneManager.LoadSceneAsync("Game");
                yield return GameSceneSteps.WaitForGame();
                var game = Object.FindFirstObjectByType<GameLifetimeScope>();
                Assert.That(game.Container.Resolve<ISpriteResolver>(), Is.SameAs(images));
                Assert.That(game.Container.Resolve<IUiTextReader>(), Is.SameAs(texts));
                Assert.That(game.Container.Resolve<PresentationCatalog>(), Is.SameAs(catalog));
                foreach (var key in GameUiTextKeys.Required)
                    Assert.That(texts.GetText(key), Is.EqualTo(catalog.UiTexts[key]), key);
                yield return SceneManager.LoadSceneAsync("Result");
                using (LifetimeScope.EnqueueParent(root))
                {
                    yield return SceneManager.LoadSceneAsync("Start");
                    var again = Object.FindFirstObjectByType<StartLifetimeScope>();
                    var resolver = again.Container.Resolve<ISpriteResolver>();
                    Assert.That(resolver, Is.SameAs(images));
                    Assert.That(again.Container.Resolve<IUiTextReader>(), Is.SameAs(texts));
                    Assert.That(resolver.GetSprite(CommonSlotIds.Tape), Is.SameAs(logo));
                }
                yield return SceneManager.LoadSceneAsync("Result");
                Assert.That(logo != null && texture != null, Is.True);
            }
            yield return null;
            Assert.That(logo == null, Is.True);
            Assert.That(texture == null, Is.True);
            Assert.Throws<System.ObjectDisposedException>(() => images.GetSprite(CommonSlotIds.Tape));
            Assert.That(owner.Container.Resolve<ISpriteResolver>(), Is.SameAs(ownerImages));
            Assert.That(ownerImages.GetSprite(CommonSlotIds.Tape), Is.SameAs(ownerLogo));
            Assert.That(ownerLogo != null, Is.True);
        }

        [UnityTest]
        public IEnumerator W31_03_SettingsStayAvailableAndNotifyOnceAfterEachSceneChange()
        {
            yield return SceneManager.LoadSceneAsync("Start");
            var root = Object.FindFirstObjectByType<RootLifetimeScope>();
            var first = Object.FindFirstObjectByType<StartLifetimeScope>();
            var audio = first.Container.Resolve<IAudioPlayer>();
            var sources = root.GetComponentsInChildren<AudioSource>();
            Assert.That(sources, Has.Length.EqualTo(3));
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
