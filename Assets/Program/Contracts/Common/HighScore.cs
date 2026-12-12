namespace Hackathon26Win07.Contracts.Common
{
    public interface IHighScoreReader
    {
        int Get();
    }

    public interface IHighScoreWriter
    {
        HighScoreUpdate Submit(int score);
    }

    public interface IHighScoreResetter
    {
        bool Reset();
    }

    public sealed class HighScoreUpdate
    {
        public int Previous { get; }
        public int Current { get; }
        public bool IsNewRecord { get; }
        public bool SaveFailed { get; }

        public HighScoreUpdate(int previous, int current, bool isNewRecord, bool saveFailed)
        {
            Previous = previous;
            Current = current;
            IsNewRecord = isNewRecord;
            SaveFailed = saveFailed;
        }
    }
}
