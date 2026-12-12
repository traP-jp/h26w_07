namespace Hackathon26Win07.Game.Core.Random
{
    // SplitMix64。符号なし64 bitの桁あふれも含めて同じSeedから同じ列を返す。
    internal readonly struct RandomState
    {
        public ulong State { get; }

        public RandomState(ulong state) => State = state;

        public (double Sample, RandomState Next) Draw()
        {
            unchecked
            {
                ulong next = State + 0x9e3779b97f4a7c15UL;
                ulong value = next;
                value = (value ^ (value >> 30)) * 0xbf58476d1ce4e5b9UL;
                value = (value ^ (value >> 27)) * 0x94d049bb133111ebUL;
                value ^= value >> 31;
                // 上位53 bitを [0, 1) へ。抽選に使った入力状態には書き戻さない。
                return ((value >> 11) / 9007199254740992d, new RandomState(next));
            }
        }
    }
}
