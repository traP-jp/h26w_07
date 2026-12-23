using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Infrastructure;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    // 終了時は Root の音源が先に消えることがある（Scope の破棄順）。消えた音源に再生・停止を送っても、例外もログも出さない（事後審査 M14 B1）。
    public sealed class AudioOutputDestroyedTests
    {
        [UnityTest]
        public IEnumerator W101_M14_音源が壊れた後の再生と停止は例外もログも出さない()
        {
            // テストランナーが持つ Root の音源は、後の試験が3つあることを前提にしているので壊さない。別の Root を作り、その音源だけを壊す。
            var owner = Object.FindFirstObjectByType<RootLifetimeScope>();
            var before = new HashSet<AudioSource>(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None));
            using (var root = owner.CreateChild<RootLifetimeScope>(builder =>
                builder.RegisterInstance(new IsolateRootStorage.InMemoryStorage()).As<ISettingsStore, IHighScoreStore>()))
            {
                var player = root.Container.Resolve<IAudioPlayer>();
                // どの LifetimeScope の下に作られても取り違えないように、Resolve の前後で増えた音源を壊す相手にする
                var created = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
                    .Where(s => !before.Contains(s)).ToArray();
                Assert.That(created, Has.Length.EqualTo(3), "前提: 別の Root が BGM・SE・ループの SE の音源を作る");
                Assert.That(created.Select(s => s.gameObject).Distinct().Count(), Is.EqualTo(1), "前提: 3つは同じ GameObject にある");

                // StopLoopSe は、鳴らしているループの SE があるときだけ出力に届くので、先に鳴らしておく
                player.PlayBgm(AudioIds.KitchenBgm);
                player.StartLoopSe("placeholder_se");

                Object.DestroyImmediate(created[0].gameObject);
                Assert.That(created.All(s => s == null), Is.True, "前提: 音源が壊れた");

                Assert.DoesNotThrow(() => player.StopBgm(), "StopBgm");
                Assert.DoesNotThrow(() => player.StopLoopSe("placeholder_se"), "StopLoopSe");
                Assert.DoesNotThrow(() => player.PlaySe("placeholder_se"), "PlaySe");
                Assert.DoesNotThrow(() => player.PlayBgm(AudioIds.KitchenBgm), "PlayBgm");
                Assert.DoesNotThrow(() => player.StartLoopSe("placeholder_se"), "StartLoopSe");
            }

            // Scope の破棄（UnityAudioOutput.Dispose）も壊れた音源に触る。エラーのログが出ていないことを確かめる
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
