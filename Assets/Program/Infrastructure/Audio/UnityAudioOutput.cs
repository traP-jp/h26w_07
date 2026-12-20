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
        readonly AudioSource loopSe;
        readonly CompositeDisposable subscriptions = new CompositeDisposable();

        public UnityAudioOutput(LifetimeScope root, ISettingsReader settings)
        {
            // Rootの子として生成し、シーンをまたいで同じ3系統を使う。
            var audio = new GameObject("Audio");
            audio.transform.SetParent(root.transform, false);
            bgm = audio.AddComponent<AudioSource>();
            bgm.playOnAwake = false;
            bgm.loop = true;
            se = audio.AddComponent<AudioSource>();
            se.playOnAwake = false;
            loopSe = audio.AddComponent<AudioSource>();
            loopSe.playOnAwake = false;
            loopSe.loop = true;
            settings.BgmVolume.Subscribe(value => bgm.volume = value).AddTo(subscriptions);
            settings.SeVolume.Subscribe(value =>
            {
                se.volume = value;
                loopSe.volume = value;
            }).AddTo(subscriptions);
        }

        // 終了時は Root の音源が先に消えることがある（Scope の破棄順）。消えた音源には触らない。
        public void PlayBgm(AudioClip clip)
        {
            if (bgm == null) return;
            if (bgm.clip == clip && bgm.isPlaying) return;
            bgm.clip = clip;
            bgm.Play();
        }

        public void StopBgm() { if (bgm != null) bgm.Stop(); }

        public void PlaySe(AudioClip clip) { if (se != null) se.PlayOneShot(clip); }

        public void StartLoopSe(AudioClip clip)
        {
            if (loopSe == null) return;
            loopSe.Stop();
            loopSe.clip = clip;
            loopSe.Play();
        }

        public void StopLoopSe() { if (loopSe != null) loopSe.Stop(); }

        public void Dispose()
        {
            subscriptions.Dispose();
            if (bgm != null) bgm.Stop();
            if (se != null) se.Stop();
            if (loopSe != null) loopSe.Stop();
        }
    }
}
