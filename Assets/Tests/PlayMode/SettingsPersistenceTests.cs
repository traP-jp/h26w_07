using System;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Infrastructure;
using NUnit.Framework;
using UnityEngine;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class SettingsPersistenceTests
    {
        [Test(Description = "W26-03 Root の設定を共有し、再生成後に PlayerPrefs から3値を復元する")]
        public void RestoresSavedSettingsUnderAnIsolatedKey()
        {
            string key = "W26.Tests." + Guid.NewGuid().ToString("N");
            try
            {
                using (var root = BuildRoot(key))
                {
                    var reader = root.Resolve<ISettingsReader>();
                    using (var scene = root.CreateScope())
                    {
                        var writer = scene.Resolve<ISettingsWriter>();
                        Assert.That(writer, Is.SameAs(reader));
                        writer.SetBgmVolume(0.25f);
                        writer.SetSeVolume(0.75f);
                        writer.SetWheelSensitivity(1.5f);
                        Assert.That(PlayerPrefs.HasKey(key), Is.False);
                        Assert.That(writer.Save(), Is.True);
                        Assert.That(PlayerPrefs.HasKey(key), Is.True);
                        writer.SetSeVolume(0f);
                    }
                    Assert.That(reader.SeVolume.CurrentValue, Is.Zero);
                }

                using var nextRoot = BuildRoot(key);
                var restored = nextRoot.Resolve<ISettingsReader>();
                Assert.That(restored.BgmVolume.CurrentValue, Is.EqualTo(0.25f));
                Assert.That(restored.SeVolume.CurrentValue, Is.EqualTo(0.75f));
                Assert.That(restored.WheelSensitivity.CurrentValue, Is.EqualTo(1.5f));
            }
            finally
            {
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        static IObjectResolver BuildRoot(string key)
        {
            var builder = new ContainerBuilder();
            builder.RegisterSettingsService(key);
            return builder.Build();
        }
    }
}
