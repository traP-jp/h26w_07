using Hackathon26Win07.Contracts.Game;

namespace Hackathon26Win07.Game.TypeIII
{
    // 客の反応の段から、客の顔の絵を選ぶ（仕様書 12.1、W66）。段の境目は ReactionSlots が決める。
    public static class CustomerFaces
    {
        // reaction が null なら、反応なし（注文を待っている間）
        public static string SlotFor(string customerId, ReactionKind? reaction)
        {
            switch (reaction)
            {
                case ReactionKind.Great: return GameSlotIds.CustomerHappy(customerId);
                case ReactionKind.Meh: return GameSlotIds.CustomerMeh(customerId);
                case ReactionKind.Angry: return GameSlotIds.CustomerAngry(customerId);
                // 満足は、待っている間と同じふだんの顔
                default: return GameSlotIds.CustomerCalm(customerId);
            }
        }
    }
}
