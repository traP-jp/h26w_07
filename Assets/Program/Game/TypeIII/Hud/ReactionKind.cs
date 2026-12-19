using Hackathon26Win07.Contracts.Game;

namespace Hackathon26Win07.Game.TypeIII
{
    // 客の反応の4段階（仕様書 11.2）。吹き出しの出方を段階ごとに変えるために View へ渡す。
    // 段階の境目は ReactionSlots が決めるので、ここでは境目を持たず、選ばれた絵のスロットから引く
    public enum ReactionKind { Great, Good, Meh, Angry }

    internal static class ReactionKinds
    {
        internal static ReactionKind FromSlot(string slotId)
        {
            switch (slotId)
            {
                case GameSlotIds.ReactionGreat: return ReactionKind.Great;
                case GameSlotIds.ReactionGood: return ReactionKind.Good;
                case GameSlotIds.ReactionMeh: return ReactionKind.Meh;
                default: return ReactionKind.Angry;
            }
        }
    }
}
