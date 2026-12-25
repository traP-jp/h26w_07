using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Contracts.Game
{
    public interface IPracticeEntry
    {
        // 未予約なら null。検証済みの練習は最初の Game で一度だけ消費する。
        PracticeLesson Consume();
    }

    public interface IPracticeOutput
    {
        PracticeLesson Lesson { get; }
        void RequestNext(int stepNumber, int pageIndex);
        void Finish(bool play);
    }
}
