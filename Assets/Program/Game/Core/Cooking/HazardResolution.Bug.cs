namespace Hackathon26Win07.Game.Core.Cooking
{
    internal readonly struct BugResolution
    {
        public int? RemovedId { get; }
        public bool Burned { get; }
        public int MixedCount => RemovedId.HasValue && !Burned ? 1 : 0;

        public BugResolution(int? removedId, bool burned)
        {
            RemovedId = removedId;
            Burned = burned;
        }
    }

    internal static partial class HazardResolution
    {
        // 氷の効果を反映した当該Tickの実効火力と、最大段階の下限を比較する（HOLD-02）。
        public static BugResolution ResolveBug(int id, bool touchesPot, bool touchesFire,
            float effectivePower, float burnMinPower)
        {
            if (touchesFire && effectivePower >= burnMinPower)
                return new BugResolution(id, true);
            return touchesPot ? new BugResolution(id, false) : default;
        }
    }
}
