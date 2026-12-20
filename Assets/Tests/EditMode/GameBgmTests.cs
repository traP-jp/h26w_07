using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class GameBgmTests
    {
        [Test, Category("W91"), Description("W91-01")]
        public void W91_01_KitchenBgmLoadsFromItsSharedId()
        {
            var clip = Resources.Load<AudioClip>("Audio/" + AudioIds.KitchenBgm);
            Assert.That(clip != null, Is.True);
            // 渡された曲の長さと形式。別の曲や途中で切れたファイルを見つける
            Assert.That(clip.length, Is.EqualTo(63.36f).Within(0.1f));
            Assert.That(clip.channels, Is.EqualTo(2));
            Assert.That(clip.frequency, Is.EqualTo(44100));
        }

        [Test, Category("W91"), Description("W91-02")]
        public void W91_02_KitchenBgmIsImportedForStreaming()
        {
            var importer = AssetImporter.GetAtPath("Assets/Audio/Resources/Audio/bgm/kitchen.wav") as AudioImporter;
            Assert.That(importer != null, Is.True);
            var settings = importer.defaultSampleSettings;
            Assert.That(settings.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
            Assert.That(settings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis));
            Assert.That(settings.quality, Is.EqualTo(0.8f).Within(0.001f));
            Assert.That(settings.preloadAudioData, Is.False);
            Assert.That(importer.loadInBackground, Is.False);
            Assert.That(importer.forceToMono, Is.False);
            Assert.That(importer.ContainsSampleSettingsOverride("Standalone"), Is.False);
        }

        [Test, Category("W91"), Description("W91-03")]
        public void W91_03_PresenterPlaysOnceAndStopsOnce()
        {
            var audio = new RecordingPlayer();
            var presenter = new GameBgmPresenter(audio);
            Assert.That(audio.Calls, Is.Empty);
            presenter.Initialize();
            Assert.That(audio.Calls, Is.EqualTo(new[] { "PlayBgm bgm/kitchen" }));
            presenter.Dispose();
            presenter.Dispose();
            Assert.That(audio.Calls, Is.EqualTo(new[] { "PlayBgm bgm/kitchen", "StopBgm" }));

            var untouched = new RecordingPlayer();
            new GameBgmPresenter(untouched).Dispose();
            Assert.That(untouched.Calls, Is.Empty, "鳴らしていない BGM は止めない");
        }

        // 効果音の要求も同じ列に入れ、BGM 以外を呼ばないことも確かめる
        sealed class RecordingPlayer : IAudioPlayer
        {
            public readonly List<string> Calls = new List<string>();
            public void PlayBgm(string id) => Calls.Add("PlayBgm " + id);
            public void StopBgm() => Calls.Add("StopBgm");
            public void PlaySe(string id) => Calls.Add("PlaySe " + id);
            public void StartLoopSe(string id) => Calls.Add("StartLoopSe " + id);
            public void StopLoopSe(string id) => Calls.Add("StopLoopSe " + id);
        }
    }
}
