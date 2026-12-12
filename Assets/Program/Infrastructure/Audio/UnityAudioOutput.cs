using System;
using Hackathon26Win07.Contracts.Common;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Hackathon26Win07.Infrastructure
{
    sealed class UnityAudioOutput : IAudioOutput, IDisposable
    {
        readonly AudioSource bgm;
        readonly AudioSource se;
        readonly CompositeDisposable subscriptions = new CompositeDisposable();

        public UnityAudioOutput(LifetimeScope root, ISettingsReader settings)
        {
            // Rootの子として生成し、シーンをまたいで同じ2系統を使う。
            var audio = new GameObject("Audio");
            audio.transform.SetParent(root.transform, false);
            bgm = audio.AddComponent<AudioSource>();
            bgm.playOnAwake = false;
            bgm.loop = true;
            se = audio.AddComponent<AudioSource>();
            se.playOnAwake = false;
            settings.BgmVolume.Subscribe(value => bgm.volume = value).AddTo(subscriptions);
            settings.SeVolume.Subscribe(value => se.volume = value).AddTo(subscriptions);
        }

        public void PlayBgm(AudioClip clip)
        {
            if (bgm.clip == clip && bgm.isPlaying) return;
            bgm.clip = clip;
            bgm.Play();
        }

        public void StopBgm() => bgm.Stop();

        public void PlaySe(AudioClip clip) => se.PlayOneShot(clip);

        public void Dispose()
        {
            subscriptions.Dispose();
            if (bgm != null) bgm.Stop();
            if (se != null) se.Stop();
        }
    }
}
