using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.TypeIII
{
    // 客の反応の絵を選ぶ（仕様書 11.2）。段階の境目は制作データの reactionTiers で、読み込むときに 0〜1 に直してある。
    public sealed class ReactionSlots
    {
        readonly float _great;
        readonly float _good;

        public ReactionSlots(PresentationRules rules)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            _great = rules.GreatThreshold;
            _good = rules.GoodThreshold;
        }

        // 境目ちょうどは上の段階にする。品質が無い・数でない成功は、比べた結果がどちらも偽になり「微妙」になる
        public string SlotFor(string reactionId, float? quality)
        {
            if (reactionId != ReactionIds.Success) return GameSlotIds.ReactionAngry;
            if (quality >= _great) return GameSlotIds.ReactionGreat;
            return quality >= _good ? GameSlotIds.ReactionGood : GameSlotIds.ReactionMeh;
        }
    }
}
