using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Contracts.Game
{
    public interface IPracticeOutput
    {
        PracticeLesson Lesson { get; }
        void RequestNext();
        void Finish(bool play);
    }
}
