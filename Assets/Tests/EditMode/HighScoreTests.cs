using Hackathon26Win07.Infrastructure;
using NUnit.Framework;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class HighScoreTests
    {
        sealed class RecordingStore : IHighScoreStore
        {
            public int Saved = 100;
            public int Attempts;
            public bool Fail;

            public int Load() => Saved;

            public bool TrySave(int score)
            {
                Attempts++;
                if (Fail) return false;
                Saved = score;
                return true;
            }
        }

        [TestCase(99, 100, false, 0)]
        [TestCase(100, 100, false, 0)]
        [TestCase(101, 101, true, 1)]
        [Description("W27-01")]
        public void SavesOnlyStrictlyHigherScores(int score, int current, bool isNew, int attempts)
        {
            var store = new RecordingStore();
            var service = new HighScoreService(store);
            var update = service.Submit(score);

            Assert.That(update.Previous, Is.EqualTo(100));
            Assert.That(update.Current, Is.EqualTo(current));
            Assert.That(update.IsNewRecord, Is.EqualTo(isNew));
            Assert.That(update.SaveFailed, Is.False);
            Assert.That(service.Get(), Is.EqualTo(current));
            Assert.That(store.Saved, Is.EqualTo(current));
            Assert.That(store.Attempts, Is.EqualTo(attempts));
        }

        [Test(Description = "W27-02")]
        public void FailedSaveReportsTheRecordAndKeepsItInMemory()
        {
            var store = new RecordingStore { Fail = true };
            var service = new HighScoreService(store);
            var update = service.Submit(101);

            Assert.That(update.SaveFailed, Is.True);
            Assert.That(update.Previous, Is.EqualTo(100));
            Assert.That(update.Current, Is.EqualTo(101));
            Assert.That(update.IsNewRecord, Is.True);
            Assert.That(service.Get(), Is.EqualTo(101));
            Assert.That(store.Saved, Is.EqualTo(100));
            Assert.That(service.Submit(101).IsNewRecord, Is.False);
            Assert.That(store.Attempts, Is.EqualTo(1));
        }

        [Test(Description = "W27-02")]
        public void ResetChangesTheRecordOnlyAfterSaveSucceeds()
        {
            var store = new RecordingStore { Fail = true };
            var service = new HighScoreService(store);
            Assert.That(service.Reset(), Is.False);
            Assert.That(service.Get(), Is.EqualTo(100));
            Assert.That(store.Saved, Is.EqualTo(100));

            store.Fail = false;
            Assert.That(service.Reset(), Is.True);
            Assert.That(service.Get(), Is.Zero);
            Assert.That(store.Saved, Is.Zero);
            Assert.That(store.Attempts, Is.EqualTo(2));
        }
    }
}
