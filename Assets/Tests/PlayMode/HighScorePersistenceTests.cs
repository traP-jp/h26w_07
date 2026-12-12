using System;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Infrastructure;
using NUnit.Framework;
using UnityEngine;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class HighScorePersistenceTests
    {
        [Test(Description = "W27-03")]
        public void ReloadsOnlyTheRecordAndPreservesSettingsOnReset()
        {
            var key = "W27." + Guid.NewGuid().ToString("N");
            var volumeKey = key + ".Volume";
            try
            {
                PlayerPrefs.SetFloat(volumeKey, 0.25f);
                using (var scope = Build(key))
                {
                    var reader = scope.Resolve<IHighScoreReader>();
                    Assert.That(reader.Get(), Is.Zero);
                    var writer = scope.Resolve<IHighScoreWriter>();
                    Assert.That(writer, Is.SameAs(reader));
                    Assert.That(writer.Submit(850).SaveFailed, Is.False);
                    Assert.That(reader.Get(), Is.EqualTo(850));
                }

                Assert.That(PlayerPrefs.GetInt(key), Is.EqualTo(850));
                using (var scope = Build(key))
                {
                    var reader = scope.Resolve<IHighScoreReader>();
                    Assert.That(reader.Get(), Is.EqualTo(850));
                    var resetter = scope.Resolve<IHighScoreResetter>();
                    Assert.That(resetter, Is.SameAs(reader));
                    Assert.That(resetter.Reset(), Is.True);
                    Assert.That(reader.Get(), Is.Zero);
                }

                using var reloaded = Build(key);
                Assert.That(reloaded.Resolve<IHighScoreReader>().Get(), Is.Zero);
                Assert.That(PlayerPrefs.GetFloat(volumeKey), Is.EqualTo(0.25f));
            }
            finally
            {
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.DeleteKey(volumeKey);
                PlayerPrefs.Save();
            }
        }

        static IObjectResolver Build(string key)
        {
            var builder = new ContainerBuilder();
            builder.RegisterHighScore(key);
            return builder.Build();
        }
    }
}
